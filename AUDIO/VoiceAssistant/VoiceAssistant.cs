// Schedules spoken and text-only transmissions through a single priority queue.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

public enum VoiceLifecycle { Started, Finished, Interrupted, Cancelled, Rejected }

public sealed class VoiceAssistant
{
    internal sealed record Request(Node Owner, string Id, AudioDefinition Sound, int Priority, bool Interruptible = true,
        bool Resume = false, double ExpirationSeconds = 0, Action<long, bool, double> Started = null,
        Action<long> SpeechEnded = null, Action<long> Cleared = null);

    private sealed record Entry(long Token, Request Request, ulong Deadline);

    private readonly AudioManager audio;
    private readonly AudioStreamPlayer player;
    private readonly List<Entry> waiting = new();
    private readonly HashSet<Node> paused = new();
    private Entry current;
    private long nextToken;
    private bool voiced;
    private bool hasPresentation;
    private bool speechPlaying;
    private double remainingSpeech;

    public event Action<long, VoiceLifecycle> Lifecycle;
    internal bool Busy => current != null || waiting.Count != 0;

    internal VoiceAssistant(AudioManager audio, AudioStreamPlayer player)
    {
        this.audio = audio;
        this.player = player;
    }

    // =========================================================
    public long Say(string cueId, Node owner = null, double expirationSeconds = 0)
    {
        var sound = audio.FindSound(cueId);
        return Submit(new Request(owner ?? audio.GetTree().CurrentScene, cueId, sound, sound?.Priority ?? 0,
            ExpirationSeconds: expirationSeconds));
    }

    internal long Submit(Request request)
    {
        long token = ++nextToken;
        ulong now = Time.GetTicksMsec();
        ulong deadline = request.ExpirationSeconds > 0
            ? now + (ulong)(request.ExpirationSeconds * 1000) : ulong.MaxValue;
        var entry = new Entry(token, request, deadline);
        if (string.IsNullOrWhiteSpace(request.Id) || (request.Started == null && !CanSpeak(request.Sound)) ||
            (current != null && Same(current, entry)) || waiting.Exists(item => Same(item, entry)))
        {
            Notify(token, VoiceLifecycle.Rejected);
            return 0;
        }

        Prune(now);
        if (Eligible(entry) && (current == null ||
            (current.Request.Interruptible && request.Priority > current.Request.Priority)))
        {
            var interrupted = current;
            if (interrupted != null) End(VoiceLifecycle.Interrupted);
            Begin(entry);
            if (interrupted?.Request.Resume == true && interrupted.Deadline > now)
                Enqueue(interrupted with { Token = ++nextToken });
        }
        else if (!Enqueue(entry)) return 0;
        audio.Wake();
        return token;
    }

    private void Notify(long token, VoiceLifecycle outcome)
    {
        if (Lifecycle != null) Callable.From(() => Lifecycle?.Invoke(token, outcome)).CallDeferred();
    }

    private static bool Same(Entry a, Entry b) => a.Request.Owner == b.Request.Owner && a.Request.Id == b.Request.Id;

    private bool Enqueue(Entry entry)
    {
        int capacity = Math.Clamp(audio.Config.VoiceQueue, 0, 32);
        if (waiting.Count >= capacity)
        {
            if (capacity == 0 || entry.Request.Priority <= waiting[^1].Request.Priority)
            {
                Notify(entry.Token, VoiceLifecycle.Rejected);
                return false;
            }
            var displaced = waiting[^1];
            waiting.RemoveAt(waiting.Count - 1);
            Notify(displaced.Token, VoiceLifecycle.Rejected);
        }
        int index = waiting.FindIndex(item => item.Request.Priority < entry.Request.Priority);
        waiting.Insert(index < 0 ? waiting.Count : index, entry);
        return true;
    }

    private bool CanSpeak(AudioDefinition sound) => audio.VoiceEnabled && sound?.Stream != null &&
        sound.Category == GameAudioCategory.Voice && sound.Mode == GameAudioMode.OneShot && !sound.Positional;

    private bool Eligible(Entry entry) => entry.Request.Owner == null || !paused.Contains(entry.Request.Owner);

