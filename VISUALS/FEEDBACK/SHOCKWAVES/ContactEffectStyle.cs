// Compiles a cosmetic override for a projectile spark or shield ricochet.
using Godot;

namespace MassiveRts;

[GlobalClass]
public partial class ContactEffectStyle : Resource
{
    [Export] public Color Tint { get; set; } = Colors.White;
    [Export(PropertyHint.Range, "0,1,0.01")] public float Opacity { get; set; } = 1f;
    [Export(PropertyHint.Range, "0,3,0.01")] public float Scale { get; set; } = 1f;
    [Export(PropertyHint.Range, "0.1,3,0.01")] public float LifetimeScale { get; set; } = 1f;

    internal ContactEffectVisual Compile() => new(
        new Color(Tint.R, Tint.G, Tint.B, SmokeStyle.Limit(Opacity, 0f, 1f)),
        SmokeStyle.Limit(Scale, 0f, 3f), SmokeStyle.Limit(LifetimeScale, .1f, 3f));
}

internal readonly record struct ContactEffectVisual(Color Modulation, float Scale, float LifetimeScale)
{
    internal static readonly ContactEffectVisual Legacy = new(Colors.White, 1f, 1f);
    internal bool Visible => Scale > 0f && Modulation.A > 0f;
}
