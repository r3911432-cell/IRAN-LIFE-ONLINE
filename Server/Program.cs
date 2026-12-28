using IranLifeOnline.Server;

var builder = WebApplication.CreateBuilder(args);

var maxPlayers = Math.Clamp(
    builder.Configuration.GetValue("GameServer:MaxPlayers", 5),
    1,
    50);

var accessToken = builder.Configuration["GameServer:AccessToken"];
if (string.IsNullOrWhiteSpace(accessToken))
{
    accessToken = Environment.GetEnvironmentVariable("GAME_SERVER_ACCESS_TOKEN");
}

builder.Services.AddSingleton(serviceProvider =>
    new GameHub(
        maxPlayers,
        accessToken ?? string.Empty,
        serviceProvider.GetRequiredService<ILogger<GameHub>>()));

var app = builder.Build();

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

app.MapGet("/status", (GameHub hub) => Results.Ok(new
{
    connectedPlayers = hub.ConnectedPlayers,
    maxPlayers = hub.MaxPlayers,
    protocolVersion = 1,
    features = new[]
    {
        "player-presence",
        "position-sync",
        "synchronized-emotes"
    }
}));

app.Map("/ws", async context =>
{
    var hub = context.RequestServices.GetRequiredService<GameHub>();

    if (!hub.IsConfigured)
    {
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        await context.Response.WriteAsync(
            "Game server access token is not configured. See Server/README.md.");
        return;
    }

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
