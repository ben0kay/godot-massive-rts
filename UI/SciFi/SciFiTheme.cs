// Builds and shares the native styles and grabber textures used by opt-in controls.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

public enum SciFiButtonStyle { Primary, Secondary, Compact, Danger, Selected }
public enum SciFiFrameStyle { Window, Panel, Header, Preview, Card, Minimal }

internal static class SciFiTheme
{
    internal static readonly StringName[] ButtonStates =
        { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" };
    internal static readonly StringName[] SliderStyles = { "slider", "grabber_area", "grabber_area_highlight" };
    internal static readonly StringName[] SliderIcons = { "grabber", "grabber_highlight", "grabber_disabled" };
    internal static readonly StringName[] ButtonColors =
        { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color", "font_disabled_color" };

    private static readonly Dictionary<(SciFiButtonStyle, Color, int, int), StyleBoxFlat[]> Buttons = new();
    private static readonly Dictionary<(bool, int, Color, Color), StyleBoxFlat[]> Tracks = new();
    private static readonly Dictionary<(Color, int, int, float, float), Texture2D> Grabbers = new();
    private static Shader glowShader;
    internal static Shader GlowShader => glowShader ??=
        GD.Load<Shader>("res://UI/SciFi/Shaders/FrameGlow.gdshader");

    // =========================================================
    // Keep the project palette and typography as the starting point for a scoped theme.
    internal static Theme CreateScope(Theme original)
    {
        var theme = original == null ? new Theme() : (Theme)original.Duplicate();
        UIMasterConfig ui = UIMasterConfig.Current;
        if (original == null)
            theme.DefaultFontSize = ui.TextSize;
        theme.SetColor("font_color", "Label", ui.Text);
        return theme;
    }

    internal static StyleBoxFlat FrameBox(Color fill, Color edge, int border, int chamfer)
    {
        var box = new StyleBoxFlat
        {
            BgColor = fill,
            BorderColor = edge,
            CornerDetail = 1
        };
        box.SetBorderWidthAll(border);
        box.SetCornerRadiusAll(chamfer);
        return box;
    }

    // =========================================================
    // Use native state boxes so labels, icons, shortcuts and focus remain Godot-owned.
    internal static StyleBoxFlat[] ButtonBoxes(SciFiButtonStyle preset, Color accent, SciFiUIConfig config)
    {
        int chamfer = Mathf.Clamp(Mathf.RoundToInt(config.CornerChamfer * 0.55f), 0, 20);
        int border = Mathf.Clamp(Mathf.RoundToInt(config.BorderThickness), 1, 4);
        var key = (preset, accent, chamfer, border);
        if (Buttons.TryGetValue(key, out var cached))
            return cached;

        UIMasterConfig ui = UIMasterConfig.Current;
        Color fill = ui.Panel.Lerp(accent, preset == SciFiButtonStyle.Primary ? 0.2f : 0.08f);
        if (preset == SciFiButtonStyle.Danger)
            fill = ui.Panel.Lerp(ui.Danger, 0.6f);
        Color idleEdge = accent.Darkened(0.48f);
        if (preset == SciFiButtonStyle.Selected)
        {
            fill = fill.Lerp(accent, 0.17f);
            idleEdge = accent;
        }

        var boxes = new[]
        {
            FrameBox(fill, idleEdge, border, chamfer),
            FrameBox(fill.Lerp(accent, 0.14f), accent, border, chamfer),
            FrameBox(fill.Lerp(accent, 0.25f), accent.Lightened(0.2f), border, chamfer),
            FrameBox(fill.Lerp(accent, 0.31f), accent.Lightened(0.24f), border, chamfer),
            FrameBox(ui.Background.Lerp(ui.Panel, 0.55f), ui.Button, border, chamfer),
            FrameBox(Colors.Transparent, accent.Lightened(0.55f), 2, chamfer)
        };
        boxes[5].DrawCenter = false;
        bool compact = preset == SciFiButtonStyle.Compact;
        foreach (var box in boxes)
        {
            box.ContentMarginLeft = box.ContentMarginRight = compact ? 7 : 12;
            box.ContentMarginTop = box.ContentMarginBottom = compact ? 3 : 7;
        }
        if (Buttons.Count >= 64)
            Buttons.Clear();
        Buttons[key] = boxes;
        return boxes;
    }

    internal static StyleBoxFlat[] SliderBoxes(bool vertical, Color? accent, SciFiUIConfig config)
    {
        int thickness = Mathf.Clamp(config.TrackThickness, 2, 12);
        Color fill = accent ?? config.FilledTrackColor;
        var key = (vertical, thickness, config.TrackBackground, fill);
        if (Tracks.TryGetValue(key, out var cached))
            return cached;

        var boxes = new[]
        {
            FrameBox(config.TrackBackground, Colors.Transparent, 0, thickness / 2),
            FrameBox(fill, Colors.Transparent, 0, thickness / 2),
            FrameBox(fill.Lightened(0.22f), Colors.Transparent, 0, thickness / 2)
        };
        foreach (var box in boxes)
        {
            box.ContentMarginLeft = box.ContentMarginRight = vertical ? thickness * 0.5f : 0;
            box.ContentMarginTop = box.ContentMarginBottom = vertical ? 0 : thickness * 0.5f;
        }
        if (Tracks.Count >= 64)
            Tracks.Clear();
        Tracks[key] = boxes;
        return boxes;
    }

    // =========================================================
    // Bake a small analytic halo into the native icon. All states use identical
    // dimensions, including when glow is off, so the slider travel never jumps.
    internal static Texture2D Grabber(Color accent, SciFiUIConfig config, float brightness, bool disabled = false)
    {
        int size = Mathf.Clamp(config.GrabberSize, 6, 28);
        int margin = Mathf.Clamp(config.GrabberGlowRadius, 0, 14);
        float glow = config.EnableShaderGlow && !disabled
            ? Mathf.Clamp(config.GrabberGlowIntensity * brightness * config.GlowIntensity, 0, 1) : 0;
        var key = (accent, size, margin, glow, brightness);
        if (Grabbers.TryGetValue(key, out var cached))
            return cached;

        int width = size + 2 * margin;
        var image = Image.CreateEmpty(width, width, false, Image.Format.Rgba8);
        float radius = size * 0.5f;
        Color core = accent.Lightened(Mathf.Clamp((brightness - 0.5f) * 0.57f, 0, 0.8f));
        for (int y = 0; y < width; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float dx = Mathf.Abs(x + 0.5f - width * 0.5f);
                float dy = Mathf.Abs(y + 0.5f - width * 0.5f);
                float distance = Mathf.Max(Mathf.Max(dx, dy) - radius,
                    (dx + dy - radius * 1.36f) * 0.7071f);
                float edge = Mathf.Clamp(0.5f - distance, 0, 1);
                float halo = margin == 0 ? 0 : Mathf.Clamp(1 - distance / margin, 0, 1);
                float opacity = Mathf.Max(edge, halo * halo * glow);
                Color color = accent.Lerp(core, edge);
                image.SetPixel(x, y, new Color(color, opacity * accent.A));
            }
        }
        if (Grabbers.Count >= 128)
            Grabbers.Clear();
        Texture2D texture = ImageTexture.CreateFromImage(image);
        Grabbers[key] = texture;
        return texture;
    }
}
