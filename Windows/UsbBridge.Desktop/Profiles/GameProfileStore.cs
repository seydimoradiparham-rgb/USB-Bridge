using System.IO;
using System.Text.Json;
using UsbBridge.Desktop.Models;

namespace UsbBridge.Desktop.Profiles;

/// <summary>Persists per-game profiles under the current user's local application data.</summary>
public sealed class GameProfileStore
{
    private const int MaxProfiles = 64;
    private readonly string _filePath;
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    public GameProfileStore(string? filePath = null)
    {
        _filePath = filePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "UsbBridge", "profiles.json");
    }

    public async Task<IReadOnlyList<GameProfile>> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_filePath)) return [new GameProfile()];

        await using var stream = new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.Read,
            16 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
        var profiles = await JsonSerializer.DeserializeAsync<List<GameProfile>>(stream, Options, cancellationToken)
            .ConfigureAwait(false) ?? [];
        ValidateCollection(profiles);
        return profiles;
    }

    public async Task SaveAsync(IEnumerable<GameProfile> profiles, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profiles);
        var snapshot = profiles.ToList();
        ValidateCollection(snapshot);

        var directory = Path.GetDirectoryName(_filePath)
            ?? throw new InvalidOperationException("Profile path must include a directory.");
        Directory.CreateDirectory(directory);
        var temporaryPath = _filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";

        try
        {
            await using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, 16 * 1024, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await JsonSerializer.SerializeAsync(stream, snapshot, Options, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }
            File.Move(temporaryPath, _filePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }

    private static void ValidateCollection(IReadOnlyCollection<GameProfile> profiles)
    {
        if (profiles.Count is 0 or > MaxProfiles)
            throw new InvalidDataException($"A profile collection must contain 1 to {MaxProfiles} profiles.");

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var profile in profiles)
        {
            profile.Validate();
            if (profile.Id.Length > 80 || profile.Name.Length > 80)
                throw new InvalidDataException("Profile ID and name must not exceed 80 characters.");
            if (!ids.Add(profile.Id))
                throw new InvalidDataException($"Duplicate profile ID: {profile.Id}");
            if (profile.KeyBindings.Count > 128)
                throw new InvalidDataException("A profile cannot contain more than 128 key bindings.");
            foreach (var pair in profile.KeyBindings)
            {
                if (string.IsNullOrWhiteSpace(pair.Key) || pair.Key.Length > 32 ||
                    string.IsNullOrWhiteSpace(pair.Value) || pair.Value.Length > 64)
                    throw new InvalidDataException("Key binding names must be non-empty and within size limits.");
            }
        }
    }
}
