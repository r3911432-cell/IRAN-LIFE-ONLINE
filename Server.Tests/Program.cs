using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using IranLifeOnline.Server;

var dataDirectory = Path.Combine(
    Path.GetTempPath(),
    "iran-life-online-tests",
    Guid.NewGuid().ToString("N"));

const string testPassword = "Test-only-password-2030!";

try
{
    var store = await AccountStore.CreateAsync(dataDirectory);

    Require(await store.CheckStorageReadyAsync(),
        "The account storage directory should pass a write readiness probe.");

    var registration = await store.RegisterAsync(
        "Pilot_One",
        "Pilot One",
        testPassword);

    Require(registration.Succeeded, "A valid account should register.");
    var registeredSession = registration.Session
        ?? throw new InvalidOperationException("Registration should issue a session.");

    Require(registeredSession.Profile.UserName == "pilot_one",
        "Usernames should be normalized.");
    Require(store.GetProfileForSession(registeredSession.SessionToken) is not null,
        "A new session should resolve to the account.");

    var registeredFingerprint = store.GetActiveSessionFingerprint(
        registeredSession.SessionToken,
        registeredSession.Profile.AccountId);
    Require(registeredFingerprint is not null &&
            store.IsSessionFingerprintActive(registeredFingerprint, registeredSession.Profile.AccountId),
        "A live game session should be verifiable from its stored fingerprint.");

    var duplicate = await store.RegisterAsync(
        "PILOT_ONE",
        "Another Pilot",
        "Another-test-password-2030!");

    Require(!duplicate.Succeeded && duplicate.ErrorCode == "username_taken",
        "Duplicate usernames should be rejected without regard to case.");

    var concurrentRegistrations = await Task.WhenAll(
        Enumerable.Range(0, 4).Select(index => store.RegisterAsync(
            "Race_Account",
            "Race Pilot",
            $"Race-test-password-{index}-2030!")));

    Require(concurrentRegistrations.Count(result => result.Succeeded) == 1,
        "Only one concurrent registration for a username may succeed.");
    Require(concurrentRegistrations.Count(result =>
            !result.Succeeded && result.ErrorCode == "username_taken") == 3,
        "All other concurrent registrations must receive username_taken.");

    var wrongPassword = await store.LoginAsync("pilot_one", "incorrect-password");
    Require(!wrongPassword.Succeeded && wrongPassword.ErrorCode == "invalid_credentials",
        "Incorrect credentials should not create a session.");

    var accountFile = Path.Combine(dataDirectory, "accounts.json");
    var storedText = await File.ReadAllTextAsync(accountFile);

    Require(!storedText.Contains(testPassword, StringComparison.Ordinal),
        "The account file must never contain a plaintext password.");
    Require(!storedText.Contains(registeredSession.SessionToken, StringComparison.Ordinal),
        "The account file must never contain a live session token.");
    Require(storedText.Contains("passwordHash", StringComparison.OrdinalIgnoreCase),
        "The account file should contain a password hash.");

    var reloadedStore = await AccountStore.CreateAsync(dataDirectory);

    Require(reloadedStore.GetProfileForSession(registeredSession.SessionToken) is null,
        "In-memory sessions should not survive a server restart.");

    var loginAfterRestart = await reloadedStore.LoginAsync("PILOT_ONE", testPassword);

    Require(loginAfterRestart.Succeeded && loginAfterRestart.Session is not null,
        "An account should remain available after reloading the account store.");
    Require(loginAfterRestart.Session!.Profile.AccountId == registeredSession.Profile.AccountId,
        "The account ID should remain stable after reloading.");

    var loginFingerprint = reloadedStore.GetActiveSessionFingerprint(
        loginAfterRestart.Session.SessionToken,
        loginAfterRestart.Session.Profile.AccountId);
    Require(loginFingerprint is not null,
        "An authenticated session should expose a non-secret fingerprint.");
    Require(reloadedStore.RevokeSession(loginAfterRestart.Session.SessionToken),
        "A valid session should be revocable.");
    Require(reloadedStore.GetProfileForSession(loginAfterRestart.Session.SessionToken) is null,
        "A revoked session should no longer resolve.");
    Require(!reloadedStore.IsSessionFingerprintActive(
            loginFingerprint,
            loginAfterRestart.Session.Profile.AccountId),
        "A revoked session fingerprint must no longer be active.");

    Console.WriteLine("PASS: registration and username normalization");
    Console.WriteLine("PASS: duplicate-account and invalid-password rejection");
    Console.WriteLine("PASS: concurrent duplicate registrations are serialized safely");
    Console.WriteLine("PASS: storage write readiness probe");
    Console.WriteLine("PASS: passwords and session tokens are not stored in plaintext");
    Console.WriteLine("PASS: account profile survives store reload");
    Console.WriteLine("PASS: sessions expire on restart and can be revoked");
    Console.WriteLine("All account-store checks passed.");
}
finally
{
    if (Directory.Exists(dataDirectory))
    {
        Directory.Delete(dataDirectory, recursive: true);
    }
}

var corruptedDataDirectory = Path.Combine(
    Path.GetTempPath(),
    "iran-life-online-corrupt-store-tests",
    Guid.NewGuid().ToString("N"));

Directory.CreateDirectory(corruptedDataDirectory);
await File.WriteAllTextAsync(
    Path.Combine(corruptedDataDirectory, "accounts.json"),
    "{ this is not valid JSON");

try
{
    await AccountStore.CreateAsync(corruptedDataDirectory);
    throw new InvalidOperationException(
        "A corrupted account store must not be silently accepted or overwritten.");
}
catch (JsonException)
{
    Console.WriteLine("PASS: corrupted account storage is rejected without reset");
}
finally
{
    if (Directory.Exists(corruptedDataDirectory))
    {
        Directory.Delete(corruptedDataDirectory, recursive: true);
    }
}

await RunCareerEconomyStoreChecksAsync();
await RunPhoneStoreChecksAsync();
await RunFinstagramStoreChecksAsync();
await RunDriverLicenseStoreChecksAsync();
await RunCityLawStoreChecksAsync();
await ModerationReportStoreChecks.RunAsync();

Require(JobCatalog.All.Count == 10 &&
        JobCatalog.All.Select(job => job.JobId).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 10 &&
        JobCatalog.All.All(job => job.Objectives.Length == 3 &&
            job.Objectives.Select(objective => objective.ObjectiveId).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 3),
    "The Isfahan work board must expose ten jobs with three uniquely named ordered checkpoints each.");
Console.WriteLine("PASS: ten server-owned Isfahan jobs and unique route checkpoints");
Require(WorldSafetyCatalog.IsInsideSpawnSafeZone(
            WorldSafetyCatalog.MainWorldId,
            WorldSafetyCatalog.OutdoorAreaId,
            WorldSafetyCatalog.SpawnX,
            WorldSafetyCatalog.SpawnY,
            WorldSafetyCatalog.SpawnZ) &&
        !WorldSafetyCatalog.IsInsideSpawnSafeZone(
            WorldSafetyCatalog.MainWorldId,
            WorldSafetyCatalog.OutdoorAreaId,
            WorldSafetyCatalog.SpawnX + WorldSafetyCatalog.SafeZoneRadius + 1f,
            WorldSafetyCatalog.SpawnY,
            WorldSafetyCatalog.SpawnZ) &&
        !WorldSafetyCatalog.IsInsideSpawnSafeZone(
            WorldSafetyCatalog.MainWorldId,
            "home_private",
            WorldSafetyCatalog.SpawnX,
            WorldSafetyCatalog.SpawnY,
            WorldSafetyCatalog.SpawnZ),
    "The designated Isfahan outdoor arrival plaza must be the only spawn safe-zone area.");
Console.WriteLine("PASS: Isfahan safe spawn plaza boundary checks");

Require(VehicleMovementRules.TryMeasureSpeedKph(
            0f, 0f, 0f, 10f, 0f, 0f, 1.0d, 50f, out var measuredVehicleSpeed) &&
        Math.Abs(measuredVehicleSpeed - 33.3f) < 0.1f,
    "Accepted vehicle speed must be derived from server-observed displacement and elapsed time.");
Require(!VehicleMovementRules.TryMeasureSpeedKph(
            0f, 0f, 0f, 40f, 0f, 0f, 0.1d, 50f, out _),
    "Vehicle movement beyond the server-measured speed envelope must be rejected.");
Require(VehicleMovementRules.TryMeasureSpeedKph(
            0f, 0f, 0f, 0.5f, 0f, 0f, 0.1d, 50f, out var jitterSpeed) &&
        jitterSpeed == 0f,
    "The network-jitter allowance must not inflate measured traffic speed.");
Require(!VehicleMovementRules.TryMeasureSpeedKph(
            0f, 0f, 0f, 1f, 0f, 0f, 0d, 50f, out _),
    "Vehicle speed measurement must reject a zero elapsed interval.");
Console.WriteLine("PASS: server-measured vehicle speed, movement envelope, and jitter handling");

var voicePlayer = new PlayerState(
    Guid.NewGuid(), "Voice A", 0f, 0f, 0f, 0f, "main", "outdoor", null);
var voicePlayerAtEdge = voicePlayer with { X = VoiceProximityRules.Radius };
var voicePlayerOutside = voicePlayer with { X = VoiceProximityRules.Radius + 0.01f };
var voicePlayerOtherWorld = voicePlayer with { WorldId = "private_world" };
var voicePlayerOtherInterior = voicePlayer with { InteriorId = "home_private" };
var voicePlayerInvalidPosition = voicePlayer with { X = float.NaN };

Require(VoiceProximityRules.IsWithinRange(voicePlayer, voicePlayerAtEdge),
    "Players exactly on the configured voice-radius boundary should hear one another.");
Require(!VoiceProximityRules.IsWithinRange(voicePlayer, voicePlayerOutside),
    "Players outside the configured voice radius must not hear one another.");
Require(!VoiceProximityRules.IsWithinRange(voicePlayer, voicePlayerOtherWorld) &&
        !VoiceProximityRules.IsWithinRange(voicePlayer, voicePlayerOtherInterior),
    "Voice must never cross world or interior boundaries.");
Require(!VoiceProximityRules.IsWithinRange(voicePlayer, voicePlayerInvalidPosition),
    "Non-finite player coordinates must never qualify for proximity voice.");
Console.WriteLine("PASS: proximity voice radius, world/interior isolation, and invalid-position rejection");



var serverBaseUrl = Environment.GetEnvironmentVariable("SERVER_BASE_URL");
if (!string.IsNullOrWhiteSpace(serverBaseUrl))
{
    await RunWebSocketIntegrationChecksAsync(serverBaseUrl);
}

