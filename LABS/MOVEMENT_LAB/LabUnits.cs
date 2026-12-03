// Owns the experimental catalogue, seeded deployment and fixed-step unit state.
using System;
using System.Diagnostics;
using Godot;

namespace MassiveRts.MovementLab;

internal readonly record struct LabUnitDefinition(string Name, Vector2 Size, float Radius, float Speed,
    float Weight, float MaxHealth, float Damage, float Range, float PreferredRange, float Cooldown,
    float TurnSpeed, float PushResistance, float MaxSlope, float SizeTier = 1f, float PassOverMaximumTier = 0f);

internal enum LabEngagement : byte { Waiting, Moving, Holding, InRange, Attacking, Obstructed, WaitingForNavigation, Stuck }

internal struct LabUnit
{
    public Vector2 Position, PreviousPosition, Velocity, Intention, Displacement, SeparationDisplacement;
    public float Facing, Health, ReadyAt, StationaryDuration, StuckDuration;
    public int Faction, Type, Target, AliveSlot;
    public LabEngagement Engagement;
    public bool HoldingPreferred, HoldPosition, HasDestination, InWeaponRange, WaitingForRoute;
    public Vector2 Destination, NavigationDirection, AvoidanceDirection, Proposed, Accepted;
    public float ObstructedDuration;
    public double ProfiledDistance;
    public long TargetChanges, FirstRangeTick, Crossings;
}

internal sealed class LabUnits
{
    public const double StepSeconds = 1.0 / 60;
    private const float Dt = (float)StepSeconds;

    internal const int LegacyTypeCount = 5, ShortWalker = 5, TallWalker = 6;

    public static readonly LabUnitDefinition[] Defaults =
    {
        new("Circle", new(.7f, .7f), .35f, 5, 1, 55, 8, .12f, .06f, .6f, 9, .1f, 58),
        new("Square", new(.8f, .8f), .57f, 3.8f, 2, 95, 13, .15f, .08f, .85f, 7, .2f, 54),
        new("Triangle", new(.8f, .9f), .61f, 4.5f, 1, 45, 9, 9, 8, 1.1f, 8, .1f, 58, SizeTier: 2),
        new("Rectangle", new(1.1f, 1.6f), .98f, 5.5f, 5, 150, 18, 7, 6, 1, 4, .55f, 36, SizeTier: 3),
        new("Large rectangle", new(1.6f, 2.4f), 1.45f, 3, 10, 260, 33, 11, 10, 1.5f, 2.5f, .8f, 30, SizeTier: 4),
        new("Short walker proxy", new(.8f, .8f), .57f, 3.8f, 2, 95, 13, .15f, .08f, .85f, 7, .2f, 54, SizeTier: 3),
        new("Tall walker proxy", new(1.4f, 1.7f), 1.1f, 3.8f, 5, 150, 13, .15f, .08f, .85f, 4, .4f, 58, SizeTier: 5, PassOverMaximumTier: 2)
    };

    public readonly LabUnit[] Units;
    public readonly LabUnitDefinition[] Catalogue;
    public readonly LabTerrain Terrain;
    public readonly LabSpatialIndex Index;
    public readonly ILabTargeting Targeting;
    public readonly ILabEngagement Engagement;
    public readonly ILabMovement Movement;
    public readonly ILabNavigation Navigation;
    public readonly ILabAvoidance Avoidance;
    public readonly ILabSeparation Solver;
    internal readonly bool[] PassOverPairs;
    public ILabSeparationMetrics Separation => Solver as ILabSeparationMetrics;
    public string Fingerprint { get; }
    public float HalfExtent => Terrain.Extent;
    private readonly LabRun settings;
    private readonly bool buildPreMoveIndex;
    private readonly int[][] living;
    private readonly int[] remaining;
    private readonly float[] pendingDamage;
    private readonly LabGoal[] goals;
    private readonly Vector2[] proposals;
    public int Alive => remaining[0] + remaining[1];
    public bool Finished => settings.Combat && (remaining[0] == 0 || remaining[1] == 0);
    public long Ticks { get; private set; }

