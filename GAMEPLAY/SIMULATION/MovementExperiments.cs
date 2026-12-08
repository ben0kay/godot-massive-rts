// Owns Test Clash movement experiment requests, field lifetimes and interval metrics.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Godot;

namespace MassiveRts;

internal sealed partial class MovementExperiments
{
    internal enum MovementBackend { Original, Cruise1, Cruise2, Horizon1, March1, Brain1, Brain2, Core1 }
    internal enum Consumer { Voluntary, Separation, March }

    internal readonly record struct Settings(bool Master, bool Clearance, bool Separation, bool Verify, bool Corridors = false, bool Cruise = false, bool Scheduled = false, bool SafeWindow = false, bool March = false, bool Brain = false, bool UniversalBrain = false, bool Core = false)
    {
        internal MovementBackend Backend => !Master ? MovementBackend.Original :
            Core ? MovementBackend.Core1 : UniversalBrain ? MovementBackend.Brain2 : Brain ? MovementBackend.Brain1 : March ? MovementBackend.March1 : SafeWindow ? MovementBackend.Horizon1 : Scheduled ? MovementBackend.Cruise2 : Cruise ? MovementBackend.Cruise1 : MovementBackend.Original;
        internal bool Enabled => Master && (Clearance || Separation);
        public override string ToString() => $"master {Flag(Master)} · PROD1 {Flag(Clearance)} · PROD4 {Flag(Separation)} · PROD2 {Flag(Corridors)} · movement {Backend} · verification {Flag(Verify)}";
        private static string Flag(bool enabled) => enabled ? "on" : "off";
    }

    internal struct Counters
    {
        internal long Attempts, Certified, Avoided, Waiting, Unsupported, Occupied, Boundary, Limits;
        internal long LookupsTimed, LookupTicks, Comparisons, Mismatches;
    }

    internal struct CruiseCounts
    {
        internal long Attempts, Bypasses, Exits, Renewals, Decisions, Waypoints, Refreshes, CompletedTicks, CompletedIntervals;
    }

    private struct ConsumerState
    {
        internal Counters Counts;
        internal int VerificationSequence, Comparisons;
        internal uint TimingSequence;
    }

    internal readonly record struct Snapshot(Settings Requested, Settings Active, int Revision, int ReadyFields,
        int Profiles, int Bytes, int PrebuiltFields, string Status, Counters Voluntary, Counters Separation,
        long PrepTicks, long Builds, long Invalidations, CruiseCounts Cruise, long InputsTicks, int SurfaceCells, int GradientBytes,
        MarchCounts March, Counters MarchClearance, int MarchBytes, BrainSample[] BrainSamples, CoreCounts Core);

    private const int MaxFields = 16;
    private const int VerifyStride = 128;
    private const int VerifyLimit = 512;
    private const int TimingStride = 64;
    private readonly Dictionary<ObstacleField, OpenSpaceClearance> proofs = new(MaxFields);
    private ObstacleField root, pending, lastField;
    private OpenSpaceClearance lastProof;
    private bool lastKnown, collecting, resetPending, separationApplicable;
    private Consumer? rejectedBy;
    private int ready, prebuilt, revision;
    private ulong profiles;
    private long prepTicks, builds, invalidations;
    private readonly ConsumerState[] consumers = new ConsumerState[3];

    internal Settings Requested { get; private set; }
    internal Settings Active { get; private set; }
    private CruiseCounts cruiseCounts;
    internal static bool Sim30FallsBack(MovementBackend backend) =>
        backend is not (MovementBackend.Original or MovementBackend.Core1);
    private bool sim30Active;
    private Settings EffectiveRequest => sim30Active && Sim30FallsBack(Requested.Backend)
        ? Requested with { Cruise = false, Scheduled = false, SafeWindow = false, March = false,
            Brain = false, UniversalBrain = false }
        : Requested;