static async Task RunWebSocketIntegrationChecksAsync(string baseUrl)
{
    using var httpClient = new HttpClient
    {
        BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/")
    };

    var suffix = Guid.NewGuid().ToString("N")[..8];
    var password = "Integration-test-password-2030!";
    var firstSession = await RegisterTestAccountAsync(
        httpClient, $"ws_one_{suffix}", "WebSocket One", password);
    var secondSession = await RegisterTestAccountAsync(
        httpClient, $"ws_two_{suffix}", "WebSocket Two", password);

    using (var profileRequest = new HttpRequestMessage(
        HttpMethod.Post, "api/finstagram/profile"))
    {
        profileRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", firstSession.SessionToken);
        profileRequest.Content = JsonContent.Create(new
        {
            handle = "ci_" + suffix,
            bio = "Integration test profile"
        });

        using var profileResponse = await httpClient.SendAsync(profileRequest);
        Require(profileResponse.IsSuccessStatusCode,
            "An authenticated account should be able to create a Finstagram profile.");
    }

    using (var secondProfileRequest = new HttpRequestMessage(
        HttpMethod.Post, "api/finstagram/profile"))
    {
        secondProfileRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", secondSession.SessionToken);
        secondProfileRequest.Content = JsonContent.Create(new
        {
            handle = "ci_other_" + suffix,
            bio = "Second integration profile"
        });

        using var secondProfileResponse = await httpClient.SendAsync(secondProfileRequest);
        Require(secondProfileResponse.IsSuccessStatusCode,
            "A second authenticated account should be able to create a Finstagram profile.");
    }

    using (var feedRequest = new HttpRequestMessage(
        HttpMethod.Get, "api/finstagram/feed"))
    {
        feedRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", firstSession.SessionToken);
        using var feedResponse = await httpClient.SendAsync(feedRequest);
        Require(feedResponse.IsSuccessStatusCode,
            "An authenticated account should be able to load its Finstagram feed.");
        using var feedJson = JsonDocument.Parse(
            await feedResponse.Content.ReadAsStringAsync());
        Require(feedJson.RootElement.GetProperty("profile")
                .GetProperty("handle").GetString() == "ci_" + suffix,
            "The Finstagram feed should contain the signed-in account's profile.");
    }

    var testPhoto = CreateLargeTestJpeg();

    string uploadedPostId;
    using (var uploadRequest = new HttpRequestMessage(
        HttpMethod.Post, "api/finstagram/posts?caption=CI%20camera%20photo"))
    {
        uploadRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", firstSession.SessionToken);
        uploadRequest.Content = new ByteArrayContent(testPhoto);
        uploadRequest.Content.Headers.ContentType =
            new MediaTypeHeaderValue("image/jpeg");

        using var uploadResponse = await httpClient.SendAsync(uploadRequest);
        Require(uploadResponse.IsSuccessStatusCode,
            "The dedicated Finstagram JPEG endpoint should accept uploads larger than the default small JSON body limit.");

        using var postJson = JsonDocument.Parse(
            await uploadResponse.Content.ReadAsStringAsync());
        uploadedPostId = postJson.RootElement.GetProperty("postId").GetString()
            ?? throw new InvalidOperationException("The Finstagram post response has no post ID.");
    }

    using (var mediaRequest = new HttpRequestMessage(
        HttpMethod.Get, "api/finstagram/media/" + uploadedPostId))
    {
        mediaRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", firstSession.SessionToken);
        using var mediaResponse = await httpClient.SendAsync(mediaRequest);
        Require(mediaResponse.IsSuccessStatusCode,
            "The authenticated Finstagram media endpoint should return an uploaded photo.");
        var returnedPhoto = await mediaResponse.Content.ReadAsByteArrayAsync();
        Require(returnedPhoto.SequenceEqual(testPhoto),
            "The Finstagram media endpoint should return the exact uploaded bytes.");
    }

    using (var likeRequest = new HttpRequestMessage(
        HttpMethod.Post, "api/finstagram/posts/" + uploadedPostId + "/like"))
    {
        likeRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", firstSession.SessionToken);
        using var likeResponse = await httpClient.SendAsync(likeRequest);
        Require(likeResponse.IsSuccessStatusCode,
            "An authenticated player should be able to like a Finstagram post.");
        using var likeJson = JsonDocument.Parse(await likeResponse.Content.ReadAsStringAsync());
        Require(likeJson.RootElement.GetProperty("likeCount").GetInt32() == 1 &&
                likeJson.RootElement.GetProperty("likedByCurrentUser").GetBoolean(),
            "The Finstagram like endpoint should return the viewer's updated like state.");
    }

    using (var secondLikeRequest = new HttpRequestMessage(
        HttpMethod.Post, "api/finstagram/posts/" + uploadedPostId + "/like"))
    {
        secondLikeRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", secondSession.SessionToken);
        using var secondLikeResponse = await httpClient.SendAsync(secondLikeRequest);
        Require(secondLikeResponse.IsSuccessStatusCode,
            "A second authenticated player should be able to like the same post.");
        using var secondLikeJson = JsonDocument.Parse(
            await secondLikeResponse.Content.ReadAsStringAsync());
        Require(secondLikeJson.RootElement.GetProperty("likeCount").GetInt32() == 2 &&
                secondLikeJson.RootElement.GetProperty("likedByCurrentUser").GetBoolean(),
            "Finstagram likes should be counted per account without overwriting another player's like.");
    }

    using (var unlikeRequest = new HttpRequestMessage(
        HttpMethod.Post, "api/finstagram/posts/" + uploadedPostId + "/like"))
    {
        unlikeRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", firstSession.SessionToken);
        using var unlikeResponse = await httpClient.SendAsync(unlikeRequest);
        Require(unlikeResponse.IsSuccessStatusCode,
            "The author should be able to remove their own like.");
        using var unlikeJson = JsonDocument.Parse(await unlikeResponse.Content.ReadAsStringAsync());
        Require(unlikeJson.RootElement.GetProperty("likeCount").GetInt32() == 1 &&
                !unlikeJson.RootElement.GetProperty("likedByCurrentUser").GetBoolean(),
            "Toggling a like a second time should remove only the current account's like.");
    }

    using (var commentRequest = new HttpRequestMessage(
        HttpMethod.Post, "api/finstagram/posts/" + uploadedPostId + "/comments"))
    {
        commentRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", firstSession.SessionToken);
        commentRequest.Content = JsonContent.Create(new { text = "Great in-game photo!" });
        using var commentResponse = await httpClient.SendAsync(commentRequest);
        Require(commentResponse.IsSuccessStatusCode,
            "An authenticated player with a Finstagram profile should be able to comment.");
    }

    using (var secondCommentRequest = new HttpRequestMessage(
        HttpMethod.Post, "api/finstagram/posts/" + uploadedPostId + "/comments"))
    {
        secondCommentRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", secondSession.SessionToken);
        secondCommentRequest.Content = JsonContent.Create(new { text = "Looks like a fun place." });
        using var secondCommentResponse = await httpClient.SendAsync(secondCommentRequest);
        Require(secondCommentResponse.IsSuccessStatusCode,
            "A second authenticated player should be able to comment on the same post.");
    }

    using (var commentsRequest = new HttpRequestMessage(
        HttpMethod.Get, "api/finstagram/posts/" + uploadedPostId + "/comments"))
    {
        commentsRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", firstSession.SessionToken);
        using var commentsResponse = await httpClient.SendAsync(commentsRequest);
        Require(commentsResponse.IsSuccessStatusCode,
            "Authenticated players should be able to load Finstagram comments.");
        using var commentsJson = JsonDocument.Parse(await commentsResponse.Content.ReadAsStringAsync());
        Require(commentsJson.RootElement.GetProperty("comments").GetArrayLength() == 2,
            "The Finstagram comments endpoint should return comments from both accounts.");
    }

    using (var followRequest = new HttpRequestMessage(
        HttpMethod.Post, "api/finstagram/follow/ci_other_" + suffix))
    {
        followRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", firstSession.SessionToken);
        using var followResponse = await httpClient.SendAsync(followRequest);
        Require(followResponse.IsSuccessStatusCode,
            "An authenticated Finstagram player should be able to follow another profile.");
        using var followJson = JsonDocument.Parse(await followResponse.Content.ReadAsStringAsync());
        Require(followJson.RootElement.GetProperty("isFollowing").GetBoolean(),
            "The follow endpoint should return the new following state.");
    }

    using (var unfollowRequest = new HttpRequestMessage(
        HttpMethod.Post, "api/finstagram/follow/ci_other_" + suffix))
    {
        unfollowRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", firstSession.SessionToken);
        using var unfollowResponse = await httpClient.SendAsync(unfollowRequest);
        Require(unfollowResponse.IsSuccessStatusCode,
            "An authenticated Finstagram player should be able to unfollow a profile.");
        using var unfollowJson = JsonDocument.Parse(await unfollowResponse.Content.ReadAsStringAsync());
        Require(!unfollowJson.RootElement.GetProperty("isFollowing").GetBoolean(),
            "Toggling the follow endpoint again should remove the relationship.");
    }

    var serverUri = new Uri(httpClient.BaseAddress!, "/ws");
    var builder = new UriBuilder(serverUri)
    {
        Scheme = serverUri.Scheme == "https" ? "wss" : "ws"
    };

    using var firstSocket = new ClientWebSocket();
    using var secondSocket = new ClientWebSocket();
    var extraSockets = new List<ClientWebSocket>();

    await firstSocket.ConnectAsync(builder.Uri, CancellationToken.None);
    await SendJsonAsync(firstSocket, new
    {
        type = "join",
        sessionToken = firstSession.SessionToken
    });

    using (await ReceiveExpectedMessageAsync(firstSocket, "welcome"))
    {
    }

    using (await ReceiveExpectedMessageAsync(firstSocket, "worldSnapshot"))
    {
    }

    await secondSocket.ConnectAsync(builder.Uri, CancellationToken.None);
    await SendJsonAsync(secondSocket, new
    {
        type = "join",
        sessionToken = secondSession.SessionToken
    });

    using (await ReceiveExpectedMessageAsync(secondSocket, "welcome"))
    {
    }

    using (await ReceiveExpectedMessageAsync(secondSocket, "worldSnapshot"))
    {
    }

    using (await ReceiveExpectedMessageAsync(firstSocket, "playerJoined"))
    {
    }

    await SendJsonAsync(secondSocket, new
    {
        type = "vehiclemove",
        vehicleNetworkId = "test_vehicle",
        x = 1.0f,
        y = 0.0f,
        z = 1.0f,
        heading = 0.0f,
        speedKph = 0.0f
    });

    using (var licenseRequired = await ReceiveExpectedMessageAsync(secondSocket, "error"))
    {
        Require(licenseRequired.RootElement.GetProperty("code").GetString() == "driver_license_required",
            "A player without the game driving license must not move vehicles on the server.");
    }

    await SendJsonAsync(secondSocket, new
    {
        type = "economy",
        action = "enterProperty"
    });

    using (var homeLocked = await ReceiveExpectedMessageAsync(secondSocket, "error"))
    {
        Require(homeLocked.RootElement.GetProperty("code").GetString() == "no_active_owned_home",
            "The home-entry route must now reach the server-owned property gate and reject accounts without an active owned home.");
    }

    await SendJsonAsync(secondSocket, new
    {
        type = "move",
        x = 6.0f,
        y = 0.0f,
        z = 0.0f,
        heading = 90.0f,
        worldId = "invented_world",
        interiorId = "private_room"
    });

    using (var areaError = await ReceiveExpectedMessageAsync(secondSocket, "error"))
    {
        Require(areaError.RootElement.GetProperty("code").GetString() == "area_not_available",
            "A client must not invent a world or interior identifier.");
    }

    await SendJsonAsync(secondSocket, new
    {
        type = "move",
        x = 80.0f,
        y = 0.0f,
        z = 0.0f,
        heading = 90.0f,
        worldId = "main",
        interiorId = "outdoor"
    });

    using (var corrected = await ReceiveExpectedMessageAsync(secondSocket, "positionCorrected"))
    {
        Require(Math.Abs(corrected.RootElement.GetProperty("x").GetSingle()) < 0.001f,
            "A teleport attempt must be corrected to the last server-accepted position.");
    }

    await SendJsonAsync(secondSocket, new
    {
        type = "move",
        x = 0.5f,
        y = 0.0f,
        z = 0.0f,
        heading = 90.0f,
        worldId = "main",
        interiorId = "outdoor"
    });

    using (var moved = await ReceiveExpectedMessageAsync(firstSocket, "playerMoved"))
    {
        var player = moved.RootElement.GetProperty("player");
        Require(Math.Abs(player.GetProperty("x").GetSingle() - 0.5f) < 0.001f,
            "The other player should receive a valid nearby movement update.");
    }

    await SendJsonAsync(secondSocket, new
    {
        type = "emote",
        emoteId = "wave"
    });

    using (var emote = await ReceiveExpectedMessageAsync(firstSocket, "playerEmote"))
    {
        Require(emote.RootElement.GetProperty("emoteId").GetString() == "wave",
            "The nearby player should receive the synchronized emote.");
    }

    await SendJsonAsync(secondSocket, new
    {
        type = "move",
        x = 1.0f,
        y = 0.0f,
        z = 0.0f,
        heading = 90.0f,
        worldId = "main",
        interiorId = "outdoor"
    });

    using (var movedAfterGesture = await ReceiveExpectedMessageAsync(firstSocket, "playerMoved"))
    {
        var player = movedAfterGesture.RootElement.GetProperty("player");
        Require(Math.Abs(player.GetProperty("x").GetSingle() - 1.0f) < 0.001f,
            "The next valid movement update should advance from the corrected position.");
        Require(player.GetProperty("activeEmote").ValueKind == JsonValueKind.Null,
            "A one-shot gesture must not remain in persistent player state or replay on movement.");
    }

    // The server intentionally rate-limits emotes to one event per 900 ms.
    await Task.Delay(TimeSpan.FromMilliseconds(1000));

    await SendJsonAsync(secondSocket, new
    {
        type = "emote",
        emoteId = "dance"
    });

    using (var dance = await ReceiveExpectedMessageAsync(firstSocket, "playerEmote"))
    {
        Require(dance.RootElement.GetProperty("emoteId").GetString() == "dance",
            "The server should synchronize the added dance emote.");
    }

    // Keep the first two test accounts connected and add 28 more.
    Guid? disconnectedPlayerId = null;
    AuthSession? disconnectedSession = null;
    // CI configures the server cap to 30 and auth test budget to 40/minute.
    for (var index = 0; index < 28; index++)
    {
        var extraSession = await RegisterTestAccountAsync(
            httpClient,
            $"ws_extra_{index:D2}_{suffix}",
            $"Load Player {index:D2}",
            password);
        if (index == 0)
        {
            disconnectedPlayerId = extraSession.Profile.AccountId;
            disconnectedSession = extraSession;
        }

        var extraSocket = new ClientWebSocket();
        await extraSocket.ConnectAsync(builder.Uri, CancellationToken.None);
        extraSockets.Add(extraSocket);
        await SendJsonAsync(extraSocket, new
        {
            type = "join",
            sessionToken = extraSession.SessionToken
        });

        using (await ReceiveExpectedMessageAsync(extraSocket, "welcome")) { }
        using (await ReceiveExpectedMessageAsync(extraSocket, "careerState")) { }
        using (await ReceiveExpectedMessageAsync(extraSocket, "economyState")) { }
        using (await ReceiveExpectedMessageAsync(extraSocket, "inventoryState")) { }
        using (await ReceiveExpectedMessageAsync(extraSocket, "missionState")) { }
        using (await ReceiveExpectedMessageAsync(extraSocket, "worldSnapshot")) { }
        using (await ReceiveExpectedMessageAsync(extraSocket, "vehicleSnapshot")) { }
    }

    // Each established client receives one playerJoined event per extra account.
    for (var index = 0; index < 28; index++)
    {
        using (await ReceiveExpectedMessageAsync(firstSocket, "playerJoined")) { }
        using (await ReceiveExpectedMessageAsync(secondSocket, "playerJoined")) { }
    }

    using (var statusResponse = await httpClient.GetAsync("status"))
    {
        statusResponse.EnsureSuccessStatusCode();
        using var statusJson = JsonDocument.Parse(
            await statusResponse.Content.ReadAsStringAsync());
        Require(statusJson.RootElement.GetProperty("connectedPlayers").GetInt32() == 30 &&
                statusJson.RootElement.GetProperty("maxPlayers").GetInt32() == 30,
            "The server must hold 30 simultaneous authenticated WebSocket players.");
    }

    var overflowSession = await RegisterTestAccountAsync(
        httpClient, $"ws_overflow_{suffix}", "Overflow Player", password);
    using (var overflowSocket = new ClientWebSocket())
    {
        await overflowSocket.ConnectAsync(builder.Uri, CancellationToken.None);
        await SendJsonAsync(overflowSocket, new
        {
            type = "join",
            sessionToken = overflowSession.SessionToken
        });

        using var fullResponse = await ReceiveExpectedMessageAsync(overflowSocket, "error");
        Require(fullResponse.RootElement.GetProperty("code").GetString() == "server_full",
            "The 31st player must be rejected when the server is configured for 30 players.");
    }

    // A normal WebSocket close must release the server slot and notify the remaining players.
    await extraSockets[0].CloseOutputAsync(
        WebSocketCloseStatus.NormalClosure,
        "disconnect cleanup integration check",
        CancellationToken.None);

    using (var disconnected = await ReceiveExpectedMessageAsync(firstSocket, "playerLeft"))
    {
        Require(disconnected.RootElement.GetProperty("playerId").GetGuid() == disconnectedPlayerId,
            "The server should publish the exact ID of the disconnected player.");
    }

    using (var afterDisconnectResponse = await httpClient.GetAsync("status"))
    {
        afterDisconnectResponse.EnsureSuccessStatusCode();
        using var afterDisconnectJson = JsonDocument.Parse(
            await afterDisconnectResponse.Content.ReadAsStringAsync());
        Require(afterDisconnectJson.RootElement.GetProperty("connectedPlayers").GetInt32() == 29,
            "A normally disconnected WebSocket player must release their server slot.");
    }

    // The same authenticated account should be able to reconnect after a normal disconnect.
    var sessionToReconnect = disconnectedSession
        ?? throw new InvalidOperationException("The disconnected integration account was not captured.");
    var reconnectedSocket = new ClientWebSocket();
    extraSockets.Add(reconnectedSocket);
    await reconnectedSocket.ConnectAsync(builder.Uri, CancellationToken.None);
    await SendJsonAsync(reconnectedSocket, new
    {
        type = "join",
        sessionToken = sessionToReconnect.SessionToken
    });

    using (await ReceiveExpectedMessageAsync(reconnectedSocket, "welcome")) { }
    using (await ReceiveExpectedMessageAsync(reconnectedSocket, "careerState")) { }
    using (await ReceiveExpectedMessageAsync(reconnectedSocket, "economyState")) { }
    using (await ReceiveExpectedMessageAsync(reconnectedSocket, "inventoryState")) { }
    using (await ReceiveExpectedMessageAsync(reconnectedSocket, "missionState")) { }
    using (await ReceiveExpectedMessageAsync(reconnectedSocket, "worldSnapshot")) { }
    using (await ReceiveExpectedMessageAsync(reconnectedSocket, "vehicleSnapshot")) { }

    using (var reconnectJoined = await ReceiveExpectedMessageAsync(firstSocket, "playerJoined"))
    {
        Require(reconnectJoined.RootElement.GetProperty("player").GetProperty("playerId").GetGuid() ==
                sessionToReconnect.Profile.AccountId,
            "The original player should be allowed back into the server after disconnecting.");
    }
    using (await ReceiveExpectedMessageAsync(secondSocket, "playerJoined")) { }

    using (var afterReconnectResponse = await httpClient.GetAsync("status"))
    {
        afterReconnectResponse.EnsureSuccessStatusCode();
        using var afterReconnectJson = JsonDocument.Parse(
            await afterReconnectResponse.Content.ReadAsStringAsync());
        Require(afterReconnectJson.RootElement.GetProperty("connectedPlayers").GetInt32() == 30,
            "A disconnected account must be able to reclaim the released slot.");
    }

    using (var logoutRequest = new HttpRequestMessage(HttpMethod.Post, "api/auth/logout"))
    {
        logoutRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", secondSession.SessionToken);
        using var logoutResponse = await httpClient.SendAsync(logoutRequest);
        Require(logoutResponse.StatusCode == System.Net.HttpStatusCode.NoContent,
            "A logged-in user should be able to revoke the active session.");
    }

    await SendJsonAsync(secondSocket, new { type = "ping" });
    using (var revoked = await ReceiveExpectedMessageAsync(secondSocket, "error"))
    {
        Require(revoked.RootElement.GetProperty("code").GetString() == "session_revoked",
            "A logged-out WebSocket client must not keep issuing game commands.");
    }

    using (var playerLeft = await ReceiveExpectedMessageAsync(firstSocket, "playerLeft"))
    {
        Require(playerLeft.RootElement.GetProperty("playerId").GetGuid() ==
                secondSession.Profile.AccountId,
            "The remaining client should be notified when a logged-out player is removed.");
    }

    foreach (var extraSocket in extraSockets)
    {
        try
        {
            if (extraSocket.State == WebSocketState.Open)
            {
                await extraSocket.CloseOutputAsync(
                    WebSocketCloseStatus.NormalClosure,
                    "integration test complete",
                    CancellationToken.None);
            }
        }
        finally
        {
            extraSocket.Dispose();
        }
    }

    await firstSocket.CloseOutputAsync(
        WebSocketCloseStatus.NormalClosure,
        "integration test complete",
        CancellationToken.None);

    Console.WriteLine("PASS: 30 simultaneous authenticated players and server-full rejection");
    Console.WriteLine("PASS: player movement is broadcast to the other client");
    Console.WriteLine("PASS: nearby emote events reach the other client");
    Console.WriteLine("PASS: logout revokes WebSocket commands and notifies remaining clients");
}

