using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using IranLifeOnline.Server;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    // All current HTTP endpoints accept only small JSON payloads.
    options.Limits.MaxRequestBodySize = 16 * 1024;
});

var maxPlayers = Math.Clamp(
    builder.Configuration.GetValue("GameServer:MaxPlayers", 30),
    1,
    50);

var authPermitsPerMinute = Math.Clamp(
    builder.Configuration.GetValue("GameServer:AuthPermitsPerMinute", 8),
    8,
    60);

var configuredDataDirectory =
    Environment.GetEnvironmentVariable("GAME_SERVER_DATA_DIR") ??
    builder.Configuration["GameServer:DataDirectory"] ??
    Path.Combine(AppContext.BaseDirectory, "data");

var dataDirectory = Path.GetFullPath(configuredDataDirectory);
var accountStore = await AccountStore.CreateAsync(dataDirectory);
var skinStore = await SkinStore.CreateAsync(dataDirectory);
var careerStore = await CareerStore.CreateAsync(dataDirectory);
var driverLicenseStore = await DriverLicenseStore.CreateAsync(dataDirectory);
var moderationReports = await ModerationReportStore.CreateAsync(dataDirectory);
var phoneStore = await PhoneStore.CreateAsync(dataDirectory);
var finstagramStore = await FinstagramStore.CreateAsync(dataDirectory);
var cityLawStore = await CityLawStore.CreateAsync(dataDirectory);

builder.Services.AddSingleton(accountStore);
builder.Services.AddSingleton(skinStore);
builder.Services.AddSingleton(careerStore);
builder.Services.AddSingleton(driverLicenseStore);
builder.Services.AddSingleton(moderationReports);
builder.Services.AddSingleton(phoneStore);
builder.Services.AddSingleton(finstagramStore);
builder.Services.AddSingleton(cityLawStore);
builder.Services.AddSingleton<LiveKitVoiceService>();
builder.Services.AddSingleton(serviceProvider =>
    new GameHub(
        maxPlayers,
        serviceProvider.GetRequiredService<AccountStore>(),
        serviceProvider.GetRequiredService<SkinStore>(),
        serviceProvider.GetRequiredService<CareerStore>(),
        serviceProvider.GetRequiredService<DriverLicenseStore>(),
        serviceProvider.GetRequiredService<PhoneStore>(),
        serviceProvider.GetRequiredService<LiveKitVoiceService>(),
        serviceProvider.GetRequiredService<CityLawStore>(),
        serviceProvider.GetRequiredService<ILogger<GameHub>>()));
builder.Services.AddHostedService<VoiceSubscriptionBackgroundService>();
builder.Services.AddHostedService<PhoneCallMaintenanceBackgroundService>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = authPermitsPerMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

var app = builder.Build();

var forwardedHeaders = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
    ForwardLimit = 1
};

// The cloud Compose setup gives Caddy this fixed address on a private-only network.
// Do not expose the Kestrel port publicly; only the reverse proxy should reach it.
forwardedHeaders.KnownIPNetworks.Add(
    System.Net.IPNetwork.Parse("172.30.0.0/24"));

app.UseForwardedHeaders(forwardedHeaders);
app.UseRateLimiter();
app.UseWebSockets(new WebSocketOptions
{
    KeepAliveInterval = TimeSpan.FromSeconds(20)
});

app.MapGet("/", () => Results.Ok(new
{
    service = "IRAN-LIFE-ONLINE game server",
    status = "running",
    protocolVersion = 1
}));

app.MapGet("/health", () => Results.Ok(new
{
    status = "ok",
    timestampUtc = DateTimeOffset.UtcNow
}));

app.MapGet("/ready", async (
    AccountStore accounts,
    CareerStore careers,
    CityLawStore cityLaw,
    ModerationReportStore moderationReports,
    HttpContext context) =>
{
    var accountStorageReady = await accounts.CheckStorageReadyAsync(context.RequestAborted);
    var careerStorageReady = await careers.CheckStorageReadyAsync(context.RequestAborted);
    var cityLawStorageReady = await cityLaw.CheckStorageReadyAsync(context.RequestAborted);
    var moderationStorageReady = await moderationReports.CheckStorageReadyAsync(context.RequestAborted);
    if (!accountStorageReady || !careerStorageReady || !cityLawStorageReady || !moderationStorageReady)
    {
        return Results.Problem(
            statusCode: StatusCodes.Status503ServiceUnavailable,
            title: "storage_unavailable",
            detail: "One or more persistent game-data stores are not writable.");
    }

    return Results.Ok(new
    {
        status = "ready",
        storage = "writable",
        accountStorage = "writable",
        careerStorage = "writable",
        cityLawStorage = "writable",
        moderationReportStorage = "writable",
        timestampUtc = DateTimeOffset.UtcNow
    });
});

