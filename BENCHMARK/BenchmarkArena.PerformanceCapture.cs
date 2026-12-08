// Records a bounded frame-time distribution and interval CPU counters for a live battle.
using System;
using System.Collections.Generic;
using System.Text;
using Godot;

namespace MassiveRts;

public partial class BenchmarkArena
{
    private readonly record struct CaptureCosts(double Movement, double Separation, double Targeting, double Routing, double Projectiles, double Combat);
    private sealed class BattleRecording
    {
        internal const int BinsPerMs = 4;
        internal readonly int[] FrameTimes = new int[4096];
        internal readonly double[] FrameSums = new double[4096];
        internal CaptureCosts Baseline, Total;
        internal readonly DetailedRecording Details = new();
        internal DeepMovementCapture Deep;
        internal MovementExperiments.Snapshot MovementStart;
        internal DeepMovementCapture.CompositePopulation GroundStart;
        internal bool PreviousEngagementRecording;
        internal EngagementPlanner.AlternativeCounters AlternativesStart;
        internal EngagementPlanner.PartialCounters PartialStart;
        internal readonly long Started = Stamp();
        internal long PreviousFrame;
        internal long Frames, Steps, SkippedAtStart;
        internal int RequestedHz;
        internal float StepSeconds;
        internal int QueuePeak, OldestPeak;
        internal double TickMs, WorstTickMs;
        internal HorizonCapture Horizon;
        internal string StartingArmy, StartingCamera;
        internal int RouterRefreshesAtStart, ConnectivityInvalidationsAtStart;
        internal TerrainConnectivity.Counts ConnectivityStart;
        internal ObstacleNavigation.CorridorExperiment.Counts CorridorStart;
        internal SeparationCaptureSettings SeparationSettings;
        internal SeparationSystem.PassProfile SeparationProfile;
        internal bool SeparationChanged, UsedHardSeparation, UsedOriginalSeparation, UsedA3Separation;
        internal string SeparationFailure;
        internal double SeparationPenetration, WorstFrameMs;
        internal float SeparationMaxPenetration;
        internal long SeparationYieldSkipped, SeparationYieldPushed, SeparationExitCapped;
        internal (long Candidates, long Visibility, long Terrain, long Reuse, long Invalidations, long Decisions, long Deferred, long Cpu) EngagementStart;
    }

    private BattleRecording recording;
    private CanvasLayer recordingLayer;
    private Label recordingIndicator, recordingStatus;
    private int lastRecordingSecond;
    private Button standardCaptureButton, deepCaptureButton, loadingReportButton;
    private string captureToolbarFeedback;
    private long captureToolbarFeedbackUntil;

    // =========================================================
    // Pinned Test Clash controls share the existing recorder and clipboard handlers.
    private void AddPerformanceCaptureControls(VBoxContainer toolbar)
    {
        var buttons = new GridContainer { Columns = 2 };
        buttons.AddThemeConstantOverride("h_separation", 3);
        buttons.AddThemeConstantOverride("v_separation", 2);
        toolbar.AddChild(buttons);

        Button AddButton(string title, Action action, string tooltip)
        {
            var button = UIButtonFactory.Create(title, action, UIButtonStyle.Compact);
            UIButtonFactory.ApplyDeploymentCompact(button);
            button.CustomMinimumSize = new Vector2(0f, 24f);
            button.AddThemeFontSizeOverride("font_size", 11);
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            button.FocusMode = Control.FocusModeEnum.None;
            button.TooltipText = tooltip;
            buttons.AddChild(button);
            return button;
        }

        standardCaptureButton = AddButton("Record Perf", () => TogglePerformanceRecording(false),
            "Start or stop a standard performance recording. Stop copies the report. Shortcut: Shift+F6.");
        deepCaptureButton = AddButton("Record Deep", () => TogglePerformanceRecording(true),
            "Start or stop detailed movement profiling. Stop copies the report. Shortcut: Shift+F7.");
        loadingReportButton = AddButton("Copy Load", CopyLastBattleLoadingReport,
            "Copy the retained Fight preparation report, when available for this attempt.");
        AddButton("Copy Nav", CopyTerrainNavigationReport,
            "Copy current navigation and performance diagnostics. Shortcut: Shift+F4.");

        recordingStatus = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        recordingStatus.AddThemeFontSizeOverride("font_size", 11);
        toolbar.AddChild(recordingStatus);
        toolbar.VisibilityChanged += UpdateMovementRecordingStatus;
        UpdateMovementRecordingStatus();
    }