    // =========================================================
    public LabUnits(LabRun settings, LabUnitDefinition[] catalogue)
    {
        this.settings = settings;
        Catalogue = catalogue;
        Units = new LabUnit[settings.Count];
        goals = new LabGoal[Units.Length];
        proposals = new Vector2[Units.Length];
        if (settings.Combat) pendingDamage = new float[Units.Length];
        int red = settings.Scenario == LabScenario.SurroundTarget ? 1 : Units.Length / 2;
        remaining = new[] { Units.Length - red, red };
        living = new[] { new int[remaining[0]], new int[remaining[1]] };
        float maxRadius = 0;
        foreach (var type in catalogue) maxRadius = Math.Max(maxRadius, type.Radius);
        var formation = settings.Deployment;
        int columns = formation.Columns > 0 ? formation.Columns :
            Mathf.CeilToInt(Mathf.Sqrt(remaining[0] * (settings.Scenario == LabScenario.MixedTanks ? 3 : 1)));
        if (formation.Columns == 0 && settings.Scenario is LabScenario.MarchingColumns or LabScenario.NarrowPassage or LabScenario.TwoWayPassage)
            columns = Mathf.CeilToInt(Mathf.Sqrt(remaining[0]) * .33f);
        columns = Mathf.Clamp(columns, Math.Min(remaining[0], (remaining[0] + 199) / 200), remaining[0]);
        float spacing = formation.Spacing / Mathf.Sqrt(formation.Density);
        int rows = (remaining[0] + columns - 1) / columns;
        float extent = Math.Max(32, Math.Max(columns * spacing / 2, rows * spacing + formation.Distance / 2) + maxRadius + 10);
        Terrain = new LabTerrain(settings.Terrain, extent, settings.TerrainPenalty);
        Deploy(columns, spacing, formation.Distance);
        Fingerprint = ComputeFingerprint();
        var target = LabAlgorithms.Resolve(LabAlgorithms.Targeting, settings.TargetId);
        var engage = LabAlgorithms.Resolve(LabAlgorithms.Engagement, settings.EngagementId);
        var navigation = LabAlgorithms.Resolve(LabAlgorithms.Navigation, settings.NavigationId);
        var movement = LabAlgorithms.Resolve(LabAlgorithms.Movement, settings.MovementId);
        var avoidance = LabAlgorithms.Resolve(LabAlgorithms.Avoidance, settings.AvoidanceId);
        var solver = LabAlgorithms.ResolveSeparation(settings.SolverId);
        buildPreMoveIndex = target.NeedsIndex || avoidance.NeedsIndex;
        bool predictiveIndex = solver.Id == LabPredictiveSeparation.AlgorithmId && settings.PredictiveAvoidance.Active;
        if (buildPreMoveIndex || solver.NeedsIndex || predictiveIndex)
            Index = new LabSpatialIndex(Units.Length, extent, Mathf.Max(2, maxRadius * 2 + settings.Separation.Gap));
        if (settings.PassOver && LabOptimizedSeparation.SupportsPassOver(solver.Id))
            PassOverPairs = LabPassOver.Compile(Units, catalogue);
        var context = new LabAlgorithmContext(settings, Units, catalogue, Index, PassOverPairs);
        Targeting = target.Create(context);
        Engagement = engage.Create(context);
        Navigation = navigation.Create(context);
        Movement = movement.Create(context);
        Avoidance = avoidance.Create(context);
        Solver = solver.Create(context);
    }

