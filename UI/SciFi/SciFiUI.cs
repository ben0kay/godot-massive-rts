// Provides the opt-in styling API for native controls and cosmetic frames.
using System;
using System.Runtime.CompilerServices;
using Godot;

namespace MassiveRts;

public static class SciFiUI
{
    private static readonly ConditionalWeakTable<Control, ThemeScope> Themes = new();
    private static readonly ConditionalWeakTable<Button, ButtonSkin> Buttons = new();
    private static readonly ConditionalWeakTable<Slider, SliderSkin> Sliders = new();
    private static readonly ConditionalWeakTable<Control, SciFiFrame> Frames = new();

    // =========================================================
    // Scope palette and typography to this menu. Each control opts into effects separately.
    public static void ApplyTheme(Control root, SciFiUIConfig config = null)
    {
        config ??= SciFiUIConfig.Current;
        if (config.EnableSciFiEffects)
        {
            var scope = Themes.GetValue(root, key => new ThemeScope(key.Theme, SciFiTheme.CreateScope(key.Theme)));
            root.Theme = scope.Styled;
        }
        else if (Themes.TryGetValue(root, out var scope))
        {
            root.Theme = scope.Original;
            Themes.Remove(root);
        }
    }

    public static void StyleButton(Button button, SciFiButtonStyle preset = SciFiButtonStyle.Secondary,
        Color? accent = null, SciFiUIConfig config = null)
    {
        config ??= SciFiUIConfig.Current;
        if (config.EnableSciFiEffects)
        {
            Color color = accent ?? (preset == SciFiButtonStyle.Danger ? new Color("#ff647c") : config.BorderColor);
            Buttons.GetValue(button, owner => new ButtonSkin(owner)).Apply(preset, color, config);
        }
        else if (Buttons.TryGetValue(button, out var skin))
        {
            skin.Restore();
            Buttons.Remove(button);
        }
    }

    public static void StyleSlider(Slider slider, Color? accent = null, SciFiUIConfig config = null)
    {
        config ??= SciFiUIConfig.Current;
        if (config.EnableSciFiEffects)
            Sliders.GetValue(slider, owner => new SliderSkin(owner)).Apply(accent, config);
        else if (Sliders.TryGetValue(slider, out var skin))
        {
            skin.Restore();
            Sliders.Remove(slider);
        }
    }

    // =========================================================
    // Use a Node2D mount so a Container never measures or lays out its decoration.
    public static SciFiFrame AttachFrame(Control host, SciFiFrameStyle preset = SciFiFrameStyle.Panel,
        Color? accent = null, SciFiUIConfig config = null, bool showFill = true, bool extendGlow = true)
    {
        var frame = Frames.GetValue(host, owner =>
        {
            var decoration = new SciFiFrame { Size = owner.Size, MouseFilter = Control.MouseFilterEnum.Ignore };
            var mount = new Node2D { Name = "SciFiFrameMount" };
            mount.AddChild(decoration);
            owner.AddChild(mount);
            owner.MoveChild(mount, 0);
            owner.Resized += () =>
            {
                if (GodotObject.IsInstanceValid(decoration))
                    decoration.Size = owner.Size;
            };
            return decoration;
        });
        frame.Configure(preset, accent ?? Colors.Transparent, config, showFill, extendGlow);
        return frame;
    }

    private sealed record ThemeScope(Theme Original, Theme Styled);

    private static Action CaptureBoxes(Control control, StringName[] names)
    {
        var previous = Array.ConvertAll(names,
            name => control.HasThemeStyleboxOverride(name) ? control.GetThemeStylebox(name) : null);
        return () =>
        {
            for (int i = 0; i < names.Length; i++)
            {
                if (previous[i] == null)
                    control.RemoveThemeStyleboxOverride(names[i]);
                else
                    control.AddThemeStyleboxOverride(names[i], previous[i]);
            }
        };
    }

