// Shared painted-battle loading UI and frame-driven preparation (BATTLE-LOAD0).
using System;
using Godot;

namespace MassiveRts;

public partial class BenchmarkArena
{
    private enum BattleLoadingStage { None, Battlefield, Units, Targets, Navigation, NavigationPreparation, TerrainConnectivity, Corridors, Visuals }
    private BattleLoadingStage loadingStage;
    private CanvasLayer loadingLayer;
    private Label loadingStageLabel, loadingDetail, loadingPercent, loadingSummary;
    private ProgressBar loadingProgress;
    private Action pendingBattleStart;
    private int loadingWaitFrames, loadingGraphIndex;
    private bool loadingNavigationInitialized;
    private bool BattleLoading => loadingStage != BattleLoadingStage.None;

    // Lock keyboard/mouse input as well as the GUI while deployment is frozen.
    public override void _Input(InputEvent input)
    {
        if (BattleLoading) GetViewport().SetInputAsHandled();
    }

    private void BeginBattleLoading(int startingSoldiers, Action prepare)
    {
        long phase = LoadingStamp();
        EnsureBattleLoadingView();
        loadingSummary.Text = $"{BattleBoundary * 2f:0} × {BattleBoundary * 2f:0} map   ·   {startingSoldiers:N0} starting ground units";
        loadingProgress.Value = 0;
        loadingGraphIndex = 0;
        loadingNavigationInitialized = false;
        SetBattleLoadingStage(BattleLoadingStage.Battlefield, "Preparing battlefield…", 10,
            "Building obstacle fields and initializing battle data");
        pendingBattleStart = prepare;
        loadingWaitFrames = 1;
        loadingLayer.Show();
        SetDeploymentEditing(false);
        campaignHud?.ShowPreparing();
        LoadingPhase("Loading overlay and deployment input lock", phase);
        loadingProfile?.EndSlice();
        loadingProfile?.EndFrame();
    }

    private bool AdvancePendingBattleStart()
    {
        if (pendingBattleStart == null) return false;
        // Leave an entire _Process/render opportunity between showing the UI
        // and starting the synchronous preparation. No artificial timer.
        if (loadingWaitFrames-- > 0) return true;
        Action prepare = pendingBattleStart;
        pendingBattleStart = null;
        loadingProfile?.BeginSlice();
        try
        {
            prepare();
            SetBattleLoadingStage(BattleLoadingStage.Units, "Spawning units…", 25,
                $"0 / {targetCount:N0} soldiers");
        }
        catch (Exception error)
        {
            FailBattleLoading(error);
        }
        finally
        {
            loadingProfile?.EndSlice();
        }
        return true;
    }

    private void ShowUnitLoadingProgress()
    {
        float fraction = targetCount == 0 ? 1f : units.Count / (float)targetCount;
        SetBattleLoadingStage(BattleLoadingStage.Units, "Spawning units…", 25 + 20 * fraction,
            $"{units.Count:N0} / {targetCount:N0} soldiers");
    }

    private void ShowTargetLoadingProgress()
    {
        float fraction = autoAttackCount == 0 ? 1f : preparedTargets / (float)autoAttackCount;
        SetBattleLoadingStage(BattleLoadingStage.Targets, "Preparing initial targets…", 45 + 20 * fraction,
            $"{preparedTargets:N0} / {autoAttackCount:N0} soldiers");
    }

