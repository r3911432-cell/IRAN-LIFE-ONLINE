using IranLifeOnline.Server;

var dataDirectory = Path.Combine(
    Path.GetTempPath(),
    "iran-life-online-tests",
    Guid.NewGuid().ToString("N"));

const string testPassword = "Test-only-password-2030!";

try
{
    var store = await AccountStore.CreateAsync(dataDirectory);

    var registration = await store.RegisterAsync(
        "Pilot_One",
        "Pilot One",
        testPassword);

    Require(registration.Succeeded, "A valid account should register.");
    Require(registration.Session is not null, "Registration should issue a session.");
    Require(registration.Session!.Profile.UserName == "pilot_one",
        "Usernames should be normalized.");
    Require(store.GetProfileForSession(registration.Session.SessionToken) is not null,
        "A new session should resolve to the account.");

    var duplicate = await store.RegisterAsync(
        "PILOT_ONE",
        "Another Pilot",
        "Another-test-password-2030!");

    Require(!duplicate.Succeeded && duplicate.ErrorCode == "username_taken",
        "Duplicate usernames should be rejected without regard to case.");

    var wrongPassword = await store.LoginAsync("pilot_one", "incorrect-password");
    Require(!wrongPassword.Succeeded && wrongPassword.ErrorCode == "invalid_credentials",
        "Incorrect credentials should not create a session.");

    var accountFile = Path.Combine(dataDirectory, "accounts.json");
    var storedText = await File.ReadAllTextAsync(accountFile);

    Require(!storedText.Contains(testPassword, StringComparison.Ordinal),
        "The account file must never contain a plaintext password.");
    Require(!storedText.Contains(registration.Session.SessionToken, StringComparison.Ordinal),
        "The account file must never contain a live session token.");
    Require(storedText.Contains("passwordHash", StringComparison.OrdinalIgnoreCase),
        "The account file should contain a password hash.");

    var reloadedStore = await AccountStore.CreateAsync(dataDirectory);

    Require(reloadedStore.GetProfileForSession(registration.Session.SessionToken) is null,
        "In-memory sessions should not survive a server restart.");

    var loginAfterRestart = await reloadedStore.LoginAsync("PILOT_ONE", testPassword);

    Require(loginAfterRestart.Succeeded && loginAfterRestart.Session is not null,
        "An account should remain available after reloading the account store.");
    Require(loginAfterRestart.Session!.Profile.AccountId == registration.Session.Profile.AccountId,
        "The account ID should remain stable after reloading.");

    Require(reloadedStore.RevokeSession(loginAfterRestart.Session.SessionToken),
        "A valid session should be revocable.");
    Require(reloadedStore.GetProfileForSession(loginAfterRestart.Session.SessionToken) is null,
        "A revoked session should no longer resolve.");

    Console.WriteLine("PASS: registration and username normalization");
    Console.WriteLine("PASS: duplicate-account and invalid-password rejection");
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

static void Require(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException($"Test failed: {message}");
    }
}
