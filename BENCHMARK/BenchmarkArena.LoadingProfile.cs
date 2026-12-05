using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using Godot;

namespace MassiveRts;

public partial class BenchmarkArena
{
    private BattleLoadingProfile loadingProfile, lastLoadingProfile;
    private int loadingAttempt;

    private sealed class BattleLoadingProfile(long accepted, string context, int types)
    {
        internal readonly int[,] Deployed = new int[Factions.Count, types], Reserve = new int[Factions.Count, types];
        internal readonly Dictionary<string, (long Ticks, int Calls, long Max)> Phases = new();
        internal ObstacleNavigation.StartupProfile[] Navigation;
        internal ObstacleNavigation.MovementFieldSummary? ObstacleSummary;
        internal string PaintSummary, State, PreparationSummary;
        internal long Work, Wait, LargestSlice, End, AllocatedBytes;
        internal int Frames;
        private long previousEnd = accepted;
        private long sliceStart;
        private readonly long initialAllocations = GC.GetAllocatedBytesForCurrentThread();

        internal void BeginFrame()
        {
            Wait += Stopwatch.GetTimestamp() - previousEnd;
            Frames++;
        }

        internal void EndFrame() => previousEnd = Stopwatch.GetTimestamp();

        internal void BeginSlice(long start = 0) => sliceStart = start == 0 ? Stopwatch.GetTimestamp() : start;

        internal void EndSlice()
        {
            if (sliceStart == 0) return;
            long elapsed = Stopwatch.GetTimestamp() - sliceStart;
            Work += elapsed;
            LargestSlice = Math.Max(LargestSlice, elapsed);
            sliceStart = 0;
        }

        internal void Add(string phase, long elapsed)
        {
            var row = Phases.GetValueOrDefault(phase);
            Phases[phase] = (row.Ticks + elapsed, row.Calls + 1, Math.Max(row.Max, elapsed));
        }

        internal void Finish(string state)
        {
            EndSlice();
            End = Stopwatch.GetTimestamp() - accepted;
            AllocatedBytes = GC.GetAllocatedBytesForCurrentThread() - initialAllocations;
            State = state;
        }

