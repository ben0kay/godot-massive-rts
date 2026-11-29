// Debug-only audio and mission presentation diagnostics with synthetic in-memory tones.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

public partial class AudioTester : Node3D
{
    [Export] public MissionDialogueSequence Sample { get; set; }
    private MissionDialogueController dialogue;
    private AudioManager audio;
    private readonly List<string> registered = new();
    private Label status;
    private double battleSeconds;
    private bool paused;

    // =========================================================
    public override void _Ready()
    {
        if (!OS.IsDebugBuild()) return;
        audio = AudioManager.Instance;
        if (audio == null) return;
        var camera = new Camera3D { Position = new Vector3(0, 8, 18), Current = true };
        AddChild(camera);
        camera.LookAt(Vector3.Zero);
        AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(40, 40),
            Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoColor = new Color("162838") } } });

        var layer = new CanvasLayer();
        AddChild(layer);
        var actions = new VBoxContainer { Position = new Vector2(18, 18), CustomMinimumSize = new Vector2(278, 0) };
        layer.AddChild(actions);
        var panel = TacticalHudStyle.Panel(actions, TacticalHudStyle.Silver);
        panel.AddChild(TacticalHudStyle.Label("Audio Diagnostics", 20, TacticalHudStyle.Text));
        status = TacticalHudStyle.Label("Synthetic tones and sample transmissions", 13, TacticalHudStyle.Silver);
        panel.AddChild(status);

        Register("ui", 550, GameAudioCategory.UI, 20);
        Register("world", 180, GameAudioCategory.WorldSfx, 20, spatial: true);
        Register("priority", 360, GameAudioCategory.WorldSfx, 80, spatial: true);
        Register("voice", 285, GameAudioCategory.Voice, 65, seconds: 3);
        Register("warning", 420, GameAudioCategory.Voice, 100);
        Register("ambience", 80, GameAudioCategory.Ambience, 20, loop: true);
        audio.Voice.Lifecycle += OnVoice;
        dialogue = new MissionDialogueController(Sample);
        AddChild(dialogue);

        Button("Play UI tone", () => audio.Play("audio1_debug_ui", this));
        Button("Play positional tone left / right", () =>
        {
            audio.PlayAt("audio1_debug_world", new Vector3(-7, 0, 0), source: 1, owner: this);
            audio.PlayAt("audio1_debug_priority", new Vector3(7, 0, 0), source: 2, owner: this);
        });
        Button("Stress world budget and preempt", () =>
        {
            int accepted = 0;
            for (int i = 0; i < 96; i++)
                if (audio.PlayAt("audio1_debug_world", new Vector3(i % 12 - 6, 0, i / 12 - 4), i, this)) accepted++;
            bool priority = audio.PlayAt("audio1_debug_priority", Vector3.Zero, owner: this);
            status.Text = $"World requests accepted: {accepted}/96 • priority: {priority}";
        });
        Button("Toggle ambience bed", () =>
        {
            if (!audio.StopEmitter("audio1_debug_ambience"))
                audio.StartEmitter("audio1_debug_ambience", owner: this);
        });
        Button("Queue two ordinary voices", () =>
        {
            audio.Voice.Say("audio1_debug_voice", this);
            dialogue.Trigger(MissionDialogueTrigger.MissionEvent, "voiced");
            dialogue.Flush();
        });
        Button("Interrupt with emergency voice", () => audio.Voice.Say("audio1_debug_warning", this));
        Button("Start deployment / retry", () => { paused = false; battleSeconds = 0; dialogue.BeginAttempt(); });
        Button("Start battle", () => Trigger(MissionDialogueTrigger.BattleStarted));
        Button("Advance battle clock 10 seconds", () =>
        {
            if (paused) return;
            dialogue.AdvanceClock(battleSeconds += 10);
            dialogue.Flush();
        });
        Button("Publish named event (voiced)", () => Trigger(MissionDialogueTrigger.MissionEvent, "voiced"));
        Button("Release Blue reinforcements", () => Trigger(MissionDialogueTrigger.ReinforcementsArrived, "blue"));
        Button("Pause / resume mission narration", () => dialogue.Pause(paused = !paused));
        Button("Show victory", () => dialogue.EndAttempt(true));
        Button("Show defeat", () => dialogue.EndAttempt(false));
        Button("Cancel mission dialogue", () => dialogue.EndAttempt(null));

        void Button(string title, Action action) => panel.AddChild(UIButtonFactory.Create(title, action, UIButtonStyle.Compact));
        void Trigger(MissionDialogueTrigger kind, string id = null)
        {
            dialogue.Trigger(kind, id);
            dialogue.Flush();
        }
    }

    public override void _ExitTree()
    {
        if (audio == null || !IsInstanceValid(audio)) return;
        audio.Voice.Lifecycle -= OnVoice;
        audio.StopOwnedBy(this);
        foreach (string id in registered) audio.UnregisterSound(id);
    }

    private void OnVoice(long token, VoiceLifecycle outcome) => status.Text = $"Voice request {token} · {outcome}";

    private void Register(string name, float frequency, GameAudioCategory category, int priority, bool spatial = false,
        bool loop = false, float seconds = .7f)
    {
        const int rate = 12000;
        int samples = (int)(rate * seconds);
        var pcm = new byte[samples * 2];
        for (int i = 0; i < samples; i++)
        {
            double envelope = loop ? 1 : Math.Min(1, Math.Min(i, samples - i) / (rate * .02));
            short sample = (short)(Math.Sin(2 * Math.PI * frequency * i / rate) * 3500 * envelope);
            pcm[i * 2] = (byte)sample;
            pcm[i * 2 + 1] = (byte)(sample >> 8);
        }

        var sound = new AudioDefinition { Id = "audio1_debug_" + name, Positional = spatial, Category = category,
            Priority = priority, VolumeDb = -12, MaxDistance = 95, MaximumInstances = 128,
            Mode = loop ? GameAudioMode.Loop : GameAudioMode.OneShot,
            Stream = new AudioStreamWav { Data = pcm, Format = (AudioStreamWav.FormatEnum)1, MixRate = rate,
                LoopMode = (AudioStreamWav.LoopModeEnum)(loop ? 1 : 0), LoopEnd = samples } };
        if (audio.RegisterSound(sound)) registered.Add(sound.Id);
    }
}