app.MapGet("/status", (GameHub hub, LiveKitVoiceService voice) => Results.Ok(new
{
    connectedPlayers = hub.ConnectedPlayers,
    maxPlayers = hub.MaxPlayers,
    protocolVersion = 1,
    voiceConfigured = voice.IsConfigured,
    features = voice.IsConfigured
        ? new[]
        {
            "account-registration",
            "account-login",
            "persistent-account-profiles",
            "player-presence",
            "position-sync",
            "synchronized-emotes",
            "persistent-player-skins",
            "synchronized-player-skins",
            "nearby-text-chat",
            "proximity-voice",
            "player-safety-reports",
            "persistent-wallet",
            "server-owned-jobs",
            "ten-isfahan-job-routes",
            "persistent-driving-license",
            "isfahan-safe-spawn-plaza",
            "persistent-story-missions",
            "persistent-vehicle-ownership",
            "networked-owned-vehicles",
            "persistent-property-ownership",
            "purchase-only-homes",
            "nearby-credit-transfers",
            "cooperative-group-jobs",
            "server-priced-item-store",
            "persistent-player-inventory",
            "home-interiors-locked",
            "persistent-fictional-sim-numbers",
            "phone-call-signalling",
            "scooter-beroz-vehicle-recovery",
            "finstagram-photo-posts",
            "server-measured-traffic-citations",
            "police-station-case-processing",
            "timed-city-detention",
            "one-time-lawyer-appeals"
        }
        : new[]
        {
            "account-registration",
            "account-login",
            "persistent-account-profiles",
            "player-presence",
            "position-sync",
            "synchronized-emotes",
            "persistent-player-skins",
            "synchronized-player-skins",
            "nearby-text-chat",
            "player-safety-reports",
            "persistent-wallet",
            "server-owned-jobs",
            "ten-isfahan-job-routes",
            "persistent-driving-license",
            "isfahan-safe-spawn-plaza",
            "persistent-story-missions",
            "persistent-vehicle-ownership",
            "networked-owned-vehicles",
            "persistent-property-ownership",
            "owned-home-interiors",
            "nearby-credit-transfers",
            "cooperative-group-jobs",
            "server-priced-item-store",
            "persistent-player-inventory",
            "private-home-item-storage",
            "persistent-fictional-sim-numbers",
            "phone-call-signalling",
            "scooter-beroz-vehicle-recovery",
            "finstagram-photo-posts",
            "server-measured-traffic-citations",
            "police-station-case-processing",
            "timed-city-detention",
            "one-time-lawyer-appeals"
        }
}));

app.MapPost("/api/auth/register", async (
    RegisterRequest request,
    AccountStore accounts,
    HttpContext context) =>
{
    var result = await accounts.RegisterAsync(
        request.UserName,
        request.DisplayName,
        request.Password,
        context.RequestAborted);

    if (!result.Succeeded)
    {
        var statusCode = result.ErrorCode == "username_taken"
            ? StatusCodes.Status409Conflict
            : StatusCodes.Status400BadRequest;

        return (IResult)Results.Problem(
            statusCode: statusCode,
            title: result.ErrorCode,
            detail: result.Error);
    }

    return Results.Ok(result.Session);
}).RequireRateLimiting("auth");

app.MapPost("/api/auth/login", async (
    LoginRequest request,
    AccountStore accounts,
    HttpContext context) =>
{
    var result = await accounts.LoginAsync(
        request.UserName,
        request.Password,
        context.RequestAborted);

    if (!result.Succeeded)
    {
        return Results.Problem(
            statusCode: StatusCodes.Status401Unauthorized,
            title: result.ErrorCode,
            detail: result.Error);
    }

    return Results.Ok(result.Session);
}).RequireRateLimiting("auth");

app.MapGet("/api/me", (HttpContext context, AccountStore accounts) =>
{
    var token = ReadBearerToken(context);
    var profile = accounts.GetProfileForSession(token);

    if (profile is null)
    {
        return Results.Problem(
            statusCode: StatusCodes.Status401Unauthorized,
            title: "invalid_session",
            detail: "The session is missing, expired, or invalid.");
    }

    return Results.Ok(profile);
});

