// Shows the shared menu styles and exposes live visual settings for comparison.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

public partial class SciFiUIShowcase : Control
{
    private readonly List<Action> refreshStyles = new();
    private SciFiUIConfig settings;
    private Label status;

    public override void _Ready()
    {
        settings = (SciFiUIConfig)SciFiUIConfig.Current.Duplicate();

        var background = new ColorRect
        {
            Color = UIMasterConfig.Current.Background.Darkened(0.44f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(background);
        background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var scroll = new ScrollContainer { FollowFocus = true };
        AddChild(scroll);
        scroll.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var canvas = new MarginContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        Pad(canvas, 30);
        scroll.AddChild(canvas);
        var center = new CenterContainer();
        canvas.AddChild(center);

        var window = new MarginContainer { CustomMinimumSize = new Vector2(700, 0) };
        Pad(window, 28);
        center.AddChild(window);
        refreshStyles.Add(() => SciFiUI.AttachFrame(window, SciFiFrameStyle.Window, config: settings));
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", 18);
        window.AddChild(body);
        body.AddChild(Heading("SCI-FI UI SHOWCASE", 30));

        var options = new HBoxContainer();
        options.AddThemeConstantOverride("separation", 12);
        body.AddChild(options);
        AddOption(options, "Shader glow", settings.EnableShaderGlow, value => settings.EnableShaderGlow = value);
        AddOption(options, "Animated highlights", settings.EnableAnimatedHighlights, value => settings.EnableAnimatedHighlights = value);
        AddOption(options, "Reduced motion", settings.ReducedMotion, value => settings.ReducedMotion = value);

        var columns = new HBoxContainer();
        columns.AddThemeConstantOverride("separation", 20);
        body.AddChild(columns);
        Color amber = new("#ffc46d");
        Color red = new("#fb627c");
        var controls = Panel(columns, "COMMAND CONTROLS");
        var previewPanel = Panel(columns, "MAP PREVIEW", amber);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        controls.AddChild(row);
        AddButton(row, "Generate", SciFiButtonStyle.Primary);
        AddButton(row, "Randomize", SciFiButtonStyle.Secondary);

        row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        controls.AddChild(row);
        AddButton(row, "Reset", SciFiButtonStyle.Compact);
        AddButton(row, "Discard", SciFiButtonStyle.Danger, red);
        AddButton(row, "Disabled", SciFiButtonStyle.Secondary).Disabled = true;
        var toggle = AddButton(controls, "Overlay", SciFiButtonStyle.Secondary);
        toggle.ToggleMode = true;
        toggle.ButtonPressed = true;
        toggle.Toggled += value => status.Text = value ? "Overlay enabled" : "Overlay disabled";

        var coverage = Heading("Forest coverage 45%", 16);
        controls.AddChild(coverage);
        var horizontal = new HSlider { MinValue = 0, MaxValue = 100, Step = 1, Value = 45 };
        controls.AddChild(horizontal);
        refreshStyles.Add(() => SciFiUI.StyleSlider(horizontal, config: settings));
        horizontal.ValueChanged += value => coverage.Text = $"Forest coverage {value:0}%";

        var previewRow = new HBoxContainer();
        previewRow.AddThemeConstantOverride("separation", 16);
        previewPanel.AddChild(previewRow);
        var map = new CenterContainer
        {
            CustomMinimumSize = new Vector2(248, 162),
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        previewRow.AddChild(map);
        refreshStyles.Add(() => SciFiUI.AttachFrame(map, SciFiFrameStyle.Preview, amber, settings));
        map.AddChild(Heading("Terrain preview", 18));
        var vertical = new VSlider
        {
            MinValue = 0, MaxValue = 100, Step = 1, Value = 65,
            TooltipText = "Preview zoom"
        };
        previewRow.AddChild(vertical);
        refreshStyles.Add(() => SciFiUI.StyleSlider(vertical, amber, settings));
        var zoom = Heading("Preview zoom 65%", 16);
        previewPanel.AddChild(zoom);
        vertical.ValueChanged += value => zoom.Text = $"Preview zoom {value:0}%";

        status = Heading("Overlay enabled", 16);
        body.AddChild(status);
        RefreshStyles();
    }

    private void RefreshStyles()
    {
        SciFiUI.ApplyTheme(this, settings);
        foreach (var apply in refreshStyles)
            apply();
    }

    private void AddOption(Container parent, string text, bool initial, Action<bool> set)
    {
        var option = new Button { Text = text, ToggleMode = true, ButtonPressed = initial };
        parent.AddChild(option);
        refreshStyles.Add(() => SciFiUI.StyleButton(option, SciFiButtonStyle.Compact, config: settings));
        option.Toggled += enabled =>
        {
            set(enabled);
            RefreshStyles();
        };
    }

    private Button AddButton(Container parent, string text, SciFiButtonStyle preset, Color? accent = null)
    {
        var button = new Button { Text = text };
        parent.AddChild(button);
        refreshStyles.Add(() => SciFiUI.StyleButton(button, preset, accent, settings));
        if (preset != SciFiButtonStyle.Selected)
            button.Pressed += () => status.Text = $"{text} pressed";
        return button;
    }

    private VBoxContainer Panel(Container parent, string title, Color? accent = null)
    {
        var panel = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        parent.AddChild(panel);
        Pad(panel, 14);
        refreshStyles.Add(() => SciFiUI.AttachFrame(panel, SciFiFrameStyle.Panel, accent, settings));
        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 12);
        panel.AddChild(content);

        var header = new MarginContainer();
        Pad(header, 7);
        content.AddChild(header);
        refreshStyles.Add(() => SciFiUI.AttachFrame(header, SciFiFrameStyle.Header, accent, settings, extendGlow: false));
        header.AddChild(Heading(title, 16));
        return content;
    }

    private static Label Heading(string text, int fontSize)
    {
        var label = new Label { Text = text };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        return label;
    }

    private static void Pad(MarginContainer container, int padding)
    {
        container.AddThemeConstantOverride("margin_left", padding);
        container.AddThemeConstantOverride("margin_right", padding);
        container.AddThemeConstantOverride("margin_top", padding);
        container.AddThemeConstantOverride("margin_bottom", padding);
    }
}
