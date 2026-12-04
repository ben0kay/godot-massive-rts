// Owns Test Clash movement experiment requests, field lifetimes and interval metrics.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Godot;

namespace MassiveRts;

internal sealed class MovementExperiments
{
    internal readonly record struct Settings(bool Master, bool Clearance, bool Verify)
    {
        internal bool Enabled => Master && Clearance;
        public override string ToString() => $"master {Flag(Master)} · PROD1 {Flag(Clearance)} · verification {Flag(Verify)}";
        private static string Flag(bool enabled) => enabled ? "on" : "off";
    }

    internal struct Counters
    {
        internal long Attempts, Certified, Avoided, Waiting, Unsupported, Occupied, Boundary, Limits;
        internal long LookupsTimed, LookupTicks, PrepTicks, Builds, Invalidations, Comparisons, Mismatches;
    }

    internal readonly record struct Snapshot(Settings Requested, Settings Active, int Revision, int ReadyFields,
        int Profiles, int Bytes, string Status, Counters Counts);

    private const int MaxFields = 16;
    private const int VerifyStride = 128;
    private const int VerifyLimit = 512;
    private const int TimingStride = 64;
    private readonly Dictionary<ObstacleField, OpenSpaceClearance> proofs = new(MaxFields);
    private ObstacleField root, pending, lastField;
    private OpenSpaceClearance lastProof;
    private bool lastKnown, rejected, collecting, hasTick;
    private int ready, revision, verificationSequence, comparisons;
    private uint timingSequence;
    private ulong profiles;
    private Counters counts;

    internal Settings Requested { get; private set; }
    internal Settings Active { get; private set; }
    internal (int Revision, (int Ready, bool Loading, bool NoField) Field) DisplayVersion =>
        (revision, (ready, pending != null, root == null || root.RectangleCount == 0));

    internal string Status => rejected ? "Error · verification mismatch, using Original" :
        Requested != Active && (Requested.Enabled || Active.Enabled) ? "Pending · applies on next simulation tick" :
        !Active.Enabled ? "Original" :
        root == null || root.RectangleCount == 0 ? "Fallback · no movement obstacles" :
        pending != null || proofs.Count == 0 ? "Preparing · exact fallback until ready" :
        ready == 0 ? "Fallback · field outside proof limits" :
        $"Active · {ready} certified field(s)";

    internal MovementExperiments(Settings defaults) => Requested = defaults;

    internal void Request(Settings requested)
    {
        if (Requested == requested) return;
        Requested = requested;
        revision++;
    }

    internal void ResetToOriginal()
    {
        Request(default);
    }

    internal void EndBattle()
    {
        ClearFields();
        rejected = false;
        hasTick = false;
        comparisons = verificationSequence = 0;
        Active = default;
        revision++;
    }

    internal MovementExperiments BeginTick(ObstacleField field, bool capture)
    {
        collecting = capture;
        if (!hasTick || Requested != Active)
        {
            hasTick = true;
            if (Requested != Active) revision++;
            Active = Requested;
            if (!Active.Enabled)
            {
                ClearFields();
                if (!Active.Master && !Active.Clearance) rejected = false;
            }
        }
        if (!Active.Enabled || rejected) return null;
        if (root != field)
        {
            if (root != null && collecting) counts.Invalidations++;
            ClearFields();
            root = field;
        }

        if (pending != null)
        {
            long start = Stopwatch.GetTimestamp();
            var proof = OpenSpaceClearance.Build(pending);
            proofs.Add(pending, proof);
            if (proof != null) ready++;
            if (collecting)
            {
                counts.Builds++;
                counts.PrepTicks += Stopwatch.GetTimestamp() - start;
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
        ready = 0;
        profiles = 0;
    }

    // =========================================================
    // Lookup only the exact effective field used by this voluntary ClipMove.
    // At most one missing field is queued for the next fixed step.
    internal bool Certify(ObstacleField field, byte type, Vector2 from, Vector2 to, float radius,
        out bool verify)
    {
        verify = false;
        if (rejected || from == to || field.RectangleCount == 0) return false;
        bool timed = collecting && (++timingSequence & (TimingStride - 1)) == 1;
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
        if (certified && Active.Verify && comparisons < VerifyLimit &&
            (++verificationSequence & (VerifyStride - 1)) == 1)
        {
            verify = true;
            comparisons++;
        }

        if (collecting)
        {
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

    internal void Compare(Vector2 exact, Vector2 certified)
    {
        if (collecting) counts.Comparisons++;
        if (exact == certified) return;
        if (collecting) counts.Mismatches++;
        rejected = true;
        revision++;
    }

    internal Snapshot Read() => new(Requested, Active, revision, ready,
        System.Numerics.BitOperations.PopCount(profiles), ready * OpenSpaceClearance.PayloadBytes, Status, counts);

    internal static string Describe(Snapshot start, Snapshot end, long steps)
    {
        var a = start.Counts;
        var b = end.Counts;
        long attempts = b.Attempts - a.Attempts, certified = b.Certified - a.Certified;
        long timed = b.LookupsTimed - a.LookupsTimed;
        double sampleMs = Ms(b.LookupTicks - a.LookupTicks);
        double estimate = timed == 0 ? 0 : sampleMs * attempts / timed;
        string timing = timed == 0 ? "unavailable" :
            $"{sampleMs:F3} sampled ms ({timed:N0} samples at 1/{TimingStride}) · {estimate / Math.Max(1, steps):F3} estimated ms/tick";
        string configuration = start.Revision == end.Revision ? "fixed" : "MIXED configuration · exclude from controlled A/B";
        return $"Movement experiment · {configuration}\n" +
            $"  Requested start/end: {start.Requested} / {end.Requested}\n" +
            $"  Effective start/end: {(start.Status ?? "Original")} / {(end.Status ?? "Original")} · active switches {start.Active} / {end.Active}\n" +
            $"  Attempts {attempts:N0} · certified {certified:N0} ({certified / (double)Math.Max(1, attempts):P1}) · exact fallback {attempts - certified:N0} · BVH bypasses {b.Avoided - a.Avoided:N0}\n" +
            $"  Fallback pending {b.Waiting - a.Waiting:N0} · unsupported/cap {b.Unsupported - a.Unsupported:N0} · occupied {b.Occupied - a.Occupied:N0} · boundary {b.Boundary - a.Boundary:N0} · proof limits {b.Limits - a.Limits:N0}\n" +
            $"  Lookup {timing} · synchronous build elapsed {Ms(b.PrepTicks - a.PrepTicks):F3} ms ({b.Builds - a.Builds:N0} builds attempted)\n" +
            $"  Field replacements {b.Invalidations - a.Invalidations:N0} · end ready fields {end.ReadyFields:N0} · end unit types with proof lookups {end.Profiles:N0} · proof array payload {end.Bytes:N0} bytes\n" +
            $"  Verification comparisons {b.Comparisons - a.Comparisons:N0} · mismatches {b.Mismatches - a.Mismatches:N0} (max {VerifyLimit} per battle, every {VerifyStride} certified steps while enabled)";
    }

    private static double Ms(long ticks) => ticks * 1000d / Stopwatch.Frequency;
}
