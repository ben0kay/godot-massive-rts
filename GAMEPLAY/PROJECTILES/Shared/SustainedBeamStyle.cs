// Shared cosmetic preset for persistent mobile beam effects; no gameplay values.
using Godot;

namespace MassiveRts;

[GlobalClass]
public partial class SustainedBeamStyle : Resource
{
    [Export] public bool OverrideTint { get; set; }
    [Export] public Color Tint { get; set; } = Colors.White;
    [Export(PropertyHint.Range, "0.01,4,0.01")] public float Width { get; set; } = .65f;
    [Export(PropertyHint.Range, "0,1,0.01")] public float Intensity { get; set; } = 1f;
    [Export] public bool ImpactFlare { get; set; } = true;

    internal SustainedBeamVisual Compile() => new(OverrideTint ? Tint : null,
        SmokeStyle.Limit(Width, .01f, 4f), SmokeStyle.Limit(Intensity, 0f, 1f), ImpactFlare);
}

public readonly record struct SustainedBeamVisual(Color? Tint, float Width, float Intensity, bool ImpactFlare)
{
    internal static readonly SustainedBeamVisual Legacy = new(null, .65f, 1f, true);
    internal Color Colour(byte faction)
    {
        Color tint = Tint ?? Factions.Color(faction).Lightened(.32f);
        return new Color(tint.R, tint.G, tint.B, Mathf.Clamp(tint.A * Intensity, 0f, 1f));
    }
}
