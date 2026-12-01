// Authoring values for the cosmetic ring drawn by the shared impact renderer.
using Godot;

namespace MassiveRts;

[GlobalClass]
public partial class ShockwaveStyle : Resource
{
    [Export(PropertyHint.Range, "0,8,0.01")] public float InitialRadiusScale { get; set; } = .08f;
    [Export(PropertyHint.Range, "0,8,0.01")] public float FinalRadiusScale { get; set; } = 1f;
    [Export] public Color Tint { get; set; } = Colors.White;
    [Export(PropertyHint.Range, "0,1,0.01")] public float FactionBlend { get; set; } = .22f;
    [Export(PropertyHint.Range, "0,1,0.01")] public float Opacity { get; set; } = 1f;
    [Export(PropertyHint.Range, "0.01,5,0.01")] public float Duration { get; set; } = .35f;

    internal ShockwaveVisual Compile() => new(
        Bounded(InitialRadiusScale, .08f, 0f, 8f), Bounded(FinalRadiusScale, 1f, 0f, 8f),
        Tint, Bounded(FactionBlend, .22f, 0f, 1f), Bounded(Opacity, 1f, 0f, 1f),
        Bounded(Duration, .35f, .01f, 5f));

    private static float Bounded(float value, float fallback, float min, float max) =>
        float.IsFinite(value) ? Mathf.Clamp(value, min, max) : fallback;
}

internal readonly record struct ShockwaveVisual(float InitialRadiusScale, float FinalRadiusScale,
    Color Tint, float FactionBlend, float Opacity, float Duration)
{
    internal const float LegacyDuration = .35f;
    internal static readonly ShockwaveVisual Legacy = new(.08f, 1f, Colors.White, .22f, 1f, LegacyDuration);
    internal static readonly ShockwaveVisual Neutral = Legacy with { FactionBlend = 0f };
    internal static readonly ShockwaveVisual BlueEnergy = Neutral with
    {
        Tint = new Color("#48aaff"), FinalRadiusScale = 1.5f, Opacity = .85f, Duration = .65f
    };
}
