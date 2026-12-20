using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace KeyGrip.Core;

public static class ProfileNormalizer
{
    public const int MaxProfiles = 40;
    public const int MaxProfileNameLength = 36;

    /// <summary>Makes deserialized data complete, unique, bounded and safe to run.</summary>
    public static void Normalize(MappingData data)
    {
        data.Version = MappingData.CurrentVersion;
        data.StickResponseMs = Math.Clamp(data.StickResponseMs, 0, DefaultMappings.MaxStickResponseMs);
        data.Profiles ??= [];

        if (data.Profiles.Count > MaxProfiles)
        {
            data.Profiles.RemoveRange(MaxProfiles, data.Profiles.Count - MaxProfiles);
        }

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var validProfiles = new List<MappingProfile>();
        foreach (var raw in data.Profiles)
        {
            if (raw is null)
            {
                continue;
            }

            var profile = raw;
            profile.Id = profile.Id?.Trim() ?? "";
            if (profile.Id.Length == 0 || !ids.Add(profile.Id))
            {
                profile.Id = Guid.NewGuid().ToString("N");
                ids.Add(profile.Id);
            }

            var baseName = CleanName(profile.Name);
            var name = baseName;
            int suffix = 2;
            while (!names.Add(name))
            {
                name = $"{baseName} {suffix++}";
            }

            profile.Name = name;
            profile.Bindings = NormalizeBindings(profile.Bindings);
            validProfiles.Add(profile);
        }

        if (validProfiles.Count == 0)
        {
            validProfiles.Add(DefaultMappings.CreateProfile("default", "Default"));
        }

        data.Profiles = validProfiles;
        if (!data.Profiles.Any(profile => profile.Id == data.SelectedProfileId))
        {
            data.SelectedProfileId = data.Profiles[0].Id;
        }
    }

    private static string CleanName(string? name)
    {
        var cleaned = Regex.Replace(name?.Trim() ?? "", @"\s+", " ");
        if (cleaned.Length == 0)
        {
            cleaned = "Profile";
        }

        return cleaned.Length <= MaxProfileNameLength
            ? cleaned
            : cleaned[..MaxProfileNameLength].TrimEnd();
    }

    private static Dictionary<PadControl, KeyBinding> NormalizeBindings(
        IReadOnlyDictionary<PadControl, KeyBinding>? existing)
    {
        var defaults = DefaultMappings.CreateBindings();
        var result = new Dictionary<PadControl, KeyBinding>();
        var used = new HashSet<KeyId>();

        foreach (var info in PadControls.All)
        {
            if (existing is not null
                && existing.TryGetValue(info.Control, out var candidate)
                && IsUsable(candidate, used))
            {
                var name = string.IsNullOrWhiteSpace(candidate.Name)
                    ? KeyNames.GetDisplayName(candidate.ScanCode, candidate.Extended, candidate.VirtualKey)
                    : candidate.Name.Trim();
                result[info.Control] = candidate with { Name = name };
                used.Add(candidate.Id);
                continue;
            }

            var fallback = defaults[info.Control];
            if (!IsUsable(fallback, used))
            {
                // There are 24 defaults and 24 controls, so this only guards against
                // unexpected future changes to the default layout.
                fallback = defaults.Values.First(candidate => IsUsable(candidate, used));
            }

            result[info.Control] = fallback with { };
            used.Add(fallback.Id);
        }

        return result;
    }

    private static bool IsUsable(KeyBinding binding, HashSet<KeyId> used) =>
        binding is not null
        && binding.VirtualKey is > 0 and < 0x100
        && binding.ScanCode is >= 0 and <= 0xFF
        && !KeyNames.IsReserved(binding)
        && !used.Contains(binding.Id);
}

public sealed class ProfileStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public ProfileStore(string? filePath = null)
    {
        FilePath = filePath ?? DefaultFilePath;
    }

    public static string DefaultDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KeyGrip");

    public static string DefaultFilePath => Path.Combine(DefaultDirectory, "profiles.json");

    public string FilePath { get; }

    public string? Warning { get; private set; }

    public MappingData Load()
    {
        Warning = null;
        if (!File.Exists(FilePath))
        {
            return MappingData.CreateDefault();
        }

        try
        {
            var json = File.ReadAllText(FilePath, Encoding.UTF8);
            var data = JsonSerializer.Deserialize<MappingData>(json, JsonOptions)
                       ?? throw new JsonException("The profile file was empty.");
            if (data.Version > MappingData.CurrentVersion)
            {
                throw new NotSupportedException(
                    $"This profile file was made by a newer KeyGrip (format {data.Version}).");
            }

            ProfileNormalizer.Normalize(data);
            return data;
        }
        catch (Exception exception) when (
            exception is JsonException or NotSupportedException or IOException or UnauthorizedAccessException)
        {
            var backup = TryBackupCorruptFile();
            Warning = backup is null
                ? "Your saved profiles could not be read, so KeyGrip loaded its defaults."
                : $"Your saved profiles could not be read. A backup was kept at {backup}, and KeyGrip loaded its defaults.";
            return MappingData.CreateDefault();
        }
    }

    public void Save(MappingData data)
    {
        ProfileNormalizer.Normalize(data);
        var directory = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(data, JsonOptions);
        var temporaryPath = FilePath + ".tmp";
        File.WriteAllText(temporaryPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.Move(temporaryPath, FilePath, overwrite: true);
    }

    private string? TryBackupCorruptFile()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return null;
            }

            var backup = $"{FilePath}.corrupt-{DateTime.Now:yyyyMMdd-HHmmss}.json";
            File.Copy(FilePath, backup, overwrite: true);
            return backup;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
