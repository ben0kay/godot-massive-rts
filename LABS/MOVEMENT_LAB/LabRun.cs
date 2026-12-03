// Stores editable per-run settings and serializable experiment attributes.
using System;
using System.Text.Json.Serialization;

namespace MassiveRts.MovementLab;

internal sealed class LabRun
{
    public int Version { get; set; } = 1;
    public int Count { get; set; } = 1000;
    public int Seed { get; set; } = 12345;
    public int[][] Weights { get; set; } = new[] { new[] { 100, 0, 0, 0, 0 }, new[] { 100, 0, 0, 0, 0 } };
    public float[][] Attributes { get; set; }
    public LabScenario Scenario { get; set; }
    public LabTerrainKind Terrain { get; set; }
    public float TerrainPenalty { get; set; } = .5f;
    public LabDeployment Deployment { get; set; } = new(0, 3, 1, 36);
    public LabSeparationSettings Separation { get; set; } = new(2, 64, 0, .8f, .3f);
    public int SeparationWorkers { get; set; }
    public bool PassOver { get; set; }
    public string SolverId { get; set; } = LabOptimizedSeparation.OriginalId;
    public string TargetId { get; set; } = "target.slot";
    public string EngagementId { get; set; } = "engage.direct";
    public string MovementId { get; set; } = "move.half-distance";
    public string NavigationId { get; set; } = "nav.direct";
    public string AvoidanceId { get; set; } = "avoid.none";
    public bool Combat { get; set; }
    public int TargetInterval { get; set; } = 12;
    public int Speed { get; set; } = 1;
    public int RunTicks { get; set; } = 600;
    public bool Profile { get; set; } = true;
    public bool OverlapQuality { get; set; }
    public LabPredictiveSettings PredictiveAvoidance { get; set; } = LabPredictiveSettings.Default;
    public LabSoftRepulsionSettings SoftRepulsion { get; set; } = LabSoftRepulsionSettings.Default;

    [JsonIgnore]
    public string AlgorithmChoices => $"{TargetId}/{EngagementId}/{MovementId}/{SolverId}/{NavigationId}/{AvoidanceId}";

    public LabUnitDefinition[] BuildCatalogue()
    {
        var definitions = (LabUnitDefinition[])LabUnits.Defaults.Clone();
        if (Attributes == null) return definitions;
        for (int i = 0; i < Math.Min(definitions.Length, Attributes.Length); i++)
        {
            float[] a = Attributes[i];
            definitions[i] = definitions[i] with { Radius = a[0], Speed = a[1], Weight = a[2],
                PushResistance = a[3], Range = a[4], PreferredRange = Math.Min(a[4], a[5]),
                TurnSpeed = a[6], MaxHealth = a[7], Damage = a[8], Cooldown = a[9], MaxSlope = a[10] };
        }
        return definitions;
    }

    public static float[] Values(in LabUnitDefinition d) => new[] { d.Radius, d.Speed, d.Weight, d.PushResistance,
        d.Range, d.PreferredRange, d.TurnSpeed, d.MaxHealth, d.Damage, d.Cooldown, d.MaxSlope };
}
