// Builds the shared collapsible battlefield lighting and weather controls.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal static class BattlefieldVisualDebug
{
    // =========================================================
    internal static HSlider AddTo(Node parent, float top, BattlefieldWeather weather, DirectionalLight3D sun,
        Basis defaultBasis, BattlefieldLightSettings lightingSettings, Action<float> setDarkness,
        Action applyLight, out VBoxContainer sections, bool groupEnvironment = false,
        Action<VBoxContainer> buildPinnedControls = null)
    {
        var box = new PanelContainer();
        parent.AddChild(box);
        box.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        box.OffsetLeft = -372;
        box.MouseForcePassScrollEvents = false;
        box.OffsetRight = -12;
        box.OffsetTop = top;
        box.OffsetBottom = top + 32;
        box.AddThemeStyleboxOverride("panel", UIButtonFactory.Box(new Color("#172432ed"), new Color("#40586b"), 6));

        var column = new VBoxContainer();
        box.AddChild(column);
        var scroll = new ScrollContainer
        {
            Visible = false, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            MouseForcePassScrollEvents = false
        };
        var sliders = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var header = UIButtonFactory.Create("▸ DEBUG", () => scroll.Visible = !scroll.Visible, UIButtonStyle.Compact);
        UIButtonFactory.ApplyDeploymentCompact(header);
        column.AddChild(header);
        // Optional toolbar stays outside the scroll area, but closes with Debug.
        VBoxContainer pinned = null;
        if (buildPinnedControls != null)
        {
            pinned = new VBoxContainer { Visible = false };
            pinned.AddThemeConstantOverride("separation", 3);
            column.AddChild(pinned);
            buildPinnedControls(pinned);
        }
        column.AddChild(scroll);
        scroll.AddChild(sliders);

        var viewport = box.GetViewport();
        void ResizeDebugPanel()
        {
            header.Text = scroll.Visible ? "▾ DEBUG" : "▸ DEBUG";
            float pinnedHeight = pinned != null && scroll.Visible
                ? pinned.GetCombinedMinimumSize().Y + column.GetThemeConstant("separation") : 0f;
            float available = viewport.GetVisibleRect().Size.Y - box.OffsetTop
                - header.GetCombinedMinimumSize().Y - pinnedHeight - 28f;
            scroll.CustomMinimumSize = new Vector2(0f,
                Mathf.Clamp(sliders.GetCombinedMinimumSize().Y, 0f, Mathf.Max(0f, available)));
            box.ResetSize();
        }

        viewport.SizeChanged += ResizeDebugPanel;
        box.TreeExiting += () => viewport.SizeChanged -= ResizeDebugPanel;
        sliders.MinimumSizeChanged += ResizeDebugPanel;
        if (pinned != null) pinned.MinimumSizeChanged += ResizeDebugPanel;
        scroll.VisibilityChanged += () =>
        {
            if (pinned != null) pinned.Visible = scroll.Visible;
            ResizeDebugPanel();
        };
        if (groupEnvironment) sliders.AddThemeConstantOverride("separation", 3);
        var environment = groupEnvironment
            ? BenchmarkPanel.Section(sliders, "Lighting & Environment", false, out _, compact: true)
            : sliders;
        var startingLighting = new List<(HSlider Slider, double Value)>();
        BattlefieldWeatherControls.AddPresets(environment, weather, () =>
        {
            foreach (var (slider, value) in startingLighting) slider.Value = value;
        });
        sections = sliders;
        var lighting = BenchmarkPanel.Section(environment, "Lighting & Time of Day", true, out _, compact: groupEnvironment);
        BattlefieldWeatherControls.AddClouds(BenchmarkPanel.Section(environment, "Clouds", false, out _, compact: groupEnvironment), weather);
        BattlefieldWeatherControls.AddFog(BenchmarkPanel.Section(environment, "Fog & Atmosphere", false, out _, compact: groupEnvironment), weather);
        BattlefieldWeatherControls.AddRain(BenchmarkPanel.Section(environment, "Rain & Weather", false, out _, compact: groupEnvironment), weather);
        BattlefieldWeatherControls.AddLightning(BenchmarkPanel.Section(environment, "Lightning & Storms", false, out _, compact: groupEnvironment), weather);
        HSlider Slider(string label, float value, float maximum, string suffix, string tooltip, Action<float> update)
        {
            var row = new HBoxContainer();
            lighting.AddChild(row);
            var text = new Label { Text = label, CustomMinimumSize = new Vector2(74, 0), TooltipText = tooltip };
            text.AddThemeFontSizeOverride("font_size", 12);
            row.AddChild(text);
            var range = new HSlider
            {
                MaxValue = maximum, Step = 1, Value = value, Scrollable = false,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                FocusMode = Control.FocusModeEnum.None, TooltipText = tooltip
            };
            row.AddChild(range);
            var readout = new Label
            {
                Text = Readout(value), CustomMinimumSize = new Vector2(36, 0),
                HorizontalAlignment = HorizontalAlignment.Right
            };
            readout.AddThemeFontSizeOverride("font_size", 12);
            row.AddChild(readout);
            range.ValueChanged += next =>
            {
                readout.Text = Readout(next);
                update((float)next);
            };
            startingLighting.Add((range, value));
            return range;

            string Readout(double amount) => $"{amount:0}{suffix}";
        }

        var timeOfDay = Slider("Time of Day", lightingSettings.Darkness * 100f, 100f, "%",
            "0% daylight · 100% night. Blends light color, strength and ambient fill.", setDarkness);
        Slider("Day fill", lightingSettings.DayFill * 100f, 200f, "%", "Ambient fill at full daylight.", value =>
        {
            lightingSettings.DayFill = value / 100f;
            applyLight();
        });
        Slider("Night fill", lightingSettings.NightFill * 100f, 200f, "%", "Effective ambient fill at full night.", value =>
        {
            lightingSettings.NightFill = value / 100f;
            applyLight();
        });
        Slider("Daylight", lightingSettings.DayStrength * 100f, 400f, "%", "Directional light strength at full daylight.", value =>
        {
            lightingSettings.DayStrength = value / 100f;
            applyLight();
        });
        Slider("Moonlight", lightingSettings.MoonScale * 100f, 200f, "%", "Moonlight strength relative to the default daylight strength.", value =>
        {
            lightingSettings.MoonScale = value / 100f;
            applyLight();
        });
        Slider("Direction", 0f, 360f, "°", "Rotate the sun and moon direction around the battlefield.", value =>
        {
            sun.Basis = defaultBasis.Rotated(Vector3.Up, Mathf.DegToRad(value));
            BattlefieldLighting.SetLightDirection(sun);
        });
        return timeOfDay;
    }
}
