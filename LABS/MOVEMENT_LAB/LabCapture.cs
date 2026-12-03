// Accumulates a bounded set of per-run lab measurements for clipboard comparison.
using System;

namespace MassiveRts.MovementLab;

internal sealed class LabCapture(string settings, LabUnits simulation, long skippedAtStart)
{
    private readonly long startTick = simulation.Ticks;
    private readonly int startAlive = simulation.Alive;
    private double wallSeconds, worstFrame, cpuMs, separationMs, penetration;
    private long frames, candidates, overlaps, budgetHits;
    private float peakPenetration;

    public void Frame(double seconds, double tickCpuMs)
    {
        wallSeconds += seconds;
        worstFrame = Math.Max(worstFrame, seconds);
        cpuMs += tickCpuMs;
        frames++;
    }

    public void Separation(LabSeparation solver, double milliseconds)
    {
        separationMs += milliseconds;
        candidates += solver.Candidates;
        overlaps += solver.Overlaps;
        budgetHits += solver.BudgetHits;
        penetration += solver.PenetrationSum;
        peakPenetration = Math.Max(peakPenetration, solver.PeakPenetration);
    }

    public string Report(LabUnits end, long skipped)
    {
        long ticks = end.Ticks - startTick;
        double seconds = Math.Max(.000001, wallSeconds);
        double divisor = Math.Max(1, ticks);
        string contacts = end.Separation == null ? "Physical separation off · pair metrics unavailable" :
            $"Separation CPU {separationMs / divisor:F3} ms/tick · {candidates:N0} candidates · {overlaps:N0} overlaps\n" +
            $"Mean / peak observed penetration {penetration / Math.Max(1, overlaps):F3} / {peakPenetration:F3} · " +
            $"{budgetHits:N0} unit passes at budget";
        return $"MOVEMENT LAB · {wallSeconds:F2} s wall time\n{settings}\n" +
            $"Active {startAlive:N0} → {end.Alive:N0}\n" +
            $"Ticks {startTick:N0} → {end.Ticks:N0} · {ticks * LabUnits.StepSeconds:F2} s simulated\n" +
            $"FPS avg {frames / seconds:F1} · worst frame {worstFrame * 1000:F2} ms\n" +
            $"SIM {ticks / seconds:F1} Hz · {skipped - skippedAtStart:N0} skipped · CPU {cpuMs / divisor:F3} ms/tick\n" +
            contacts;
    }
}
