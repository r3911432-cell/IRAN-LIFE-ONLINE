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

    var serverUri = new Uri(httpClient.BaseAddress!, "/ws");
    var builder = new UriBuilder(serverUri)
    {
        Scheme = serverUri.Scheme == "https" ? "wss" : "ws"
    };

    using var firstSocket = new ClientWebSocket();
    using var secondSocket = new ClientWebSocket();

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

    await firstSocket.CloseOutputAsync(
        WebSocketCloseStatus.NormalClosure,
        "integration test complete",
        CancellationToken.None);

    Console.WriteLine("PASS: two authenticated clients join over WebSocket");
    Console.WriteLine("PASS: player movement is broadcast to the other client");
    Console.WriteLine("PASS: nearby emote events reach the other client");
    Console.WriteLine("PASS: logout revokes WebSocket commands and notifies remaining clients");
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

static void Require(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException($"Test failed: {message}");
    }
}
