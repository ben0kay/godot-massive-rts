// Direct-pursuit experiment scoped to one router and its immutable effective fields.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Godot;

namespace MassiveRts;

public sealed partial class ObstacleNavigation
{
    internal CorridorExperiment CorridorCertificates { get; set; }

    internal sealed class CorridorExperiment(MovementExperiments owner)
    {
        private readonly Dictionary<ObstacleField, CorridorClearanceField> fields = new();
        private readonly int version = owner.CorridorVersion;
        private bool rejected;
        private int verificationSequence, timingSequence;
        private Counts counts;
        internal bool CaptureTiming { get; set; }
        internal int Ready => fields.Count;
        internal bool Active => !rejected && version == owner.CorridorVersion && owner.WantsCorridors;
        internal string Status => rejected ? "verification mismatch · exact fallback" :
            Active ? $"{Ready} field(s) ready" : "exact fallback · applies next Fight";

        internal struct Counts
        {
            internal long Attempts, Certified, MarginReuse, ExistingReuse, Avoided, Missing, Unsupported, Near, Limit,
                Steps, Samples, SampleTicks, Compared, Mismatch;

            internal static string Describe(Counts a, Counts b) =>
                $"PROD2 · eligible requests {(b.Attempts - a.Attempts) + (b.ExistingReuse - a.ExistingReuse):N0} · proof attempts {b.Attempts - a.Attempts:N0} · field certified {b.Certified - a.Certified:N0} · variable memo hits {b.MarginReuse - a.MarginReuse:N0} · legacy memo hits {b.ExistingReuse - a.ExistingReuse:N0}\n" +
                $"  Fresh exact calls bypassed {b.Avoided - a.Avoided:N0} (verification deducted; memo savings reported separately) · fallback missing/unsupported/near/step limit {b.Missing - a.Missing:N0}/{b.Unsupported - a.Unsupported:N0}/{b.Near - a.Near:N0}/{b.Limit - a.Limit:N0} · steps {b.Steps - a.Steps:N0}\n" +
                $"  Sampled proof calls {b.Samples - a.Samples:N0} · {(b.SampleTicks - a.SampleTicks) * 1000d / Stopwatch.Frequency:F3} ms total sampled incl. misses/verification · exact comparisons/mismatches {b.Compared - a.Compared:N0}/{b.Mismatch - a.Mismatch:N0}";
        }

        internal void Add(ObstacleField field, CorridorClearanceField clearance) => fields.Add(field, clearance);
        internal Counts Read() => counts;
        internal void ReleaseFields() => fields.Clear();
        internal void ExistingMemoHit() => counts.ExistingReuse++;

        internal bool TryClear(ObstacleField field, Vector2 start, Vector2 goal, float radius, float stop,
            bool reuse, float oldMargin, Vector2 oldStart, Vector2 oldGoal, out float margin, out bool reused)
        {
            counts.Attempts++;
            bool sample = CaptureTiming && (++timingSequence & 63) == 1;
            long begin = sample ? Stopwatch.GetTimestamp() : 0;
            bool clear = TryClearCore(field, start, goal, radius, stop, reuse, oldMargin, oldStart, oldGoal,
                out margin, out reused);
            if (sample)
            {
                counts.Samples++;
                counts.SampleTicks += Stopwatch.GetTimestamp() - begin;
            }
            return clear;
        }

        private bool TryClearCore(ObstacleField field, Vector2 start, Vector2 goal, float radius, float stop,
            bool reuse, float oldMargin, Vector2 oldStart, Vector2 oldGoal, out float margin, out bool reused)
        {
            margin = 0;
            reused = false;
            if (oldMargin > .01f && CorridorClearanceField.Supported(start, goal, radius) &&
                CorridorClearanceField.WithinMargin(oldStart, start, oldMargin - .01d) &&
                CorridorClearanceField.WithinMargin(oldGoal, goal, oldMargin - .01d))
            {
                reused = true;
            }
            else
            {
                if (!fields.TryGetValue(field, out var clearance))
                {
                    counts.Missing++;
                    return false;
                }
                var failure = clearance.Trace(start, goal, radius, out margin, out int steps);
                counts.Steps += steps;
                switch (failure)
                {
                    case CorridorClearanceField.Failure.Unsupported: counts.Unsupported++; return false;
                    case CorridorClearanceField.Failure.NearGeometry: counts.Near++; return false;
                    case CorridorClearanceField.Failure.StepLimit: counts.Limit++; return false;
                }
            }

            bool verify = owner.Requested.Verify && counts.Compared < 512 && (++verificationSequence & 127) == 1;
            if (verify)
            {
                counts.Compared++;
                // Verify the actual full-radius claim, including when the
                // legacy shortened approach would independently return true.
                if (!CanApproach(field, start, goal, radius, stop, out bool direct) || !direct)
                {
                    counts.Mismatch++;
                    rejected = true;
                    fields.Clear();
                    owner.NotifyCorridorStatus();
                    return false;
                }
                // With a clear full-radius leg, CanApproach returns true
                // immediately, independent of stop distance.
            }
            if (reused) counts.MarginReuse++;
            else
            {
                counts.Certified++;
                counts.Avoided += (reuse ? 2 : 1) - (verify ? 1 : 0);
            }
            return true;
        }
    }
}
