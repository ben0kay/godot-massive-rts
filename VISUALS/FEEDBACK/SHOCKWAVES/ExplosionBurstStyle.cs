// Optional authored overrides for the pooled projectile impact burst.
using Godot;

namespace MassiveRts;

[GlobalClass]
public partial class ExplosionBurstStyle : Resource
{
    [Export(PropertyHint.Range, "0,4,0.01")] public float Scale { get; set; } = 1f;
    [Export(PropertyHint.Range, "0.01,2,0.01")] public float Duration { get; set; } = .35f;
    [Export(PropertyHint.Range, "0,4,0.01")] public float Intensity { get; set; } = 1f;
    [Export] public bool OverrideTint { get; set; }
    [Export] public Color Tint { get; set; } = Colors.White;

    internal ExplosionBurstVisual Compile() => new(Visual(Scale, 1f, 0f, 4f), Visual(Duration, .35f, .01f, 2f),
        Visual(Intensity, 1f, 0f, 4f), OverrideTint ? Tint : null);

    internal static float Visual(float value, float fallback, float min, float max) =>
        float.IsFinite(value) ? Mathf.Clamp(value, min, max) : fallback;
}

internal readonly record struct ExplosionBurstVisual(float Scale, float Duration, float Intensity, Color? Tint)
{
    internal static readonly ExplosionBurstVisual Legacy = new(1f, .35f, 1f, null);
}
