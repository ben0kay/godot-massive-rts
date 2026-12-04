// Reports the selected production separation backend and adds its timings to Shift+F6 captures.
using System;
using System.Text;

namespace MassiveRts;

public partial class BenchmarkArena
{
    private readonly record struct SeparationCaptureSettings(SeparationBackend Backend, int Workers,
        SeparationMode Mode, bool StrongEnemy, bool Weighted, bool Allied, bool Sidestep, bool Hold,
        float HardOverlap, int Budget, float Gap, float Cap, AlliedYieldSettings Yield, string WalkerPassOver);

    private SeparationCaptureSettings ReadSeparationCaptureSettings() => new(
        panel.RequestedSeparationBackend, panel.RequestedSeparationWorkers, panel.Separation,
        panel.StrongEnemySeparation, panel.WeightedSeparation, panel.AlliedYield, panel.MeleeSidestep,
        panel.MeleeHold, panel.HardOverlap, Config.SeparationNeighbourBudget, Config.SeparationGap,
        separationPushPerStep, alliedYieldSettings, DescribeWalkerPassOver());

    private static void RecordSeparationPass(BattleRecording capture, SeparationSystem solver)
    {
        ref var total = ref capture.SeparationProfile;
        var pass = solver.LastPass;
        total.Grid += pass.Grid;
        total.Partition += pass.Partition;
        total.Clear += pass.Clear;
        total.Scan += pass.Scan;
        total.Dispatch += pass.Dispatch;
        total.Join += pass.Join;
        total.Reduction += pass.Reduction;
        total.Apply += pass.Apply;
        total.Serial += pass.Serial;
        total.Parallel += pass.Parallel;
        total.Effective = Math.Max(total.Effective, pass.Effective);
        total.PeakImbalance = Math.Max(total.PeakImbalance, pass.PeakImbalance);
        for (int i = 0; i < pass.Effective; i++) total.Candidates[i] += pass.Candidates[i];
        capture.SeparationPenetration += solver.ProfilePenetrationSum;
        capture.SeparationMaxPenetration = Math.Max(capture.SeparationMaxPenetration, solver.MaxPenetration);
        capture.SeparationYieldSkipped += solver.YieldSkipped;
        capture.SeparationYieldPushed += solver.YieldPushed;
        capture.SeparationExitCapped += solver.ExitCapped;
        capture.SeparationFailure ??= solver.ParallelFailure;
        if (pass.Effective != 0)
        {
            capture.UsedOriginalSeparation |= solver.ActiveBackend == SeparationBackend.Original;
            capture.UsedA3Separation |= solver.ActiveBackend == SeparationBackend.ParallelA3 || pass.Parallel > 0;
        }
    }

    private void CheckSeparationCaptureConfiguration(BattleRecording capture) =>
        capture.SeparationChanged |= capture.SeparationSettings != ReadSeparationCaptureSettings();

    private string DescribeWalkerPassOver()
    {
        if (units?.WalkerPassOverRequested != true) return "Off";
        if (panel.Separation != SeparationMode.Normal) return "Inactive (requires Normal separation)";
        return units.Catalog.HasCrowdPassOverPairs ? "On" : "Inactive (no authored pairs)";
    }

    private void UpdateSeparationBackendOverlay(bool separating)
    {
        var requested = panel.RequestedSeparationBackend;
        int workers = panel.RequestedSeparationWorkers;
        string selected = $"Requested {BenchmarkPanel.BackendName(requested)} · workers {BenchmarkPanel.WorkerName(workers)}";
        if (IsEditorClashTest)
            selected += $"\nWalker pass-over: {DescribeWalkerPassOver()} · next battle {(panel.RequestedWalkerPassOver ? "On" : "Off")}";
        if (!panel.UsesNormalPairs)
        {
            panel.SetSeparationBackendStatus($"{selected}\nActive: {panel.Separation} · normal pair solver inactive");
            return;
        }
        if (!separating || separation == null || !separation.MatchesRequest(requested, workers))
        {
            string previous = separation == null ? "none" : BenchmarkPanel.BackendName(separation.ActiveBackend);
            panel.SetSeparationBackendStatus($"{selected}\nLast backend: {previous} · applies on next eligible simulation tick");
            return;
        }
        int effective = separation.LastPass.Effective;
        string path = effective > 1 ? "parallel" : effective == 1 ? "serial" : "no eligible pairs";
        string failure = separation.ParallelFailure == null ? "" : $"\nWorker failure · fell back to Original: {separation.ParallelFailure}";
        panel.SetSeparationBackendStatus($"{selected}\nActive {BenchmarkPanel.BackendName(separation.ActiveBackend)} · {effective} effective ({path}){failure}");
    }