    internal bool UseCruise => Active.Backend != MovementBackend.Original;
    internal HorizonCapture Horizon { get; private set; }
    internal bool UseScheduled => UsesScheduled(Active.Backend);
    internal bool UseSafeWindow => UsesHorizon(Active.Backend) && !horizonRejected;
    private static bool UsesScheduled(MovementBackend backend) => backend == MovementBackend.Cruise2 || UsesHorizon(backend);
    private static bool UsesHorizon(MovementBackend backend) => backend is MovementBackend.Horizon1 or MovementBackend.March1 or MovementBackend.Brain1 or MovementBackend.Brain2;
    private bool horizonRejected;
    private int horizonVerificationSequence, horizonComparisons;
    internal string SafeWindowStatus => UsesHorizon(Active.Backend) && horizonRejected ? " · Horizon verification mismatch; CRUISE2 for scheduled fallback" : "";

    internal bool CoversPaddedHorizon(ObstacleField field, Vector2 start, Vector2 goal, float radius) =>
        proofs.TryGetValue(field, out var proof) && proof?.Check(start, goal, radius) == OpenSpaceClearance.Result.Clear;

    internal Vector2 AcceptHorizonStep(ObstacleField field, Vector2 from, Vector2 desired, float radius)
    {
        bool verify = Active.Verify && horizonComparisons < VerifyLimit &&
            (++horizonVerificationSequence & (VerifyStride - 1)) == 1;
        if (!verify)
        {
            if (Horizon != null) Horizon.SweepsAvoided++;
            return desired;
        }

        var actual = field.ClipMove(from, desired, radius);
        horizonComparisons++;
        if (Horizon != null) Horizon.SweepComparisons++;
        if (actual != desired)
        {
            if (Horizon != null) Horizon.SweepMismatches++;
            horizonRejected = true;
            CruiseStartTick = CruiseTick + 1;
            revision++;
        }
        return actual;
    }

    internal void RecordScheduled(bool hit, bool waypoint, int interval, bool refresh)
    {
        if (!collecting) return;
        if (hit && waypoint) cruiseCounts.Waypoints++;
        if (interval > 0)
        {
            cruiseCounts.CompletedTicks += interval;
            cruiseCounts.CompletedIntervals++;
        }
        if (refresh) cruiseCounts.Refreshes++;
    }

    internal void RecordFullDecision()
    {
        if (collecting) cruiseCounts.Decisions++;
    }
    internal int CruiseTick { get; private set; }
    internal int CruiseStartTick { get; private set; }

    internal void RecordCruiseAttempt(bool hit, bool exited)
    {
        if (!collecting) return;
        cruiseCounts.Attempts++;
        if (hit) cruiseCounts.Bypasses++;
        if (exited) cruiseCounts.Exits++;
    }

    internal void RecordCruiseExit()
    {
        if (collecting) cruiseCounts.Exits++;
    }

    internal void RecordCruiseRenewal()
    {
        if (collecting) cruiseCounts.Renewals++;
    }

    internal bool WantsCorridors => Requested.Master && Requested.Corridors;
    internal int CorridorVersion { get; private set; }
    internal void NotifyCorridorStatus() => revision++;
    internal bool UseVoluntary => Active.Master && Active.Clearance && rejectedBy == null;
    internal bool UseSeparation => Active.Master && Active.Separation && separationApplicable && rejectedBy == null;
    internal (int Revision, (int Ready, bool Loading, bool NoField) Field) DisplayVersion =>
        (revision, (ready, pending != null, root == null || root.RectangleCount == 0));

    internal string Status
    {
        get
        {
            if (rejectedBy is Consumer failed) return $"Error · {Label(failed)} verification mismatch · Original for both";
            if (EffectiveRequest != Active && (Requested.Enabled || Active.Enabled))
                return "Pending · applies on next simulation tick";
            if (!Active.Enabled) return "Original";
            string unavailable = Active.Separation && !separationApplicable ? " · PROD4 requires Normal separation" : "";
            if (!UseVoluntary && !UseSeparation) return "Original" + unavailable;
            if (root == null || root.RectangleCount == 0) return "Exact fallback · no movement obstacles" + unavailable;
            if (pending != null || proofs.Count == 0) return "Preparing · exact fallback for fields without proof" + unavailable;
            if (ready == 0) return "Exact fallback · field outside proof limits" + unavailable;
            string active = UseVoluntary && UseSeparation ? "PROD1 + PROD4" : UseVoluntary ? "PROD1" : "PROD4";
            return $"Active · {active} · {ready} certified field(s)" + unavailable;
        }
    }