    private bool CanStartPerformanceRecording =>
        units != null && !spawning && !BattleLoading && mode != BenchmarkMode.RenderingOnly;

    private void UpdateMovementRecordingStatus()
    {
        if (recordingStatus == null || !GodotObject.IsInstanceValid(recordingStatus)) return;
        bool active = recording != null;
        bool deep = recording?.Deep != null;
        bool canStart = CanStartPerformanceRecording;
        SetButton(standardCaptureButton, active && !deep ? "Stop & Copy" : "Record Perf",
            active ? deep : !canStart);
        SetButton(deepCaptureButton, active && deep ? "Stop & Copy" : "Record Deep",
            active ? !deep : !canStart);
        bool loadingUnavailable = lastLoadingProfile == null || BattleLoading;
        if (loadingReportButton.Disabled != loadingUnavailable) loadingReportButton.Disabled = loadingUnavailable;
        if (captureToolbarFeedback != null && Stamp() >= captureToolbarFeedbackUntil)
            captureToolbarFeedback = null;
        string status = active ? RecordingText(recording, lastRecordingSecond) :
            canStart ? "Ready to record" : "Start a battle to record";
        if (captureToolbarFeedback != null) status += "\n" + captureToolbarFeedback;
        if (recordingStatus.Text != status) recordingStatus.Text = status;

        static void SetButton(Button button, string text, bool disabled)
        {
            if (button.Text != text) button.Text = text;
            if (button.Disabled != disabled) button.Disabled = disabled;
        }
    }

    private void ShowCaptureToolbarFeedback(string message)
    {
        if (recordingStatus == null || !GodotObject.IsInstanceValid(recordingStatus)) return;
        captureToolbarFeedback = message;
        captureToolbarFeedbackUntil = Stamp() + 3L * System.Diagnostics.Stopwatch.Frequency;
        UpdateMovementRecordingStatus();
    }

    private void ReleaseRecordingIndicator()
    {
        recordingLayer?.QueueFree();
        recordingLayer = null;
        recordingIndicator = null;
        UpdateMovementRecordingStatus();
    }

    private CaptureCosts ReadCaptureCosts() => new(movementMs, separationMs, targetingMs, routeBuildMs, projectileMs, combatMs);

    private string CaptureCamera() =>
        $"zoom {camera.Size:F1} · {(camera.StrategicIcons ? "strategic icons" : camera.StrategicOverhead ? "overhead 3D" : "3D")} · speed {BattleSpeed:F2}×";

    private string CaptureArmy()
    {
        var counts = new Dictionary<(byte Faction, string Type), int>();
        for (int id = 0; id < units.Count; id++)
        {
            if (units.Health[id] <= 0f) continue;
            var key = (units.Faction[id], catalog[units.Type[id]].Name);
            counts[key] = counts.GetValueOrDefault(key) + 1;
        }
        airSquadron?.AddPerformanceComposition(counts);
        var result = new StringBuilder();
        for (byte faction = 0; faction < Factions.Count; faction++)
        {
            int total = 0;
            var line = new StringBuilder();
            foreach (var (key, count) in counts)
            {
                if (key.Faction != faction) continue;
                if (line.Length != 0) line.Append(", ");
                line.Append(key.Type).Append(' ').Append(count);
                total += count;
            }
            result.AppendLine($"{Factions.Name(faction)} {total:N0} · {(total == 0 ? "empty" : line.ToString())}");
        }
        return result.ToString().TrimEnd();
    }