    private sealed class ButtonSkin
    {
        private readonly Button button;
        private readonly Action restoreBoxes;
        private readonly Color?[] previousColors;
        private readonly int? previousFontSize;
        private readonly ColorRect glow = new() { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        private ShaderMaterial material;
        private SciFiUIConfig config;
        private SciFiButtonStyle preset;
        private Tween transition;
        private float currentGlow;
        private float targetGlow = -1;
        private float margin;

        internal ButtonSkin(Button button)
        {
            this.button = button;
            restoreBoxes = CaptureBoxes(button, SciFiTheme.ButtonStates);
            previousFontSize = button.HasThemeFontSizeOverride("font_size") ? button.GetThemeFontSize("font_size") : null;
            previousColors = Array.ConvertAll(SciFiTheme.ButtonColors, name =>
                button.HasThemeColorOverride(name) ? (Color?)button.GetThemeColor(name) : null);
            button.AddChild(glow);
            button.Draw += SyncState;
            button.Resized += Resize;
            button.VisibilityChanged += OnVisibilityChanged;
            button.TreeExiting += StopTransition;
        }

        internal void Apply(SciFiButtonStyle style, Color accent, SciFiUIConfig settings)
        {
            config = settings;
            preset = style;
            var boxes = SciFiTheme.ButtonBoxes(style, accent, settings);
            UIMasterConfig ui = UIMasterConfig.Current;
            // Native option buttons and manually created buttons also follow the shared text scale.
            button.AddThemeFontSizeOverride("font_size", Math.Min(previousFontSize ?? ui.TextSize, ui.TextSize));
            for (int i = 0; i < boxes.Length; i++)
                button.AddThemeStyleboxOverride(SciFiTheme.ButtonStates[i], boxes[i]);
            for (int i = 0; i < SciFiTheme.ButtonColors.Length; i++)
                button.AddThemeColorOverride(SciFiTheme.ButtonColors[i],
                    i == SciFiTheme.ButtonColors.Length - 1 ? ui.MutedText : ui.Text);

            StopTransition();
            glow.Hide();
            if (!settings.EnableShaderGlow || SciFiTheme.GlowShader is not Shader shader)
                return;

            if (material == null)
            {
                material = new ShaderMaterial { Shader = shader };
                glow.Material = material;
            }
            margin = Mathf.Ceil(settings.GlowRadius) + 2;
            material.SetShaderParameter("accent", accent.Lightened(0.14f));
            material.SetShaderParameter("chamfer", (float)boxes[0].CornerRadiusTopLeft);
            material.SetShaderParameter("border", settings.BorderThickness);
            material.SetShaderParameter("halo_radius", settings.GlowRadius);
            material.SetShaderParameter("halo_margin", margin);
            material.SetShaderParameter("corner_length", settings.CornerAccentLength * 0.45f);
            material.SetShaderParameter("corner_brightness", settings.CornerAccentBrightness * 0.6f);
            Resize();
            SetIntensity(ReadIntensity());
            targetGlow = currentGlow;
            glow.Show();
        }

        internal void Restore()
        {
            StopTransition();
            button.Draw -= SyncState;
            button.Resized -= Resize;
            button.VisibilityChanged -= OnVisibilityChanged;
            button.TreeExiting -= StopTransition;
            glow.Hide();
            glow.QueueFree();
            restoreBoxes();
            if (previousFontSize is int size) button.AddThemeFontSizeOverride("font_size", size);
            else button.RemoveThemeFontSizeOverride("font_size");
            for (int i = 0; i < previousColors.Length; i++)
            {
                StringName name = SciFiTheme.ButtonColors[i];
                if (previousColors[i] is Color color)
                    button.AddThemeColorOverride(name, color);
                else
                    button.RemoveThemeColorOverride(name);
            }
        }

        private void Resize()
        {
            if (material == null)
                return;
            Vector2 padding = Vector2.One * margin;
            glow.Position = -padding;
            glow.Size = button.Size + padding * 2;
            material.SetShaderParameter("surface_size", button.Size);
        }

        private float ReadIntensity()
        {
            if (button.Disabled)
                return config.DisabledGlow * config.GlowIntensity;
            float intensity = button.GetDrawMode() switch
            {
                BaseButton.DrawMode.Hover => config.HoverGlow,
                BaseButton.DrawMode.Pressed or BaseButton.DrawMode.HoverPressed => config.PressedGlow,
                _ => config.NormalGlow
            };
            if (button.HasFocus() || preset == SciFiButtonStyle.Selected)
                intensity = Mathf.Max(intensity, config.FocusGlow);
            return intensity * config.GlowIntensity;
        }

        // =========================================================
        // Native redraws cover hover, focus, pressed, selected and disabled state changes.
        private void SyncState()
        {
            if (!glow.IsVisibleInTree())
                return;
            float next = ReadIntensity();
            if (Mathf.IsEqualApprox(targetGlow, next))
                return;
            StopTransition();
            targetGlow = next;
            if (config.ReducedMotion || !config.EnableAnimatedHighlights || config.HoverTransition <= 0 || button.Disabled)
                SetIntensity(next);
            else
            {
                transition = button.CreateTween();
                transition.TweenMethod(Callable.From<float>(SetIntensity), currentGlow, next, config.HoverTransition);
            }
        }

        private void SetIntensity(float intensity)
        {
            currentGlow = intensity;
            material.SetShaderParameter("glow", intensity);
            material.SetShaderParameter("inner_light", config.InnerHighlight * intensity);
        }

        private void OnVisibilityChanged()
        {
            if (glow.IsVisibleInTree())
            {
                targetGlow = ReadIntensity();
                SetIntensity(targetGlow);
            }
            else
                StopTransition();
        }

        private void StopTransition()
        {
            transition?.Kill();
            transition = null;
        }
    }