    private bool AdvanceLoadingNavigation()
    {
        if (loadingStage == BattleLoadingStage.Targets)
        {
            SetBattleLoadingStage(BattleLoadingStage.Navigation, "Preparing navigation…", 65,
                "Preparing shared movement data");
            return false;
        }
        if (loadingStage == BattleLoadingStage.Navigation)
        {
            if (!loadingNavigationInitialized)
            {
                loadingNavigationInitialized = true;
                long phase = LoadingStamp();
                if (grid != null) trample = TrampleSystem.Create(units, autoAttackCount);
                LoadingPhase("Trample setup", phase);
                phase = LoadingStamp();
                if (mode != BenchmarkMode.RenderingOnly) RebuildBattleNavigation(deferGraphs: true);
                LoadingPhase("Router, movement permission filtering, BVHs and graph registration", phase);
                // The current bounded routing opt-in deliberately builds graphs
                // on demand. Do not introduce eager work for that configuration.
                int total = navigation?.StartupGraphCount ?? 0;
                if (total > 0)
                {
                    SetBattleLoadingStage(BattleLoadingStage.Navigation, "Building navigation graphs…", 65,
                        $"0 / {total:N0} unit-type graphs");
                    return false;
                }
            }
            int graphCount = navigation?.StartupGraphCount ?? 0;
            if (loadingGraphIndex < graphCount)
            {
                // One complete legacy graph per frame. Individual graph builds
                // may still stall; preserve the existing legacy schedule.
                long phase = LoadingStamp();
                navigation.PrepareStartupGraph(loadingGraphIndex++);
                LoadingPhase("Eager navigation graph build", phase);
                SetBattleLoadingStage(BattleLoadingStage.Navigation, "Building navigation graphs…",
                    65 + 25 * loadingGraphIndex / (float)graphCount,
                    $"{loadingGraphIndex:N0} / {graphCount:N0} unit-type graphs");
                return false;
            }
            if (navigationPreparation is { } preparation)
            {
                long phase = LoadingStamp();
                preparation.Initialize(catalog, navigation, obstacles,
                    movementExperiments?.CanPrewarm(panel.Separation == SeparationMode.Normal) == true);
                LoadingPhase("Experimental navigation demand selection", phase);
                loadingStage = BattleLoadingStage.NavigationPreparation;
            }
        }
        if (loadingStage == BattleLoadingStage.NavigationPreparation)
        {
            var preparation = navigationPreparation;
            long phase = LoadingStamp();
            bool finished = preparation.Advance(movementExperiments, obstacles);
            LoadingPhase("Experimental clearance preparation", phase);
            if (!finished)
            {
                SetBattleLoadingStage(BattleLoadingStage.NavigationPreparation, "Preparing clearance…",
                    65 + 25 * preparation.Processed / (float)preparation.Total,
                    $"{preparation.Processed} / {preparation.Total} selected fields checked");
                return false;
            }
            if (preparation.WantsConnectivity)
            {
                SetBattleLoadingStage(BattleLoadingStage.TerrainConnectivity, "Preparing terrain connectivity…", 90,
                    "Selecting movement profiles");
                return false;
            }
        }
        if (loadingStage == BattleLoadingStage.TerrainConnectivity)
        {
            long phase = LoadingStamp();
            bool finished = navigationPreparation.AdvanceConnectivity(navigation, obstacles,
                units.ForestCrushing?.DenseEnabled != true);
            LoadingPhase("Terrain connectivity preparation slice", phase);
            if (!finished)
            {
                SetBattleLoadingStage(BattleLoadingStage.TerrainConnectivity, "Preparing terrain connectivity…", 90,
                    navigationPreparation.RegionProgress);
                return false;
            }
        }
        if ((loadingStage is BattleLoadingStage.NavigationPreparation or BattleLoadingStage.TerrainConnectivity) &&
            navigationPreparation.WantsCorridors)
        {
            SetBattleLoadingStage(BattleLoadingStage.Corridors, "Preparing corridor clearance…", 90,
                "Selecting participating movement fields");
            return false;
        }
        if (loadingStage == BattleLoadingStage.Corridors)
        {
            long phase = LoadingStamp();
            bool finished = navigationPreparation.AdvanceCorridors(navigation, obstacles, movementExperiments);
            LoadingPhase("Direct pursuit clearance preparation slice", phase);
            if (!finished)
            {
                SetBattleLoadingStage(BattleLoadingStage.Corridors, "Preparing corridor clearance…", 90,
                    navigationPreparation.CorridorProgress);
                return false;
            }
        }
        if (loadingStage is BattleLoadingStage.Navigation or BattleLoadingStage.NavigationPreparation or
            BattleLoadingStage.TerrainConnectivity or BattleLoadingStage.Corridors)
        {
            SetBattleLoadingStage(BattleLoadingStage.Visuals, "Initializing visuals…", 90,
                "Preparing armies, aircraft and effects");
            return false;
        }
        return loadingStage == BattleLoadingStage.Visuals;
    }

    private void SetBattleLoadingStage(BattleLoadingStage stage, string title, double progress, string detail)
    {
        loadingStage = stage;
        loadingStageLabel.Text = title;
        loadingDetail.Text = detail;
        loadingProgress.Value = Math.Max(loadingProgress.Value, Math.Clamp(progress, 0, 100));
        loadingPercent.Text = $"~{loadingProgress.Value:0}%";
    }