        internal string Format(RuntimeUnitCatalog catalog)
        {
            static double Ms(long ticks) => ticks * 1000d / Stopwatch.Frequency;
            var report = new StringBuilder("PERF-BATTLE-LOAD1\n");
            report.AppendLine(context);
            report.AppendLine($"{State} · Fight-to-end {Ms(End):F3} ms · measured slices {Ms(Work):F3} ms · loading frames {Frames}");
            report.AppendLine($"Between processing frames {Ms(Wait):F3} ms · unattributed elapsed {Ms(Math.Max(0, End - Work - Wait)):F3} ms · largest slice {Ms(LargestSlice):F3} ms");
            report.AppendLine($"Calling-thread managed allocations during interval {AllocatedBytes:N0} B (includes diagnostics and other frame work)");
            report.AppendLine("\nPreparation phases by total elapsed · total / calls / largest call");
            foreach (var (phase, row) in Phases.OrderByDescending(pair => pair.Value.Ticks))
                report.AppendLine($"{phase} · {Ms(row.Ticks):F3} ms / {row.Calls:N0} / {Ms(row.Max):F3} ms");
            if (Phases.Count > 0)
            {
                var largest = Phases.MaxBy(pair => pair.Value.Max);
                report.AppendLine($"Largest named operation · {largest.Key} · {Ms(largest.Value.Max):F3} ms (includes pre-acceptance rows)");
            }

            report.AppendLine("\nGround army by faction · deployed / known reserve");
            for (byte faction = 0; faction < Factions.Count; faction++)
            for (int type = 0; type < catalog.Count; type++)
                if (Deployed[faction, type] != 0 || Reserve[faction, type] != 0)
                    report.AppendLine($"{Factions.Name(faction)} · {catalog[type].Name} · {Deployed[faction, type]:N0} / {Reserve[faction, type]:N0}");

            report.AppendLine("\nCatalogue routing profiles · type, tier, slope, footprint, effective movement field and graph");
            double unusedGraphMs = 0;
            long unusedMatrixBytes = 0;
            int unusedGraphs = 0;
            for (int type = 0; type < catalog.Count; type++)
            {
                int deployed = 0, reserve = 0;
                for (int faction = 0; faction < Factions.Count; faction++)
                {
                    deployed += Deployed[faction, type];
                    reserve += Reserve[faction, type];
                }
                ref readonly var unit = ref catalog[type];
                string demand = deployed > 0 ? "deployed" : reserve > 0 ? "reserve only" : "unused";
                report.Append($"{unit.Name} ({unit.Id}) · {demand} {deployed:N0}/{reserve:N0} · tier {unit.SizeTier:0.##} · slope {unit.MaximumSlopeDegrees:0.##}° · radius {unit.Footprint:0.###}");
                if (Navigation is { } nav)
                {
                    var row = nav[type];
                    report.Append($" · field #{row.FieldId} · BVH nodes/leaves {row.Nodes:N0}/{row.Rectangles:N0} · ");
                    if (row.GraphMs is double ms)
                    {
                        report.Append($"eager {ms:F3} ms · {row.Candidates:N0} candidates · {row.PairChecks:N0} edge checks · {row.MatrixBytes:N0} B matrix payload");
                        if (demand == "unused")
                        {
                            unusedGraphMs += ms;
                            unusedMatrixBytes += row.MatrixBytes;
                            unusedGraphs++;
                        }
                    }
                    else report.Append(State == "Completed" ? "deferred until requested" : "graph unavailable at failure");
                }
                else report.Append(" · router snapshot unavailable");
                report.AppendLine();
            }
            var slowest = (Navigation ?? Array.Empty<ObstacleNavigation.StartupProfile>())
                .Select((row, type) => (row, type)).Where(entry => entry.row.GraphMs.HasValue)
                .OrderByDescending(entry => entry.row.GraphMs).Take(3);
            foreach (var (row, type) in slowest)
                report.AppendLine($"Slow graph · {catalog[type].Name} · {row.GraphMs:F3} ms");
            report.AppendLine($"Unused eager graphs · {unusedGraphs:N0} · {unusedGraphMs:F3} ms · {unusedMatrixBytes:N0} B matrix payload");

            report.AppendLine();
            report.AppendLine(PreparationSummary ?? "Experimental navigation preparation · requested OFF · effective OFF");
            report.AppendLine("\nObstacle complexity at preparation end");
            report.AppendLine(PaintSummary ?? "Authored terrain paint counters unavailable.");
            report.AppendLine(ObstacleSummary?.Format() ?? "Movement field summary unavailable.");
            report.AppendLine("\nMeasurement limits");
            report.AppendLine("Stopwatch measures elapsed execution, including blocking, scheduling and GC. Phase rows describe slice contents and graph constructor timing is nested in graph slices. Do not add them to slice totals.");
            report.AppendLine("Between-frame time includes engine work, rendering and scheduling. Unattributed time includes in-frame work outside the measured slices. Pre-acceptance rows are outside Fight-to-end.");
            report.AppendLine("Heightfield creation, paint/slope compilation, scenery and shared materials may already exist from map/preview setup. BVH construction and permission filtering are included in field/router work; independent subphase times and native allocations are unavailable.");
            report.AppendLine("Equal field IDs show reuse of the same filtered geometry. Tier rules govern tagged blockers such as dense forest and wrecks. The active slope profile selects natural slope blockers, and footprint affects clearance and bridge passage. Graphs are per catalogue type and matrix payload excludes scratch arrays and object overhead. The snapshot counts compiled rectangles for provenance without scanning terrain cells. Attempt number does not establish cache temperature.");
            return report.ToString().TrimEnd();
        }
    }

    private long LoadingStamp() => loadingProfile == null ? 0 : Stopwatch.GetTimestamp();

    private void LoadingPhase(string name, long start)
    {
        if (start != 0) loadingProfile?.Add(name, Stopwatch.GetTimestamp() - start);
    }

    private void FinishLoadingProfile(string state, bool captureNavigation = false)
    {
        if (loadingProfile is not { } profile) return;
        if (captureNavigation)
        {
            long phase = LoadingStamp();
            profile.Navigation = navigation?.ReadStartupProfiles();
            profile.ObstacleSummary = ObstacleNavigation.ReadMovementField(obstacles);
            profile.PaintSummary = autoBattlerPaint?.NavigationPaintReport;
            LoadingPhase("Startup diagnostic snapshot", phase);
        }
        profile.PreparationSummary = navigationPreparation?.Describe();
        profile.Finish(state);
        loadingProfile = null;
        lastLoadingProfile = profile;
    }

    private void CopyLastBattleLoadingReport()
    {
        if (lastLoadingProfile == null)
        {
            ReportBattleLoadingError("No battle loading report is available for this attempt.");
            return;
        }
        DisplayServer.ClipboardSet(lastLoadingProfile.Format(catalog));
        ShowCaptureToolbarFeedback("Loading report copied.");
        ReportBattleLoadingError("Battle loading report copied.");
    }
}