static byte[] CreateSmallTestJpeg()
{
    const string base64 =
        "/9j/4AAQSkZJRgABAQAAAQABAAD/2wBDAFA3PEY8MlBGQUZaVVBfeMiCeG5uePWvuZHI////////////////////////////////////////////////////2wBDAVVaWnhpeOuCguv/////////////////////////////////////////////////////////////////////////wAARCAACAAIDASIAAhEBAxEB/8QAFQABAQAAAAAAAAAAAAAAAAAAAAP/xAAUEAEAAAAAAAAAAAAAAAAAAAAA/8QAFAEBAAAAAAAAAAAAAAAAAAAAAv/EABQRAQAAAAAAAAAAAAAAAAAAAAD/2gAMAwEAAhEDEQA/AJgAT//Z";
    return Convert.FromBase64String(base64);
}

static byte[] CreateLargeTestJpeg()
{
    const int desiredLength = 40 * 1024;
    var jpeg = CreateSmallTestJpeg();
    var appPayloadLength = desiredLength - jpeg.Length - 4;
    var appSegmentLength = appPayloadLength + 2;
    if (appPayloadLength < 0 || appSegmentLength > ushort.MaxValue)
    {
        throw new InvalidOperationException("The generated JPEG APP segment length is invalid.");
    }

    var result = new byte[desiredLength];
    result[0] = jpeg[0];
    result[1] = jpeg[1];
    result[2] = 0xFF;
    result[3] = 0xEF; // APP15 metadata segment.
    result[4] = (byte)(appSegmentLength >> 8);
    result[5] = (byte)appSegmentLength;
    jpeg.AsSpan(2).CopyTo(result.AsSpan(6 + appPayloadLength));
    return result;
}

