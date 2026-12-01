// Optional cosmetic settings for travelling projectile glows and tower launch halos.
using Godot;

namespace MassiveRts;

[GlobalClass]
public partial class GroundGlowStyle : Resource
{
    [Export] public bool OverrideTint { get; set; }
    [Export] public Color Tint { get; set; } = Colors.White;
    [Export(PropertyHint.Range, "0,3,0.01")] public float Scale { get; set; } = 1f;
    [Export(PropertyHint.Range, "0,4,0.01")] public float Intensity { get; set; } = 1f;
    [Export(PropertyHint.Range, "0.1,3,0.01")] public float DurationScale { get; set; } = 1f;

    internal GroundGlowVisual Compile() => new(OverrideTint ? Tint : null,
        SmokeStyle.Limit(Scale, 0f, 3f), SmokeStyle.Limit(Intensity, 0f, 4f),
        SmokeStyle.Limit(DurationScale, .1f, 3f));
}

internal readonly record struct GroundGlowVisual(Color? Tint, float Scale, float Intensity, float DurationScale)
{
    internal static readonly GroundGlowVisual Legacy = new(null, 1f, 1f, 1f);
    internal bool Visible => Scale > 0f && Intensity > 0f;
    internal Color Colour(Color fallback)
    {
        var color = Tint ?? fallback;
        return new Color(color.R * Intensity, color.G * Intensity, color.B * Intensity, 1f);
    }
}