    private void TogglePerformanceRecording(bool deep)
    {
        if (recording != null)
        {
            if ((recording.Deep != null) == deep) StopPerformanceRecording();
            else panel.Status.Text = "Stop the active capture first.";
            return;
        }
        if (!CanStartPerformanceRecording)
        {
            panel.Status.Text = "Start a battle before recording performance.";
            return;
        }

        captureToolbarFeedback = null;
        var startArmy = CaptureArmy();
        recording = new BattleRecording
        {
            Baseline = ReadCaptureCosts(), StartingArmy = startArmy,
            RequestedHz = RequestedSimulationHz, StepSeconds = Config.TickSeconds,
            RouterRefreshesAtStart = routerRefreshCount,
            ConnectivityStart = navigation?.Connectivity?.Read() ?? retiredConnectivity,
            CorridorStart = navigation?.CorridorCertificates?.Read() ?? retiredCorridors,
            ConnectivityInvalidationsAtStart = connectivityInvalidations,
            StartingCamera = CaptureCamera(), SkippedAtStart = skippedSteps,
            SeparationSettings = ReadSeparationCaptureSettings(),
            EngagementStart = units.Engagement?.CaptureCounters() ?? default,
            Deep = deep ? new DeepMovementCapture() : null,
            Horizon = new HorizonCapture(units.Position.Length),
            MovementStart = movementExperiments?.Read() ?? default,
            GroundStart = deep ? new DeepMovementCapture.CompositePopulation(units) : null,
            PreviousEngagementRecording = units.Engagement?.Recording == true,
            AlternativesStart = units.Engagement?.CaptureAlternatives() ?? default,
            PartialStart = units.Engagement?.CapturePartial() ?? default
        };
        recording.PreviousFrame = recording.Started;
        StartDetailedCapture(recording.Details);
        if (units.Engagement != null) units.Engagement.Recording = true;
        recordingLayer = new CanvasLayer { Layer = 25 };
        AddChild(recordingLayer);
        recordingIndicator = new Label { Text = RecordingText(recording, 0), Position = new Vector2(12, 12),
            MouseFilter = Control.MouseFilterEnum.Ignore };
        recordingIndicator.AddThemeColorOverride("font_color", new Color(1f, .45f, .42f));
        recordingLayer.AddChild(recordingIndicator);
        lastRecordingSecond = 0;
        UpdateMovementRecordingStatus();
        SampleCaptureQueue();
    }

    private static string RecordingText(BattleRecording capture, int seconds) =>
        $"● REC {(capture.Deep == null ? "Performance" : "Deep Profile")}  {seconds / 60:D2}:{seconds % 60:D2}";

    private void SampleCaptureFrame()
    {
        if (recording is not { } capture) return;
        long now = Stamp();
        int seconds = (int)((now - capture.Started) / System.Diagnostics.Stopwatch.Frequency);
        if (seconds != lastRecordingSecond)
        {
            lastRecordingSecond = seconds;
            recordingIndicator.Text = RecordingText(capture, seconds);
            if (recordingStatus?.IsVisibleInTree() == true) UpdateMovementRecordingStatus();
        }
        double ms = (now - capture.PreviousFrame) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        capture.PreviousFrame = now;
        int bin = (int)Math.Min(capture.FrameTimes.Length - 1, ms * BattleRecording.BinsPerMs);
        capture.Frames++;
        capture.WorstFrameMs = Math.Max(capture.WorstFrameMs, ms);
        capture.FrameTimes[bin]++;
        capture.FrameSums[bin] += ms;
        SampleCaptureQueue();
    }

    private void SampleCaptureQueue()
    {
        if (recording is not { } capture || navigation == null) return;
        capture.QueuePeak = Math.Max(capture.QueuePeak, navigation.QueueDepth);
        capture.OldestPeak = Math.Max(capture.OldestPeak, navigation.OldestPendingUpdates);
    }