    internal MovementExperiments(Settings defaults) => Requested = defaults;

    internal void Request(Settings requested)
    {
        if (Requested == requested) return;
        if (WantsCorridors && !(requested.Master && requested.Corridors)) CorridorVersion++;
        Requested = requested;
        revision++;
    }

    internal void ResetToOriginal()
    {
        Request(default);
        resetPending = true;
    }

    internal void EndBattle()
    {
        ClearFields();
        rejectedBy = null;
        resetPending = false;
        separationApplicable = false;
        Array.Clear(consumers);
        cruiseCounts = default;
        marchCounts = default;
        SuspendCore();
        coreCounts = default;
        brainTargets = null;
        brainSamples = null;
        marchLegs = null;
        marchRouter = null;
        marchSource = null;
        marchValidFrom = 0;
        Horizon = null;
        ClearSafeWindowVerification();
        ClearPreparedInputs();
        prepTicks = builds = invalidations = 0;
        Active = default;
        sim30Active = false;
        revision++;
    }

    private void ClearSafeWindowVerification()
    {
        horizonRejected = false;
        horizonVerificationSequence = horizonComparisons = 0;
    }

    internal bool CanPrewarm(bool normalSeparation) =>
        Requested.Master && (Requested.Clearance || (Requested.Separation && normalSeparation));

    internal bool TryPrewarm(ObstacleField source, ObstacleField effective)
    {
        // Use the same root and effective field keys as BeginTick and Certify.
        // BeginTick keeps the proofs if the authoritative root still matches.
        if (root == null) root = source;
        if (root != source || proofs.Count >= MaxFields) return false;
        if (proofs.TryGetValue(effective, out var existing)) return existing != null;
        return BuildProof(effective, prewarm: true);
    }

    private bool BuildProof(ObstacleField field, bool prewarm)
    {
        var proof = OpenSpaceClearance.Build(field);
        proofs.Add(field, proof);
        if (proof == null) return false;
        ready++;
        if (prewarm) prebuilt++;
        return true;
    }

    internal MovementExperiments BeginTick(ObstacleField field, bool capture, bool normalSeparation, int tick, HorizonCapture horizon = null, bool sim30 = false)
    {
        collecting = capture;
        sim30Active = sim30;
        var effective = EffectiveRequest;
        Horizon = UsesScheduled(effective.Backend) ? horizon : null;
        if (effective.Backend != MovementBackend.Original)
        {
            CruiseTick = tick;
            if (effective.Backend != Active.Backend || resetPending) CruiseStartTick = tick;
        }
        if (resetPending)
        {
            rejectedBy = null;
            ClearSafeWindowVerification();
            resetPending = false;
            ClearFields();
            revision++;
        }
        if (effective != Active)
        {
            if (UseMarch && effective.Backend != Active.Backend)
            {
                marchLegs = null;
                brainTargets = null;
                marchRouter = null;
                marchSource = null;
                marchValidFrom = 0;
            }
            Active = effective;
            revision++;
        }
        if (separationApplicable != normalSeparation)
        {
            separationApplicable = normalSeparation;
            if (Active.Separation && Active.Master) revision++;
        }
        if (!UseVoluntary && !UseSeparation)
        {
            if (root != null) ClearFields();
            return null;
        }
        if (root != field)
        {
            if (root != null && collecting) invalidations++;
            ClearFields();
            root = field;
        }

        if (pending != null)
        {
            long start = collecting ? Stopwatch.GetTimestamp() : 0;
            BuildProof(pending, prewarm: false);
            if (collecting)
            {
                builds++;
                prepTicks += Stopwatch.GetTimestamp() - start;
            }
            pending = lastField = null;
        }
        profiles = 0;
        return this;
    }

