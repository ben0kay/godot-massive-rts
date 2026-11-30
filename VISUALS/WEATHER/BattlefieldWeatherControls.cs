// Binds weather controls to the single weather instance owned by each battle.
using Godot;

namespace MassiveRts;

internal static class BattlefieldWeatherControls
{
    internal static void AddFog(VBoxContainer parent, BattlefieldWeather weather)
    {
        var enabled = Toggle(parent, "Enable fog and haze");
        var mist = Slider(parent, "Mist density", 0, 100, 1, "%");
        var drift = Slider(parent, "Drift speed", 0, 6, .1, " u/s");
        var haze = Slider(parent, "Haze intensity", 0, 100, 1, "%");
        var river = Toggle(parent, "River mist");
        bool synchronizing = false;

        void Read()
        {
            synchronizing = true;
            var settings = weather.Fog;
            enabled.SetPressedNoSignal(settings.Enabled);
            mist.Value = settings.Mist * 100f;
            drift.Value = settings.Drift;
            haze.Value = settings.Haze * 100f;
            river.SetPressedNoSignal(settings.RiverMist);
            synchronizing = false;
        }

        void Write()
        {
            if (synchronizing) return;
            weather.ConfigureFog(new(enabled.ButtonPressed, (float)mist.Value / 100f,
                (float)drift.Value, (float)haze.Value / 100f, river.ButtonPressed));
        }

        enabled.Toggled += _ => Write();
        river.Toggled += _ => Write();
        mist.ValueChanged += _ => Write();
        drift.ValueChanged += _ => Write();
        haze.ValueChanged += _ => Write();
        weather.FogChanged += Read;
        parent.TreeExiting += () => weather.FogChanged -= Read;
        Read();
    }

