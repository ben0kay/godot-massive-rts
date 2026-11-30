// Draws a non-interactive, resizable sci-fi frame for scenes and code-built menus.
using Godot;

namespace MassiveRts;

[Tool]
[GlobalClass]
public partial class SciFiFrame : Control
{
    private SciFiUIConfig config;
    private SciFiFrameStyle preset = SciFiFrameStyle.Panel;
    private Color accentOverride = Colors.Transparent;
    private bool showFill = true;
    private bool extendGlow = true;
    private ColorRect glowRect;
    private ShaderMaterial shaderMaterial;
    private StyleBoxFlat fallback;

    [Export] public SciFiUIConfig Config { get => config; set { config = value; Refresh(); } }
    [Export] public SciFiFrameStyle Preset { get => preset; set { preset = value; Refresh(); } }
    [Export] public Color AccentOverride { get => accentOverride; set { accentOverride = value; Refresh(); } }
    [Export] public bool ShowFill { get => showFill; set { showFill = value; Refresh(); } }
    [Export] public bool ExtendGlow { get => extendGlow; set { extendGlow = value; Refresh(); } }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
        Refresh();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized)
            UpdateGeometry();
    }

    public override void _Draw()
    {
        if (fallback != null && Size.X > 0 && Size.Y > 0)
            DrawStyleBox(fallback, new Rect2(Vector2.Zero, Size));
    }

    internal void Configure(SciFiFrameStyle style, Color accent, SciFiUIConfig settings, bool fill, bool extend)
    {
        preset = style;
        accentOverride = accent;
        config = settings;
        showFill = fill;
        extendGlow = extend;
        Refresh();
    }

    // =========================================================
    // Refresh on demand after Inspector or runtime settings changes.
    public void Refresh()
    {
        if (!IsInsideTree())
            return;

        SciFiUIConfig settings = Config ?? SciFiUIConfig.Current;
        Color accent = AccentOverride.A > 0 ? AccentOverride : settings.BorderColor;
        var (scale, strength, animated) = Preset switch
        {
            SciFiFrameStyle.Window => (1f, 1.15f, true),
            SciFiFrameStyle.Header => (0.55f, 0.9f, false),
            SciFiFrameStyle.Preview => (0.85f, 1.05f, true),
            SciFiFrameStyle.Card => (0.6f, 0.78f, false),
            SciFiFrameStyle.Minimal => (0.35f, 0.52f, false),
            _ => (0.8f, 0.85f, false)
        };
        float cut = settings.CornerChamfer * scale;
        Color fill = ShowFill ? new Color(UIMasterConfig.Current.Panel.Darkened(0.32f), settings.BackgroundOpacity) : Colors.Transparent;
        fallback = null;
        if (glowRect != null)
            glowRect.Hide();

        if (settings.EnableSciFiEffects)
        {
            if (settings.EnableShaderGlow && SciFiTheme.GlowShader is Shader shader)
            {
                if (glowRect == null)
                {
                    shaderMaterial = new ShaderMaterial { Shader = shader };
                    glowRect = new ColorRect { MouseFilter = MouseFilterEnum.Ignore, Material = shaderMaterial };
                    AddChild(glowRect);
                }
                shaderMaterial.SetShaderParameter("accent", accent.Lightened(0.12f));
                shaderMaterial.SetShaderParameter("fill_color", fill);
                shaderMaterial.SetShaderParameter("chamfer", cut);
                shaderMaterial.SetShaderParameter("border", settings.BorderThickness);
                shaderMaterial.SetShaderParameter("halo_radius", settings.GlowRadius * scale);
                shaderMaterial.SetShaderParameter("glow", strength * settings.GlowIntensity);
                shaderMaterial.SetShaderParameter("corner_length", settings.CornerAccentLength * scale);
                shaderMaterial.SetShaderParameter("corner_brightness", settings.CornerAccentBrightness);
                shaderMaterial.SetShaderParameter("marking", settings.DecorativeLineIntensity * scale);
                shaderMaterial.SetShaderParameter("animation_speed",
                    animated && settings.EnableAnimatedHighlights && !settings.ReducedMotion ? settings.AnimationSpeed : 0f);
                UpdateGeometry();
                glowRect.Show();
            }
            else
            {
                fallback = SciFiTheme.FrameBox(fill, accent.Darkened(0.36f),
                    Mathf.Clamp(Mathf.RoundToInt(settings.BorderThickness), 1, 4),
                    Mathf.Clamp(Mathf.RoundToInt(cut), 0, 36));
            }
        }
        QueueRedraw();
    }

    private void UpdateGeometry()
    {
        if (glowRect == null)
            return;
        float margin = ExtendGlow ? Mathf.Ceil((Config ?? SciFiUIConfig.Current).GlowRadius) + 2 : 0;
        Vector2 padding = Vector2.One * margin;
        glowRect.Position = -padding;
        glowRect.Size = Size + padding * 2;
        shaderMaterial.SetShaderParameter("surface_size", Size);
        shaderMaterial.SetShaderParameter("halo_margin", margin);
    }
}