static async Task<AuthSession> RegisterTestAccountAsync(
    HttpClient httpClient,
    string userName,
    string displayName,
    string password)
{
    using var response = await httpClient.PostAsJsonAsync(
        "api/auth/register",
        new RegisterRequest(userName, displayName, password));

    var responseText = await response.Content.ReadAsStringAsync();
    if (!response.IsSuccessStatusCode)
    {
        throw new InvalidOperationException(
            $"Test account registration failed ({(int)response.StatusCode}): {responseText}");
    }

    return JsonSerializer.Deserialize<AuthSession>(
        responseText,
        new JsonSerializerOptions(JsonSerializerDefaults.Web))
        ?? throw new InvalidOperationException("The server returned an empty auth session.");
}

static async Task SendJsonAsync(WebSocket socket, object payload)
{
    var bytes = JsonSerializer.SerializeToUtf8Bytes(
        payload,
        new JsonSerializerOptions(JsonSerializerDefaults.Web));

    await socket.SendAsync(
        new ArraySegment<byte>(bytes),
        WebSocketMessageType.Text,
        endOfMessage: true,
        CancellationToken.None);
}

static async Task<JsonDocument> ReceiveExpectedMessageAsync(
    WebSocket socket,
    string expectedType)
{
    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
    var buffer = new byte[4096];
    using var stream = new MemoryStream();

    while (true)
    {
        var result = await socket.ReceiveAsync(
            new ArraySegment<byte>(buffer),
            timeout.Token);

        if (result.MessageType == WebSocketMessageType.Close)
        {
            throw new InvalidOperationException(
                $"WebSocket closed before '{expectedType}' was received.");
        }

        if (result.MessageType != WebSocketMessageType.Text ||
            stream.Length + result.Count > 8 * 1024)
        {
            throw new InvalidOperationException("The server returned an invalid test message.");
        }

        stream.Write(buffer, 0, result.Count);
        if (!result.EndOfMessage)
        {
            continue;
        }

        var document = JsonDocument.Parse(stream.ToArray());
        var actualType = document.RootElement.TryGetProperty("type", out var typeProperty)
            ? typeProperty.GetString()
            : null;

        if (actualType == "error" && expectedType != "error")
        {
            var message = document.RootElement.TryGetProperty("message", out var messageProperty)
                ? messageProperty.GetString()
                : "Unknown server error.";
            document.Dispose();
            throw new InvalidOperationException($"Server returned an error: {message}");
        }

        if (actualType == expectedType)
        {
            return document;
        }

        document.Dispose();
        stream.SetLength(0);
    }
}

static async Task RunDriverLicenseStoreChecksAsync()
{
    var dataDirectory = Path.Combine(
        Path.GetTempPath(),
        "iran-life-online-driver-license-tests",
        Guid.NewGuid().ToString("N"));

    try
    {
        var store = await DriverLicenseStore.CreateAsync(dataDirectory);
        var accountId = Guid.NewGuid();
        var initial = await store.GetSnapshotAsync(accountId);
        var started = await store.StartTestAsync(accountId);
        var wrongOrder = await store.CompleteCheckpointAsync(
            accountId, DrivingTestCatalog.All[1].ObjectiveId);

        Require(!initial.HasDriverLicense &&
                started.Succeeded &&
                started.Snapshot.TestInProgress &&
                started.Snapshot.NextObjectiveId == DrivingTestCatalog.All[0].ObjectiveId &&
                !wrongOrder.Succeeded &&
                wrongOrder.ErrorCode == "driving_test_wrong_checkpoint",
            "A new account must start without a driving license and the server must enforce checkpoint order.");

        var finalResult = started;
        foreach (var checkpoint in DrivingTestCatalog.All)
        {
            // Leave a small margin beyond the server threshold to avoid timer/scheduler jitter on CI runners.
            await Task.Delay(TimeSpan.FromSeconds(checkpoint.MinimumSeconds) + TimeSpan.FromMilliseconds(250));
            finalResult = await store.CompleteCheckpointAsync(
                accountId, checkpoint.ObjectiveId);
            Require(finalResult.Succeeded,
                "A correctly ordered checkpoint must be accepted after the server minimum time.");
        }

        Require(finalResult.LicenseGranted &&
                finalResult.Snapshot.HasDriverLicense &&
                !finalResult.Snapshot.TestInProgress,
            "The third completed checkpoint must issue the persistent game driving license.");

        var reloaded = await DriverLicenseStore.CreateAsync(dataDirectory);
        var persisted = await reloaded.GetSnapshotAsync(accountId);
        var repeatedStart = await reloaded.StartTestAsync(accountId);
        Require(persisted.HasDriverLicense &&
                persisted.LicenseIssuedAtUtc is not null &&
                !repeatedStart.Succeeded &&
                repeatedStart.ErrorCode == "driver_license_already_issued",
            "An issued driving license must survive a store reload and cannot be re-issued.");

        Console.WriteLine("PASS: ordered driving test, minimum checkpoint timing and persistent license");
    }
    finally
    {
        if (Directory.Exists(dataDirectory))
        {
            Directory.Delete(dataDirectory, recursive: true);
        }
    }
}