app.MapPost("/api/auth/logout", (HttpContext context, AccountStore accounts) =>
{
    var token = ReadBearerToken(context);
    if (token is null || !accounts.RevokeSession(token))
    {
        return Results.Problem(
            statusCode: StatusCodes.Status401Unauthorized,
            title: "invalid_session",
            detail: "The session is missing, expired, or invalid.");
    }

    return Results.NoContent();
});

app.MapPost("/api/moderation/report", async (
    ModerationReportRequest request,
    HttpContext context,
    AccountStore accounts,
    GameHub hub,
    ModerationReportStore reports) =>
{
    var profile = accounts.GetProfileForSession(ReadBearerToken(context));
    if (profile is null)
    {
        return Results.Problem(
            statusCode: StatusCodes.Status401Unauthorized,
            title: "invalid_session",
            detail: "Log in before submitting a player report.");
    }

    if (!hub.TryGetPlayerState(profile.AccountId, out var reporterState))
    {
        return Results.Problem(
            statusCode: StatusCodes.Status409Conflict,
            title: "game_connection_required",
            detail: "Join the game world before submitting a player report.");
    }

    if (!Guid.TryParse(request.TargetPlayerId, out var targetPlayerId) ||
        targetPlayerId == profile.AccountId ||
        !hub.TryGetPlayerState(targetPlayerId, out var targetState))
    {
        return Results.Problem(
            statusCode: StatusCodes.Status400BadRequest,
            title: "invalid_report_target",
            detail: "Choose another player who is currently connected to the game.");
    }

    var source = (request.Source ?? string.Empty).Trim().ToLowerInvariant();
    var allowedRadius = source switch
    {
        "voice" => LiveKitVoiceService.ProximityRadius,
        "chat" => 60f,
        _ => 0f
    };

    var dx = reporterState.X - targetState.X;
    var dy = reporterState.Y - targetState.Y;
    var dz = reporterState.Z - targetState.Z;
    var sameArea = reporterState.WorldId == targetState.WorldId &&
                   reporterState.InteriorId == targetState.InteriorId;
    var withinSourceRadius = allowedRadius > 0f &&
        ((dx * dx) + (dy * dy) + (dz * dz)) <= allowedRadius * allowedRadius;

    if (!sameArea || !withinSourceRadius)
    {
        return Results.Problem(
            statusCode: StatusCodes.Status400BadRequest,
            title: "report_target_not_nearby",
            detail: "Reports can only be sent for a player in the relevant nearby area.");
    }

    var result = await reports.SubmitAsync(
        profile.AccountId,
        targetPlayerId,
        request.Category,
        source,
        context.RequestAborted);

    if (!result.Accepted)
    {
        var status = result.ErrorCode == "report_rate_limited"
            ? StatusCodes.Status429TooManyRequests
            : StatusCodes.Status400BadRequest;

        return Results.Problem(
            statusCode: status,
            title: result.ErrorCode,
            detail: "The report could not be accepted.");
    }

    return Results.Ok(new { accepted = true });
});

app.MapPost("/api/finstagram/profile", async (
    FinstagramProfileRequest request,
    HttpContext context,
    AccountStore accounts,
    FinstagramStore finstagram) =>
{
    var profile = accounts.GetProfileForSession(ReadBearerToken(context));
    if (profile is null)
    {
        return Results.Problem(
            statusCode: StatusCodes.Status401Unauthorized,
            title: "invalid_session",
            detail: "Log in before creating a Finstagram profile.");
    }

    var result = await finstagram.CreateOrUpdateProfileAsync(
        profile.AccountId, request.Handle, request.Bio, context.RequestAborted);
    if (!result.Succeeded)
    {
        var status = result.ErrorCode == "finstagram_handle_taken"
            ? StatusCodes.Status409Conflict
            : StatusCodes.Status400BadRequest;
        return Results.Problem(
            statusCode: status,
            title: result.ErrorCode,
            detail: result.Error);
    }

    return Results.Ok(result.Profile);
});

app.MapGet("/api/finstagram/feed", async (
    HttpContext context,
    AccountStore accounts,
    FinstagramStore finstagram) =>
{
    var profile = accounts.GetProfileForSession(ReadBearerToken(context));
    if (profile is null)
    {
        return Results.Problem(
            statusCode: StatusCodes.Status401Unauthorized,
            title: "invalid_session",
            detail: "Log in before opening Finstagram.");
    }

    return Results.Ok(await finstagram.GetFeedAsync(
        profile.AccountId, context.RequestAborted));
});

