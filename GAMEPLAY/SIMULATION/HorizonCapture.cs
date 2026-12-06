// Aggregates CRUISE2 exit, lifetime and renewal observations inside an active F6/F7 capture.
using System;
using System.Text;

namespace MassiveRts;

internal sealed class HorizonCapture(int capacity)
{
    internal enum ExitReason
    {
        Scheduled, SoldierEndpoint, TargetEndpoint, TargetReplaced, TargetDead, Detection,
        Engagement, Intent, OrderOrHold, FieldOrProfile, Progress, Sidestep, Clip, Route,
        Lifecycle, MissedVisit, Unknown, Count
    }

    private const int LifetimeBuckets = 6;
    private const int TickBuckets = 1024;
    private const double TickBucketMs = 0.1;
    private readonly long[,] exits = new long[2, (int)ExitReason.Count];
    private readonly long[,] permitted = new long[2, LifetimeBuckets];
    private readonly long[,] completed = new long[4, LifetimeBuckets];
    private readonly int[] lastClosed = new int[capacity];
    private readonly bool[] seen = new bool[capacity];
    private readonly long[] tickTimes = new long[TickBuckets];
    private readonly long[,] issues = new long[2, 2];
    private readonly long[,] geometry = new long[2, 2];
    private readonly long[,] geometryMeasured = new long[2, 2];
    private int issuesThisTick, renewalsThisTick, peakIssues, peakRenewals, issuesAtWorstTick;
    private double peakIssueTickMs, worstTickMs;
    private long tickCount;

    private static int Bucket(int ticks) =>
        ticks <= 1 ? 0 : ticks < 4 ? 1 : ticks < 8 ? 2 : ticks < 16 ? 3 : ticks < 30 ? 4 : 5;

    internal void Issue(int id, bool waypoint, int permit, long corridorCalls)
    {
        int kind = waypoint ? 1 : 0, renewal = seen[id] ? 1 : 0;
        issues[kind, renewal]++;
        if (corridorCalls >= 0)
        {
            geometryMeasured[kind, renewal]++;
            geometry[kind, renewal] += corridorCalls;
        }
        seen[id] = true;
        lastClosed[id] = 0;
        permitted[kind, Bucket(permit)]++;
        issuesThisTick++;
        renewalsThisTick += renewal;
    }

    internal void Exit(int id, int issued, int tick, bool waypoint, ExitReason reason)
    {
        int token = issued + 1;
        if (lastClosed[id] == token) return;
        lastClosed[id] = token;
        seen[id] = true;
        int kind = waypoint ? 1 : 0;
        exits[kind, (int)reason]++;
        completed[kind * 2 + (reason == ExitReason.Scheduled ? 0 : 1), Bucket(tick - issued)]++;
    }

    internal bool WasClosed(int id, int issued) => lastClosed[id] == issued + 1;

    internal void Tick(double ms)
    {
        tickTimes[Math.Clamp((int)(ms / TickBucketMs), 0, TickBuckets - 1)]++;
        tickCount++;
        if (ms > worstTickMs)
        {
            worstTickMs = ms;
            issuesAtWorstTick = issuesThisTick;
        }
        if (issuesThisTick > peakIssues)
        {
            peakIssues = issuesThisTick;
            peakIssueTickMs = ms;
        }
        peakRenewals = Math.Max(peakRenewals, renewalsThisTick);
        issuesThisTick = renewalsThisTick = 0;
    }

    private string Percentile(double p)
    {
        if (tickCount == 0) return "n/a";
        long rank = (long)Math.Ceiling(tickCount * p);
        for (int i = 0; i < tickTimes.Length; i++)
        {
            rank -= tickTimes[i];
            if (rank <= 0)
                return i == TickBuckets - 1 ? $"≥{i * TickBucketMs:F1}" : $"<{(i + 1) * TickBucketMs:F1}";
        }
        return "n/a";
    }

    internal string Describe(int direct, int waypoint)
    {
        var text = new StringBuilder("HORIZON0 · CRUISE2 guidance and tick cost\n");
        text.AppendLine($"Tick CPU p50 {Percentile(.50)} · p95 {Percentile(.95)} · p99 {Percentile(.99)} · max {worstTickMs:F3} ms (0.1 ms buckets)");
        text.AppendLine($"Peak starts/renewals per tick {peakIssues:N0} (tick {peakIssueTickMs:F3} ms) · subsequent issues peak {peakRenewals:N0} · starts/renewals on slowest tick {issuesAtWorstTick:N0}");
        text.AppendLine($"Active at capture end (retained after last movement visit) · direct {direct:N0} · waypoint {waypoint:N0}");
        text.AppendLine("Lifetime buckets (ticks): 0–1 / 2–3 / 4–7 / 8–15 / 16–29 / 30+.");
        for (int kind = 0; kind < 2; kind++)
        {
            text.AppendLine($"{(kind == 0 ? "Direct" : "Waypoint")} · legacy usable margin 0.5: {issues[kind, 0] + issues[kind, 1]:N0} issues");
            text.AppendLine($"  Permitted {Row(permitted, kind)} · scheduled {Row(completed, kind * 2)} · premature {Row(completed, kind * 2 + 1)}");
            for (int renewal = 0; renewal < 2; renewal++)
                text.AppendLine($"  {(renewal == 0 ? "First observed issue" : "Subsequent issue")} {issues[kind, renewal]:N0} · corridor geometry in issuing Steer {geometry[kind, renewal]:N0} across {geometryMeasured[kind, renewal]:N0} deep-observed issues");
            text.Append("  Exits:");
            for (int reason = 0; reason < (int)ExitReason.Count; reason++)
                if (exits[kind, reason] != 0) text.Append($" {(ExitReason)reason} {exits[kind, reason]:N0};");
            text.AppendLine();
        }
        text.Append("Issues and exits can straddle capture boundaries. Issuing Steer counts include failed subqueries and reuse can issue with zero new geometry. Endpoint failures identify the failing guard, not the displacement writer.");
        return text.ToString();
    }

    private static string Row(long[,] buckets, int row) =>
        $"{buckets[row, 0]:N0}/{buckets[row, 1]:N0}/{buckets[row, 2]:N0}/{buckets[row, 3]:N0}/{buckets[row, 4]:N0}/{buckets[row, 5]:N0}";
}
