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
        Action<VBoxContainer> buildPinnedControls = null, float lightDirection = 0f)
    {
        const float margin = 12f;
        var box = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        parent.AddChild(box);
        // Use viewport-local placement rather than a right anchor that can grow
        // beyond the screen when a nested control raises its minimum width.
        box.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft);
        box.MouseForcePassScrollEvents = false;
        var panelStyle = UIButtonFactory.Box(new Color("#172432ed"), new Color("#40586b"), 6);
        box.AddThemeStyleboxOverride("panel", panelStyle);

        var column = new VBoxContainer();
        box.AddChild(column);
        var scroll = new ScrollContainer
        {
            Visible = false,
            // Normally the panel fits the controls. On narrow viewports allow
            // horizontal scrolling instead of clipping the right-hand switches.
            HorizontalScrollMode = ScrollContainer.ScrollMode.Auto,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            MouseForcePassScrollEvents = false
        };
        var sliders = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var headerRow = new HBoxContainer();
        column.AddChild(headerRow);
        var header = UIButtonFactory.Create("▸ DEBUG", () => scroll.Visible = !scroll.Visible, UIButtonStyle.Compact);
        UIButtonFactory.ApplyDeploymentCompact(header);
        header.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        header.FocusMode = Control.FocusModeEnum.None;
        headerRow.AddChild(header);
        var dragHandle = new Label
        {
            Text = "↔ Drag",
            CustomMinimumSize = new Vector2(48f, 0f),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseDefaultCursorShape = Control.CursorShape.Move,
            TooltipText = "Drag to move the Debug panel."
        };
        dragHandle.AddThemeFontSizeOverride("font_size", 11);
        headerRow.AddChild(dragHandle);

        // The capture dock stays visible when settings are collapsed.
        VBoxContainer pinned = null;
        if (buildPinnedControls != null)
        {
            pinned = new VBoxContainer();
            pinned.AddThemeConstantOverride("separation", 2);
            column.AddChild(pinned);
            buildPinnedControls(pinned);
        }
        column.AddChild(scroll);
        scroll.AddChild(sliders);

        var viewport = box.GetViewport();
        bool moved = false, dragging = false, resizeQueued = false;
        Vector2 dragOffset = Vector2.Zero;

        Vector2 ClampPosition(Vector2 position)
        {
            var bounds = viewport.GetVisibleRect();
            Vector2 min = bounds.Position + Vector2.One * margin;
            Vector2 max = bounds.End - box.Size - Vector2.One * margin;
            return new Vector2(Mathf.Clamp(position.X, min.X, Mathf.Max(min.X, max.X)),
                Mathf.Clamp(position.Y, min.Y, Mathf.Max(min.Y, max.Y)));
        }

        void ResizeDebugPanel()
        {
            resizeQueued = false;
            if (!GodotObject.IsInstanceValid(box) || !box.IsInsideTree()) return;
            var bounds = viewport.GetVisibleRect();
            Vector2 padding = panelStyle.GetMinimumSize();
            Vector2 content = sliders.GetCombinedMinimumSize();
            Vector2 dock = pinned?.GetCombinedMinimumSize() ?? Vector2.Zero;
            Vector2 heading = headerRow.GetCombinedMinimumSize();
            float separation = column.GetThemeConstant("separation");
            float baseHeight = padding.Y + heading.Y + (pinned != null ? dock.Y + separation : 0f);
            float maxWidth = Mathf.Max(0f, bounds.Size.X - 2f * margin);
            float dockWidth = Mathf.Max(heading.X, dock.X) + padding.X;
            float preferred = scroll.Visible
                ? Mathf.Max(360f, content.X + padding.X + scroll.GetVScrollBar().GetCombinedMinimumSize().X + 4f)
                : pinned != null ? 260f : 360f;
            float width = Mathf.Min(maxWidth, Mathf.Max(dockWidth, Mathf.Min(preferred, 540f)));
            float horizontalBar = content.X > width - padding.X - scroll.GetVScrollBar().GetCombinedMinimumSize().X
                ? scroll.GetHScrollBar().GetCombinedMinimumSize().Y : 0f;
            float available = Mathf.Max(0f, bounds.Size.Y - Mathf.Max(top, margin) - margin - baseHeight - separation);
            var scrollMinimum = new Vector2(0f, scroll.Visible ? Mathf.Min(content.Y + horizontalBar, available) : 0f);
            if (scroll.CustomMinimumSize != scrollMinimum) scroll.CustomMinimumSize = scrollMinimum;
            box.Size = new Vector2(width, box.GetCombinedMinimumSize().Y);
            Vector2 desired = moved ? box.GlobalPosition :
                new Vector2(bounds.End.X - margin - box.Size.X, bounds.Position.Y + top);
            box.GlobalPosition = ClampPosition(desired);
        }

        // Coalesce layout changes (including nested section toggles) and wait
        // until minimum-size propagation has completed. No per-frame layout work.
        void QueueResize()
        {
            if (resizeQueued || !GodotObject.IsInstanceValid(box)) return;
            resizeQueued = true;
            Callable.From(ResizeDebugPanel).CallDeferred();
        }

        dragHandle.GuiInput += input =>
        {
            if (input is InputEventMouseButton mouse && mouse.ButtonIndex == MouseButton.Left)
            {
                dragging = mouse.Pressed;
                if (dragging)
                {
                    moved = true;
                    dragOffset = box.GetGlobalMousePosition() - box.GlobalPosition;
                }
                dragHandle.AcceptEvent();
            }
            else if (input is InputEventMouseMotion motion && dragging)
            {
                if ((motion.ButtonMask & MouseButtonMask.Left) == 0) dragging = false;
                else box.GlobalPosition = ClampPosition(box.GetGlobalMousePosition() - dragOffset);
                dragHandle.AcceptEvent();
            }
        };
        box.VisibilityChanged += () => { if (!box.IsVisibleInTree()) dragging = false; else QueueResize(); };
        viewport.SizeChanged += QueueResize;
        box.TreeExiting += () => viewport.SizeChanged -= QueueResize;
        sliders.MinimumSizeChanged += QueueResize;
        box.MinimumSizeChanged += QueueResize;
        if (pinned != null) pinned.MinimumSizeChanged += QueueResize;
        scroll.VisibilityChanged += () =>
        {
            header.Text = scroll.Visible ? "▾ DEBUG" : "▸ DEBUG";
            QueueResize();
        };
        QueueResize();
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
        Slider("Direction", lightDirection, 360f, "°", "Rotate the sun and moon direction around the battlefield.", value =>
        {
            sun.Basis = defaultBasis.Rotated(Vector3.Up, Mathf.DegToRad(value));
            BattlefieldLighting.SetLightDirection(sun);
        });
        return timeOfDay;
    }
}
