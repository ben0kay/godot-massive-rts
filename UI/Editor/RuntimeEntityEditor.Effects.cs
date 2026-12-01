// Plays production combat effects inside the isolated Entity Editor viewport.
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
    private bool previewBurst, previewBurstOnly, previewMuzzle;
    private MultiMesh previewFlashBatch;
    private MuzzleFlashVisual previewFlash;
    private ExplosionBurstVisual? previewBurstStyle;
    private float previewFlashScale;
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
        presets.AddItem("Muzzle flash");
        presets.AddItem("Explosion burst");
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
        var scale = Slider("Scale", 0, 4);
        var intensity = Slider("Intensity", 0, 4);
        var overrideTint = new CheckButton { Text = "Override burst tint" };
        fields.AddChild(overrideTint);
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
            var row = new VBoxContainer();
            fields.AddChild(row);
            row.AddChild(value);
            var slider = new HSlider { MinValue = minimum, MaxValue = maximum, Step = .01 };
            row.AddChild(slider);
            SciFiUI.StyleSlider(slider);
            slider.ValueChanged += number => value.Text = $"{label} · {number:0.##}";
            return slider;
        }

        void ResetPreset()
        {
            previewMuzzle = presets.Selected == 3;
            previewBurstOnly = presets.Selected == 4;
            previewBurst = presets.Selected == 1 || previewBurstOnly;
            var projectile = previewBurst || previewMuzzle ? GD.Load<ProjectileDefinition>(BroadsideProjectile) : null;
            var flashStyle = projectile?.LaunchMuzzleFlash?.Compile() ?? MuzzleFlashVisual.Legacy;
            var burstStyle = projectile?.ImpactBurst?.Compile() ?? ExplosionBurstVisual.Legacy;
            bool ringControls = !previewMuzzle && !previewBurstOnly;
            initial.GetParent<Control>().Visible = final.GetParent<Control>().Visible =
                blend.GetParent<Control>().Visible = opacity.GetParent<Control>().Visible = ringControls;
            scale.GetParent<Control>().Visible = intensity.GetParent<Control>().Visible = !ringControls;
            overrideTint.Visible = previewBurstOnly;
            faction.Visible = !previewMuzzle;
            duration.MaxValue = ringControls ? 5f : 2f;
            previewFlashScale = projectile?.LaunchEffectScale ?? 1f;
            previewBurstStyle = projectile?.ImpactBurst?.Compile();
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
            duration.Value = previewMuzzle ? flashStyle.Duration : previewBurstOnly ? burstStyle.Duration : style.Duration;
            tint.Color = previewMuzzle ? flashStyle.Tint : previewBurstOnly ? burstStyle.Tint ?? Colors.White : style.Tint;
            scale.Value = previewMuzzle ? flashStyle.Scale : burstStyle.Scale;
            intensity.Value = previewMuzzle ? flashStyle.Intensity : burstStyle.Intensity;
            overrideTint.ButtonPressed = burstStyle.Tint.HasValue;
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
            if (previewMuzzle)
                previewFlash = new((float)scale.Value, (float)duration.Value, (float)intensity.Value, tint.Color);
            if (previewBurstOnly)
            {
                previewEffect = ShockwaveVisual.Neutral with { Opacity = 0f, Duration = (float)duration.Value };
                previewBurstStyle = new ExplosionBurstVisual((float)scale.Value, (float)duration.Value,
                    (float)intensity.Value, overrideTint.ButtonPressed ? tint.Color : null);
            }
            sceneryExtent = previewMuzzle ? Mathf.Max(2f, previewFlash.Scale * 2f) : previewBurstOnly
                ? Mathf.Max(4f, effectRadius * (float)scale.Value * 2.6f)
                : Mathf.Max(4f, effectRadius * Mathf.Max(previewEffect.InitialRadiusScale, previewEffect.FinalRadiusScale) * 2.6f);
            FramePreview();
            RestartEffectPreview();
        }
    }

    private void RestartEffectPreview()
    {
        effectsRenderer.Clear();
        if (previewFlashBatch != null) previewFlashBatch.VisibleInstanceCount = 0;
        if (previewMuzzle)
        {
            previewFlashBatch ??= ProjectileLaunchEffects.CreateFlashBatch(effectsWorld, new ShaderMaterial
            {
                Shader = GD.Load<Shader>("res://GAMEPLAY/PROJECTILES/Shared/ProjectileLaunchEffects.gdshader")
            }, 1);
            effectRemaining = previewFlash.Duration;
            ProjectileLaunchEffects.WriteFlash(previewFlashBatch, 0, Vector3.Zero, 0f, previewFlashScale, previewFlash);
            previewFlashBatch.VisibleInstanceCount = 1;
        }
        else
        {
            effectsRenderer.EmitImpact(Vector3.Zero, effectRadius, previewEffect,
                previewBurst ? Vector3.Zero : (Vector3?)null, previewFaction, burst: previewBurstStyle);
            effectsRenderer.Sync();
            effectRemaining = previewBurst
                ? Mathf.Max(previewEffect.Duration, (previewBurstStyle ?? ExplosionBurstVisual.Legacy).Duration)
                : previewEffect.Duration;
        }
        effectPlaying = true;
    }

    private void StopEffectPreview()
    {
        effectLoop = effectPlaying = false;
        effectsRenderer?.Clear();
        effectsRenderer?.Hide();
        if (previewFlashBatch != null) previewFlashBatch.VisibleInstanceCount = 0;
    }

    public override void _Process(double delta)
    {
        if (!showEffects || !effectPlaying || !editScreen.IsVisibleInTree()) return;
        effectsRenderer.Advance((float)delta);
        effectsRenderer.Sync();
        effectRemaining -= (float)delta;
        if (previewMuzzle)
        {
            if (effectRemaining > 0f)
                ProjectileLaunchEffects.WriteFlash(previewFlashBatch, 0, Vector3.Zero,
                    previewFlash.Duration - effectRemaining, previewFlashScale, previewFlash);
            else previewFlashBatch.VisibleInstanceCount = 0;
        }
        if (effectRemaining > 0f) return;
        if (effectLoop) RestartEffectPreview();
        else effectPlaying = false;
    }
}