    private sealed class SliderSkin
    {
        private readonly Slider slider;
        private readonly Action restoreBoxes;
        private readonly Texture2D[] previousIcons;
        private Texture2D normal;
        private Texture2D hover;
        private Texture2D drag;
        private bool dragging;

        internal SliderSkin(Slider slider)
        {
            this.slider = slider;
            restoreBoxes = CaptureBoxes(slider, SciFiTheme.SliderStyles);
            previousIcons = Array.ConvertAll(SciFiTheme.SliderIcons, name =>
                slider.HasThemeIconOverride(name) ? slider.GetThemeIcon(name) : null);
            slider.DragStarted += StartDrag;
            slider.DragEnded += EndDrag;
            slider.VisibilityChanged += OnVisibilityChanged;
            slider.TreeExiting += OnTreeExiting;
        }

        internal void Apply(Color? accent, SciFiUIConfig settings)
        {
            Color color = accent ?? settings.BorderColor;
            var boxes = SciFiTheme.SliderBoxes(slider is VSlider, accent, settings);
            for (int i = 0; i < boxes.Length; i++)
                slider.AddThemeStyleboxOverride(SciFiTheme.SliderStyles[i], boxes[i]);
            normal = SciFiTheme.Grabber(color, settings, 1);
            hover = SciFiTheme.Grabber(color, settings, settings.GrabberHoverBrightness);
            drag = SciFiTheme.Grabber(color, settings, settings.GrabberDragBrightness);
            slider.AddThemeIconOverride(SciFiTheme.SliderIcons[2],
                SciFiTheme.Grabber(UIMasterConfig.Current.MutedText.Darkened(0.4f), settings, 0.55f, disabled: true));
            SetDragging(dragging);
        }

        internal void Restore()
        {
            slider.DragStarted -= StartDrag;
            slider.DragEnded -= EndDrag;
            slider.VisibilityChanged -= OnVisibilityChanged;
            slider.TreeExiting -= OnTreeExiting;
            restoreBoxes();
            for (int i = 0; i < previousIcons.Length; i++)
            {
                if (previousIcons[i] == null)
                    slider.RemoveThemeIconOverride(SciFiTheme.SliderIcons[i]);
                else
                    slider.AddThemeIconOverride(SciFiTheme.SliderIcons[i], previousIcons[i]);
            }
        }

        private void StartDrag() => SetDragging(true);
        private void EndDrag(bool valueChanged) => SetDragging(false);
        private void OnTreeExiting()
        {
            if (dragging)
                SetDragging(false);
        }

        private void OnVisibilityChanged()
        {
            if (dragging && !slider.IsVisibleInTree())
                SetDragging(false);
        }

        private void SetDragging(bool active)
        {
            dragging = active;
            slider.AddThemeIconOverride(SciFiTheme.SliderIcons[0], active ? drag : normal);
            slider.AddThemeIconOverride(SciFiTheme.SliderIcons[1], active ? drag : hover);
        }
    }
}
