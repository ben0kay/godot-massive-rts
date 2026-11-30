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
