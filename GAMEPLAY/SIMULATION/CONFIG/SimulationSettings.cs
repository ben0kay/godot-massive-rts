// Shared defaults applied when an arena compiles its soldier and projectile catalogues.
using Godot;

namespace MassiveRts;

public enum BattleSimulationFrequency { Sim60, Sim30 }

[Tool]
[GlobalClass]
public partial class SimulationSettings : Resource
{
    public const string DefaultPath = "res://GAMEPLAY/SIMULATION/CONFIG/DefaultSimulationSettings.tres";
    private const float DefaultMovementSpeedMultiplier = 0.8f;

    [Export] public BattleSimulationFrequency DefaultBattleSimulationFrequency { get; set; } = BattleSimulationFrequency.Sim60;

    [Export] public bool EnableBattleLoadingProfiling { get; set; } = true;
    [Export] public bool EnableExperimentalNavigationPreparation { get; set; }
    [Export] public bool PrepareAllParticipatingNavigationProfiles { get; set; }
    [Export] public bool EnableTerrainConnectivity { get; set; }
    [Export(PropertyHint.Range, "1,5000,1")] public int TerrainConnectivityElapsedMs { get; set; } = 1500;
    [Export(PropertyHint.Range, "1,64,1")] public int TerrainConnectivityMemoryMiB { get; set; } = 24;
    [Export(PropertyHint.Range, "1,150,1")] public int CertificatePreparationWorkMs { get; set; } = 100;

    [Export(PropertyHint.Range, "0.1,4.0,0.05")]
    public float MovementSpeedMultiplier { get; set; } = DefaultMovementSpeedMultiplier;

    [ExportGroup("Experimental Movement · Test Clash")]
    [Export] public bool EnableMovementExperiments { get; set; }
    [Export] public bool EnableOpenSpaceClearance { get; set; }
    [Export] public bool EnableDirectPursuitCorridorCertificates { get; set; }
    [Export] public bool EnableCruiseMovement { get; set; }
    [Export] public bool EnableSeparationClearance { get; set; }
    [Export] public bool VerifyOpenSpaceClearance { get; set; }

    [ExportGroup("Physical Separation")]
    [Export] public bool EnableTestClashWalkerPassOver { get; set; }
    [Export] public SeparationBackend DefaultSeparationBackend { get; set; } = SeparationBackend.Original;
    [Export(PropertyHint.Enum, "Automatic:0,1:1,2:2,4:4,8:8")]
    public int DefaultSeparationWorkers { get; set; }

    [ExportGroup("Forest Destruction")]
    [Export] public bool EnableForestCrushing { get; set; } = true;
    [Export] public bool EnableDenseForestCrushing { get; set; }
    [Export(PropertyHint.Range, "2,10,0.5,or_greater")] public float MinimumDenseForestCrushTier { get; set; } = 7f;
    [Export(PropertyHint.Range, "1,10,0.5,or_greater")] public float MinimumForestCrushTier { get; set; } = 4f;
    [Export(PropertyHint.Range, "1,32,1")] public int ForestCellsClearedPerTick { get; set; } = 2;
    [Export(PropertyHint.Range, "0,512,1")] public int MaximumFallingTrees { get; set; } = 128;
    [Export(PropertyHint.Range, "0.05,5,0.05")] public float MinimumTreeFallSeconds { get; set; } = .35f;
    [Export(PropertyHint.Range, "0.05,10,0.05")] public float MaximumTreeFallSeconds { get; set; } = 2f;
    [Export(PropertyHint.Range, "0.1,5,0.1")] public float TreeFallSpeedMultiplier { get; set; } = 1f;
    [Export(PropertyHint.Range, "0,60,0.5")] public float FallenTreeLifetime { get; set; } = 15f;
    [Export(PropertyHint.Range, "0.05,2,0.05")] public float ForestRefreshInterval { get; set; } = .25f;

    [ExportGroup("Terrain Navigation")]
    // Sampled at battle initialization. Off keeps legacy routing.
    [Export] public bool EnableBoundedTerrainNavigation { get; set; }

    [Export] public bool EnableNaturalSlopeMovement { get; set; }