    private void ClearFields()
    {
        if (proofs.Count != 0) proofs.Clear();
        root = pending = lastField = null;
        lastProof = null;
        lastKnown = false;
        ready = prebuilt = 0;
        profiles = 0;
    }

    // =========================================================
    // Lookup only the exact effective field used by this ClipMove.
    // At most one missing field is queued for the next fixed step.
    internal bool Certify(ObstacleField field, byte type, Vector2 from, Vector2 to, float radius, Consumer consumer,
        out bool verify)
    {
        verify = false;
        if (rejectedBy != null || from == to || field.RectangleCount == 0) return false;
        ref ConsumerState state = ref consumers[(int)consumer];
        bool timed = collecting && (++state.TimingSequence & (TimingStride - 1)) == 1;
        long start = timed ? Stopwatch.GetTimestamp() : 0;
        if (lastField != field)
        {
            lastField = field;
            lastKnown = proofs.TryGetValue(field, out lastProof);
        }
        if (!lastKnown && pending == null && proofs.Count < MaxFields) pending = field;

        var result = lastProof?.Check(from, to, radius) ?? OpenSpaceClearance.Result.Limits;
        bool certified = result == OpenSpaceClearance.Result.Clear;
        if (lastProof != null && type < 64) profiles |= 1UL << type;
        if (certified && Active.Verify && state.Comparisons < VerifyLimit &&
            (++state.VerificationSequence & (VerifyStride - 1)) == 1)
        {
            verify = true;
            state.Comparisons++;
        }

        if (collecting)
        {
            ref Counters counts = ref state.Counts;
            counts.Attempts++;
            if (timed)
            {
                counts.LookupsTimed++;
                counts.LookupTicks += Stopwatch.GetTimestamp() - start;
            }
            if (certified)
            {
                counts.Certified++;
                if (!verify) counts.Avoided++;
            }
            else if (lastProof == null)
            {
                if (!lastKnown && proofs.Count < MaxFields) counts.Waiting++;
                else counts.Unsupported++;
            }
            else if (result == OpenSpaceClearance.Result.Occupied) counts.Occupied++;
            else if (result == OpenSpaceClearance.Result.Boundary) counts.Boundary++;
            else counts.Limits++;
        }
        return certified;
    }

    internal void Compare(Vector2 exact, Vector2 certified, Consumer consumer)
    {
        ref Counters counts = ref consumers[(int)consumer].Counts;
        if (collecting) counts.Comparisons++;
        if (exact == certified) return;
        if (collecting) counts.Mismatches++;
        rejectedBy = consumer;
        ClearFields();
        revision++;
    }

    internal Snapshot Read() => new(Requested, Active, revision, ready,
        System.Numerics.BitOperations.PopCount(profiles), ready * OpenSpaceClearance.PayloadBytes,
        prebuilt, Status, consumers[(int)Consumer.Voluntary].Counts, consumers[(int)Consumer.Separation].Counts,
        prepTicks, builds, invalidations, cruiseCounts, inputsTicks, surfaceFlags?.Count ?? 0, gradientBytes,
        marchCounts, consumers[(int)Consumer.March].Counts, MarchBytes, CopyBrainSamples(), coreCounts);