    internal static void AddClouds(VBoxContainer parent, BattlefieldWeather weather)
    {
        var enabled = Toggle(parent, "Enable cloud shadows");
        var coverage = Slider(parent, "Cloud coverage", 0, 100, 1, "%");
        var intensity = Slider(parent, "Shadow intensity", 0, 70, 1, "%");
        var scale = Slider(parent, "Cloud scale", 20, 500, 1, " u");
        var softness = Slider(parent, "Edge softness", 0, 100, 1, "%");
        var speed = Slider(parent, "Drift speed", 0, 20, .1, " u/s");
        var direction = Slider(parent, "Wind direction", 0, 360, 1, "°");
        var variation = Slider(parent, "Shape variation", 0, 100, 1, "%");
        var seedRow = new HBoxContainer();
        seedRow.AddChild(new Label { Text = "Cloud seed" });
        var seed = new SpinBox
        {
            MinValue = int.MinValue, MaxValue = int.MaxValue, Step = 1,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        seedRow.AddChild(seed);
        parent.AddChild(seedRow);
        bool synchronizing = false;

        void Read()
        {
            synchronizing = true;
            var settings = weather.Clouds;
            enabled.SetPressedNoSignal(settings.Enabled);
            coverage.Value = settings.Coverage * 100f;
            intensity.Value = settings.Intensity * 100f;
            scale.Value = settings.Scale;
            softness.Value = settings.Softness * 100f;
            speed.Value = settings.Speed;
            direction.Value = settings.Direction;
            variation.Value = settings.Variation * 100f;
            seed.Value = settings.Seed;
            synchronizing = false;
        }

        void Write()
        {
            if (synchronizing) return;
            weather.ConfigureClouds(new(enabled.ButtonPressed, (float)coverage.Value / 100f,
                (float)intensity.Value / 100f, (float)scale.Value, (float)softness.Value / 100f,
                (float)speed.Value, (float)direction.Value, (float)variation.Value / 100f, (int)seed.Value));
        }

        enabled.Toggled += _ => Write();
        foreach (var control in new Range[] { coverage, intensity, scale, softness, speed, direction, variation, seed })
            control.ValueChanged += _ => Write();
        weather.CloudsChanged += Read;
        parent.TreeExiting += () => weather.CloudsChanged -= Read;
        Read();
    }

    internal static void AddPresets(VBoxContainer parent, BattlefieldWeather weather, System.Action resetLighting = null)
    {
        var row = new HBoxContainer();
        parent.AddChild(row);
        var choice = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        foreach (string label in new[] { "Clear", "Partly Cloudy", "Overcast", "Misty", "Light Rain", "Heavy Rain", "Custom" })
            choice.AddItem(label);
        row.AddChild(choice);
        var reset = UIButtonFactory.Create("Reset Environment", () =>
        {
            weather.ApplyPreset(BattlefieldWeather.WeatherPreset.Clear);
            resetLighting?.Invoke();
        }, UIButtonStyle.Compact);
        row.AddChild(reset);

        void Read() => choice.Select((int)weather.Preset);
        choice.ItemSelected += index => weather.ApplyPreset((BattlefieldWeather.WeatherPreset)index);
        weather.PresetChanged += Read;
        parent.TreeExiting += () => weather.PresetChanged -= Read;
        Read();
    }

    internal static void AddRain(VBoxContainer parent, BattlefieldWeather weather)
    {
        var enabled = Toggle(parent, "Enable rain");
        var intensity = Slider(parent, "Rain intensity", 0, 100, 1, "%");
        var length = Slider(parent, "Streak length", 4, 36, 1, " px");
        var speed = Slider(parent, "Fall speed", 0, 3, .05, "×");
        var opacity = Slider(parent, "Rain opacity", 0, 100, 1, "%");
        var wind = Slider(parent, "Wind influence", 0, 100, 1, "%");
        var wetness = Slider(parent, "Ground wetness", 0, 100, 1, "%");
        bool synchronizing = false;

        void Read()
        {
            synchronizing = true;
            var settings = weather.Rain;
            enabled.SetPressedNoSignal(settings.Enabled);
            intensity.Value = settings.Intensity * 100f;
            length.Value = settings.Length;
            speed.Value = settings.Speed;
            opacity.Value = settings.Opacity * 100f;
            wind.Value = settings.WindInfluence * 100f;
            wetness.Value = settings.Wetness * 100f;
            synchronizing = false;
        }

        void Write()
        {
            if (synchronizing) return;
            weather.ConfigureRain(new(enabled.ButtonPressed, (float)intensity.Value / 100f,
                (float)length.Value, (float)speed.Value, (float)opacity.Value / 100f,
                (float)wind.Value / 100f, (float)wetness.Value / 100f));
        }

        enabled.Toggled += _ => Write();
        foreach (var slider in new[] { intensity, length, speed, opacity, wind, wetness })
            slider.ValueChanged += _ => Write();
        weather.RainChanged += Read;
        parent.TreeExiting += () => weather.RainChanged -= Read;
        Read();
    }

    internal static void AddLightning(VBoxContainer parent, BattlefieldWeather weather)
    {
        var lightning = weather.Lightning;
        var enabled = Toggle(parent, "Enable lightning");
        var bolts = Toggle(parent, "Show lightning bolts");
        var branches = Toggle(parent, "Branching bolts");
        var reduced = Toggle(parent, "Reduce atmospheric flash");
        var distribution = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        foreach (string label in new[] { "Entire Map", "Near Camera", "Mixed" }) distribution.AddItem(label);
        var row = new HBoxContainer();
        row.AddChild(new Label { Text = "Strike distribution" });
        row.AddChild(distribution);
        parent.AddChild(row);
        var min = Slider(parent, "Min interval", 3, 30, 1, " s");
        var max = Slider(parent, "Max interval", 3, 60, 1, " s");
        var radius = Slider(parent, "Light radius", 10, 250, 1, " u");
        var brightness = Slider(parent, "Strike brightness", 0, 100, 1, "%");
        var atmosphere = Slider(parent, "Atmospheric flash", 0, 30, 1, "%");
        var duration = Slider(parent, "Flash duration", .10, 1, .05, " s");
        var height = Slider(parent, "Bolt height", 20, 200, 1, " u");
        var randomStrike = UIButtonFactory.Create("Trigger Random Strike", () => lightning.Trigger(false), UIButtonStyle.Compact);
        var nearStrike = UIButtonFactory.Create("Trigger Strike Near Camera", () => lightning.Trigger(true), UIButtonStyle.Compact);
        parent.AddChild(randomStrike);
        parent.AddChild(nearStrike);
        bool synchronizing = false;

        void Read()
        {
            synchronizing = true;
            var s = lightning.Current;
            enabled.SetPressedNoSignal(s.Enabled);
            bolts.SetPressedNoSignal(s.Bolts);
            branches.SetPressedNoSignal(s.Branches);
            reduced.SetPressedNoSignal(s.ReducedFlash);
            distribution.Select((int)s.Distribution);
            min.Value = s.MinInterval;
            max.Value = s.MaxInterval;
            radius.Value = s.Radius;
            brightness.Value = s.Brightness * 100f;
            atmosphere.Value = s.Atmosphere * 100f;
            duration.Value = s.Duration;
            height.Value = s.Height;
            randomStrike.Disabled = nearStrike.Disabled = !s.Enabled;
            synchronizing = false;
        }

        void Write()
        {
            if (synchronizing) return;
            lightning.Configure(new(enabled.ButtonPressed, bolts.ButtonPressed, branches.ButtonPressed,
                reduced.ButtonPressed, (BattlefieldLightning.StrikeDistribution)distribution.Selected,
                (float)min.Value, (float)max.Value, (float)radius.Value, (float)brightness.Value / 100f,
                (float)atmosphere.Value / 100f, (float)duration.Value, (float)height.Value));
        }

        foreach (var toggle in new[] { enabled, bolts, branches, reduced }) toggle.Toggled += _ => Write();
        distribution.ItemSelected += _ => Write();
        foreach (var slider in new[] { min, max, radius, brightness, atmosphere, duration, height })
            slider.ValueChanged += _ => Write();
        lightning.Changed += Read;
        parent.TreeExiting += () => lightning.Changed -= Read;
        Read();
    }

    private static CheckButton Toggle(VBoxContainer parent, string title)
    {
        var toggle = new CheckButton { Text = title, FocusMode = Control.FocusModeEnum.None };
        parent.AddChild(toggle);
        return toggle;
    }

    private static HSlider Slider(VBoxContainer parent, string title, double min, double max, double step, string suffix)
    {
        var row = new HBoxContainer();
        parent.AddChild(row);
        var label = new Label { CustomMinimumSize = new Vector2(114, 0) };
        label.AddThemeFontSizeOverride("font_size", 12);
        row.AddChild(label);
        var slider = new HSlider
        {
            MinValue = min, MaxValue = max, Step = step, Scrollable = false,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, FocusMode = Control.FocusModeEnum.None
        };
        row.AddChild(slider);
        var value = new Label { CustomMinimumSize = new Vector2(48, 0), HorizontalAlignment = HorizontalAlignment.Right };
        value.AddThemeFontSizeOverride("font_size", 12);
        row.AddChild(value);
        label.Text = title;
        void Readout(double amount) => value.Text = $"{amount:0.##}{suffix}";
        slider.ValueChanged += Readout;
        Readout(slider.Value);
        return slider;
    }
}