    // Sampled at battle initialization. Off uses the original bounded route queue.
    [Export] public bool EnableIndependentRouteScheduling { get; set; }
    [Export] public bool EnableRefinementNodeClearanceReuse { get; set; }
    [Export] public bool EnableSharedRouteReuse { get; set; } = true;

    internal const int LegacyTerrainRectangleLimit = 128;
    internal const int MaxExactTerrainRectangles = 256;

    [Export(PropertyHint.Range, "128,256,1")]
    public int ExactTerrainRectangleLimit { get; set; } = 192;

    [ExportGroup("Autonomous Engagement")]
    [Export] public bool EnableAutonomousEngagement { get; set; }
    [Export] public bool EnableWeaponAwareApproaches { get; set; }
    [Export] public bool EnableEngagementDiagnostics { get; set; }

    [Export] public bool EnableEngagementDecisionScheduling { get; set; }
    [Export(PropertyHint.Enum, "1 Hz:1,2 Hz:2,4 Hz:4,10 Hz:10,60 Hz:60")]
    public int EngagementDecisionFrequency { get; set; } = 2;
    internal int EffectiveEngagementDecisionFrequency =>
        EngagementDecisionFrequency is 1 or 2 or 4 or 10 or 60 ? EngagementDecisionFrequency : 2;
    [Export] public bool EnableFiringPositionCaching { get; set; }
    [Export] public bool EnableStaggeredEngagementDecisions { get; set; }

    [Export] public bool EnableEngagementFastPaths { get; set; }

    [Export] public bool EnableEngagementCurrentShotPrediction { get; set; }
    [Export] public bool EnableEngagementIndirectArcPrediction { get; set; }

    internal bool UseWeaponAwareEngagement => EnableAutonomousEngagement && EnableWeaponAwareApproaches;

    [Export] public bool EnableAlternativeFiringPositions { get; set; }

    [Export] public bool EnableEngagementPartialApproaches { get; set; }

    internal bool UseEngagementPartialApproaches => UseAlternativeFiringPositions && EnableEngagementPartialApproaches;

    internal bool UseAlternativeFiringPositions => UseWeaponAwareEngagement && EnableAlternativeFiringPositions;
    internal bool ScheduleEngagement => EnableEngagementDecisionScheduling || UseAlternativeFiringPositions;
    internal bool RetainEngagementIntentions => EnableFiringPositionCaching || ScheduleEngagement;

    internal bool UseEngagementFastPaths =>
        EnableAutonomousEngagement && EnableWeaponAwareApproaches && EnableEngagementFastPaths;

    internal string DescribeEngagement()
    {
        string diagnostic = EnableEngagementDiagnostics ? " · diagnostics on" : " · diagnostics off";
        if (!UseWeaponAwareEngagement)
            return (EnableAutonomousEngagement ? "master on · weapon-aware off" : "master off · legacy") + diagnostic;
        string scheduling = ScheduleEngagement
            ? $"{EffectiveEngagementDecisionFrequency} Hz{(EnableStaggeredEngagementDecisions || UseAlternativeFiringPositions ? " staggered" : " grouped")}"
            : "on demand";
        string cache = RetainEngagementIntentions ? (EnableFiringPositionCaching ? "on" : "required by scheduler") : "off";
        return $"master on · weapon-aware on · {scheduling} · cache {cache} · fast paths {Flag(EnableEngagementFastPaths)} · " +
            $"current-shot prediction {Flag(EnableEngagementCurrentShotPrediction)} · arc prediction {Flag(EnableEngagementIndirectArcPrediction)} · alternative positions {Flag(UseAlternativeFiringPositions)} · partial approaches {Flag(UseEngagementPartialApproaches)}{diagnostic}";

        static string Flag(bool enabled) => enabled ? "on" : "off";
    }

    internal int EffectiveExactTerrainRectangleLimit =>
        Mathf.Clamp(ExactTerrainRectangleLimit, LegacyTerrainRectangleLimit, MaxExactTerrainRectangles);

    public float EffectiveMovementSpeedMultiplier =>
        float.IsFinite(MovementSpeedMultiplier) && MovementSpeedMultiplier > 0f
            ? Mathf.Clamp(MovementSpeedMultiplier, 0.1f, 4f) : DefaultMovementSpeedMultiplier;
}