app.MapPost("/api/finstagram/posts", async (
    HttpContext context,
    AccountStore accounts,
    FinstagramStore finstagram) =>
{
    var profile = accounts.GetProfileForSession(ReadBearerToken(context));
    if (profile is null)
    {
        return Results.Problem(
            statusCode: StatusCodes.Status401Unauthorized,
            title: "invalid_session",
            detail: "Log in before publishing a Finstagram photo.");
    }

    if (!string.Equals(context.Request.ContentType?.Split(';')[0].Trim(),
            "image/jpeg", StringComparison.OrdinalIgnoreCase))
    {
        return Results.Problem(
            statusCode: StatusCodes.Status415UnsupportedMediaType,
            title: "finstagram_jpeg_required",
            detail: "Upload one JPEG captured from the in-game camera.");
    }

    var limitFeature = context.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>();
    if (limitFeature is not null && !limitFeature.IsReadOnly)
    {
        limitFeature.MaxRequestBodySize = FinstagramStore.MaximumPhotoBytes;
    }

    if (context.Request.ContentLength is > FinstagramStore.MaximumPhotoBytes)
    {
        return Results.Problem(
            statusCode: StatusCodes.Status413PayloadTooLarge,
            title: "finstagram_photo_too_large",
            detail: "A Finstagram photo must be 512 KiB or smaller.");
    }

    await using var memory = new MemoryStream();
    var buffer = new byte[16 * 1024];
    while (true)
    {
        var read = await context.Request.Body.ReadAsync(
            buffer.AsMemory(0, buffer.Length), context.RequestAborted);
        if (read == 0)
        {
            break;
        }

        if (memory.Length + read > FinstagramStore.MaximumPhotoBytes)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status413PayloadTooLarge,
                title: "finstagram_photo_too_large",
                detail: "A Finstagram photo must be 512 KiB or smaller.");
        }

        await memory.WriteAsync(buffer.AsMemory(0, read), context.RequestAborted);
    }

    var result = await finstagram.AddPostAsync(
        profile.AccountId,
        context.Request.Query["caption"].ToString(),
        memory.ToArray(),
        context.RequestAborted);

    if (!result.Succeeded)
    {
        var status = result.ErrorCode == "finstagram_daily_limit"
            ? StatusCodes.Status429TooManyRequests
            : StatusCodes.Status400BadRequest;
        return Results.Problem(
            statusCode: status,
            title: result.ErrorCode,
            detail: result.Error);
    }

    return Results.Ok(result.Post);
});

app.MapPost("/api/finstagram/posts/{postId}/like", async (
    string postId,
    HttpContext context,
    AccountStore accounts,
    FinstagramStore finstagram) =>
{
    var profile = accounts.GetProfileForSession(ReadBearerToken(context));
    if (profile is null)
    {
        return Results.Problem(
            statusCode: StatusCodes.Status401Unauthorized,
            title: "invalid_session",
            detail: "Log in before liking a Finstagram post.");
    }

    var result = await finstagram.ToggleLikeAsync(
        profile.AccountId, postId, context.RequestAborted);
    if (!result.Succeeded)
    {
        var status = result.ErrorCode == "finstagram_post_not_found"
            ? StatusCodes.Status404NotFound
            : StatusCodes.Status400BadRequest;
        return Results.Problem(
            statusCode: status,
            title: result.ErrorCode,
            detail: result.Error);
    }

    return Results.Ok(result.Post);
});

app.MapPost("/api/finstagram/follow/{handle}", async (
    string handle,
    HttpContext context,
    AccountStore accounts,
    FinstagramStore finstagram) =>
{
    var profile = accounts.GetProfileForSession(ReadBearerToken(context));
    if (profile is null)
    {
        return Results.Problem(
            statusCode: StatusCodes.Status401Unauthorized,
            title: "invalid_session",
            detail: "Log in before following a Finstagram profile.");
    }

    var result = await finstagram.ToggleFollowAsync(
        profile.AccountId, handle, context.RequestAborted);
    if (!result.Succeeded)
    {
        var status = result.ErrorCode switch
        {
            "finstagram_profile_not_found" => StatusCodes.Status404NotFound,
            "finstagram_cannot_follow_self" => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest
        };
        return Results.Problem(
            statusCode: status,
            title: result.ErrorCode,
            detail: result.Error);
    }

    return Results.Ok(new { isFollowing = result.IsFollowing });
});

