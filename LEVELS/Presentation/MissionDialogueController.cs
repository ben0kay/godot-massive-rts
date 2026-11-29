// Dispatches authored mission triggers and binds one narration card to the active voice token.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

internal sealed partial class MissionDialogueController : Node
{
    private readonly MissionDialogueDefinition[] events, timed;
    private readonly List<MissionDialogueDefinition> due = new();
    private readonly HashSet<string> fired = new(StringComparer.Ordinal);
    private NarrationDisplay display;
    private long presentation;
    private int nextTimed;
    private bool stopped, paused;
    private VoiceAssistant Voice => AudioManager.Instance?.Voice;

    internal MissionDialogueController(MissionDialogueSequence sequence)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var entries = new List<MissionDialogueDefinition>();
        foreach (var line in sequence.Entries)
        {
            if (line == null || string.IsNullOrWhiteSpace(line.Id)) continue;
            if (ids.Add(line.Id)) entries.Add(line);
            else GD.PushWarning($"Duplicate mission dialogue ID: {line.Id}");
        }

        events = entries.Where(line => line.TriggerType != MissionDialogueTrigger.BattleElapsedTime)
            .OrderByDescending(line => line.Priority).ToArray();
        timed = entries.Where(line => line.TriggerType == MissionDialogueTrigger.BattleElapsedTime)
            .OrderBy(line => line.TriggerSeconds).ThenByDescending(line => line.Priority).ToArray();
    }

    public override void _Ready()
    {
        display = GD.Load<PackedScene>("res://UI/Narration/NarrationDisplay.tscn").Instantiate<NarrationDisplay>();
        AddChild(display);
        display.Completed += () => Voice?.CompletePresentation(presentation);
    }

    public override void _ExitTree() => Voice?.CancelOwner(this);

    // =========================================================
    internal void BeginAttempt()
    {
        Voice?.CancelOwner(this);
        stopped = false;
        fired.Clear();
        nextTimed = 0;
        due.Clear();
        display.UseResultLayout(false);
        Pause(false);
        Trigger(MissionDialogueTrigger.DeploymentStarted);
        Flush();
    }

    internal void EndAttempt(bool? victory)
    {
        Voice?.CancelOwner(this);
        due.Clear();
        Pause(false);
        display.UseResultLayout(true);
        if (victory.HasValue)
        {
            Trigger(victory.Value ? MissionDialogueTrigger.MissionVictory : MissionDialogueTrigger.MissionDefeat);
            Flush();
        }
        stopped = true;
    }

    internal void Pause(bool value)
    {
        if (value == paused) return;
        paused = value;
        Voice?.PauseOwner(this, value);
        display.Pause(value);
    }

    internal void Trigger(MissionDialogueTrigger trigger, string eventId = null)
    {
        if (stopped) return;
        foreach (var line in events)
        {
            if (line.TriggerType != trigger) continue;
            if (trigger == MissionDialogueTrigger.MissionEvent &&
                (string.IsNullOrWhiteSpace(eventId) || line.TriggerEventId != eventId)) continue;
            if (trigger == MissionDialogueTrigger.ReinforcementsArrived &&
                !string.IsNullOrWhiteSpace(line.TriggerEventId) && line.TriggerEventId != eventId) continue;
            Collect(line);
        }
    }

    internal void AdvanceClock(double elapsed)
    {
        if (stopped) return;
        while (nextTimed < timed.Length && timed[nextTimed].TriggerSeconds <= elapsed)
            Collect(timed[nextTimed++]);
    }

    private void Collect(MissionDialogueDefinition line)
    {
        if (line.OncePerAttempt && fired.Contains(line.Id)) return;
        if (!due.Contains(line)) due.Add(line);
    }

    // =========================================================
    // Dispatch a frame's triggers in priority order. LINQ ordering is stable for equal priorities.
    internal void Flush()
    {
        if (due.Count == 0) return;
        foreach (var line in due.OrderByDescending(line => line.Priority))
        {
            if (line.OncePerAttempt) fired.Add(line.Id);
            Submit(line);
        }
        due.Clear();
    }

    private void Submit(MissionDialogueDefinition line)
    {
        var audio = AudioManager.Instance;
        if (audio == null) return;
        var sound = line.VoiceDefinition ?? audio.FindSound(line.VoiceCueId);
        var options = audio.CurrentOptions;
        bool show = options.NarrationText && !string.IsNullOrWhiteSpace(line.Text);
        Action<long, bool, double> started = show ? (token, voiced, duration) =>
        {
            presentation = token;
            display.ShowMessage(line.Text, line.Speaker, voiced, line.CharactersPerSecond,
                line.MinimumHoldSeconds, duration, options.InstantNarration);
        } : null;
        audio.Voice.Submit(new VoiceAssistant.Request(this, line.Id, sound, line.Priority, line.Interruptible,
            line.ResumeAfterInterrupt, line.ExpirationSeconds, started, token =>
            {
                if (presentation == token) display.SpeechFinished();
            }, token =>
            {
                if (presentation != token) return;
                presentation = 0;
                if (IsInstanceValid(display)) display.Clear();
            }));
    }
}
