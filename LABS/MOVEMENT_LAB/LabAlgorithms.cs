// Registers lab algorithm choices by stable ID and constructs run-owned instances.
using System;

namespace MassiveRts.MovementLab;

internal readonly record struct LabAlgorithm<T>(string Id, string Name, Func<LabAlgorithmContext, T> Create, bool NeedsIndex = false);
internal readonly record struct LabAlgorithmContext(LabRun Run, LabUnit[] Units, LabUnitDefinition[] Catalogue, LabSpatialIndex Index, bool[] PassOverPairs);

internal static class LabAlgorithms
{
    public static readonly LabAlgorithm<ILabTargeting>[] Targeting =
    {
        new("target.slot", "Slot reference", _ => new LabSlotTargeting()),
        new("target.nearest-local", "Bounded local nearest", c => new LabNearestTargeting(c.Run.TargetInterval), true)
    };

    public static readonly LabAlgorithm<ILabEngagement>[] Engagement =
    {
        new("engage.direct", "Direct pursuit", _ => new LabEngagementRule(false)),
        new("engage.preferred", "Preferred range", _ => new LabEngagementRule(true))
    };

    public static readonly LabAlgorithm<ILabNavigation>[] Navigation =
    {
        new("nav.direct", "Direct", _ => new LabDirectNavigation())
    };

    public static readonly LabAlgorithm<ILabMovement>[] Movement =
    {
        new("move.half-distance", "Half-distance reference", _ => new LabDirectMovement(true)),
        new("move.clamped", "Clamped approach", _ => new LabDirectMovement(false))
    };

    public static readonly LabAlgorithm<ILabAvoidance>[] Avoidance =
    {
        new("avoid.none", "Off", _ => new LabNoAvoidance())
    };

    public static readonly LabAlgorithm<ILabSeparation>[] Separation =
    {
        new("sep.none", "Off", _ => new LabNoSeparation()),
        new(LabOptimizedSeparation.OriginalId, "SEP-A — Original",
            c => new LabOptimizedSeparation(c.Units, c.Catalogue, c.Run.Separation, passOverPairs: c.PassOverPairs)),
        new(LabOptimizedSeparation.A1Id, "SEP-A.1 — Optimized Collision Mathematics",
            c => new LabOptimizedSeparation(c.Units, c.Catalogue, c.Run.Separation, LabOptimizedSeparation.Version.A1, passOverPairs: c.PassOverPairs)),
        new(LabOptimizedSeparation.A2Id, "SEP-A.2 — Redundant Collision Elimination",
            c => new LabOptimizedSeparation(c.Units, c.Catalogue, c.Run.Separation, LabOptimizedSeparation.Version.A2)),
        new(LabOptimizedSeparation.A3Id, "SEP-A.3 — Multithreaded Physical Separation",
            c => new LabOptimizedSeparation(c.Units, c.Catalogue, c.Run.Separation,
                LabOptimizedSeparation.Version.A3, c.Run.SeparationWorkers, c.PassOverPairs)),
        new(LabOptimizedSeparation.A31Id, "SEP-A.3.1 — Optimized Correction Reduction",
            c => new LabOptimizedSeparation(c.Units, c.Catalogue, c.Run.Separation,
                LabOptimizedSeparation.Version.A31, c.Run.SeparationWorkers, c.PassOverPairs))
    };

    // Historical IDs still resolve for direct research runs.
    private static readonly LabAlgorithm<ILabSeparation>[] RetiredSeparation =
    {
        new("sep.baseline", "Weighted grid", c => new LabSeparation(c.Units, c.Catalogue, c.Index, c.Run.Separation), true),
        new("sep.directional-b", "Directional Cell Probing (B)",
            c => new LabDirectionalSeparation(c.Units, c.Catalogue, c.Run.Separation)),
        new(LabSoftRepulsion.AlgorithmId, "Soft Directional Repulsion (C)",
            c => new LabSoftRepulsion(c.Units, c.Catalogue, c.Index, c.Run.SoftRepulsion), true),
        new(LabPredictiveSeparation.AlgorithmId, "Predictive Avoidance + Physical Separation (D)",
            c => new LabPredictiveSeparation(c.Units, c.Catalogue, c.Index, c.Run.Separation, c.Run.PredictiveAvoidance))
    };

    public static LabAlgorithm<ILabSeparation> ResolveSeparation(string id)
    {
        int index = IndexOf(Separation, id);
        return index >= 0 ? Separation[index] : Resolve(RetiredSeparation, id);
    }

    public static int IndexOf<T>(LabAlgorithm<T>[] options, string id) => Array.FindIndex(options, x => x.Id == id);
    public static LabAlgorithm<T> Resolve<T>(LabAlgorithm<T>[] options, string id)
    {
        int index = IndexOf(options, id);
        return index >= 0 ? options[index] : throw new InvalidOperationException($"Unknown lab algorithm ID: {id}");
    }
}
