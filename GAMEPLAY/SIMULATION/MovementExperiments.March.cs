// Owns bounded direct march legs and capture counters for the MARCH1 experiment.
using Godot;

namespace MassiveRts;

internal sealed partial class MovementExperiments
{
    internal readonly record struct MarchLeg(Vector2 Heading, int Target, int Expires, int LastTick)
    {
        internal const int MaxTicks = 12;
        internal const int PayloadBytes = 5 * sizeof(int);
    }

    internal record struct MarchCounts(long Visits, long Candidates, long Steps, long Issues, long Expired,
        long Interrupted, long Clipped, long Recovery, long SurfaceExits, long BarricadeExits);

    private MarchLeg[] marchLegs;
    private ObstacleNavigation marchRouter;
    private ObstacleField marchSource;
    private int marchValidFrom;
    private MarchCounts marchCounts;

    internal bool UseMarch => Active.Backend == MovementBackend.March1;

    internal MarchLeg[] MarchLegs(int capacity, ObstacleNavigation router, ObstacleField source, out int validFrom)
    {
        if (marchRouter != router || marchSource != source)
        {
            marchRouter = router;
            marchSource = source;
            marchValidFrom = CruiseTick;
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

    internal void RecordMarchStep(bool clipped, bool recovery, bool barricade = false)
    {
        if (!collecting) return;
        marchCounts.Steps++;
        if (clipped) marchCounts.Clipped++;
        if (recovery) marchCounts.Recovery++;
        if (barricade) marchCounts.BarricadeExits++;
    }

    private static string DescribeMarch(Snapshot start, Snapshot end, long steps)
    {
        var a = start.March;
        var b = end.March;
        long visits = b.Visits - a.Visits;
        long executed = b.Steps - a.Steps;
        return $"  MARCH1 Circle visits {visits:N0} · initial candidates {b.Candidates - a.Candidates:N0} · executed {executed:N0} " +
            $"({executed / (double)System.Math.Max(1, visits):P1}) · legs issued {b.Issues - a.Issues:N0}\n" +
            $"  Expired {b.Expired - a.Expired:N0} · interrupted before execution {b.Interrupted - a.Interrupted:N0} · " +
            $"of which surface speed {b.SurfaceExits - a.SurfaceExits:N0} · " +
            $"clipped {b.Clipped - a.Clipped:N0} · recovery {b.Recovery - a.Recovery:N0} · " +
            $"barricade {b.BarricadeExits - a.BarricadeExits:N0} · leg payload {end.MarchBytes:N0} bytes\n" +
            DescribeConsumer(Consumer.March, start.MarchClearance, end.MarchClearance, steps);
    }
}