    private void Deploy(int columns, float spacing, float distance)
    {
        var random = new Random(settings.Seed);
        int id = 0;
        for (int faction = 0; faction < 2; faction++)
        {
            int totalWeight = 0;
            for (int type = 0; type < Catalogue.Length; type++) totalWeight += Weight(settings.Weights[faction], type);
            for (int slot = 0; slot < remaining[faction]; slot++, id++)
            {
                int type = 0;
                if (totalWeight > 0)
                {
                    int roll = random.Next(totalWeight);
                    while (roll >= Weight(settings.Weights[faction], type)) roll -= Weight(settings.Weights[faction], type++);
                }
                int row = slot / columns;
                int rowWidth = Math.Min(columns, remaining[faction] - row * columns);
                float sign = faction == 0 ? -1 : 1;
                var position = new Vector2((slot % columns - (rowWidth - 1) * .5f) * spacing + random.NextSingle() * .08f,
                    (distance * .5f + row * spacing + random.NextSingle() * .08f) * sign);
                if (settings.Scenario == LabScenario.SurroundTarget && faction == 0)
                {
                    float angle = Mathf.Tau * (slot % columns) / columns;
                    position = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (distance * .5f + row * spacing);
                }
                if (settings.Scenario == LabScenario.TankThroughAllies && faction == 0 && slot == 0)
                {
                    type = 4;
                    position = new Vector2(0, -(distance * .5f + (remaining[0] / columns + 1) * spacing));
                }
                if (settings.Scenario == LabScenario.SurroundTarget && faction == 1)
                {
                    type = 4;
                    position = Vector2.Zero;
                }
                if (settings.Scenario == LabScenario.WalkerPassage && slot < 2)
                {
                    type = slot == 0 ? TallWalker : faction == 0 ? ShortWalker : 4;
                    position = new Vector2(slot == 0 ? 0 : faction == 0 ? 1.3f : -.85f,
                        sign * (slot == 0 ? distance * .5f + spacing : distance * .25f));
                }
                position = LegalSpawn(position, Catalogue[type], sign);
                var unit = new LabUnit { Position = position, PreviousPosition = position, Faction = faction,
                    Type = type, Target = -1, Health = Catalogue[type].MaxHealth, FirstRangeTick = -1,
                    AliveSlot = slot, Facing = faction == 0 ? 0 : Mathf.Pi };
                LabScenarios.Order(ref unit, settings.Scenario, HalfExtent);
                Units[id] = unit;
                living[faction][slot] = id;
            }
        }
    }

    private static int Weight(int[] weights, int type) => type < weights.Length ? weights[type] : 0;

    private Vector2 LegalSpawn(Vector2 point, LabUnitDefinition unit, float side)
    {
        if (Terrain.CanStand(point, unit)) return point;
        float edge = HalfExtent - unit.Radius - .01f;
        point.X = Mathf.Clamp(point.X, -edge, edge);
        for (int i = 0; i <= 64; i++)
        {
            float z = Mathf.Lerp(Mathf.Clamp(Mathf.Abs(point.Y), 0, edge), edge, i / 64f) * side;
            var candidate = new Vector2(point.X, z);
            if (Terrain.CanStand(candidate, unit)) return candidate;
        }
        throw new InvalidOperationException($"No legal spawn for {unit.Name}. Increase its slope limit or choose another terrain.");
    }

