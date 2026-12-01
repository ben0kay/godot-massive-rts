// Plays the production shockwave provider inside the isolated Entity Editor viewport.
using Godot;

namespace MassiveRts;

public partial class RuntimeEntityEditor
{
    private const string BroadsideProjectile = "res://GAMEPLAY/PROJECTILES/Types/BroadsideWarhead/BroadsideWarhead.tres";
    private bool showEffects;
    private SubViewport effectsWorld;
    private ShockwaveRenderer effectsRenderer;
    private bool effectLoop, effectPlaying;
    private float effectRemaining, effectRadius;
    private ShockwaveVisual previewEffect;
    private bool previewBurst;
    private byte? previewFaction;

    private void BuildEffectPreview()
    {
        ClearSceneryFields();
        if (effectsRenderer == null)
        {
            effectsRenderer = new ShockwaveRenderer();
            effectsWorld.AddChild(effectsRenderer);
        }
        effectsRenderer.Show();

        var presets = new OptionButton();
        presets.AddItem("Neutral white");
        presets.AddItem("Broadside Artillery");
        presets.AddItem("Blue energy");
        fields.AddChild(presets);
        SciFiUI.StyleButton(presets, SciFiButtonStyle.Compact);
        var faction = new OptionButton();
        faction.AddItem("No faction");
        faction.AddItem("Blue");
        faction.AddItem("Red");
        faction.AddItem("Green");
        fields.AddChild(faction);
        SciFiUI.StyleButton(faction, SciFiButtonStyle.Compact);

        var initial = Slider("Initial radius multiplier", 0, 8);
        var final = Slider("Final radius multiplier", 0, 8);
        var blend = Slider("Faction blend", 0, 1);
        var opacity = Slider("Opacity", 0, 1);
        var duration = Slider("Duration (seconds)", .01, 5);
        var tint = new ColorPickerButton { Text = "Tint", EditAlpha = false };
        fields.AddChild(tint);
        SciFiUI.StyleButton(tint, SciFiButtonStyle.Compact);
        var loop = new CheckButton { Text = "Loop" };
        fields.AddChild(loop);
        loop.Toggled += enabled => effectLoop = enabled;
        fields.AddChild(UIButtonFactory.CreateSciFi("Play / restart", Play, SciFiButtonStyle.Primary));
        fields.AddChild(UIButtonFactory.CreateSciFi("Reset preset", ResetPreset, SciFiButtonStyle.Compact));
        presets.ItemSelected += _ => ResetPreset();
        zoom = 1f;
        sceneryPan = sceneryTarget = Vector3.Zero;
        ResetPreset();

        HSlider Slider(string label, double minimum, double maximum)
        {
            var value = MenuLayout.Label(label);
            fields.AddChild(value);
            var slider = new HSlider { MinValue = minimum, MaxValue = maximum, Step = .01 };
            fields.AddChild(slider);
            SciFiUI.StyleSlider(slider);
            slider.ValueChanged += number => value.Text = $"{label} · {number:0.##}";
            return slider;
        }

        void ResetPreset()
        {
            previewBurst = presets.Selected == 1;
            var projectile = previewBurst ? GD.Load<ProjectileDefinition>(BroadsideProjectile) : null;
            var style = presets.Selected switch
            {
                1 => projectile?.ImpactShockwave?.Compile() ?? ShockwaveVisual.Legacy,
                2 => ShockwaveVisual.BlueEnergy,
                _ => ShockwaveVisual.Neutral
            };
            effectRadius = projectile?.ExplosionRadius ?? 2.5f;
            initial.Value = style.InitialRadiusScale;
            final.Value = style.FinalRadiusScale;
            blend.Value = style.FactionBlend;
            opacity.Value = style.Opacity;
            duration.Value = style.Duration;
            tint.Color = style.Tint;
            faction.Select(previewBurst ? 1 : 0);
            Play();
        }

        void Play()
        {
            previewEffect = new((float)initial.Value, (float)final.Value, tint.Color, (float)blend.Value,
                (float)opacity.Value, (float)duration.Value);
            previewFaction = faction.Selected switch
            {
                1 => Factions.Blue, 2 => Factions.Red, 3 => Factions.Green, _ => (byte?)null
            };
            sceneryExtent = Mathf.Max(4f, effectRadius * Mathf.Max(previewEffect.InitialRadiusScale, previewEffect.FinalRadiusScale) * 2.6f);
            FramePreview();
            RestartEffectPreview();
        }
    }

    private void RestartEffectPreview()
    {
        effectsRenderer.Clear();
        effectsRenderer.EmitImpact(Vector3.Zero, effectRadius, previewEffect,
            previewBurst ? Vector3.Zero : (Vector3?)null, previewFaction);
        effectsRenderer.Sync();
        effectRemaining = previewBurst ? Mathf.Max(previewEffect.Duration, ShockwaveVisual.LegacyDuration) : previewEffect.Duration;
        effectPlaying = true;
    }

    private void StopEffectPreview()
    {
        effectLoop = effectPlaying = false;
        effectsRenderer?.Clear();
        effectsRenderer?.Hide();
    }

    public override void _Process(double delta)
    {
        if (!showEffects || !effectPlaying || !editScreen.IsVisibleInTree()) return;
        effectsRenderer.Advance((float)delta);
        effectsRenderer.Sync();
        effectRemaining -= (float)delta;
        if (effectRemaining > 0f) return;
        if (effectLoop) RestartEffectPreview();
        else effectPlaying = false;
    }
}