app.MapPost("/api/finstagram/posts/{postId}/comments", async (
    string postId,
    FinstagramCommentRequest request,
    HttpContext context,
    AccountStore accounts,
    FinstagramStore finstagram) =>
{
    var profile = accounts.GetProfileForSession(ReadBearerToken(context));
    if (profile is null)
    {
        return Results.Problem(
            statusCode: StatusCodes.Status401Unauthorized,
            title: "invalid_session",
            detail: "Log in before commenting on a Finstagram post.");
    }

    var result = await finstagram.AddCommentAsync(
        profile.AccountId, postId, request.Text, context.RequestAborted);
    if (!result.Succeeded)
    {
        var status = result.ErrorCode switch
        {
            "finstagram_post_not_found" => StatusCodes.Status404NotFound,
            "finstagram_comment_rate_limited" => StatusCodes.Status429TooManyRequests,
            _ => StatusCodes.Status400BadRequest
        };
        return Results.Problem(
            statusCode: status,
            title: result.ErrorCode,
            detail: result.Error);
    }

    return Results.Ok(result.Comment);
});

app.MapGet("/api/finstagram/posts/{postId}/comments", async (
    string postId,
    HttpContext context,
    AccountStore accounts,
    FinstagramStore finstagram) =>
{
    var profile = accounts.GetProfileForSession(ReadBearerToken(context));
    if (profile is null)
    {
        return Results.Problem(
            statusCode: StatusCodes.Status401Unauthorized,
            title: "invalid_session",
            detail: "Log in before viewing Finstagram comments.");
    }

    return Results.Ok(new
    {
        comments = await finstagram.GetCommentsAsync(
            postId, context.RequestAborted)
    });
});

app.MapGet("/api/finstagram/media/{postId}", async (
    string postId,
    HttpContext context,
    AccountStore accounts,
    FinstagramStore finstagram) =>
{
    var profile = accounts.GetProfileForSession(ReadBearerToken(context));
    if (profile is null)
    {
        return Results.Problem(
            statusCode: StatusCodes.Status401Unauthorized,
            title: "invalid_session",
            detail: "Log in before viewing Finstagram photos.");
    }

    var mediaPath = await finstagram.GetMediaPathAsync(
        postId, context.RequestAborted);
    return mediaPath is null
        ? Results.NotFound()
        : Results.File(mediaPath, "image/jpeg");
});

app.MapGet("/api/voice/session", (
    HttpContext context,
    AccountStore accounts,
    GameHub hub,
    LiveKitVoiceService voice) =>
{
    var profile = accounts.GetProfileForSession(ReadBearerToken(context));
    if (profile is null)
    {
        return Results.Problem(
            statusCode: StatusCodes.Status401Unauthorized,
            title: "invalid_session",
            detail: "Log in before requesting voice access.");
    }

    if (!hub.TryGetPlayerState(profile.AccountId, out var playerState))
    {
        return Results.Problem(
            statusCode: StatusCodes.Status409Conflict,
            title: "game_connection_required",
            detail: "Join the game world before requesting voice access.");
    }

    var session = voice.CreateSession(playerState);
    if (session is null)
    {
        return Results.Problem(
            statusCode: StatusCodes.Status503ServiceUnavailable,
            title: "voice_not_configured",
            detail: "The voice service is not configured or this game area is not enabled.");
    }

    return Results.Ok(session);
}).RequireRateLimiting("auth");

app.Map("/ws", async context =>
{
    var hub = context.RequestServices.GetRequiredService<GameHub>();

    if (!context.WebSockets.IsWebSocketRequest)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsync("A WebSocket connection is required.");
        return;
    }

    using var socket = await context.WebSockets.AcceptWebSocketAsync();
    await hub.HandleConnectionAsync(socket, context.RequestAborted);
});

app.Run();

static string? ReadBearerToken(HttpContext context)
{
    var authorization = context.Request.Headers.Authorization.ToString();
    const string prefix = "Bearer ";

    if (!authorization.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
    {
        return null;
    }

    var token = authorization[prefix.Length..].Trim();
    return token.Length is >= 40 and <= 128 ? token : null;
}

internal sealed class FinstagramProfileRequest
{
    public string Handle { get; set; } = string.Empty;
    public string Bio { get; set; } = string.Empty;
}