    // =========================================================
    public void Step(LabCapture capture = null)
    {
        Ticks++;
        long phase = capture?.Detailed == true ? Stopwatch.GetTimestamp() : 0;
        if (buildPreMoveIndex)
        {
            Index.Rebuild(Units);
            phase = capture?.Stamp(LabPhase.Grid, phase) ?? phase;
        }
        Targeting.Acquire(Units, living, remaining, Index, Ticks);
        phase = capture?.Stamp(LabPhase.Target, phase) ?? phase;
        Engagement.Plan(Units, Catalogue, goals, settings.Combat);
        for (int i = 0; i < Units.Length; i++)
            Units[i].Intention = goals[i].Travel > LabEngagementRule.Tolerance ? goals[i].Direction : Vector2.Zero;
        phase = capture?.Stamp(LabPhase.Engage, phase) ?? phase;
        Navigation.Route(Units, goals, Terrain);
        for (int i = 0; i < Units.Length; i++)
        {
            Units[i].WaitingForRoute = goals[i].Waiting;
            Units[i].NavigationDirection = goals[i].Travel > LabEngagementRule.Tolerance ? goals[i].Direction : Vector2.Zero;
        }
        phase = capture?.Stamp(LabPhase.Navigate, phase) ?? phase;
        Avoidance.Steer(Units, goals, Index);
        for (int i = 0; i < Units.Length; i++)
            Units[i].AvoidanceDirection = goals[i].Travel > LabEngagementRule.Tolerance ? goals[i].Direction : Vector2.Zero;
        phase = capture?.Stamp(LabPhase.Avoid, phase) ?? phase;
        Movement.Plan(Units, Catalogue, goals, proposals, Dt);
        phase = capture?.Stamp(LabPhase.Move, phase) ?? phase;
        if (Separation is { } separation) separation.Profile = capture?.Detailed == true;
        if (Solver is ILabProposalSeparation steering)
        {
            steering.Steer(Units, proposals, buildPreMoveIndex);
            phase = capture?.Stamp(LabPhase.SeparateMovement, phase) ?? phase;
        }
        var movementSolver = Solver as ILabMovementSeparation;
        ApplyMovement(movementSolver == null);
        phase = capture?.Stamp(LabPhase.Clearance, phase) ?? phase;
        if (movementSolver != null)
        {
            movementSolver.Move(Units, Terrain, Catalogue, settings.Combat);
            phase = capture?.Stamp(LabPhase.SeparateMovement, phase) ?? phase;
        }
        Solver.Step(Units, Terrain, Catalogue);
        phase = capture?.Stamp(LabPhase.Separate, phase) ?? phase;
        if (capture != null && Separation is { } solver) capture.Contact(solver);
        ResolveCombatAndProgress(capture?.Detailed == true ? capture : null, movementSolver != null);
        capture?.Stamp(LabPhase.CombatAndProgress, phase);
    }

    private void ApplyMovement(bool applyProposal)
    {
        for (int i = 0; i < Units.Length; i++)
        {
            ref var unit = ref Units[i];
            if (unit.Health <= 0) continue;
            unit.PreviousPosition = unit.Position;
            unit.Proposed = proposals[i];
            unit.SeparationDisplacement = Vector2.Zero;
            unit.Accepted = !applyProposal || unit.Proposed == Vector2.Zero ? Vector2.Zero :
                Terrain.Accept(unit.Position, unit.Proposed, Catalogue[unit.Type]);
            unit.Position += unit.Accepted;
        }
    }

