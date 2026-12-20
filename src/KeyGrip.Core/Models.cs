using System.Text.Json.Serialization;

namespace KeyGrip.Core;

public sealed class MappingProfile
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public Dictionary<PadControl, KeyBinding> Bindings { get; set; } = new();

    public MappingProfile Clone() => new()
    {
        Id = Id,
        Name = Name,
        Bindings = Bindings.ToDictionary(pair => pair.Key, pair => pair.Value with { }),
    };
}

public sealed class MappingData
{
    public const int CurrentVersion = 2;

    public int Version { get; set; } = CurrentVersion;
    public string SelectedProfileId { get; set; } = "";
    public int StickResponseMs { get; set; } = DefaultMappings.DefaultStickResponseMs;
    public KeyBinding PauseHotkey { get; set; } = DefaultMappings.CreatePauseHotkey();
    public List<MappingProfile> Profiles { get; set; } = [];

    [JsonIgnore]
    public MappingProfile SelectedProfile =>
        Profiles.FirstOrDefault(profile => profile.Id == SelectedProfileId) ?? Profiles[0];

    public static MappingData CreateDefault()
    {
        var profile = DefaultMappings.CreateProfile("default", "Default");
        return new MappingData
        {
            Version = CurrentVersion,
            SelectedProfileId = profile.Id,
            StickResponseMs = DefaultMappings.DefaultStickResponseMs,
            PauseHotkey = DefaultMappings.CreatePauseHotkey(),
            Profiles = [profile],
        };
    }
}