static async Task RunFinstagramStoreChecksAsync()
{
    var dataDirectory = Path.Combine(
        Path.GetTempPath(),
        "iran-life-online-finstagram-tests",
        Guid.NewGuid().ToString("N"));

    try
    {
        var store = await FinstagramStore.CreateAsync(dataDirectory);
        var firstAccount = Guid.NewGuid();
        var secondAccount = Guid.NewGuid();
        var photoBytes = CreateSmallTestJpeg();

        var missingProfilePost = await store.AddPostAsync(
            firstAccount, "hello", photoBytes);
        var firstProfile = await store.CreateOrUpdateProfileAsync(
            firstAccount, "@isfahan_player", "Exploring the city");
        var duplicateHandle = await store.CreateOrUpdateProfileAsync(
            secondAccount, "ISFAHAN_PLAYER", "Another account");
        var invalidHandle = await store.CreateOrUpdateProfileAsync(
            secondAccount, "bad handle", "Invalid");

        Require(!missingProfilePost.Succeeded &&
                missingProfilePost.ErrorCode == "finstagram_profile_required" &&
                firstProfile.Succeeded &&
                firstProfile.Profile?.Handle == "isfahan_player" &&
                !duplicateHandle.Succeeded &&
                duplicateHandle.ErrorCode == "finstagram_handle_taken" &&
                !invalidHandle.Succeeded &&
                invalidHandle.ErrorCode == "invalid_finstagram_handle",
            "Finstagram must require a profile and reserve unique valid handles per account.");

        Require(JpegImageValidator.TryGetDimensions(photoBytes, out var photoWidth, out var photoHeight) &&
                photoWidth == 2 && photoHeight == 2,
            "The Finstagram JPEG validator should read valid image dimensions.");

        var malformedJpeg = new byte[] { 0xFF, 0xD8, 0xFF, 0xD9 };
        var truncatedJpeg = photoBytes[..^2];
        var oversizedDimensionJpeg = (byte[])photoBytes.Clone();
        var startOfFrame = -1;
        for (var index = 0; index < oversizedDimensionJpeg.Length - 1; index++)
        {
            if (oversizedDimensionJpeg[index] == 0xFF &&
                oversizedDimensionJpeg[index + 1] == 0xC0)
            {
                startOfFrame = index;
                break;
            }
        }

        Require(startOfFrame >= 0,
            "The JPEG fixture should contain a baseline Start Of Frame marker.");
        oversizedDimensionJpeg[startOfFrame + 7] = 0x07;
        oversizedDimensionJpeg[startOfFrame + 8] = 0x81; // 1921 pixels wide.

        Require(!JpegImageValidator.TryGetDimensions(malformedJpeg, out _, out _) &&
                !JpegImageValidator.TryGetDimensions(truncatedJpeg, out _, out _) &&
                !JpegImageValidator.TryGetDimensions(oversizedDimensionJpeg, out _, out _),
            "Malformed, truncated and over-dimension JPEG uploads must be rejected.");

        var firstPost = await store.AddPostAsync(
            firstAccount, "  Sunset over the square  ", photoBytes);
        var invalidPhoto = await store.AddPostAsync(
            firstAccount, "Bad image", malformedJpeg);
        var invalidCaption = await store.AddPostAsync(
            firstAccount, new string('x', 161), photoBytes);

        Require(firstPost.Succeeded &&
                firstPost.Post?.Handle == "isfahan_player" &&
                firstPost.Post.Caption == "Sunset over the square" &&
                !invalidPhoto.Succeeded &&
                invalidPhoto.ErrorCode == "invalid_finstagram_photo" &&
                !invalidCaption.Succeeded &&
                invalidCaption.ErrorCode == "invalid_finstagram_caption",
            "Finstagram publishing must validate JPEG structure/dimensions, caption length and profile ownership.");

        var mediaPath = await store.GetMediaPathAsync(firstPost.Post!.PostId);
        Require(mediaPath is not null &&
                File.Exists(mediaPath) &&
                (await File.ReadAllBytesAsync(mediaPath)).SequenceEqual(photoBytes),
            "Finstagram media must be stored under a server-generated media ID.");

        var secondProfile = await store.CreateOrUpdateProfileAsync(
            secondAccount, "other_player", "Another city explorer");
        var secondPost = await store.AddPostAsync(
            secondAccount, "Another city photo", photoBytes);
        var firstComment = await store.AddCommentAsync(
            firstAccount, firstPost.Post.PostId, "Beautiful view!");
        var rateLimitedComment = await store.AddCommentAsync(
            firstAccount, firstPost.Post.PostId, "Second message too soon");
        var secondComment = await store.AddCommentAsync(
            secondAccount, firstPost.Post.PostId, "I like this place.");
        var invalidComment = await store.AddCommentAsync(
            secondAccount, firstPost.Post.PostId, "   ");
        var comments = await store.GetCommentsAsync(firstPost.Post.PostId);
        var feed = await store.GetFeedAsync(firstAccount);
        Require(secondProfile.Succeeded &&
                firstComment.Succeeded &&
                rateLimitedComment.ErrorCode == "finstagram_comment_rate_limited" &&
                secondComment.Succeeded &&
                invalidComment.ErrorCode == "invalid_finstagram_comment" &&
                comments.Length == 2 &&
                comments[0].Handle == "isfahan_player" &&
                comments[1].Handle == "other_player" &&
                feed.Profile?.Handle == "isfahan_player" &&
                feed.Posts.Length == 2 &&
                feed.Posts.Any(post => post.PostId == firstPost.Post.PostId && post.CommentCount == 2) &&
                feed.Posts.Any(post => post.PostId == secondPost.Post!.PostId),
            "Finstagram comments must validate text, enforce per-account cooldown, return ordered comments and update feed counts.");

        var authorLike = await store.ToggleLikeAsync(firstAccount, firstPost.Post.PostId);
        var secondPlayerLike = await store.ToggleLikeAsync(secondAccount, firstPost.Post.PostId);
        var authorUnlike = await store.ToggleLikeAsync(firstAccount, firstPost.Post.PostId);
        var invalidLike = await store.ToggleLikeAsync(secondAccount, "not-a-post");
        Require(authorLike.Succeeded &&
                authorLike.Post?.LikeCount == 1 &&
                authorLike.Post.LikedByCurrentUser &&
                secondPlayerLike.Succeeded &&
                secondPlayerLike.Post?.LikeCount == 2 &&
                secondPlayerLike.Post.LikedByCurrentUser &&
                authorUnlike.Succeeded &&
                authorUnlike.Post?.LikeCount == 1 &&
                !authorUnlike.Post.LikedByCurrentUser &&
                !invalidLike.Succeeded &&
                invalidLike.ErrorCode == "invalid_finstagram_post",
            "Finstagram likes must toggle per account, return viewer state and reject invalid post IDs.");

        var follow = await store.ToggleFollowAsync(firstAccount, "@other_player");
        var selfFollow = await store.ToggleFollowAsync(firstAccount, "isfahan_player");
        var unfollow = await store.ToggleFollowAsync(firstAccount, "other_player");
        var followAgain = await store.ToggleFollowAsync(firstAccount, "other_player");
        var updatedProfile = await store.CreateOrUpdateProfileAsync(
            firstAccount, "isfahan_player", "Updated profile bio");
        var followedFeed = await store.GetFeedAsync(firstAccount);
        Require(secondPost.Succeeded &&
                follow.Succeeded && follow.IsFollowing &&
                selfFollow.ErrorCode == "finstagram_cannot_follow_self" &&
                unfollow.Succeeded && !unfollow.IsFollowing &&
                followAgain.Succeeded && followAgain.IsFollowing &&
                updatedProfile.Succeeded &&
                followedFeed.Posts.Single(post => post.PostId == secondPost.Post!.PostId).IsFollowingAuthor,
            "Finstagram follow toggles must persist per account, reject self-follow and expose author follow state.");

        var reloaded = await FinstagramStore.CreateAsync(dataDirectory);
        var persistedFeed = await reloaded.GetFeedAsync(firstAccount);
        var secondPlayerFeed = await reloaded.GetFeedAsync(secondAccount);
        var persistedMediaPath = await reloaded.GetMediaPathAsync(firstPost.Post.PostId);
        var persistedComments = await reloaded.GetCommentsAsync(firstPost.Post.PostId);
        Require(persistedFeed.Profile?.Handle == "isfahan_player" &&
                persistedFeed.Posts.Length == 2 &&
                persistedFeed.Posts.Single(post => post.PostId == firstPost.Post.PostId).LikeCount == 1 &&
                persistedFeed.Posts.Single(post => post.PostId == firstPost.Post.PostId).CommentCount == 2 &&
                !persistedFeed.Posts.Single(post => post.PostId == firstPost.Post.PostId).LikedByCurrentUser &&
                persistedFeed.Posts.Single(post => post.PostId == secondPost.Post!.PostId).IsFollowingAuthor &&
                secondPlayerFeed.Posts.Single(post => post.PostId == firstPost.Post.PostId).LikedByCurrentUser &&
                persistedComments.Length == 2 &&
                persistedComments[1].Text == "I like this place." &&
                persistedMediaPath is not null &&
                File.Exists(persistedMediaPath),
            "Finstagram likes, comments, follows, profiles, post metadata and photo files must survive a store reload.");

        Console.WriteLine("PASS: Finstagram profile handle validation and uniqueness");
        Console.WriteLine("PASS: in-game photo validation, captions and server media storage");
        Console.WriteLine("PASS: persistent per-account Finstagram likes and unlike state");
        Console.WriteLine("PASS: Finstagram follow/unfollow, self-follow rejection and persistence");
        Console.WriteLine("PASS: Finstagram comments, cooldown, validation and persistence");
        Console.WriteLine("PASS: Finstagram profile, feed and uploaded media persistence");
    }
    finally
    {
        if (Directory.Exists(dataDirectory))
        {
            Directory.Delete(dataDirectory, recursive: true);
        }
    }
}

static async Task RunPhoneStoreChecksAsync()
{
    var dataDirectory = Path.Combine(
        Path.GetTempPath(),
        "iran-life-online-phone-tests",
        Guid.NewGuid().ToString("N"));

    try
    {
        var store = await PhoneStore.CreateAsync(dataDirectory);
        var firstAccount = Guid.NewGuid();
        var secondAccount = Guid.NewGuid();

        var firstNumber = await store.GetOrAssignPhoneNumberAsync(firstAccount);
        var secondNumber = await store.GetOrAssignPhoneNumberAsync(secondAccount);
        var resolvedAccount = await store.FindAccountIdAsync(firstNumber);
        var unassignedNumber = await store.FindAccountIdAsync("ISF-000-0000");

        Require(PhoneStore.IsValidNumber(firstNumber) &&
                PhoneStore.IsValidNumber(secondNumber) &&
                firstNumber != secondNumber &&
                resolvedAccount == firstAccount &&
                unassignedNumber is null &&
                !PhoneStore.IsValidNumber("ISF-000-0A00"),
            "Fictional SIM numbers must be valid, unique, and resolvable only when assigned.");

        var reloaded = await PhoneStore.CreateAsync(dataDirectory);
        var persistedFirst = await reloaded.GetPhoneNumberAsync(firstAccount);
        var persistedSecond = await reloaded.GetPhoneNumberAsync(secondAccount);
        Require(persistedFirst == firstNumber &&
                persistedSecond == secondNumber &&
                await reloaded.FindAccountIdAsync(secondNumber) == secondAccount,
            "Fictional SIM assignments must persist and remain linked to the same account.");

        Console.WriteLine("PASS: fictional SIM assignment, uniqueness, lookup and persistence");
    }
    finally
    {
        if (Directory.Exists(dataDirectory))
        {
            Directory.Delete(dataDirectory, recursive: true);
        }
    }
}

