// Cosmetic trail settings compiled before projectile and aircraft rendering.
using Godot;

namespace MassiveRts;

[GlobalClass]
public partial class TrailStyle : Resource
{
    [Export] public bool OverrideTint { get; set; }
    [Export] public Color Tint { get; set; } = Colors.White;
    [Export(PropertyHint.Range, "0,4,0.01")] public float Width { get; set; } = 1f;
    [Export(PropertyHint.Range, "0,4,0.01")] public float Intensity { get; set; } = 1f;
    [Export(PropertyHint.Range, "0.1,1,0.01")] public float Length { get; set; } = 1f;

    internal TrailVisual Compile() => new(OverrideTint ? Tint : null, SmokeStyle.Limit(Width, 0f, 4f),
        SmokeStyle.Limit(Intensity, 0f, 4f), SmokeStyle.Limit(Length, .1f, 1f));
}

internal readonly record struct TrailVisual(Color? Tint, float Width, float Intensity, float Length)
{
    internal static readonly TrailVisual Legacy = new(null, 1f, 1f, 1f);
}