    private void CompleteBattleLoading()
    {
        if (navigationPreparation is { } preparation)
        {
            connectivityAttemptRequested = preparation.WantsConnectivity;
            corridorAttemptRequested = preparation.WantsCorridors;
            RefreshMovementExperimentStatus();
            lastNavigationPreparationOutcome = $"Effective at Fight: {preparation.Outcome} · {preparation.Ready} prebuilt{preparation.RegionStatus}";
            RefreshNavigationPreparationStatus();
        }
        loadingProgress.Value = 100;
        loadingPercent.Text = "100%";
        ResetBattleLoading(completed: true);
    }

    private void ResetBattleLoading(bool completed = false)
    {
        pendingBattleStart = null;
        loadingStage = BattleLoadingStage.None;
        loadingWaitFrames = loadingGraphIndex = 0;
        loadingNavigationInitialized = false;
        if (GodotObject.IsInstanceValid(loadingLayer)) loadingLayer.Hide();
        FinishLoadingProfile(completed ? "Completed" : "Canceled", captureNavigation: completed);
        if (!completed && navigationPreparation != null) movementExperiments?.EndBattle();
        navigationPreparation = null;
        if (!completed && lastNavigationPreparationOutcome != null)
        {
            lastNavigationPreparationOutcome = null;
            RefreshNavigationPreparationStatus();
        }
    }

    private void ReportBattleLoadingError(string message)
    {
        panel.Status.Text = message;
        campaignHud?.Report(message);
    }

    private void FailBattleLoading(Exception error)
    {
        GD.PushError(error.ToString());
        FinishLoadingProfile("Failed · " + error.Message, captureNavigation: true);
        var failed = lastLoadingProfile;
        ResetBattleLoading();
        EnterDeployment();
        lastLoadingProfile = failed;
        ReportBattleLoadingError("Battle preparation failed: " + error.Message);
    }

    private void EnsureBattleLoadingView()
    {
        if (loadingLayer != null) return;
        var theme = UIMasterConfig.Current;
        var cosmetics = SciFiUIConfig.Current;
        loadingLayer = new CanvasLayer { Layer = 100 };
        AddChild(loadingLayer);
        var shade = new ColorRect { Color = new Color(0f, 0f, 0f, .62f),
            MouseFilter = Control.MouseFilterEnum.Stop };
        loadingLayer.AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        shade.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var card = new PanelContainer
        {
            CustomMinimumSize = new Vector2(Mathf.Clamp(GetViewport().GetVisibleRect().Size.X - 32f, 240f, 480f), 0)
        };
        center.AddChild(card);
        SciFiUI.ApplyTheme(card);
        var frame = new StyleBoxFlat { BgColor = theme.Panel, BorderColor = theme.Accent,
            BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1, BorderWidthBottom = 1,
            CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6, CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6,
            ContentMarginLeft = 18, ContentMarginRight = 18, ContentMarginTop = 16, ContentMarginBottom = 16 };
        card.AddThemeStyleboxOverride("panel", frame);
        SciFiUI.AttachFrame(card, SciFiFrameStyle.Window, config: cosmetics, showFill: false, extendGlow: false);
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", 10);
        card.AddChild(body);
        Label AddLabel(Container parent, string text, int size, Color color)
        {
            var label = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
            label.AddThemeFontSizeOverride("font_size", size);
            label.AddThemeColorOverride("font_color", color);
            parent.AddChild(label);
            return label;
        }
        AddLabel(body, "//  BATTLEFIELD INITIALIZATION", 12, theme.Accent);
        AddLabel(body, "PREPARING BATTLE", 22, theme.Text);
        loadingSummary = AddLabel(body, "", 13, theme.MutedText);
        var row = new HBoxContainer();
        body.AddChild(row);
        loadingStageLabel = AddLabel(row, "", 15, theme.Text);
        loadingStageLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        loadingPercent = AddLabel(row, "~0%", 15, theme.Accent);
        loadingProgress = new ProgressBar { MinValue = 0, MaxValue = 100, Step = 0.1,
            ShowPercentage = false, CustomMinimumSize = new Vector2(0, 12),
            MouseFilter = Control.MouseFilterEnum.Ignore };
        var track = new StyleBoxFlat { BgColor = cosmetics.TrackBackground,
            CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3, CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3 };
        var fill = new StyleBoxFlat { BgColor = cosmetics.FilledTrackColor,
            CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3, CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3 };
        loadingProgress.AddThemeStyleboxOverride("background", track);
        loadingProgress.AddThemeStyleboxOverride("fill", fill);
        body.AddChild(loadingProgress);
        loadingDetail = AddLabel(body, "", 13, theme.MutedText);
        loadingDetail.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        AddLabel(body, "Approximate stage progress", 11, theme.MutedText);
        loadingLayer.Hide();
    }
}
