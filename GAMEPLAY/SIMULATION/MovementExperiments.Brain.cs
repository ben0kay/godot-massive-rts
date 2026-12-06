// Owns the shared autonomous decision phase and records BRAIN2 coverage.
using System;
using System.Diagnostics;
using System.Text;
using Godot;

namespace MassiveRts;

internal sealed partial class MovementExperiments
{
    internal const int BrainPeriod = MarchLeg.BrainTicks;
    internal enum BrainWake { Lifecycle, Command, Filter, Displacement, Objective }
    private const int Wake = int.MinValue;
    private int[] brainTargets;
    private BrainSample[] brainSamples;
    internal int BrainPursuitRemaining { get; set; }
    internal int BrainReplacementRemaining { get; set; }

    internal struct BrainSample
    {
        internal long Living, Enrolled, Decisions, Bypassed, Detection, Local, Pursuit, Interruptions,
            MovementReuses, SchedulerTicks, SchedulerSamples, Lifecycle, Command, Filter, Displacement, Objective;
    }

    internal bool UseUniversalBrain => Active.Backend == MovementBackend.Brain2;
    internal bool CountBrain => collecting && brainSamples != null;

    internal void PrepareBrain(UnitState units)
    {
        if (!UseUniversalBrain) return;
        if (brainTargets == null)
        {
            brainTargets = new int[units.Position.Length];
            BrainPursuitRemaining = BrainReplacementRemaining = 0;
        }
        if (collecting) brainSamples ??= new BrainSample[units.Catalog.AllCount];
    }

    internal void SuspendBrain()
    {
        brainTargets = null;
        nearbyRevision++;
    }

    internal bool BrainDue(int id) => CruiseTick % BrainPeriod == id % BrainPeriod;

    // The legacy acquisition pass and its cohort-only SIM60 visits share one decision phase.
    internal bool GroundBrainDue(int id, int type)
    {
        bool sample = CountBrain && ((id + (CruiseTick >> 1)) & 127) == 0;
        long start = sample ? Stopwatch.GetTimestamp() : 0;
        int state = brainTargets[id];
        bool awake = state <= Wake + (int)BrainWake.Objective;
        bool due = awake || BrainDue(id);
        if (CountBrain)
        {
            ref var row = ref brainSamples[type];
            if (due) row.Decisions++;
            else row.Bypassed++;
            if (awake)
            {
                switch ((BrainWake)(state - Wake))
                {
                    case BrainWake.Lifecycle: row.Lifecycle++; break;
                    case BrainWake.Command: row.Command++; break;
                    case BrainWake.Filter: row.Filter++; break;
                    case BrainWake.Displacement: row.Displacement++; break;
                    case BrainWake.Objective: row.Objective++; break;
                }
            }
            if (sample)
            {
                row.SchedulerTicks += Stopwatch.GetTimestamp() - start;
                row.SchedulerSamples++;
            }
        }
        return due;
    }

    // Round slower legacy search intervals up to a whole number of decision beats.
    internal bool BrainSearchDue(int id, int acquisitionInterval)
    {
        if (!BrainDue(id)) return false;
        const int acquisitionsPerBeat = BrainPeriod / 2;
        int beats = Math.Max(1, (acquisitionInterval + acquisitionsPerBeat - 1) / acquisitionsPerBeat);
        int beat = (CruiseTick - id % BrainPeriod + BrainPeriod) / BrainPeriod;
        return (beat + id / BrainPeriod) % beats == 0;
    }

    internal bool OwnsGroundDecision(UnitState units, int id) =>
        UseUniversalBrain && units.LiveOrders?.Kind(id) == null && units.OpeningOrders?.Active(id) != true &&
        (units.Engagement == null || !units.Catalog[units.Type[id]].Ranged);

    internal void InvalidateBrainDecision(int id, BrainWake reason)
    {
        if (brainTargets == null) return;
        brainTargets[id] = Wake + (int)reason;
    }

    internal void StoreBrainTarget(int id, int retained, bool detectable) =>
        brainTargets[id] = retained < 0 ? -1 : detectable ? retained + 1 : -retained - 2;