    // =========================================================
    private void Begin(Entry entry)
    {
        current = entry;
        var request = entry.Request;
        var sound = request.Sound;
        double duration = 0;
        voiced = CanSpeak(sound);
        hasPresentation = request.Started != null;
        speechPlaying = voiced;
        if (voiced)
        {
            player.Stream = sound.Stream;
            player.PitchScale = Mathf.Max(.05f, sound.PitchScale + (sound.PitchVariation > 0
                ? (float)GD.RandRange(-sound.PitchVariation, sound.PitchVariation) : 0));
            player.VolumeDb = sound.VolumeDb;
            player.StreamPaused = false;
            player.Play();
            duration = player.Stream.GetLength() / player.PitchScale;
            voiced = speechPlaying = player.Playing;
        }
        if (!voiced && !hasPresentation) { End(VoiceLifecycle.Rejected); return; }
        // A clip imported with looping enabled still occupies only one spoken line.
        remainingSpeech = duration > 0 ? duration + .2 : double.PositiveInfinity;
        request.Started?.Invoke(entry.Token, voiced, duration);
        Notify(entry.Token, VoiceLifecycle.Started);
    }

    internal void Advance(double delta)
    {
        Prune(Time.GetTicksMsec());
        if (current != null && current.Request.Owner != null && !GodotObject.IsInstanceValid(current.Request.Owner))
            End(VoiceLifecycle.Cancelled);
        if (current != null && Eligible(current) && speechPlaying)
        {
            remainingSpeech -= delta;
            if (!player.Playing || remainingSpeech <= 0)
            {
                player.Stop();
                speechPlaying = false;
                current.Request.SpeechEnded?.Invoke(current.Token);
                if (!hasPresentation) End(VoiceLifecycle.Finished);
            }
        }

        int index = waiting.FindIndex(Eligible);
        if (index >= 0 && (current == null ||
            (current.Request.Interruptible && waiting[index].Request.Priority > current.Request.Priority)))
        {
            var next = waiting[index];
            waiting.RemoveAt(index);
            var interrupted = current;
            if (interrupted != null) End(VoiceLifecycle.Interrupted);
            Begin(next);
            if (interrupted?.Request.Resume == true && interrupted.Deadline > Time.GetTicksMsec())
                Enqueue(interrupted with { Token = ++nextToken });
        }
        audio.SetSpeaking(speechPlaying && current != null && Eligible(current));
    }

    private void Prune(ulong now)
    {
        for (int i = waiting.Count - 1; i >= 0; i--)
        {
            var entry = waiting[i];
            if (entry.Deadline > now && (entry.Request.Owner == null || GodotObject.IsInstanceValid(entry.Request.Owner))) continue;
            waiting.RemoveAt(i);
            Notify(entry.Token, VoiceLifecycle.Rejected);
        }
    }

    internal void CompletePresentation(long token)
    {
        if (current?.Token != token) return;
        hasPresentation = false;
        if (!speechPlaying) End(VoiceLifecycle.Finished);
    }

    public bool Cancel(long token)
    {
        if (current?.Token == token) { End(VoiceLifecycle.Cancelled); return true; }
        int index = waiting.FindIndex(entry => entry.Token == token);
        if (index < 0) return false;
        waiting.RemoveAt(index);
        Notify(token, VoiceLifecycle.Cancelled);
        return true;
    }

    internal void CancelOwner(Node owner)
    {
        paused.Remove(owner);
        for (int i = waiting.Count - 1; i >= 0; i--)
            if (waiting[i].Request.Owner == owner) Cancel(waiting[i].Token);
        if (current != null && current.Request.Owner == owner) End(VoiceLifecycle.Cancelled);
    }

    internal void PauseOwner(Node owner, bool pause)
    {
        bool changed = pause ? paused.Add(owner) : paused.Remove(owner);
        if (changed && current?.Request.Owner == owner) player.StreamPaused = pause;
    }

    // =========================================================
    private void End(VoiceLifecycle outcome)
    {
        var ended = current;
        current = null;
        if (voiced) player.Stop();
        player.Stream = null;
        voiced = speechPlaying = hasPresentation = false;
        ended.Request.Cleared?.Invoke(ended.Token);
        Notify(ended.Token, outcome);
    }
}
