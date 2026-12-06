// Owns bounded direct march legs and capture counters for the MARCH1 experiment.
using System.Runtime.CompilerServices;
using Godot;

namespace MassiveRts;

internal sealed partial class MovementExperiments
{
    internal readonly record struct MarchLeg(Vector2 Heading, int Target, int Expires, int LastTick,
        Vector2 Objective = default, bool Navigating = false, bool Active = false, int EnemyUntil = 0, int EnemyRevision = 0, byte EnemyTier = 0)
    {
        internal const int MaxTicks = 12;
        internal const int BrainTicks = 30;
    }

    internal record struct MarchCounts(long Visits, long Candidates, long Steps, long Issues, long Expired,
        long Interrupted, long Clipped, long Recovery, long SurfaceExits, long BarricadeExits, long BrainNav, long BrainDecisions, long BrainDetection,
        long BrainLocal, long BrainPursuit, long BrainCombatRejections);

    private MarchLeg[] marchLegs;
    private ObstacleNavigation marchRouter;
    private ObstacleField marchSource;
    private int marchValidFrom;
    private MarchCounts marchCounts;

    internal bool UseBrain => Active.Backend == MovementBackend.Brain1 || UseUniversalBrain;
    internal bool UseMarch => Active.Backend == MovementBackend.March1 || UseBrain;
    internal int MarchBytes => (marchLegs?.Length ?? 0) * Unsafe.SizeOf<MarchLeg>();

    internal void InterruptBrain(int id, BrainWake reason = BrainWake.Lifecycle)
    {
        if (marchLegs != null) marchLegs[id] = default;
        if (UseUniversalBrain && (reason is BrainWake.Lifecycle or BrainWake.Displacement)) nearbyRevision++;
        InvalidateBrainDecision(id, reason);
    }

    internal bool TryBrainDeadline(int id, out int expiry)
    {
        ref readonly var leg = ref marchLegs[id];
        expiry = leg.Expires;
        return leg.Active && leg.LastTick == CruiseTick - 1 && leg.LastTick >= marchValidFrom;
    }

    internal bool BrainExecuted(int id)
    {
        ref readonly var leg = ref marchLegs[id];
        return leg.Active && leg.LastTick == CruiseTick;
    }

    internal void RecordBrainAcquisition(bool detection)
    {
        if (!collecting) return;
        marchCounts.BrainDecisions++;
        if (detection) marchCounts.BrainDetection++;
    }

    internal void RecordBrainSearch(bool pursuit)
    {
        if (!collecting) return;
        if (pursuit) marchCounts.BrainPursuit++;
        else marchCounts.BrainLocal++;
    }

    internal void RecordBrainCombatRejection()
    {
        if (collecting) marchCounts.BrainCombatRejections++;
    }

    internal MarchLeg[] MarchLegs(int capacity, ObstacleNavigation router, ObstacleField source, out int validFrom)
    {
        if (marchRouter != router || marchSource != source)
        {
            marchRouter = router;
            marchSource = source;
            marchValidFrom = CruiseTick;
            nearbyRevision++;
        }
        validFrom = marchValidFrom;
        return marchLegs ??= new MarchLeg[capacity];
    }

    internal void RecordMarchVisit(bool candidate)
    {
        if (!collecting) return;
        marchCounts.Visits++;
        if (candidate) marchCounts.Candidates++;
    }

    internal void RecordMarchIssue()
    {
        if (collecting) marchCounts.Issues++;
    }

    internal void RecordMarchExit(bool expired)
    {
        if (!collecting) return;
        if (expired) marchCounts.Expired++;
        else marchCounts.Interrupted++;
    }

    internal void RecordMarchSurfaceExit()
    {
        if (collecting) marchCounts.SurfaceExits++;
    }

    internal void RecordMarchStep(bool clipped, bool recovery, bool barricade = false, bool navigating = false)
    {
        if (!collecting) return;
        marchCounts.Steps++;
        if (clipped) marchCounts.Clipped++;
        if (recovery) marchCounts.Recovery++;
        if (barricade) marchCounts.BarricadeExits++;
        if (navigating) marchCounts.BrainNav++;
    }

    private static string DescribeMarch(Snapshot start, Snapshot end, long steps)
    {
        var a = start.March;
        var b = end.March;
        long visits = b.Visits - a.Visits;
        long executed = b.Steps - a.Steps;
        bool brain = start.Active.Brain || end.Active.Brain;
        long decisions = b.BrainDecisions - a.BrainDecisions;
        string brainReport = brain ?
            $"  BRAIN1 scheduled acquisitions {decisions:N0} · {decisions * 60d / System.Math.Max(1, visits):F2} per Circle visit-second · " +
            $"current-target detection {b.BrainDetection - a.BrainDetection:N0} · local searches {b.BrainLocal - a.BrainLocal:N0} · " +
            $"pursuit searches {b.BrainPursuit - a.BrainPursuit:N0} · navigating visits {b.BrainNav - a.BrainNav:N0} · " +
            $"early combat rejects {b.BrainCombatRejections - a.BrainCombatRejections:N0}\n" : "";
        return $"  {(brain ? "BRAIN1" : end.Active.UniversalBrain ? "BRAIN2 march" : "MARCH1")} Circle visits {visits:N0} · initial candidates {b.Candidates - a.Candidates:N0} · executed {executed:N0} " +
            $"({executed / (double)System.Math.Max(1, visits):P1}) · legs issued {b.Issues - a.Issues:N0}\n" +
            $"  Expired {b.Expired - a.Expired:N0} · interrupted before execution {b.Interrupted - a.Interrupted:N0} · " +
            $"of which surface speed {b.SurfaceExits - a.SurfaceExits:N0} · " +
            $"clipped {b.Clipped - a.Clipped:N0} · recovery {b.Recovery - a.Recovery:N0} · " +
            $"barricade {b.BarricadeExits - a.BarricadeExits:N0} · leg payload {end.MarchBytes:N0} bytes\n" +
            brainReport + DescribeNearby(start.Nearby, end.Nearby, steps) + DescribeConsumer(Consumer.March, start.MarchClearance, end.MarchClearance, steps);
    }
}
