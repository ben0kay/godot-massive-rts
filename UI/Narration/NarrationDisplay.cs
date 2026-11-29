// Mouse-transparent tactical transmission card with one RichTextLabel typewriter.
using System;
using Godot;

namespace MassiveRts;

public partial class NarrationDisplay : CanvasLayer
{
    [Export] public NarrationConfig Config { get; set; }
    public event Action Completed;
    private BoxContainer layout;
    private Label speaker;
    private RichTextLabel message;
    private int total;
    private double typed, elapsed;
    private float speed, hold;
    private bool waitingForSpeech, paused, resultLayout;
    private Phase phase;
    private enum Phase { Hidden, FadingIn, Typing, Holding, FadingOut }

    // =========================================================
    public override void _Ready()
    {
        Config ??= new NarrationConfig();
        layout = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, AnchorLeft = 1, AnchorRight = 1,
            OffsetTop = 200, OffsetRight = -Config.RightMargin };
        AddChild(layout);
        var contents = TacticalHudStyle.Panel(layout, TacticalHudStyle.Silver);
        contents.AddChild(TacticalHudStyle.Label("TRANSMISSION", 12, TacticalHudStyle.Silver));
        speaker = TacticalHudStyle.Label("", 16, TacticalHudStyle.Text);
        speaker.ClipText = true;
        contents.AddChild(speaker);
        message = new RichTextLabel { FitContent = true, ScrollActive = false, MouseFilter = Control.MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(0, Mathf.Max(32, Config.Height - 52)) };
        message.AddThemeColorOverride("default_color", TacticalHudStyle.Text);
        contents.AddChild(message);
        GetViewport().SizeChanged += Reflow;
        Reflow();
        Clear();
    }

    public override void _ExitTree() => GetViewport().SizeChanged -= Reflow;

    private void Reflow()
    {
        Vector2 size = GetViewport().GetVisibleRect().Size;
        layout.OffsetLeft = -Config.RightMargin - Mathf.Min(Config.Width, size.X * .42f);
        layout.OffsetTop = resultLayout ? 18 : Mathf.Clamp(size.Y * .23f, 100, 200);
    }

    internal void UseResultLayout(bool result)
    {
        resultLayout = result;
        Reflow();
    }

    // =========================================================
    public void ShowMessage(string text, string from = "", bool voiced = false,
        float charactersPerSecond = 0, float minimumHold = -1, double speechSeconds = 0, bool instant = false)
    {
        speaker.Text = string.IsNullOrWhiteSpace(from) ? "TACTICAL COMMAND" : from;
        message.Text = text;
        total = message.GetTotalCharacterCount();
        hold = minimumHold < 0 ? Config.HoldSeconds : minimumHold;
        speed = charactersPerSecond > 0 ? charactersPerSecond : Config.CharactersPerSecond;
        if (charactersPerSecond <= 0 && Config.MatchSpeechDuration && speechSeconds > 0)
            speed = Mathf.Clamp((float)(total / Math.Max(.25, speechSeconds - Config.FadeInSeconds)), 18, 85);
        typed = instant ? total : 0;
        message.VisibleCharacters = (int)typed;
        elapsed = 0;
        waitingForSpeech = voiced;
        phase = Phase.FadingIn;
        layout.Modulate = new Color(1, 1, 1, 0);
        layout.Show();
        SetProcess(!paused);
    }

    public void FinishTyping()
    {
        if (phase is Phase.Hidden or Phase.FadingOut) return;
        typed = total;
        message.VisibleCharacters = total;
        if (phase == Phase.Typing) { elapsed = 0; phase = Phase.Holding; }
    }

    internal void SpeechFinished()
    {
        waitingForSpeech = false;
        elapsed = 0;
        FinishTyping();
    }

    internal void Pause(bool pause)
    {
        paused = pause;
        SetProcess(!paused && phase != Phase.Hidden);
    }

    public void Clear()
    {
        phase = Phase.Hidden;
        layout.Hide();
        SetProcess(false);
    }

    // =========================================================
    public override void _Process(double delta)
    {
        elapsed += delta;
        switch (phase)
        {
            case Phase.FadingIn:
                Alpha(elapsed / Math.Max(.001, Config.FadeInSeconds));
                if (elapsed >= Config.FadeInSeconds)
                { Alpha(1); elapsed = 0; phase = typed >= total ? Phase.Holding : Phase.Typing; }
                break;
            case Phase.Typing:
                typed = Math.Min(total, typed + delta * Math.Max(1, speed));
                message.VisibleCharacters = (int)typed;
                if (typed >= total) { elapsed = 0; phase = Phase.Holding; }
                break;
            case Phase.Holding:
                if (waitingForSpeech) elapsed = 0;
                else if (elapsed >= hold) { elapsed = 0; phase = Phase.FadingOut; }
                break;
            case Phase.FadingOut:
                Alpha(1 - elapsed / Math.Max(.001, Config.FadeOutSeconds));
                if (elapsed >= Config.FadeOutSeconds) { Clear(); Completed?.Invoke(); }
                break;
        }
    }

    private void Alpha(double alpha) => layout.Modulate = new Color(1, 1, 1, (float)Math.Clamp(alpha, 0, 1));
}