    private static string DescribeSeparationCapture(BattleRecording capture, double ticks, double totalMs)
    {
        var settings = capture.SeparationSettings;
        var p = capture.SeparationProfile;
        bool normal = p.Serial + p.Parallel != 0;
        var actualPaths = new System.Collections.Generic.List<string>(3);
        if (capture.UsedHardSeparation) actualPaths.Add("Hard");
        if (capture.UsedOriginalSeparation) actualPaths.Add("Original");
        if (capture.UsedA3Separation) actualPaths.Add("SEP-A.3");
        string actual = actualPaths.Count == 0 ? "inactive" : string.Join(" / ", actualPaths);
        var report = new StringBuilder();
        report.AppendLine($"Separation · mode {settings.Mode} · requested {BenchmarkPanel.BackendName(settings.Backend)} · actual {actual}");
        report.AppendLine($"Walker pass-over {settings.WalkerPassOver}");
        if (capture.SeparationChanged) report.AppendLine("Separation settings changed during recording. This capture is unsuitable for controlled A/B.");
        if (capture.SeparationFailure != null)
            report.AppendLine($"Separation worker failure · Original fallback · unsuitable for controlled A/B: {capture.SeparationFailure}");
        report.AppendLine($"Separation elapsed {totalMs / ticks:F3} ms/tick · workers {BenchmarkPanel.WorkerName(settings.Workers)} configured / {p.Effective} peak effective · serial/parallel passes {p.Serial:N0}/{p.Parallel:N0}");
        report.AppendLine($"Normal solver · 1 pass per tick · budget {settings.Budget} · gap {settings.Gap:F3} · cap {settings.Cap:F3} · hard overlap {settings.HardOverlap:P0}");
        report.AppendLine($"Strong enemy {settings.StrongEnemy} · weighted {settings.Weighted} · allied yield {settings.Allied} {settings.Yield} · sidestep {settings.Sidestep} · hold {settings.Hold}");
        if (!normal) return report.ToString().TrimEnd();
        report.AppendLine($"Nested ms/tick · grid {p.Grid / ticks:F3} · partition {p.Partition / ticks:F3} · clear {p.Clear / ticks:F3} · scan {p.Scan / ticks:F3} · reduce {p.Reduction / ticks:F3} · apply/clearance {p.Apply / ticks:F3}");
        report.AppendLine($"Within scan ms/tick · dispatch {p.Dispatch / ticks:F3} · join {p.Join / ticks:F3} · peak candidate imbalance {p.PeakImbalance:F2}×");
        report.Append("Candidates per lane (first is simulation thread): ");
        for (int i = 0; i < p.Effective; i++)
        {
            if (i > 0) report.Append(" / ");
            report.Append(p.Candidates[i].ToString("N0"));
        }
        report.AppendLine();
        report.AppendLine($"Candidates {capture.Details.SeparationCandidates:N0} · budget hits {capture.Details.SeparationCaps:N0} · overlaps {capture.Details.SeparationPairs:N0} · penetration mean/max {capture.SeparationPenetration / Math.Max(1, capture.Details.SeparationPairs):F3}/{capture.SeparationMaxPenetration:F3}");
        report.AppendLine($"Normal contacts per soldier/pass {2.0 * capture.Details.SeparationPairs / Math.Max(1, capture.Details.SoldierPasses):F3}");
        report.Append($"Yield skipped / pushed / exit capped {capture.SeparationYieldSkipped:N0} / {capture.SeparationYieldPushed:N0} / {capture.SeparationExitCapped:N0}");
        return report.ToString();
    }
}
