// Applies the same interactive and disabled button styles across FRONT0.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal enum UIButtonStyle { Primary, Secondary, Compact, Danger }

internal static class UIButtonFactory
{
    private static readonly Dictionary<UIButtonStyle, StyleBoxFlat[]> Styles = new();

    public static Button Create(string text, Action pressed, UIButtonStyle style = UIButtonStyle.Secondary)
    {
        var button = new Button { Text = text };
        Apply(button, style);
        button.Pressed += pressed;
        return button;
    }

    // =========================================================
    // Keep the front-end factory workflow for menus that opt into the sci-fi styles.
    public static Button CreateSciFi(string text, Action pressed, SciFiButtonStyle preset = SciFiButtonStyle.Secondary,
        Color? accent = null, SciFiUIConfig config = null)
    {
        UIButtonStyle baseStyle = preset switch
        {
            SciFiButtonStyle.Primary => UIButtonStyle.Primary,
            SciFiButtonStyle.Compact => UIButtonStyle.Compact,
            SciFiButtonStyle.Danger => UIButtonStyle.Danger,
            _ => UIButtonStyle.Secondary
        };
        Button button = Create(text, pressed, baseStyle);
        SciFiUI.StyleButton(button, preset, accent, config);
        return button;
    }

    // =========================================================
    // Reuse immutable style boxes across dynamic and authored buttons.
    public static void Apply(Button button, UIButtonStyle style = UIButtonStyle.Secondary)
    {
        UIMasterConfig config = UIMasterConfig.Current;
        if (!Styles.TryGetValue(style, out var boxes))
        {
            Color fill = style switch
            {
                UIButtonStyle.Primary => config.Button.Lerp(config.Accent, 0.24f),
                UIButtonStyle.Danger => config.Danger,
                _ => config.Button
            };
            var focus = Box(Colors.Transparent, config.Accent, 10);
            focus.DrawCenter = false;
            focus.SetBorderWidthAll(2);
            boxes = new[]
            {
                Box(fill, config.Accent.Darkened(0.65f), 10),
                Box(fill.Lightened(0.10f), config.Accent, 10),
                Box(fill.Darkened(0.20f), config.Accent, 10),
                Box(config.Panel, config.Button, 10),
                focus
            };
            Styles.Add(style, boxes);
        }

        button.CustomMinimumSize = new Vector2(0, style == UIButtonStyle.Compact ? config.ButtonHeight * 0.8f : config.ButtonHeight);
        button.FocusMode = Control.FocusModeEnum.All;
        button.AddThemeFontSizeOverride("font_size", config.TextSize);
        button.AddThemeColorOverride("font_color", config.Text);
        button.AddThemeColorOverride("font_hover_color", config.Text);
        button.AddThemeColorOverride("font_pressed_color", config.Text);
        button.AddThemeColorOverride("font_focus_color", config.Text);
        button.AddThemeColorOverride("font_disabled_color", config.MutedText);
        button.AddThemeStyleboxOverride("normal", boxes[0]);
        button.AddThemeStyleboxOverride("hover", boxes[1]);
        button.AddThemeStyleboxOverride("pressed", boxes[2]);
        button.AddThemeStyleboxOverride("hover_pressed", boxes[2]);
        button.AddThemeStyleboxOverride("disabled", boxes[3]);
        button.AddThemeStyleboxOverride("focus", boxes[4]);
    }

    // Only the deployment dock uses this smaller treatment; shared menu
    // styles remain immutable and unchanged elsewhere.
    internal static void ApplyDeploymentCompact(Button button, int width = 0)
    {
        button.CustomMinimumSize = new Vector2(width, 32);
        button.AddThemeFontSizeOverride("font_size", 14);
        foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" })
        {
            if (button.GetThemeStylebox(state) is not StyleBoxFlat original) continue;
            var compact = (StyleBoxFlat)original.Duplicate();
            compact.ContentMarginLeft = compact.ContentMarginRight = 6;
            compact.ContentMarginTop = compact.ContentMarginBottom = 3;
            button.AddThemeStyleboxOverride(state, compact);
        }
    }

    internal static StyleBoxFlat Box(Color fill, Color edge, int padding)
    {
        var box = new StyleBoxFlat { BgColor = fill, BorderColor = edge };
        box.SetBorderWidthAll(1);
        box.SetCornerRadiusAll(UIMasterConfig.Current.CornerRadius);
        box.ContentMarginLeft = box.ContentMarginRight = padding;
        box.ContentMarginTop = box.ContentMarginBottom = padding;
        return box;
    }
}