    private void AccumulateCaptureCosts()
    {
        if (recording is not { } capture) return;
        var end = ReadCaptureCosts();
        var start = capture.Baseline;
        var total = capture.Total;
        capture.Total = new(total.Movement + end.Movement - start.Movement,
            total.Separation + end.Separation - start.Separation, total.Targeting + end.Targeting - start.Targeting,
            total.Routing + end.Routing - start.Routing, total.Projectiles + end.Projectiles - start.Projectiles,
            total.Combat + end.Combat - start.Combat);
        capture.Baseline = default;
    }

    private void StopPerformanceRecording()
    {
        if (recording is not { } capture) return;
        CheckSeparationCaptureConfiguration(capture);
        double elapsed = Elapsed(capture.Started) / 1000.0;
        AccumulateCaptureCosts();
        SampleCaptureQueue();
        AccumulateDetailedCapture();
        EndDetailedCapture(capture.Details);
        recording = null;
        ReleaseRecordingIndicator();

        var end = units.Engagement?.CaptureCounters() ?? default;
        if (units.Engagement != null) units.Engagement.Recording = capture.PreviousEngagementRecording;
        var start = capture.EngagementStart;
        long tail = (long)Math.Ceiling(capture.Frames * .01);
        long left = tail;
        double tailMs = 0;
        for (int bin = capture.FrameTimes.Length - 1; bin >= 0 && left > 0; bin--)
        {
            int count = capture.FrameTimes[bin];
            if (count == 0) continue;
            long take = Math.Min(left, count);
            tailMs += capture.FrameSums[bin] * take / count;
            left -= take;
        }
        string lowFps = tailMs > 0 ? $"{tail * 1000.0 / tailMs:F1}" : "n/a";
        var costs = capture.Total;
        double frameCount = Math.Max(1, capture.Frames);
        double tickCount = Math.Max(1, capture.Steps);
        double simulatedSeconds = capture.Steps * (double)capture.StepSeconds;
        double simDivisor = Math.Max(.001, simulatedSeconds);
        double wallDivisor = Math.Max(.001, elapsed);
        string report = $"{(capture.Deep == null ? "PERF-CAPTURE2" : "PERF-MOVEMENT-DEEP1")} · {elapsed:F2} s · map {BattleBoundary * 2:F0} · seed {battleSeed}\n" +
            $"Start army\n{capture.StartingArmy}\nEnd army\n{CaptureArmy()}\n" +
            $"Start camera · {capture.StartingCamera}\nEnd camera · {CaptureCamera()}\n" +
            $"Average FPS {capture.Frames / Math.Max(.001, elapsed):F1} · 1% low FPS {lowFps} · worst frame {capture.WorstFrameMs:F2} ms · frames {capture.Frames:N0}\n" +
            $"Simulation {capture.Steps / wallDivisor:F1} Hz achieved · requested {capture.RequestedHz} → {RequestedSimulationHz} Hz · effective {1 / capture.StepSeconds:F0} Hz · " +
            $"{capture.Steps:N0} steps · {skippedSteps - capture.SkippedAtStart:N0} skipped · {simulatedSeconds:F2} simulated seconds\n" +
            $"Tick CPU average {capture.TickMs / tickCount:F3} ms · worst {capture.WorstTickMs:F3} ms\n" +
            $"CPU ms/frame · movement (includes steering) {costs.Movement / frameCount:F3} · separation {costs.Separation / frameCount:F3} · " +
            $"targeting {costs.Targeting / frameCount:F3} · navigation route builds {costs.Routing / frameCount:F3} · combat {costs.Combat / frameCount:F3} · projectiles {costs.Projectiles / frameCount:F3}\n" +
            $"CPU ms/simulated second · simulation ticks {capture.TickMs / simDivisor:F3} · ticks + route builds {(capture.TickMs + costs.Routing) / simDivisor:F3} · movement {costs.Movement / simDivisor:F3} · separation {costs.Separation / simDivisor:F3} · targeting {costs.Targeting / simDivisor:F3} · navigation route builds {costs.Routing / simDivisor:F3} · combat {costs.Combat / simDivisor:F3} · projectiles {costs.Projectiles / simDivisor:F3}\n" +
            $"Navigation route builds {costs.Routing / wallDivisor:F3} CPU ms/wall second (outside simulation ticks)\n" +
            $"Engagement planning CPU {(end.Cpu - start.Cpu) * 1000.0 / System.Diagnostics.Stopwatch.Frequency / frameCount:F3} ms/frame (within movement) · " +
            $"decisions {end.Decisions - start.Decisions:N0} · deferred {end.Deferred - start.Deferred:N0} · decisions/sim sec {(end.Decisions - start.Decisions) / simDivisor:F1}\n" +
            $"Candidates {end.Candidates - start.Candidates:N0} · visibility {end.Visibility - start.Visibility:N0} · terrain {end.Terrain - start.Terrain:N0} · " +
            $"reuse {end.Reuse - start.Reuse:N0} · invalidations {end.Invalidations - start.Invalidations:N0}\n" +
            $"Route queue final {navigation?.QueueDepth ?? 0}/{navigation?.QueueCapacity ?? 0} · peak {capture.QueuePeak:N0} · " +
            $"oldest request peak {capture.OldestPeak:N0} router updates\n" +
            $"Engagement · {engagementSettings.DescribeEngagement()}";
        if (units.Engagement is { AlternativesEnabled: true } planner)
            report += "\n" + EngagementPlanner.DescribeAlternatives(planner.CaptureAlternatives(), capture.AlternativesStart);
        if (units.Engagement is { PartialApproachesEnabled: true } partialPlanner)
            report += "\n" + EngagementPlanner.DescribePartial(partialPlanner.CapturePartial(), capture.PartialStart);
        report += "\n\n" + DescribeSeparationCapture(capture, tickCount, costs.Separation);
        report += "\n\n" + DescribeDetailedCapture(capture, capture.StepSeconds);
        if (movementExperiments != null)
            report += "\n\n" + MovementExperiments.Describe(capture.MovementStart, movementExperiments.Read(), capture.Steps, catalog, capture.StepSeconds);
        var retained = navigation != null && movementExperiments?.UseScheduled == true
            ? navigation.ObserveHorizonBoundary(units, movementExperiments, capture.Horizon, tick, replacing: false)
            : default;
        report += "\n\n" + capture.Horizon.Describe(retained.Direct, retained.Waypoint);
        report += $"\n\nArena attempt {loadingAttempt} · router refreshes {routerRefreshCount - capture.RouterRefreshesAtStart}";
        if (connectivityAttemptRequested)
        {
            report += "\n" + TerrainConnectivity.Counts.Describe(capture.ConnectivityStart,
                navigation?.Connectivity?.Read() ?? retiredConnectivity) +
                $" · invalidations {connectivityInvalidations - capture.ConnectivityInvalidationsAtStart} · maps ready {navigation?.Connectivity?.Ready ?? 0}";
        }
        if (corridorAttemptRequested)
            report += "\n" + ObstacleNavigation.CorridorExperiment.Counts.Describe(capture.CorridorStart,
                navigation?.CorridorCertificates?.Read() ?? retiredCorridors) +
                $" · effective {navigation?.CorridorCertificates?.Status ?? "exact fallback"}";
        if (capture.Deep != null)
        {
            var wrecks = units.Wrecks?.DiagnosticCounts ?? default;
            report += $"\n\nEnd barricades {units.Barricades?.Count ?? 0:N0} · wrecks {wrecks.Units:N0} ({wrecks.UnitBlockers:N0} enabled for collision) · husks {wrecks.Husks:N0} · tower wrecks {wrecks.Towers:N0}\n";
            report += capture.Deep.Describe(catalog, capture.GroundStart,
                new DeepMovementCapture.CompositePopulation(units), capture.Steps, costs.Movement, obstacles);
        }
        DisplayServer.ClipboardSet(report);
        ShowCaptureToolbarFeedback(capture.Deep == null ? "Performance report copied." : "Deep profile copied.");
        const string copied = "Performance recording copied.";
        if (campaignHud != null) campaignHud.Report(copied);
        else panel.Status.Text = copied;
    }
}
