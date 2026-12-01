// Optional authored overrides for the projectile launch flash.
using Godot;

namespace MassiveRts;

[GlobalClass]
public partial class MuzzleFlashStyle : Resource
{
    [Export(PropertyHint.Range, "0,4,0.01")] public float Scale { get; set; } = 1f;
    [Export(PropertyHint.Range, "0.01,2,0.01")] public float Duration { get; set; } = .1f;
    [Export(PropertyHint.Range, "0,4,0.01")] public float Intensity { get; set; } = 1f;
    [Export] public Color Tint { get; set; } = new(1f, .73f, .29f);

    internal MuzzleFlashVisual Compile() => new(ExplosionBurstStyle.Visual(Scale, 1f, 0f, 4f),
        ExplosionBurstStyle.Visual(Duration, .1f, .01f, 2f), ExplosionBurstStyle.Visual(Intensity, 1f, 0f, 4f), Tint);
}

internal readonly record struct MuzzleFlashVisual(float Scale, float Duration, float Intensity, Color Tint)
{
    internal static readonly MuzzleFlashVisual Legacy = new(1f, .1f, 1f, new Color(1f, .73f, .29f));
}
