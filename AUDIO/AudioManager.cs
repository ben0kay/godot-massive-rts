// Owns bounded playback pools, scene emitters, the listener, and category mixing.
using System;
using System.Collections.Generic;
using System.IO;
using Godot;

namespace MassiveRts;

public partial class AudioManager : Node3D
{
    [Export] public AudioMasterConfig Config { get; set; }
    [Export] public AudioCatalog Catalog { get; set; }
    public static AudioManager Instance { get; private set; }
    public VoiceAssistant Voice { get; private set; }

    internal static readonly string[] BusNames = { "Master", "Music", "Ambience", "WorldSFX", "UI", "CompanionVoice" };
    private readonly int[] buses = new int[BusNames.Length];
    private readonly Dictionary<string, AudioDefinition> sounds = new(StringComparer.Ordinal);
    private readonly List<Slot> slots = new();
    private readonly Dictionary<(string Cue, long Source), Emitter> emitters = new();
    private readonly Dictionary<(string Cue, long Source), ulong> cooldowns = new();
    private readonly HashSet<(string Cue, Vector2I Cell)> sampled = new();
    private ulong sampleFrame = ulong.MaxValue;
    private ulong listenerFrame = ulong.MaxValue;
    private int spatialRequests;
    internal GameOptions CurrentOptions { get; private set; } = new(1, false, true);
    private AudioListener3D listener;
    private Camera3D camera;
    private Node scene;
    private Node pausedWorld;
    private double scanDelay;
    private float duck;
    private bool speaking;

    private sealed class Slot
    {
        public AudioStreamPlayer Flat;
        public AudioStreamPlayer3D World;
        public AudioDefinition Sound;
        public Node Owner;
        public Emitter Emitter;
        public bool FadingOut;
        public Tween Fade;
        public bool Playing => (World?.Playing ?? Flat?.Playing) == true;
        public float Volume
        {
            get => World != null ? World.VolumeDb : Flat.VolumeDb;
            set { if (World != null) World.VolumeDb = value; else Flat.VolumeDb = value; }
        }

        public void Replay()
        {
            if (World != null) World.Play(); else Flat.Play();
        }

        public void Pause(bool paused)
        {
            if (World != null) World.StreamPaused = paused; else Flat.StreamPaused = paused;
        }
    }

    private sealed class Emitter
    {
        public AudioDefinition Sound;
        public Vector3 Position;
        public Node Owner;
        public Slot Slot;
        public ulong Due;
    }

