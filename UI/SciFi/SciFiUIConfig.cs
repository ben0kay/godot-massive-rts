// Owns the Inspector-editable cosmetics for opt-in sci-fi menu controls.
using Godot;

namespace MassiveRts;

[GlobalClass]
public partial class SciFiUIConfig : Resource
{
    [ExportGroup("General")]
    [Export] public bool EnableSciFiEffects { get; set; } = true;
    [Export] public bool EnableShaderGlow { get; set; } = true;
    [Export] public bool EnableAnimatedHighlights { get; set; } = true;
    [Export] public bool ReducedMotion { get; set; }
    [Export(PropertyHint.Range, "0,2,0.01")] public float GlowIntensity { get; set; } = 1f;
    [Export(PropertyHint.Range, "0,2,0.01")] public float AnimationSpeed { get; set; } = 0.24f;

    [ExportGroup("Frames")]
    [Export(PropertyHint.Range, "0,1,0.01")] public float BackgroundOpacity { get; set; } = 0.9f;
    [Export] public Color BorderColor { get; set; } = new("#76d8eb");
    [Export(PropertyHint.Range, "1,4,0.1")] public float BorderThickness { get; set; } = 1.2f;
    [Export(PropertyHint.Range, "0,24,0.5")] public float GlowRadius { get; set; } = 10f;
    [Export(PropertyHint.Range, "0,36,1")] public float CornerChamfer { get; set; } = 13f;
    [Export(PropertyHint.Range, "0,48,1")] public float CornerAccentLength { get; set; } = 23f;
    [Export(PropertyHint.Range, "0,1,0.01")] public float CornerAccentBrightness { get; set; } = 0.94f;
    [Export(PropertyHint.Range, "0,1,0.01")] public float DecorativeLineIntensity { get; set; } = 0.38f;

    [ExportGroup("Buttons")]
    [Export(PropertyHint.Range, "0,2,0.01")] public float NormalGlow { get; set; } = 0.45f;
    [Export(PropertyHint.Range, "0,2,0.01")] public float HoverGlow { get; set; } = 1.1f;
    [Export(PropertyHint.Range, "0,2,0.01")] public float PressedGlow { get; set; } = 1.35f;
    [Export(PropertyHint.Range, "0,2,0.01")] public float FocusGlow { get; set; } = 1.05f;
    [Export(PropertyHint.Range, "0,2,0.01")] public float DisabledGlow { get; set; } = 0.04f;
    [Export(PropertyHint.Range, "0,1,0.01")] public float InnerHighlight { get; set; } = 0.26f;
    [Export(PropertyHint.Range, "0,0.5,0.01")] public float HoverTransition { get; set; } = 0.12f;

    [ExportGroup("Sliders")]
    [Export(PropertyHint.Range, "2,12,1")] public int TrackThickness { get; set; } = 4;
    [Export] public Color TrackBackground { get; set; } = new("#13283b");
    [Export] public Color FilledTrackColor { get; set; } = new("#499fb6");
    [Export(PropertyHint.Range, "6,28,1")] public int GrabberSize { get; set; } = 12;
    [Export(PropertyHint.Range, "0,14,1")] public int GrabberGlowRadius { get; set; } = 7;
    [Export(PropertyHint.Range, "0,1,0.01")] public float GrabberGlowIntensity { get; set; } = 0.58f;
    [Export(PropertyHint.Range, "0,2,0.01")] public float GrabberHoverBrightness { get; set; } = 1.32f;
    [Export(PropertyHint.Range, "0,2,0.01")] public float GrabberDragBrightness { get; set; } = 1.65f;

    private static SciFiUIConfig current;
    internal static SciFiUIConfig Current => current ??=
        GD.Load<SciFiUIConfig>("res://UI/SciFi/DefaultSciFiUIConfig.tres") ?? new SciFiUIConfig();
}
