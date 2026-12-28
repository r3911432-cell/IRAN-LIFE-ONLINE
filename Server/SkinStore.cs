using System.Collections.Concurrent;
using System.Text.Json;

namespace IranLifeOnline.Server;

/// <summary>
/// Persistent store for the six approved prototype player appearances.
/// This is deliberately separate from account credentials.
/// </summary>
public sealed class SkinStore
{
    private const string DefaultSkin = "urban_blue";

    private static readonly HashSet<string> AllowedSkins = new(StringComparer.Ordinal)
    {
        "urban_blue",
        "urban_red",
        "forest",
        "sand",
        "graphite",
        "violet"
    };

    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly string _filePath;
    private readonly SemaphoreSlim _writeGate = new(1, 1);
    private readonly ConcurrentDictionary<Guid, string> _skins = new();

    private SkinStore(string dataDirectory)
    {
        _filePath = Path.Combine(dataDirectory, "player-skins.json");
    }

    public static async Task<SkinStore> CreateAsync(
        string dataDirectory,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(dataDirectory))
        {
            throw new ArgumentException("A data directory is required.", nameof(dataDirectory));
        }

        Directory.CreateDirectory(dataDirectory);
        var store = new SkinStore(dataDirectory);

        if (!File.Exists(store._filePath))
        {
            return store;
        }

        await using var stream = new FileStream(
            store._filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 8 * 1024,
            useAsync: true);

        var stored = await JsonSerializer.DeserializeAsync<Dictionary<Guid, string>>(
            stream,
            JsonOptions,
            cancellationToken) ?? new Dictionary<Guid, string>();

        foreach (var entry in stored)
        {
            if (entry.Key != Guid.Empty && IsAllowedSkin(entry.Value))
            {
                store._skins[entry.Key] = entry.Value;
            }
        }

        return store;
    }

    public string GetSkin(Guid playerId)
    {
        return _skins.TryGetValue(playerId, out var skinId)
            ? skinId
            : DefaultSkin;
    }

    public async Task<bool> SetSkinAsync(
        Guid playerId,
        string? skinId,
        CancellationToken cancellationToken = default)
    {
        if (playerId == Guid.Empty || !IsAllowedSkin(skinId))
        {
            return false;
        }

        await _writeGate.WaitAsync(cancellationToken);
        try
        {
            var hadPrevious = _skins.TryGetValue(playerId, out var previous);
            _skins[playerId] = skinId!;

            var snapshot = _skins.ToDictionary(
                entry => entry.Key,
                entry => entry.Value);

            var temporaryPath = _filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                await using (var stream = new FileStream(
                    temporaryPath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    bufferSize: 8 * 1024,
                    useAsync: true))
                {
                    await JsonSerializer.SerializeAsync(
                        stream,
                        snapshot,
                        JsonOptions,
                        cancellationToken);
                    await stream.FlushAsync(cancellationToken);
                    stream.Flush(flushToDisk: true);
                }

                File.Move(temporaryPath, _filePath, overwrite: true);
            }
            catch
            {
                if (hadPrevious)
                {
                    _skins[playerId] = previous!;
                }
                else
                {
                    _skins.TryRemove(playerId, out _);
                }

                throw;
            }
            finally
            {
                if (File.Exists(temporaryPath))
                {
                    File.Delete(temporaryPath);
                }
            }

            return true;
        }
        finally
        {
            _writeGate.Release();
        }
    }

    public static bool IsAllowedSkin(string? skinId)
    {
        return skinId is not null && AllowedSkins.Contains(skinId);
    }
}