    // =========================================================
    public override void _Ready()
    {
        Instance = this;
        Config ??= new AudioMasterConfig();
        for (int i = 0; i < BusNames.Length; i++)
        {
            buses[i] = AudioServer.GetBusIndex(BusNames[i]);
            if (buses[i] < 0) GD.PushWarning($"GameAudio bus missing: {BusNames[i]}");
        }

        if (Catalog != null)
            foreach (var sound in Catalog.Sounds) RegisterSound(sound);
        listener = new AudioListener3D();
        AddChild(listener);
        var player = new AudioStreamPlayer { Bus = "CompanionVoice" };
        AddChild(player);
        Voice = new VoiceAssistant(this, player);
        GetTree().SceneChanged += OnSceneChanged;
        try
        {
            var options = OptionsStore.Load(out _);
            DamageRules.DamageClassificationEnabled = options.DamageClassificationEnabled;
            ApplyOptions(options);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        { GD.PushWarning(error.Message); }
        SetProcess(false);
    }

    public override void _ExitTree()
    {
        GetTree().SceneChanged -= OnSceneChanged;
        if (Instance == this) Instance = null;
    }

    private void OnSceneChanged()
    {
        var previous = scene;
        scene = GetTree().CurrentScene;
        if (previous != null) StopOwnedBy(previous);
        camera = null;
        listenerFrame = ulong.MaxValue;
        listener.ClearCurrent();
        cooldowns.Clear();
    }

    public AudioDefinition FindSound(string id) => id != null && sounds.TryGetValue(id, out var sound) ? sound : null;

    public bool RegisterSound(AudioDefinition sound)
    {
        if (sound == null || string.IsNullOrWhiteSpace(sound.Id)) return false;
        if (sounds.TryAdd(sound.Id, sound)) return true;
        GD.PushWarning($"Duplicate audio cue: {sound.Id}");
        return false;
    }

    internal void UnregisterSound(string id) => sounds.Remove(id);

    public bool Play(string id, Node owner = null) => PlayShot(FindSound(id), false, default, 0, owner);

    public bool PlayAt(string id, Vector3 position, long source = 0, Node owner = null) =>
        PlayShot(FindSound(id), true, position, source, owner);

    // =========================================================
    // Coordinates and numeric source IDs keep combat presentation independent of soldier nodes.
    private bool PlayShot(AudioDefinition sound, bool spatial, Vector3 position, long source, Node owner)
    {
        if (sound?.Stream == null || sound.Mode != GameAudioMode.OneShot ||
            sound.Category == GameAudioCategory.Voice || sound.Positional != spatial) return false;
        if (spatial && !position.IsFinite()) return false;
        var key = (sound.Id, source);
        ulong now = Time.GetTicksMsec();
        if (cooldowns.TryGetValue(key, out ulong until) && now < until) return false;
        if (spatial)
        {
            ulong frame = Engine.GetProcessFrames();
            if (sampleFrame != frame) { sampled.Clear(); spatialRequests = 0; sampleFrame = frame; }
            if (sound.MergeNearbyShots && (sampled.Count >= 96 || !sampled.Add((sound.Id,
                new Vector2I(Mathf.FloorToInt(position.X / 24), Mathf.FloorToInt(position.Z / 24)))))) return false;
            if (spatialRequests >= 128) return false;
            spatialRequests++;
        }

        if (Begin(sound, position, owner ?? GetTree().CurrentScene, null) == null) return false;
        if (sound.CooldownSeconds > 0)
        {
            if (cooldowns.Count >= 2048)
            {
                foreach (var entry in cooldowns)
                    if (entry.Value <= now) cooldowns.Remove(entry.Key);
            }
            if (cooldowns.Count < 2048) cooldowns[key] = now + (ulong)(sound.CooldownSeconds * 1000);
        }
        return true;
    }

    // =========================================================
    public bool StartEmitter(string id, Vector3 position = default, long source = 0, Node owner = null)
    {
        var sound = FindSound(id);
        if (sound?.Stream == null || sound.Mode == GameAudioMode.OneShot || sound.Category == GameAudioCategory.Voice ||
            (sound.Positional && !position.IsFinite()) || emitters.Count >= Math.Clamp(Config.Emitters, 0, 256)) return false;
        if (!emitters.TryAdd((id, source), new Emitter
            { Sound = sound, Position = position, Owner = owner ?? GetTree().CurrentScene })) return false;
        scanDelay = 0;
        Wake();
        return true;
    }

    public bool MoveEmitter(string id, long source, Vector3 position)
    {
        if (id == null || !position.IsFinite() || !emitters.TryGetValue((id, source), out var emitter)) return false;
        emitter.Position = position;
        if (emitter.Slot?.World != null) emitter.Slot.World.GlobalPosition = position;
        return true;
    }

    public bool StopEmitter(string id, long source = 0)
    {
        if (id == null || !emitters.Remove((id, source), out var emitter)) return false;
        if (emitter.Slot != null) FadeOut(emitter.Slot);
        return true;
    }

    public void StopOwnedBy(Node owner)
    {
        Voice?.CancelOwner(owner);
        foreach (var entry in emitters)
            if (entry.Value.Owner == owner) emitters.Remove(entry.Key);
        foreach (var slot in slots)
            if (slot.Sound != null && slot.Owner == owner) Release(slot);
        if (pausedWorld == owner) pausedWorld = null;
    }

    internal void PauseWorld(Node owner, bool paused)
    {
        if (!Config.PauseWorldEffects) paused = false;
        Node next = paused ? owner : null;
        if (pausedWorld == next) return;
        pausedWorld = next;
        foreach (var slot in slots)
            if (slot.Sound?.Category == GameAudioCategory.WorldSfx) slot.Pause(slot.Owner == pausedWorld && paused);
        scanDelay = 0;
    }

    private int Budget(GameAudioCategory category, bool loop) => category switch
    {
        GameAudioCategory.WorldSfx => loop ? Math.Clamp(Config.WorldLoops, 0, 64) : Math.Clamp(Config.WorldShots, 0, 128),
        GameAudioCategory.Ambience => loop ? Math.Clamp(Config.AmbienceLoops, 0, 32) : Math.Clamp(Config.AmbienceShots, 0, 32),
        GameAudioCategory.UI => loop ? 0 : Math.Clamp(Config.UiShots, 0, 32),
        GameAudioCategory.Music => Math.Clamp(Config.MusicPlayers, 0, 8),
        _ => 0
    };

    internal static int BusSlot(GameAudioCategory category) => category switch
    {
        GameAudioCategory.Music => 1, GameAudioCategory.Ambience => 2, GameAudioCategory.WorldSfx => 3,
        GameAudioCategory.UI => 4, GameAudioCategory.Voice => 5, _ => 0
    };

    // =========================================================
    private Slot Begin(AudioDefinition sound, Vector3 position, Node owner, Emitter emitter)
    {
        int bus = BusSlot(sound.Category);
        if (buses[bus] < 0 || (pausedWorld != null && owner == pausedWorld && sound.Category == GameAudioCategory.WorldSfx))
            return null;
        bool loop = sound.Mode == GameAudioMode.Loop;
        int budget = Budget(sound.Category, loop);
        if (budget == 0) return null;

        Slot free = null, replace = null;
        int concurrent = 0, sameSound = 0;
        foreach (var slot in slots)
        {
            if (slot.Sound == null)
            {
                if (free == null && (slot.World != null) == sound.Positional) free = slot;
                continue;
            }
            if (slot.Sound.Id == sound.Id) sameSound++;
            if (slot.Sound.Category != sound.Category) continue;
            if (sound.Category != GameAudioCategory.Music && (slot.Sound.Mode == GameAudioMode.Loop) != loop) continue;
            concurrent++;
            if (slot.Sound.Priority < sound.Priority && (replace == null || slot.Sound.Priority < replace.Sound.Priority))
                replace = slot;
        }
        if (sameSound >= Math.Max(1, sound.MaximumInstances) || (concurrent >= budget && replace == null)) return null;
        if (sound.Positional && (!RefreshListener() || !Audible(sound, position))) return null;

        if (concurrent >= budget)
        {
            Release(replace);
            if ((replace.World != null) == sound.Positional) free = replace;
        }

        var acquired = free ?? CreateSlot(sound.Positional);
        acquired.Sound = sound;
        acquired.Owner = owner;
        acquired.Emitter = emitter;
        float pitch = Mathf.Max(.05f, sound.PitchScale + (sound.PitchVariation > 0
            ? (float)GD.RandRange(-sound.PitchVariation, sound.PitchVariation) : 0));
        if (acquired.World != null)
        {
            acquired.World.GlobalPosition = position;
            acquired.World.Bus = BusNames[bus];
            acquired.World.Stream = sound.Stream;
            acquired.World.PitchScale = pitch;
            acquired.World.UnitSize = Mathf.Max(1, sound.MaxDistance / (4 * Mathf.Max(.1f, sound.Attenuation)));
            acquired.World.MaxDistance = 0;
        }
        else
        {
            acquired.Flat.Bus = BusNames[bus];
            acquired.Flat.Stream = sound.Stream;
            acquired.Flat.PitchScale = pitch;
        }

        acquired.Pause(false);
        acquired.Volume = emitter != null && sound.FadeInSeconds > 0 ? -60 : sound.VolumeDb;
        acquired.Replay();
        if (emitter != null && sound.FadeInSeconds > 0)
            acquired.Fade = FadeVolume(acquired, sound.VolumeDb, sound.FadeInSeconds);
        Wake();
        return acquired;
    }

    private Slot CreateSlot(bool spatial)
    {
        var slot = new Slot();
        if (spatial)
        {
            slot.World = new AudioStreamPlayer3D();
            AddChild(slot.World);
        }
        else
        {
            slot.Flat = new AudioStreamPlayer();
            AddChild(slot.Flat);
        }
        slots.Add(slot);
        return slot;
    }

    private Tween FadeVolume(Slot slot, float target, float seconds)
    {
        slot.Fade?.Kill();
        var fade = CreateTween();
        fade.TweenMethod(Callable.From<float>(value => slot.Volume = value), slot.Volume, target, seconds);
        return fade;
    }

    private void FadeOut(Slot slot)
    {
        if (slot.FadingOut) return;
        if (slot.Sound.FadeOutSeconds <= 0 || !slot.Playing) { Release(slot); return; }
        slot.FadingOut = true;
        slot.Fade = FadeVolume(slot, -60, slot.Sound.FadeOutSeconds);
        slot.Fade.TweenCallback(Callable.From(() => Release(slot)));
    }

    private static void Release(Slot slot)
    {
        slot.Fade?.Kill();
        slot.Fade = null;
        if (slot.World != null) { slot.World.Stop(); slot.World.Stream = null; }
        else { slot.Flat.Stop(); slot.Flat.Stream = null; }
        if (slot.Emitter?.Slot == slot) slot.Emitter.Slot = null;
        slot.Sound = null;
        slot.Owner = null;
        slot.Emitter = null;
        slot.FadingOut = false;
    }

    // =========================================================
    private bool RefreshListener()
    {
        ulong frame = Engine.GetProcessFrames();
        var active = GetViewport().GetCamera3D();
        if (listenerFrame == frame && camera == active) return camera != null;
        listenerFrame = frame;
        camera = active;
        if (camera == null) { listener.ClearCurrent(); return false; }
        Vector3 position = camera is IsometricCamera { FreeRoam: false } tactical
            ? tactical.AudioFocus + Vector3.Up * 8 : camera.GlobalPosition;
        listener.GlobalTransform = new Transform3D(camera.GlobalBasis, position);
        if (!listener.IsCurrent()) listener.MakeCurrent();
        return true;
    }

    private bool Audible(AudioDefinition sound, Vector3 position)
    {
        if (Config.CullDistance && listener.GlobalPosition.DistanceSquaredTo(position) >
            sound.MaxDistance * sound.MaxDistance) return false;
        return !Config.CullScreen || sound.AllowOffscreen || (!camera.IsPositionBehind(position) &&
            GetViewport().GetVisibleRect().Grow(Config.ScreenMargin).HasPoint(camera.UnprojectPosition(position)));
    }

    private void ScanEmitters(ulong now, bool cameraReady)
    {
        foreach (var entry in emitters)
        {
            var emitter = entry.Value;
            if (emitter.Owner != null && !IsInstanceValid(emitter.Owner))
            {
                if (emitter.Slot != null) Release(emitter.Slot);
                emitters.Remove(entry.Key);
                continue;
            }
            if (pausedWorld != null && emitter.Owner == pausedWorld && emitter.Sound.Category == GameAudioCategory.WorldSfx)
                continue;
            if (emitter.Sound.Positional && (!cameraReady || !Audible(emitter.Sound, emitter.Position)))
            {
                if (emitter.Slot != null) FadeOut(emitter.Slot);
                continue;
            }
            if (emitter.Slot != null || now < emitter.Due) continue;
            emitter.Slot = Begin(emitter.Sound, emitter.Position, emitter.Owner, emitter);
            if (emitter.Slot != null && emitter.Sound.Mode == GameAudioMode.Intermittent)
            {
                double min = Math.Max(.1, emitter.Sound.IntervalMinSeconds);
                double max = Math.Max(min, emitter.Sound.IntervalMaxSeconds);
                emitter.Due = now + (ulong)(GD.RandRange(min, max) * 1000);
            }
        }
    }

    // =========================================================
    internal bool VoiceEnabled => Config.VoiceShots > 0 && buses[5] >= 0;
    internal void Wake() => SetProcess(true);
    internal void SetSpeaking(bool active) => speaking = active;

    internal void ApplyOptions(GameOptions updated)
    {
        CurrentOptions = updated;
        ApplyMix();
    }

    private void ApplyMix()
    {
        for (int i = 0; i < buses.Length; i++)
        {
            if (buses[i] < 0) continue;
            float volume = CurrentOptions.Volume(i);
            float offset = i switch
            {
                1 when Config.DuckMusic => Config.MusicDuckDb,
                2 when Config.DuckAmbience => Config.AmbienceDuckDb,
                3 when Config.DuckWorld => Config.WorldDuckDb,
                _ => 0
            };
            AudioServer.SetBusMute(buses[i], volume <= 0);
            AudioServer.SetBusVolumeDb(buses[i], Mathf.LinearToDb(Mathf.Max(.0001f, volume)) + duck * offset);
        }
    }

    public override void _Process(double delta)
    {
        Voice.Advance(delta);
        float target = speaking ? 1 : 0;
        if (duck != target)
        {
            float duration = speaking ? Config.DuckAttackSeconds : Config.DuckReleaseSeconds;
            duck = Mathf.MoveToward(duck, target, (float)delta / Mathf.Max(.001f, duration));
            ApplyMix();
        }

        bool active = false, spatial = false;
        foreach (var slot in slots)
        {
            if (slot.Sound == null) continue;
            if ((slot.Owner != null && !IsInstanceValid(slot.Owner)) || (!slot.Playing && slot.Sound.Mode != GameAudioMode.Loop))
            { Release(slot); continue; }
            if (!slot.Playing && !slot.FadingOut) slot.Replay();
            active = true;
            spatial |= slot.World != null;
        }
        scanDelay -= delta;
        bool scan = emitters.Count > 0 && scanDelay <= 0;
        bool cameraReady = (spatial || scan) && RefreshListener();
        if (!cameraReady && spatial)
        {
            foreach (var slot in slots)
                if (slot.Sound != null && slot.World != null) Release(slot);
        }
        if (scan)
        {
            scanDelay = Math.Max(.05, Config.EmitterScanSeconds);
            ScanEmitters(Time.GetTicksMsec(), cameraReady);
        }
        if (!active && emitters.Count == 0 && !Voice.Busy && duck == 0) SetProcess(false);
    }
}