    internal static string Describe(Snapshot start, Snapshot end, long steps, RuntimeUnitCatalog catalog, float tickSeconds)
    {
        string configuration = start.Revision == end.Revision ? "fixed" : "MIXED configuration · exclude from controlled A/B";
        long cruiseAttempts = end.Cruise.Attempts - start.Cruise.Attempts;
        long cruiseHits = end.Cruise.Bypasses - start.Cruise.Bypasses;
        string march = start.Active.March || end.Active.March || start.Active.Brain || end.Active.Brain || start.Active.UniversalBrain || end.Active.UniversalBrain || start.March != end.March
            ? "\n" + DescribeMarch(start, end, steps) : "";
        return $"Movement experiment · {configuration}\n" +
            $"  Requested start/end: {start.Requested} / {end.Requested}\n" +
            $"  Effective start/end: {(start.Status ?? "Original")} / {(end.Status ?? "Original")} · applied switches {start.Active} / {end.Active}\n" +
            $"  Shared proof fields ready {start.ReadyFields:N0} → {end.ReadyFields:N0} · prebuilt at Fight {start.PrebuiltFields:N0} → {end.PrebuiltFields:N0} · array payload {start.Bytes:N0} → {end.Bytes:N0} bytes\n" +
            $"  Synchronous build elapsed {Ms(end.PrepTicks - start.PrepTicks):F3} ms · builds attempted {end.Builds - start.Builds:N0} · field replacements {end.Invalidations - start.Invalidations:N0} · end unit types with proof lookups {end.Profiles:N0}\n" +
            DescribeConsumer(Consumer.Voluntary, start.Voluntary, end.Voluntary, steps) + "\n" +
            DescribeConsumer(Consumer.Separation, start.Separation, end.Separation, steps) + "\n" +
            $"  Cruise attempts {cruiseAttempts:N0} · full Steer calls avoided {cruiseHits:N0} " +
            $"({cruiseHits / (double)Math.Max(1, cruiseAttempts):P1} of eligible visits) · " +
            $"exits at steering or integration {end.Cruise.Exits - start.Cruise.Exits:N0} · " +
            $"proof starts/renewals {end.Cruise.Renewals - start.Cruise.Renewals:N0}\n" +
            $"  CRUISE2 full decisions {end.Cruise.Decisions - start.Cruise.Decisions:N0} · waypoint execution {end.Cruise.Waypoints - start.Cruise.Waypoints:N0} · " +
            $"scheduled refreshes {end.Cruise.Refreshes - start.Cruise.Refreshes:N0} · " +
            $"mean completed decision interval {(end.Cruise.CompletedTicks - start.Cruise.CompletedTicks) / (double)Math.Max(1, end.Cruise.CompletedIntervals - start.Cruise.CompletedIntervals):F1} ticks\n" +
            $"  CRUISE2 prepared surface {end.SurfaceCells:N0} cells (one cell key and one flag byte per entry, plus dictionary overhead) · gradient payload {end.GradientBytes:N0} bytes · prewarm {Ms(end.InputsTicks):F3} ms" + march + DescribeBrain(start, end, steps, catalog) + DescribeCore(start, end, steps, tickSeconds);
    }

    private static string DescribeConsumer(Consumer consumer, Counters a, Counters b, long steps)
    {
        long attempts = b.Attempts - a.Attempts, certified = b.Certified - a.Certified;
        long timed = b.LookupsTimed - a.LookupsTimed;
        double sampleMs = Ms(b.LookupTicks - a.LookupTicks);
        double estimate = timed == 0 ? 0 : sampleMs * attempts / timed;
        string timing = timed == 0 ? "unavailable" :
            $"{sampleMs:F3} sampled ms ({timed:N0} samples at 1/{TimingStride}) · {estimate / Math.Max(1, steps):F3} estimated ms/tick";
        return $"{Label(consumer)}\n" +
            $"  Attempts {attempts:N0} · certified {certified:N0} ({certified / (double)Math.Max(1, attempts):P1}) · exact fallback {attempts - certified:N0} · BVH bypasses {b.Avoided - a.Avoided:N0}\n" +
            $"  Fallback pending {b.Waiting - a.Waiting:N0} · unsupported/cap {b.Unsupported - a.Unsupported:N0} · occupied {b.Occupied - a.Occupied:N0} · boundary {b.Boundary - a.Boundary:N0} · proof limits {b.Limits - a.Limits:N0}\n" +
            $"  Lookup {timing}\n" +
            $"  Verification comparisons {b.Comparisons - a.Comparisons:N0} · mismatches {b.Mismatches - a.Mismatches:N0} (max {VerifyLimit} per consumer per battle, every {VerifyStride} certified steps while enabled)";
    }

    private static string Label(Consumer consumer) => consumer switch
    {
        Consumer.Voluntary => "Voluntary movement (PROD1)",
        Consumer.March => "March / Brain voluntary movement (shared PROD1)",
        _ => "Separation corrections (PROD4)"
    };

    private static double Ms(long ticks) => ticks * 1000d / Stopwatch.Frequency;
}
