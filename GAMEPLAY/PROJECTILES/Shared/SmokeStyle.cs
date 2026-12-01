// Authoring controls for the existing bounded smoke renderers.
using Godot;

namespace MassiveRts;

[GlobalClass]
public partial class SmokeStyle : Resource
{
    [Export] public Color Tint { get; set; } = Colors.White;
    [Export(PropertyHint.Range, "0,1,0.01")] public float Opacity { get; set; } = 1f;
    [Export(PropertyHint.Range, "0,4,0.01")] public float Size { get; set; } = 1f;
    [Export(PropertyHint.Range, "0.1,4,0.01")] public float Lifetime { get; set; } = 1f;
    [Export(PropertyHint.Range, "0,4,0.01")] public float Spread { get; set; } = 1f;
    [Export(PropertyHint.Range, "0,4,0.01")] public float Rise { get; set; } = 1f;
    [Export(PropertyHint.Range, "0.25,4,0.01")] public float EmissionRate { get; set; } = 1f;

    internal SmokeVisual Compile() => new(new Color(Tint.R, Tint.G, Tint.B, Limit(Opacity, 0f, 1f)),
        Limit(Size, 0f, 4f), Limit(Lifetime, .1f, 4f), Limit(Spread, 0f, 4f), Limit(Rise, 0f, 4f), Limit(EmissionRate, .25f, 4f));

    internal static float Limit(float value, float minimum, float maximum) =>
        float.IsFinite(value) ? Mathf.Clamp(value, minimum, maximum) : 1f;
}

internal readonly record struct SmokeVisual(Color Modulation, float Size, float Lifetime, float Spread, float Rise, float EmissionRate)
{
    internal static readonly SmokeVisual Legacy = new(Colors.White, 1f, 1f, 1f, 1f, 1f);
    internal bool Visible => Size > 0f && Modulation.A > 0f;
}