static async Task RunCityLawStoreChecksAsync()
{
    var dataDirectory = Path.Combine(
        Path.GetTempPath(),
        "iran-life-online-city-law-tests",
        Guid.NewGuid().ToString("N"));
    var playerId = Guid.NewGuid();

    try
    {
        var store = await CityLawStore.CreateAsync(dataDirectory);
        Require(await store.CheckStorageReadyAsync(),
            "The city-law store should pass its persistent-storage write probe.");
        var initial = await store.GetSnapshotAsync(playerId);
        Require(initial.ActiveCitations == 0 &&
                initial.TotalCitations == 0 &&
                initial.WantedLevel == 0 &&
                !initial.IsDetained,
            "A new player should begin with a clean city-law record.");

        var citation = await store.RecordTrafficViolationAsync(playerId);
        var repeated = await store.RecordTrafficViolationAsync(playerId);
        Require(citation.Succeeded && citation.CitationIssued &&
                citation.Snapshot.ActiveCitations == 1 &&
                citation.Snapshot.TotalCitations == 1 &&
                !repeated.CitationIssued &&
                repeated.Snapshot.ActiveCitations == 1,
            "A server-measured traffic citation should persist and the citation cooldown should prevent spam.");

        var prematureProcessing = await store.StartDetentionAsync(playerId);
        Require(!prematureProcessing.Succeeded &&
                prematureProcessing.ErrorCode == "no_open_case",
            "A clean or low-level citation record should not create a detention sentence.");

        var reloaded = await CityLawStore.CreateAsync(dataDirectory);
        var persisted = await reloaded.GetSnapshotAsync(playerId);
        Require(persisted.ActiveCitations == 1 &&
                persisted.TotalCitations == 1 &&
                persisted.WantedLevel == 0 &&
                !persisted.IsDetained,
            "City-law citations must persist across a server-store reload.");

        Console.WriteLine("PASS: city-law citation cooldown, processing eligibility and persistence");

        var tierDirectory = Path.Combine(dataDirectory, "sentence-tiers");
        Directory.CreateDirectory(tierDirectory);
        var levelOnePlayer = Guid.NewGuid();
        var levelTwoPlayer = Guid.NewGuid();
        var levelThreePlayer = Guid.NewGuid();
        var levelFourPlayer = Guid.NewGuid();
        var expiredPlayer = Guid.NewGuid();

        var seededRecords = new[]
        {
            new
            {
                accountId = levelOnePlayer,
                activeCitations = 3,
                totalCitations = 3,
                lastCitationAtUtc = (DateTimeOffset?)null,
                detentionUntilUtc = (DateTimeOffset?)null,
                sentenceSeconds = 0,
                lawyerAppealUsed = false
            },
            new
            {
                accountId = levelTwoPlayer,
                activeCitations = 5,
                totalCitations = 5,
                lastCitationAtUtc = (DateTimeOffset?)null,
                detentionUntilUtc = (DateTimeOffset?)null,
                sentenceSeconds = 0,
                lawyerAppealUsed = false
            },
            new
            {
                accountId = levelThreePlayer,
                activeCitations = 7,
                totalCitations = 7,
                lastCitationAtUtc = (DateTimeOffset?)null,
                detentionUntilUtc = (DateTimeOffset?)null,
                sentenceSeconds = 0,
                lawyerAppealUsed = false
            },
            new
            {
                accountId = levelFourPlayer,
                activeCitations = 9,
                totalCitations = 9,
                lastCitationAtUtc = (DateTimeOffset?)null,
                detentionUntilUtc = (DateTimeOffset?)null,
                sentenceSeconds = 0,
                lawyerAppealUsed = false
            },
            new
            {
                accountId = expiredPlayer,
                activeCitations = 7,
                totalCitations = 7,
                lastCitationAtUtc = (DateTimeOffset?)null,
                detentionUntilUtc = (DateTimeOffset?)DateTimeOffset.UtcNow.AddMinutes(-5),
                sentenceSeconds = 600,
                lawyerAppealUsed = true
            }
        };

        await File.WriteAllTextAsync(
            Path.Combine(tierDirectory, "player-city-law.json"),
            JsonSerializer.Serialize(
                seededRecords,
                new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        var tierStore = await CityLawStore.CreateAsync(tierDirectory);
        var levelOne = await tierStore.StartDetentionAsync(levelOnePlayer);
        var levelTwo = await tierStore.StartDetentionAsync(levelTwoPlayer);
        var levelThree = await tierStore.StartDetentionAsync(levelThreePlayer);
        var levelFour = await tierStore.StartDetentionAsync(levelFourPlayer);

        Require(levelOne.Succeeded && levelOne.Snapshot.WantedLevel == 1 &&
                levelOne.Snapshot.SentenceSeconds == 60 &&
                levelTwo.Succeeded && levelTwo.Snapshot.WantedLevel == 2 &&
                levelTwo.Snapshot.SentenceSeconds == 300 &&
                levelThree.Succeeded && levelThree.Snapshot.WantedLevel == 3 &&
                levelThree.Snapshot.SentenceSeconds == 600 &&
                levelFour.Succeeded && levelFour.Snapshot.WantedLevel == 4 &&
                levelFour.Snapshot.SentenceSeconds == 10800,
            "The four legal case levels must map to 1 minute, 5 minutes, 10 minutes and 3 hours.");

        var levelOneAppeal = await tierStore.AppealWithLawyerAsync(levelOnePlayer);
        var levelTwoAppeal = await tierStore.AppealWithLawyerAsync(levelTwoPlayer);
        var levelThreeAppeal = await tierStore.AppealWithLawyerAsync(levelThreePlayer);
        var levelFourAppeal = await tierStore.AppealWithLawyerAsync(levelFourPlayer);

        Require(levelOneAppeal.Succeeded &&
                !levelOneAppeal.Snapshot.IsDetained &&
                !levelOneAppeal.Snapshot.LawyerAppealAvailable &&
                levelTwoAppeal.Succeeded &&
                levelTwoAppeal.Snapshot.SentenceSeconds == 60 &&
                levelTwoAppeal.Snapshot.IsDetained &&
                levelThreeAppeal.Succeeded &&
                levelThreeAppeal.Snapshot.SentenceSeconds == 300 &&
                levelFourAppeal.Succeeded &&
                levelFourAppeal.Snapshot.SentenceSeconds == 600,
            "A single lawyer appeal must reduce each sentence by one tier.");

        var repeatedAppeal = await tierStore.AppealWithLawyerAsync(levelFourPlayer);
        Require(!repeatedAppeal.Succeeded &&
                repeatedAppeal.ErrorCode == "lawyer_appeal_used",
            "A player must not receive more than one lawyer appeal per sentence.");

        var tierReloaded = await CityLawStore.CreateAsync(tierDirectory);
        var persistedAppeal = await tierReloaded.GetSnapshotAsync(levelFourPlayer);
        Require(persistedAppeal.IsDetained &&
                persistedAppeal.SentenceSeconds == 600 &&
                !persistedAppeal.LawyerAppealAvailable,
            "Lawyer use and reduced sentence deadlines must survive a store reload.");

        var expiredSnapshot = await tierReloaded.GetSnapshotAsync(expiredPlayer);
        Require(!expiredSnapshot.IsDetained &&
                expiredSnapshot.ActiveCitations == 4 &&
                expiredSnapshot.WantedLevel == 1 &&
                expiredSnapshot.SentenceSeconds == 0,
            "Expired sentences must clear three active citations and restore a valid case level.");

        Console.WriteLine("PASS: all four city-law sentence levels, one-time lawyer reductions and expiry persistence");

    }
    finally
    {
        if (Directory.Exists(dataDirectory))
        {
            Directory.Delete(dataDirectory, recursive: true);
        }
    }
}

static void Require(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException($"Test failed: {message}");
    }
}


static async Task RunCareerEconomyStoreChecksAsync()
{
    var dataDirectory = Path.Combine(
        Path.GetTempPath(),
        "iran-life-online-career-tests",
        Guid.NewGuid().ToString("N"));
    var firstPlayerId = Guid.NewGuid();
    var secondPlayerId = Guid.NewGuid();

    try
    {
        var store = await CareerStore.CreateAsync(dataDirectory);

        var firstInitial = await store.GetSnapshotAsync(firstPlayerId);
        var secondInitial = await store.GetSnapshotAsync(secondPlayerId);
        Require(firstInitial.WalletBalance == 250 && secondInitial.WalletBalance == 250,
            "Each new career should begin with the configured starter wallet.");

        var unknownJob = await store.StartJobAsync(firstPlayerId, "not-a-job");
        Require(!unknownJob.Succeeded && unknownJob.ErrorCode == "unknown_job",
            "The career store must reject an unknown job ID.");

        var started = await store.StartJobAsync(firstPlayerId, "courier");
        Require(started.Succeeded && started.Career.NextObjectiveId == "courier_north",
            "A valid Courier job should begin at its first ordered checkpoint.");

        var outOfOrder = await store.CompleteObjectiveAsync(firstPlayerId, "courier_east");
        Require(!outOfOrder.Succeeded &&
                outOfOrder.ErrorCode == "wrong_job_objective" &&
                outOfOrder.Career.WalletBalance == 250,
            "An out-of-order job checkpoint must not pay credits or advance progress.");

        var courierNorth = await store.CompleteObjectiveAsync(firstPlayerId, "courier_north");
        var courierEast = await store.CompleteObjectiveAsync(firstPlayerId, "courier_east");
        var courierSouth = await store.CompleteObjectiveAsync(firstPlayerId, "courier_south");
        Require(courierNorth.Succeeded && courierNorth.RewardPaid == 60 &&
                courierEast.Succeeded && courierEast.RewardPaid == 75 &&
                courierSouth.Succeeded && courierSouth.RewardPaid == 95 &&
                courierSouth.JobCompleted &&
                courierSouth.Career.WalletBalance == 480 &&
                courierSouth.Career.CompletedJobs == 1 &&
                courierSouth.Career.ActiveJobId is null,
            "Courier must pay only its configured 60/75/95 checkpoint rewards and finish once.");

        var groupPayouts = await store.AwardGroupRewardsAsync(
            new Dictionary<Guid, int>
            {
                [firstPlayerId] = 500,
                [secondPlayerId] = 300
            },
            completedJob: true);
        Require(groupPayouts[firstPlayerId].WalletBalance == 980 &&
                groupPayouts[secondPlayerId].WalletBalance == 550 &&
                groupPayouts[firstPlayerId].CompletedJobs == 2 &&
                groupPayouts[secondPlayerId].CompletedJobs == 1,
            "A cooperative reward operation must update each member's wallet and completion count.");

        var vehiclePurchase = await store.PurchaseVehicleAsync(firstPlayerId, "compact_sedan");
        Require(vehiclePurchase.Succeeded &&
                vehiclePurchase.Economy.WalletBalance == 80 &&
                vehiclePurchase.Economy.ActiveVehicleId == "compact_sedan" &&
                vehiclePurchase.Economy.OwnedVehicleIds.Contains("compact_sedan"),
            "A successful vehicle purchase must debit the wallet and persist ownership.");

        var duplicateVehicle = await store.PurchaseVehicleAsync(firstPlayerId, "compact_sedan");
        var unaffordableVehicle = await store.PurchaseVehicleAsync(firstPlayerId, "family_sedan");
        var unownedVehicleSelection = await store.SelectVehicleAsync(firstPlayerId, "family_sedan");
        Require(!duplicateVehicle.Succeeded &&
                duplicateVehicle.ErrorCode == "vehicle_already_owned" &&
                !unaffordableVehicle.Succeeded &&
                unaffordableVehicle.ErrorCode == "insufficient_funds" &&
                !unownedVehicleSelection.Succeeded &&
                unownedVehicleSelection.ErrorCode == "vehicle_not_owned",
            "The dealership must reject duplicate, unaffordable, and unowned vehicle operations.");

        await store.AwardGroupRewardsAsync(
            new Dictionary<Guid, int> { [firstPlayerId] = 6_000 },
            completedJob: false);

        var propertyPurchase = await store.PurchasePropertyAsync(firstPlayerId, "studio_apartment");
        var unownedPropertySelection = await store.SelectPropertyAsync(firstPlayerId, "family_house");
        Require(propertyPurchase.Succeeded &&
                propertyPurchase.Economy.WalletBalance == 2_080 &&
                propertyPurchase.Economy.ActivePropertyId == "studio_apartment" &&
                propertyPurchase.Economy.OwnedPropertyIds.Contains("studio_apartment") &&
                !unownedPropertySelection.Succeeded &&
                unownedPropertySelection.ErrorCode == "property_not_owned",
            "Home purchases must update the wallet and active home, and unowned homes cannot be selected.");

        var transfer = await store.TransferCreditsAsync(firstPlayerId, secondPlayerId, 100);
        var selfTransfer = await store.TransferCreditsAsync(firstPlayerId, firstPlayerId, 10);
        var zeroTransfer = await store.TransferCreditsAsync(firstPlayerId, secondPlayerId, 0);
        var oversizedTransfer = await store.TransferCreditsAsync(firstPlayerId, secondPlayerId, 100_001);
        Require(transfer.Succeeded &&
                transfer.SenderEconomy.WalletBalance == 1_980 &&
                transfer.RecipientEconomy?.WalletBalance == 650 &&
                !selfTransfer.Succeeded &&
                selfTransfer.ErrorCode == "invalid_transfer" &&
                !zeroTransfer.Succeeded &&
                zeroTransfer.ErrorCode == "transfer_amount_invalid" &&
                !oversizedTransfer.Succeeded &&
                oversizedTransfer.ErrorCode == "transfer_amount_invalid",
            "Credit transfers must debit and credit both wallets together and reject invalid amounts or self-transfers.");

        var needsPlayerId = Guid.NewGuid();
        var initialNeeds = await store.GetInventorySnapshotAsync(needsPlayerId);
        Require(initialNeeds.Hydration == 80 && initialNeeds.Energy == 80 &&
                initialNeeds.Health == 100 && initialNeeds.Hunger == 80 &&
                !initialNeeds.FlashlightEnabled,
            "A new player should receive configured health, hunger, hydration, energy and flashlight defaults.");

        await store.PurchaseInventoryItemAsync(needsPlayerId, "bottled_water", 1);
        await store.PurchaseInventoryItemAsync(needsPlayerId, "snack_pack", 1);
        await store.PurchaseInventoryItemAsync(needsPlayerId, "flashlight", 1);

        var waterUse = await store.UseInventoryItemAsync(needsPlayerId, "bottled_water");
        var snackUse = await store.UseInventoryItemAsync(needsPlayerId, "snack_pack");
        var flashlightOn = await store.UseInventoryItemAsync(needsPlayerId, "flashlight");
        var flashlightOff = await store.UseInventoryItemAsync(needsPlayerId, "flashlight");
        var missingWater = await store.UseInventoryItemAsync(needsPlayerId, "bottled_water");

        Require(waterUse.Succeeded && waterUse.Inventory.Hydration == 100 &&
                waterUse.Inventory.InventoryItems.All(item => item.ItemId != "bottled_water") &&
                snackUse.Succeeded && snackUse.Inventory.Energy == 100 &&
                snackUse.Inventory.Hunger == 100 &&
                snackUse.Inventory.InventoryItems.All(item => item.ItemId != "snack_pack") &&
                flashlightOn.Succeeded && flashlightOn.Inventory.FlashlightEnabled &&
                flashlightOff.Succeeded && !flashlightOff.Inventory.FlashlightEnabled &&
                flashlightOff.Inventory.InventoryItems.Single(item => item.ItemId == "flashlight").Quantity == 1 &&
                !missingWater.Succeeded && missingWater.ErrorCode == "inventory_item_missing",
            "Water and snacks must restore their matching needs, while the flashlight toggles without being consumed.");

        var vitalsReloadedStore = await CareerStore.CreateAsync(dataDirectory);
        var persistedNeeds = await vitalsReloadedStore.GetInventorySnapshotAsync(needsPlayerId);
        Require(persistedNeeds.Hydration == 100 &&
                persistedNeeds.Energy == 100 &&
                persistedNeeds.Health == 100 &&
                persistedNeeds.Hunger == 100 &&
                !persistedNeeds.FlashlightEnabled &&
                persistedNeeds.InventoryItems.Single(item => item.ItemId == "flashlight").Quantity == 1,
            "Health, hunger, hydration, energy and flashlight state must survive a career-store reload.");

        var criticalNeedsDirectory = Path.Combine(dataDirectory, "critical-needs");
        Directory.CreateDirectory(criticalNeedsDirectory);
        var criticalPlayerId = Guid.NewGuid();
        var legacyCareer = new[]
        {
            new
            {
                accountId = criticalPlayerId,
                walletBalance = 250,
                activeJobId = (string?)null,
                nextObjectiveIndex = 0,
                completedJobs = 0,
                lastProgressAtUtc = (DateTimeOffset?)null,
                hydration = 0,
                energy = 80,
                health = 50,
                hunger = 0,
                criticalNeedsIntervalRemainder = 0,
                lastNeedsUpdatedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-20)
            }
        };
        await File.WriteAllTextAsync(
            Path.Combine(criticalNeedsDirectory, "player-careers.json"),
            JsonSerializer.Serialize(legacyCareer, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        var criticalNeedsStore = await CareerStore.CreateAsync(criticalNeedsDirectory);
        var depletedNeeds = await criticalNeedsStore.GetInventorySnapshotAsync(criticalPlayerId);
        Require(depletedNeeds.Health == 49 &&
                depletedNeeds.Hunger == 0 &&
                depletedNeeds.Hydration == 0,
            "Health should decrease slowly only after hunger or hydration has reached zero for a sustained period.");

        var firstAidPurchase = await criticalNeedsStore.PurchaseInventoryItemAsync(
            criticalPlayerId, "first_aid_kit", 1);
        var firstAidUse = await criticalNeedsStore.UseInventoryItemAsync(
            criticalPlayerId, "first_aid_kit");
        var criticalReloaded = await CareerStore.CreateAsync(criticalNeedsDirectory);
        var restoredNeeds = await criticalReloaded.GetInventorySnapshotAsync(criticalPlayerId);
        Require(firstAidPurchase.Succeeded &&
                firstAidUse.Succeeded &&
                restoredNeeds.Health == 84 &&
                restoredNeeds.Hunger == 0 &&
                restoredNeeds.Hydration == 0 &&
                restoredNeeds.InventoryItems.All(item => item.ItemId != "first_aid_kit"),
            "A first-aid kit should restore health, be consumed once, and persist the updated player vitals.");

        var legacyDefaultsDirectory = Path.Combine(dataDirectory, "legacy-needs-defaults");
        Directory.CreateDirectory(legacyDefaultsDirectory);
        var legacyPlayerId = Guid.NewGuid();
        var legacyRecord = new[]
        {
            new
            {
                accountId = legacyPlayerId,
                walletBalance = 250,
                activeJobId = (string?)null,
                nextObjectiveIndex = 0,
                completedJobs = 0,
                lastProgressAtUtc = (DateTimeOffset?)null,
                hydration = 77,
                energy = 66,
                lastNeedsUpdatedAtUtc = DateTimeOffset.UtcNow
            }
        };
        await File.WriteAllTextAsync(
            Path.Combine(legacyDefaultsDirectory, "player-careers.json"),
            JsonSerializer.Serialize(legacyRecord, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        var legacyDefaultsStore = await CareerStore.CreateAsync(legacyDefaultsDirectory);
        var legacyDefaults = await legacyDefaultsStore.GetInventorySnapshotAsync(legacyPlayerId);
        Require(legacyDefaults.Health == 100 && legacyDefaults.Hunger == 80 &&
                legacyDefaults.Hydration == 77 && legacyDefaults.Energy == 66,
            "Older saved careers without health/hunger fields must load with safe defaults.");

        var useDecayDirectory = Path.Combine(dataDirectory, "use-decay");
        Directory.CreateDirectory(useDecayDirectory);
        var useDecayPlayerId = Guid.NewGuid();
        var useDecayRecord = new[]
        {
            new
            {
                accountId = useDecayPlayerId,
                walletBalance = 250,
                activeJobId = (string?)null,
                nextObjectiveIndex = 0,
                completedJobs = 0,
                lastProgressAtUtc = (DateTimeOffset?)null,
                hydration = 80,
                energy = 80,
                health = 100,
                hunger = 80,
                inventoryItems = new Dictionary<string, int> { ["bottled_water"] = 1 },
                lastNeedsUpdatedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-30)
            }
        };
        await File.WriteAllTextAsync(
            Path.Combine(useDecayDirectory, "player-careers.json"),
            JsonSerializer.Serialize(useDecayRecord, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        var useDecayStore = await CareerStore.CreateAsync(useDecayDirectory);
        var waterAfterElapsedTime = await useDecayStore.UseInventoryItemAsync(
            useDecayPlayerId, "bottled_water");
        Require(waterAfterElapsedTime.Succeeded &&
                waterAfterElapsedTime.Inventory.Hydration == 100 &&
                waterAfterElapsedTime.Inventory.Hunger == 74 &&
                waterAfterElapsedTime.Inventory.Energy == 74,
            "Using an item after elapsed time must first apply needs decay, rather than resetting the decay timer.");

        var utilityItemClockDirectory = Path.Combine(dataDirectory, "utility-item-clock");
        Directory.CreateDirectory(utilityItemClockDirectory);
        var utilityPlayerId = Guid.NewGuid();
        var utilityLastNeedsUpdate = DateTimeOffset.UtcNow.AddMinutes(-6);
        var utilityRecord = new[]
        {
            new
            {
                accountId = utilityPlayerId,
                walletBalance = 250,
                activeJobId = (string?)null,
                nextObjectiveIndex = 0,
                completedJobs = 0,
                lastProgressAtUtc = (DateTimeOffset?)null,
                hydration = 80,
                energy = 80,
                health = 50,
                hunger = 80,
                inventoryItems = new Dictionary<string, int>
                {
                    ["first_aid_kit"] = 1,
                    ["flashlight"] = 1
                },
                lastNeedsUpdatedAtUtc = utilityLastNeedsUpdate
            }
        };
        var utilityCareerPath = Path.Combine(utilityItemClockDirectory, "player-careers.json");
        await File.WriteAllTextAsync(
            utilityCareerPath,
            JsonSerializer.Serialize(utilityRecord, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        var utilityStore = await CareerStore.CreateAsync(utilityItemClockDirectory);
        var utilityFirstAid = await utilityStore.UseInventoryItemAsync(utilityPlayerId, "first_aid_kit");
        var utilityFlashlight = await utilityStore.UseInventoryItemAsync(utilityPlayerId, "flashlight");
        using var utilityJson = JsonDocument.Parse(await File.ReadAllTextAsync(utilityCareerPath));
        var persistedNeedsUpdate = DateTimeOffset.Parse(
            utilityJson.RootElement[0].GetProperty("lastNeedsUpdatedAtUtc").GetString()!);
        Require(utilityFirstAid.Succeeded &&
                utilityFirstAid.Inventory.Health == 85 &&
                utilityFlashlight.Succeeded &&
                utilityFlashlight.Inventory.FlashlightEnabled &&
                persistedNeedsUpdate == utilityLastNeedsUpdate.AddMinutes(5),
            "First aid and flashlight toggles must not reset the shared needs-decay clock.");

        var missionPlayerId = Guid.NewGuid();
        var unknownMission = await store.StartMissionAsync(missionPlayerId, "not-a-mission");
        var introStarted = await store.StartMissionAsync(missionPlayerId, "city_intro");
        var missionOutOfOrder = await store.CompleteMissionObjectiveAsync(missionPlayerId, "visit_garage");
        Require(!unknownMission.Succeeded &&
                unknownMission.ErrorCode == "unknown_mission" &&
                introStarted.Succeeded &&
                introStarted.Mission.ActiveMissionId == "city_intro" &&
                introStarted.Mission.NextObjectiveId == "reach_square" &&
                !missionOutOfOrder.Succeeded &&
                missionOutOfOrder.ErrorCode == "wrong_mission_objective",
            "The story mission store must accept only its catalogued mission and ordered first objective.");

        var squareObjective = await store.CompleteMissionObjectiveAsync(missionPlayerId, "reach_square");
        var garageObjective = await store.CompleteMissionObjectiveAsync(missionPlayerId, "visit_garage");
        var marketObjective = await store.CompleteMissionObjectiveAsync(missionPlayerId, "reach_market");
        Require(squareObjective.Succeeded && squareObjective.RewardPaid == 40 &&
                garageObjective.Succeeded && garageObjective.RewardPaid == 60 &&
                marketObjective.Succeeded && marketObjective.RewardPaid == 90 &&
                marketObjective.MissionCompleted &&
                marketObjective.Mission.ActiveMissionId is null &&
                marketObjective.Mission.WalletBalance == 440 &&
                marketObjective.Mission.CompletedMissionIds.Contains("city_intro") &&
                ! (await store.StartMissionAsync(missionPlayerId, "city_intro")).Succeeded,
            "The city introduction mission must pay ordered rewards once and reject replay after completion.");

        var missionReloadedStore = await CareerStore.CreateAsync(dataDirectory);
        var persistedMission = await missionReloadedStore.GetMissionSnapshotAsync(missionPlayerId);
        Require(persistedMission.WalletBalance == 440 &&
                persistedMission.ActiveMissionId is null &&
                persistedMission.LastCompletedMissionId == "city_intro" &&
                persistedMission.CompletedMissionIds.Contains("city_intro"),
            "Completed story mission status and rewards must persist across a career-store reload.");

        var cancelMissionPlayerId = Guid.NewGuid();
        await store.StartMissionAsync(cancelMissionPlayerId, "city_intro");
        var cancelledMission = await store.CancelMissionAsync(cancelMissionPlayerId);
        Require(cancelledMission.Succeeded &&
                cancelledMission.Mission.ActiveMissionId is null &&
                cancelledMission.Mission.WalletBalance == 250 &&
                cancelledMission.Mission.CompletedMissionIds.Length == 0,
            "Cancelling an unfinished story mission must clear its progress without granting rewards.");

        var itemPurchase = await store.PurchaseInventoryItemAsync(firstPlayerId, "bottled_water", 3);
        var unknownItemPurchase = await store.PurchaseInventoryItemAsync(firstPlayerId, "not-an-item", 1);
        var invalidItemQuantity = await store.PurchaseInventoryItemAsync(firstPlayerId, "bottled_water", 21);
        Require(itemPurchase.Succeeded &&
                itemPurchase.Inventory.WalletBalance == 1_950 &&
                itemPurchase.Inventory.InventoryItems.Single(item => item.ItemId == "bottled_water").Quantity == 3 &&
                !unknownItemPurchase.Succeeded &&
                unknownItemPurchase.ErrorCode == "unknown_item" &&
                !invalidItemQuantity.Succeeded &&
                invalidItemQuantity.ErrorCode == "item_quantity_invalid",
            "The item store must charge catalog prices and reject unknown items or invalid purchase quantities.");

        var depositItems = await store.MoveInventoryItemToHomeStorageAsync(
            firstPlayerId, "studio_apartment", "bottled_water", 2, deposit: true);
        var excessiveDeposit = await store.MoveInventoryItemToHomeStorageAsync(
            firstPlayerId, "studio_apartment", "bottled_water", 2, deposit: true);
        var withdrawItems = await store.MoveInventoryItemToHomeStorageAsync(
            firstPlayerId, "studio_apartment", "bottled_water", 1, deposit: false);
        var unownedHomeStorage = await store.MoveInventoryItemToHomeStorageAsync(
            firstPlayerId, "family_house", "bottled_water", 1, deposit: true);
        Require(depositItems.Succeeded &&
                depositItems.Inventory.InventoryItems.Single(item => item.ItemId == "bottled_water").Quantity == 1 &&
                depositItems.Inventory.StorageItems.Single(item => item.ItemId == "bottled_water").Quantity == 2 &&
                !excessiveDeposit.Succeeded &&
                excessiveDeposit.ErrorCode == "inventory_item_missing" &&
                withdrawItems.Succeeded &&
                withdrawItems.Inventory.InventoryItems.Single(item => item.ItemId == "bottled_water").Quantity == 2 &&
                withdrawItems.Inventory.StorageItems.Single(item => item.ItemId == "bottled_water").Quantity == 1 &&
                !unownedHomeStorage.Succeeded &&
                unownedHomeStorage.ErrorCode == "property_not_owned",
            "Home storage must move only owned item quantities and must remain tied to an owned property.");

        var taxiStarted = await store.StartJobAsync(firstPlayerId, "taxi");
        Require(taxiStarted.Succeeded && taxiStarted.Career.ActiveJobId == "taxi",
            "A player may start another route after finishing the previous job.");

        var reloaded = await CareerStore.CreateAsync(dataDirectory);
        var persistedCareer = await reloaded.GetSnapshotAsync(firstPlayerId);
        var persistedEconomy = await reloaded.GetEconomySnapshotAsync(firstPlayerId);
        var persistedRecipient = await reloaded.GetSnapshotAsync(secondPlayerId);
        var persistedInventory = await reloaded.GetInventorySnapshotAsync(firstPlayerId, "studio_apartment");
        Require(persistedCareer.WalletBalance == 1_950 &&
                persistedCareer.ActiveJobId == "taxi" &&
                persistedCareer.CompletedJobs == 2 &&
                persistedEconomy.OwnedVehicleIds.Contains("compact_sedan") &&
                persistedEconomy.ActiveVehicleId == "compact_sedan" &&
                persistedEconomy.OwnedPropertyIds.Contains("studio_apartment") &&
                persistedEconomy.ActivePropertyId == "studio_apartment" &&
                persistedInventory.InventoryItems.Single(item => item.ItemId == "bottled_water").Quantity == 2 &&
                persistedInventory.StorageItems.Single(item => item.ItemId == "bottled_water").Quantity == 1 &&
                persistedInventory.StoragePropertyId == "studio_apartment" &&
                persistedRecipient.WalletBalance == 650,
            "Wallets, active jobs, vehicle/property ownership and transfers must survive a store reload.");

        var canceled = await reloaded.CancelJobAsync(firstPlayerId);
        Require(canceled.Succeeded &&
                canceled.Career.ActiveJobId is null &&
                canceled.Career.WalletBalance == 1_950,
            "Canceling an unfinished route must clear its progress without granting extra credits.");

        Console.WriteLine("PASS: persistent story mission ordering, checkpoint rewards and replay rejection");
        Console.WriteLine("PASS: story mission completion and cancellation persistence");
        Console.WriteLine("PASS: ordered Courier rewards and job completion");
        Console.WriteLine("PASS: cooperative payout accounting");
        Console.WriteLine("PASS: vehicle and property purchases, ownership and selection");
        Console.WriteLine("PASS: atomic wallet transfer validation");
        Console.WriteLine("PASS: water/snack item effects and reusable flashlight toggle");
        Console.WriteLine("PASS: persistent hydration, energy and flashlight state");
        Console.WriteLine("PASS: item purchases and per-home storage capacity/ownership checks");
        Console.WriteLine("PASS: bag and private home storage persist after reload");
        Console.WriteLine("PASS: career, wallet, vehicle and property persistence after reload");
    }
    finally
    {
        if (Directory.Exists(dataDirectory))
        {
            Directory.Delete(dataDirectory, recursive: true);
        }
    }
}

// Moderation-report storage checks are isolated from the account/career fixtures above.
var moderationTestDirectory = Path.Combine(
    Path.GetTempPath(),
    "iran-life-online-moderation-tests",
    Guid.NewGuid().ToString("N"));
try
{
    var reports = await ModerationReportStore.CreateAsync(moderationTestDirectory);
    var reporterId = Guid.NewGuid();
    var targetId = Guid.NewGuid();

    var acceptedReport = await reports.SubmitAsync(
        reporterId, targetId, "harassment", "chat");
    var cooldownReport = await reports.SubmitAsync(
        reporterId, targetId, "spam", "voice");
    var selfReport = await reports.SubmitAsync(
        reporterId, reporterId, "other", "chat");
    var invalidCategory = await reports.SubmitAsync(
        Guid.NewGuid(), targetId, "not-a-category", "chat");
    var invalidSource = await reports.SubmitAsync(
        Guid.NewGuid(), targetId, "privacy", "direct-message");

    Require(acceptedReport.Accepted &&
            !cooldownReport.Accepted &&
            cooldownReport.ErrorCode == "report_rate_limited" &&
            !selfReport.Accepted &&
            selfReport.ErrorCode == "invalid_target" &&
            !invalidCategory.Accepted &&
            invalidCategory.ErrorCode == "invalid_report" &&
            !invalidSource.Accepted &&
            invalidSource.ErrorCode == "invalid_report",
        "Moderation reports must validate target, fixed categories and source, and enforce reporter cooldown.");

    var reportFile = Path.Combine(moderationTestDirectory, "moderation-reports.json");
    var persistedReports = await File.ReadAllTextAsync(reportFile);
    Require(persistedReports.Contains(reporterId.ToString(), StringComparison.OrdinalIgnoreCase) &&
            persistedReports.Contains(targetId.ToString(), StringComparison.OrdinalIgnoreCase) &&
            !persistedReports.Contains("messageText", StringComparison.OrdinalIgnoreCase) &&
            !persistedReports.Contains("audio", StringComparison.OrdinalIgnoreCase),
        "Moderation storage should persist account references without recording chat or audio content.");

    var reloadedReports = await ModerationReportStore.CreateAsync(moderationTestDirectory);
    var cooldownAfterReload = await reloadedReports.SubmitAsync(
        reporterId, targetId, "privacy", "voice");
    Require(!cooldownAfterReload.Accepted &&
            cooldownAfterReload.ErrorCode == "report_rate_limited",
        "The moderation reporter cooldown must survive a store reload.");

    var secondReporter = await reloadedReports.SubmitAsync(
        Guid.NewGuid(), targetId, "privacy", "voice");
    Require(secondReporter.Accepted,
        "A different player must be able to submit a valid report about the same target.");

    Console.WriteLine("PASS: moderation report validation, privacy-safe persistence and cooldown recovery");
}
finally
{
    if (Directory.Exists(moderationTestDirectory))
    {
        Directory.Delete(moderationTestDirectory, recursive: true);
    }
}