    private void ResolveCombatAndProgress(LabCapture capture, bool canYieldInRange)
    {
        float time = Ticks * Dt;
        bool profile = capture != null;
        int intending = 0, progressing = 0;
        for (int i = 0; i < Units.Length; i++)
        {
            ref var unit = ref Units[i];
            if (unit.Health <= 0) continue;
            ref readonly var definition = ref Catalogue[unit.Type];
            unit.Displacement = unit.Position - unit.PreviousPosition;
            unit.Velocity = unit.Displacement / Dt;
            bool stationary = unit.Displacement.LengthSquared() < .000001f;
            unit.StationaryDuration = stationary ? unit.StationaryDuration + Dt : 0;
            bool wantsMove = unit.Intention != Vector2.Zero;
            bool waiting = unit.WaitingForRoute;
            bool blocked = unit.Proposed != Vector2.Zero &&
                unit.Accepted.Dot(unit.Proposed) < unit.Proposed.LengthSquared() * .01f;
            bool madeProgress = unit.Displacement.Dot(unit.Intention) > .001f;
            unit.ObstructedDuration = blocked ? unit.ObstructedDuration + Dt : 0;
            unit.StuckDuration = wantsMove && !waiting && !madeProgress ? unit.StuckDuration + Dt : 0;
            unit.Engagement = waiting ? LabEngagement.WaitingForNavigation : unit.StuckDuration >= .75f
                ? LabEngagement.Stuck : blocked ? LabEngagement.Obstructed : wantsMove
                ? LabEngagement.Moving : LabEngagement.Holding;
            if (profile && ((unit.PreviousPosition.Y < 0 && unit.Position.Y >= 0) ||
                (unit.PreviousPosition.Y > 0 && unit.Position.Y <= 0))) unit.Crossings++;
            if (profile)
            {
                unit.ProfiledDistance += unit.Displacement.Length();
                if (wantsMove && !waiting)
                {
                    intending++;
                    if (madeProgress) progressing++;
                }
            }
            if (unit.HasDestination && unit.Position.DistanceSquaredTo(unit.Destination) < .001f)
            {
                if (settings.Scenario == LabScenario.ContinuousMarch)
                    unit.Destination = new Vector2(unit.Destination.X, -unit.Destination.Y);
                else { unit.HasDestination = false; unit.HoldPosition = true; }
            }

            Vector2 facing = unit.AvoidanceDirection;
            unit.InWeaponRange = false;
            if (unit.Target >= 0)
            {
                ref readonly var target = ref Units[unit.Target];
                Vector2 offset = target.Position - unit.Position;
                if (!unit.HasDestination) facing = offset;
                if (settings.Combat)
                {
                    float reach = LabEngagementRule.Reach(definition, Catalogue[target.Type]) + LabEngagementRule.Tolerance;
                    unit.InWeaponRange = offset.LengthSquared() <= reach * reach;
                    if (unit.InWeaponRange && unit.FirstRangeTick < 0) unit.FirstRangeTick = Ticks;
                    if (unit.InWeaponRange)
                    {
                        // Hold-position units and stationary engagement plans may attack after the final range check.
                        if (!wantsMove || (canYieldInRange && !unit.HasDestination &&
                            unit.Accepted.LengthSquared() < .000001f))
                        {
                            unit.Engagement = LabEngagement.InRange;
                            if (time >= unit.ReadyAt)
                            {
                                unit.ReadyAt = time + definition.Cooldown;
                                unit.Engagement = LabEngagement.Attacking;
                                pendingDamage[unit.Target] += definition.Damage;
                            }
                        }
                    }
                }
            }
            if (facing.LengthSquared() > .000001f)
                unit.Facing = Mathf.RotateToward(unit.Facing, Mathf.Atan2(facing.X, facing.Y), definition.TurnSpeed * Dt);
        }

        capture?.CrowdProgress(intending, progressing, Alive);
        if (!settings.Combat) return;
        for (int i = 0; i < Units.Length; i++)
        {
            if (pendingDamage[i] == 0) continue;
            ref var unit = ref Units[i];
            unit.Health -= pendingDamage[i];
            pendingDamage[i] = 0;
            if (unit.Health > 0) continue;
            int faction = unit.Faction;
            int replacement = living[faction][--remaining[faction]];
            living[faction][unit.AliveSlot] = replacement;
            Units[replacement].AliveSlot = unit.AliveSlot;
        }
    }

    private string ComputeFingerprint()
    {
        ulong hash = 14695981039346656037UL;
        void Add(float value) => hash = unchecked((hash ^ BitConverter.SingleToUInt32Bits(value)) * 1099511628211UL);
        foreach (var unit in Units)
        {
            Add(unit.Type); Add(unit.Faction); Add(unit.Position.X); Add(unit.Position.Y);
            Add(unit.HoldPosition ? 1 : 0); Add(unit.HasDestination ? 1 : 0); Add(unit.Destination.X); Add(unit.Destination.Y);
        }
        foreach (var d in Catalogue)
        {
            Add(d.Radius); Add(d.Speed); Add(d.Weight); Add(d.PushResistance); Add(d.Range); Add(d.PreferredRange);
            Add(d.TurnSpeed); Add(d.MaxHealth); Add(d.Damage); Add(d.Cooldown); Add(d.MaxSlope); Add(d.SizeTier); Add(d.PassOverMaximumTier);
        }
        Add((int)Terrain.Kind); Add(Terrain.Extent);
        return hash.ToString("X16");
    }
}