    // A retained positive decision can stand at distance. Close movement keeps live detection.
    internal bool TryDistantDetection(UnitState units, int id, int target, in UnitStats type, float gap,
        out bool detectable)
    {
        int decision = brainTargets[id];
        detectable = decision == target + 1;
        if (target < 0 || (!detectable && decision != -target - 2)) return false;
        if (units.Type[target] == RuntimeUnitCatalog.Dreadnaught) return false;
        float reach = type.Ranged ? units.RangedReach(id, type) :
            CombatSystem.MeleeContact(type.MeleeAttackRadius, units.Catalog[units.Type[target]].Footprint, gap);
        float wakeRange = reach + 0.5f;
        if (ObstacleField.Xz(units.Position[id]).DistanceSquaredTo(ObstacleField.Xz(units.Position[target])) <=
            wakeRange * wakeRange) return false;
        if (CountBrain) brainSamples[units.Type[id]].MovementReuses++;
        return true;
    }

    internal void RecordBrainVisit(int type, bool enrolled, bool due = false, bool aircraft = false)
    {
        ref var row = ref brainSamples[type];
        row.Living++;
        if (!enrolled) return;
        row.Enrolled++;
        if (!aircraft) return;
        if (due) row.Decisions++;
        else row.Bypassed++;
    }

    internal void RecordGroundEnrollment(int type) => brainSamples[type].Enrolled++;

    internal void RecordBrainWork(int type, bool detection = false, bool local = false, bool pursuit = false,
        bool interruption = false)
    {
        if (!CountBrain) return;
        ref var row = ref brainSamples[type];
        if (detection) row.Detection++;
        if (local) row.Local++;
        if (pursuit) row.Pursuit++;
        if (interruption) row.Interruptions++;
    }

    private BrainSample[] CopyBrainSamples() => brainSamples == null ? null : (BrainSample[])brainSamples.Clone();

    private static string DescribeBrain(Snapshot start, Snapshot end, long steps, RuntimeUnitCatalog catalog)
    {
        if (end.BrainSamples == null) return "";
        var report = new StringBuilder("\nBRAIN2 tactical coverage (separate from march execution)\n");
        long time = 0, samples = 0, gates = 0;
        foreach (var entry in catalog.All)
        {
            var b = end.BrainSamples[entry.TagType];
            var a = start.BrainSamples?[entry.TagType] ?? default;
            long living = b.Living - a.Living, enrolled = b.Enrolled - a.Enrolled, decisions = b.Decisions - a.Decisions;
            if (living == 0) continue;
            long bypassed = b.Bypassed - a.Bypassed;
            report.AppendLine($"  {entry.Name} · living {living:N0} · enrolled {enrolled:N0} · decisions {decisions:N0} " +
                $"({decisions * 60d / Math.Max(1, enrolled):F2}/enrolled unit-second) · skipped {bypassed:N0} · " +
                $"detection {b.Detection - a.Detection:N0} · local {b.Local - a.Local:N0} · pursuit {b.Pursuit - a.Pursuit:N0} · " +
                $"safety overrides {b.Interruptions - a.Interruptions:N0} · distant movement reuses {b.MovementReuses - a.MovementReuses:N0}");
            long wakes = b.Lifecycle - a.Lifecycle + b.Command - a.Command + b.Filter - a.Filter +
                b.Displacement - a.Displacement + b.Objective - a.Objective;
            if (wakes > 0)
                report.AppendLine($"    Ground wake decisions · lifecycle {b.Lifecycle - a.Lifecycle:N0} · orders {b.Command - a.Command:N0} · " +
                    $"filters {b.Filter - a.Filter:N0} · displacement {b.Displacement - a.Displacement:N0} · objectives {b.Objective - a.Objective:N0}");
            if (entry.Domain != UnitDomain.Ground) continue;
            time += b.SchedulerTicks - a.SchedulerTicks;
            samples += b.SchedulerSamples - a.SchedulerSamples;
            gates += decisions + bypassed;
        }
        if (samples != 0)
            report.AppendLine($"  Ground scheduling gate {Ms(time) * gates / samples / Math.Max(1, steps):F3} estimated ms/tick ({samples:N0} samples)");
        return report.ToString().TrimEnd();
    }
}
