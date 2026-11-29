// Persists global display, audio and narration preferences and applies them on Boot or after a successful save.
using System.Text.Json.Serialization;
using Godot;

namespace MassiveRts;

internal sealed record GameOptions(
    [property: JsonRequired] int Version,
    [property: JsonRequired] bool Fullscreen,
    [property: JsonRequired] bool VSync,
    float MasterVolume = 1f,
    float MusicVolume = 1f,
    float AmbienceVolume = 1f,
    float WorldVolume = 1f,
    float UiVolume = 1f,
    float VoiceVolume = 1f,
    bool NarrationText = true,
    bool InstantNarration = false,
    bool DamageClassificationEnabled = true)
{
    public float Volume(int bus) => bus switch
    {
        0 => MasterVolume, 1 => MusicVolume, 2 => AmbienceVolume,
        3 => WorldVolume, 4 => UiVolume, 5 => VoiceVolume, _ => 1f
    };

    public GameOptions WithVolume(int bus, float volume) => bus switch
    {
        0 => this with { MasterVolume = volume }, 1 => this with { MusicVolume = volume },
        2 => this with { AmbienceVolume = volume }, 3 => this with { WorldVolume = volume },
        4 => this with { UiVolume = volume }, 5 => this with { VoiceVolume = volume }, _ => this
    };
}

internal static class OptionsStore
{
    private static string Path => ProjectSettings.GlobalizePath("user://Settings/options.json");
    public static GameOptions Load(out bool recovered) =>
        AtomicJsonFile.Load(Path, Valid, () => new GameOptions(1, false, true), out recovered);

    public static void Save(GameOptions options)
    {
        AtomicJsonFile.Save(Path, options, Valid);
        Apply(options);
    }

    public static void Apply(GameOptions options)
    {
        DisplayServer.WindowSetMode(options.Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
        DisplayServer.WindowSetVsyncMode(options.VSync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
        AudioManager.Instance?.ApplyOptions(options);
        DamageRules.DamageClassificationEnabled = options.DamageClassificationEnabled;
    }

    private static bool Valid(GameOptions options)
    {
        if (options.Version != 1) return false;
        for (int bus = 0; bus < AudioManager.BusNames.Length; bus++)
        {
            float volume = options.Volume(bus);
            if (!float.IsFinite(volume) || volume < 0 || volume > 1) return false;
        }
        return true;
    }
}
