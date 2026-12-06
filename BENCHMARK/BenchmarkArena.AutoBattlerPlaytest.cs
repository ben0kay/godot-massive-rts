// Runs a private level-editor deployment using the authored battlefield and benchmark combat.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

public partial class BenchmarkArena
{
    private CommandSandbox autoBattlerPlaytestMap;
    private Node3D autoBattlerPlaytestPreview;
    private SoldierPlacement[] autoBattlerEnemies;
    private readonly List<BuildingPlacement> autoBattlerDefenses = new();
    private ObstacleRectangle[] autoBattlerCover, autoBattlerWater;
    private string naturalSlopeLoadError;
    private ObstacleRectangle[] autoBattlerSlopeBlockers = Array.Empty<ObstacleRectangle>();
    private ObstacleRectangle[] autoBattlerTrenchBlockers = System.Array.Empty<ObstacleRectangle>();
    private ForestCover autoBattlerForest;
    private WorldPaint autoBattlerPaint;
    private ObstacleField autoBattlerSight, autoBattlerPaintCollision;

    private readonly DisruptorGrid.LineTool blueDisruptorLine = new();
    private HashSet<Vector2I> blueDisruptors = new();
    private MultiMeshInstance3D blueDisruptorView, blueDisruptorPreview;
    private bool IsOffense => autoBattlerPlaytestMap?.AutoBattlerRules?.Objective == AutoBattlerRules.ObjectiveType.DestroyCitadel;
    private int offenseCitadelSlot = -1;
    private StructureHealth offenseCitadel;
    private bool offenseBattleEnded;
    private bool IsDefense => autoBattlerPlaytestMap?.AutoBattlerRules?.Objective == AutoBattlerRules.ObjectiveType.ProtectCitadel;
    private bool HasCitadelObjective => IsOffense || IsDefense;
    private byte AssaultFaction => IsDefense ? Factions.Red : Factions.Blue;
    private bool IsAssaultFaction(byte faction) => IsDefense ? faction != Factions.Blue : faction == Factions.Blue;
    private int EnemyGroundRemaining => units.Alive - units.FactionAlive[Factions.Blue];
    private bool HasDefenseAttackers => units.HasStructureAttackers || HasCitadelObjective;

    // Check at the tick boundary, not after rendering or a whole frame of catch-up ticks.
    private bool TryFinishOffense()
    {
        if (!HasCitadelObjective || spawning || units == null || offenseCitadel == null) return false;
        if (offenseBattleEnded) return true;
        if (airSquadron?.HasCrashes == true) return false;
        if (!offenseCitadel.Destroyed && airSquadron?.HasInterceptorEffects == true) return false;
        if (campaignRoster != null && !campaignBattleRunning) return false;
        bool attackersRemain = (IsDefense ? EnemyGroundRemaining : units.FactionAlive[Factions.Blue]) > 0 ||
            (airSquadron?.Alive(AssaultFaction) ?? 0) > 0 ||
            (IsDefense ? redWave?.Pending : blueWave?.Pending) == true;
        if (!offenseCitadel.Destroyed && (attackersRemain || (IsDefense && projectiles?.Count > 0))) return false;
        bool victory = IsDefense ? !offenseCitadel.Destroyed : offenseCitadel.Destroyed;
        offenseBattleEnded = true;
        paused = true;
        if (campaignHud != null) FinishCampaignBattle(victory ? "Victory" : "Defeat");
        else panel.Status.Text = IsDefense ? (victory ? "Victory · Blue Citadel held" : "Defeat · Blue Citadel destroyed") : victory ? "Victory · Red Citadel destroyed" : "Defeat · Blue army eliminated";
        armyBalanceHud?.RefreshCounts();
        return true;
    }

    private float DisruptorHeight(Vector3 point) =>
        autoBattlerPlaytestMap.GetNodeOrNull<CommandTerrain>("Terrain")?.Field?.At(point.X, point.Z) ?? 0f;

    private void PreviewBlueDisruptors(IReadOnlyCollection<Vector2I> cells)
    {
        if (blueDisruptorPreview != null)
            DisruptorGridVisual.Refresh(blueDisruptorPreview, cells, Factions.Blue, DisruptorHeight);
    }

    private void CancelBlueDisruptorLine()
    {
        blueDisruptorLine.Cancel();
        PreviewBlueDisruptors(Array.Empty<Vector2I>());
    }

    private bool HandleBlueDisruptors(InputEvent input) =>
        blueDisruptorLine.Handle(input, painter.TryGround, blueDisruptors, campaignRoster.OwnedDisruptorTiles,
            cell => DisruptorGrid.Inside(cell, autoBattlerPlaytestMap.MapSize) &&
                autoBattlerPlaytestMap.AutoBattlerRules.AllowsBlueDeployment(DisruptorGrid.Center(cell), DisruptorGrid.Size * 0.5f),
            draft =>
            {
                blueDisruptors = draft;
                DisruptorGridVisual.Refresh(blueDisruptorView, draft, Factions.Blue, DisruptorHeight);
            }, campaignHud.ReportDisruptors, PreviewBlueDisruptors);

    private ObstacleField BattleSight => autoBattlerPlaytestMap != null ? autoBattlerSight : baseMovementObstacles;
    private ObstacleField baseMovementObstacles;
    private float BattleBoundary => autoBattlerPlaytestMap?.MapSize * 0.5f ?? DeploymentLayout.WorldHalfWidth;

    private bool UseBoundedTerrainNavigation =>
        boundedTerrainNavigationOptIn || autoBattlerSlopeBlockers.Length != 0 || autoBattlerPaint?.RequiresBoundedTerrainRouting == true;

    private void RebuildBattleNavigation(bool deferGraphs = false, string reason = "battle setup")
    {
        long started = BeginCapturedRouterReplacement();
        if (recording != null && movementExperiments?.UseScheduled == true)
            navigation?.ObserveHorizonBoundary(units, movementExperiments, recording.Horizon, tick, replacing: true);
        if (navigation?.Connectivity is { } oldConnectivity)
        {
            retiredConnectivity = oldConnectivity.Read();
            connectivityInvalidations++;
            lastNavigationPreparationOutcome = $"Effective: connectivity invalidated · {reason}";
            RefreshNavigationPreparationStatus();
        }
        if (navigation?.CorridorCertificates is { } oldCorridors)
        {
            retiredCorridors = oldCorridors.Read();
            movementExperiments?.NotifyCorridorStatus();
        }
        navigation = offenseBattleEnded || obstacles == null ? null :
            new ObstacleNavigation(obstacles, catalog, units.Position.Length, Config.RouteSectorSize,
                Mathf.Clamp(Config.RouteCacheCapacity, 64, 8192), Mathf.Clamp(Config.RoutesPerFrame, 1, 64), deferGraphs, UseBoundedTerrainNavigation,
                forestSettings.EnableIndependentRouteScheduling, forestSettings.EnableSharedRouteReuse, engagementDiagnostics)
            {
                PartialEngagement = units.Engagement is { PartialApproachesEnabled: true } planner ? planner : null,
                ReuseRefinementNodeClearance = forestSettings.EnableRefinementNodeClearanceReuse,
                ReuseCorridors = panel.ReuseCorridors,
                ReuseWaypoints = panel.ReuseWaypoints
            };
        EndCapturedRouterReplacement(started, reason);
        if (navigation != null)
        {
            routerRefreshCount++;
            routerRefreshReason = reason;
        }
    }

    internal void ConfigureAutoBattlerPlaytest(CommandSandbox map)
    {
        autoBattlerPlaytestMap = map;
        openInDeployment = true;
        map.AuthoringPreview = true;
        if (!IsOffense)
        {
            aircraftRoster = editorCatalog != null
                ? editorCatalog.Air.Select(entry => entry.Definition).ToArray()
                : (SoldierCatalog ?? GD.Load<UnitCatalog>(UnitCatalogPath)).ReadRoster().Air.ToArray();
            RefreshAircraftFlights();
        }
        AddChild(map);
    }

    private void PrepareAutoBattlerPlaytest()
    {
        var map = autoBattlerPlaytestMap;
        playtestSun = BattlefieldLighting.AddSun(map);
        var defaultBasis = playtestSun.Basis;
        panel.PlaytestLightingChanged += (strength, fill, direction) =>
        {
            lightingSettings.DayStrength = strength;
            lightingSettings.DayFill = fill;
            playtestSun.Basis = defaultBasis.Rotated(Vector3.Up, Mathf.DegToRad(direction));
            ApplyBattlefieldLight();
        };
        ApplyBattlefieldLight();
        litUnitMaterials = BattlefieldLighting.CreateUnitMaterials(catalog, battleUnitVisuals);
        map.UpdateGroundBounds();
        blueDisruptorView = new MultiMeshInstance3D { Visible = false };
        blueDisruptorPreview = new MultiMeshInstance3D { Visible = false };
        var redDisruptorView = new MultiMeshInstance3D { Visible = false };
        map.AddChild(blueDisruptorView);
        map.AddChild(blueDisruptorPreview);
        map.AddChild(redDisruptorView);
        DisruptorGridVisual.Refresh(redDisruptorView, map.AutoBattlerRules.RedDisruptorCells.ToArray(),
            Factions.Red, DisruptorHeight);
        var commandTerrain = map.GetNodeOrNull<CommandTerrain>("Terrain");
        terrain = commandTerrain?.Field;
        var paint = autoBattlerPaint = map.GetNodeOrNull<WorldPaint>("WorldPaint");
        var (rocks, water) = paint?.Compile() ?? (Array.Empty<ObstacleRectangle>(), Array.Empty<ObstacleRectangle>());
        try
        {
            var slopes = map.CompileSlopeField(paint, catalog, forestSettings);
            NaturalSlopeMovement.ValidateAuthored(map, catalog, slopes);
            if (slopes != null) autoBattlerSlopeBlockers = slopes.Rectangles.ToArray();
        }
        catch (InvalidOperationException error)
        {
            naturalSlopeLoadError = error.Message;
        }
        autoBattlerCover = map.ReadAuthoredWalls(updateVisuals: true).Concat(rocks).ToArray();
        autoBattlerWater = water;
        weather.SetWater(paint?.MovementWater ?? water);
        autoBattlerForest = paint?.Forest;
        if (IsEditorClashTest)
        {
            RestoreClashPresetEnvironment(defaultBasis);
            AddClashLightingDebug(playtestSun, defaultBasis);
        }

        var enemies = new List<SoldierPlacement>();
        foreach (var child in map.GetNodeOrNull<Node3D>("StartingUnits")?.GetChildren() ?? new Godot.Collections.Array<Node>())
        {
            if (child is not CommandUnitPlacement group || !group.IsAuthoredEnemy) continue;
            if (!catalog.TryResolve(group.Unit?.Id, out byte type))
            {
                if (campaignRoster != null) campaignMapError = "The map contains an unrecognized enemy soldier type.";
                continue;
            }
            if (map.AutoBattlerRules.MultiFactionDeployment && !group.FitsSide(map.AutoBattlerRules, group.GlobalPosition))
            {
                campaignMapError = $"Place every {Factions.Name((byte)group.Faction)} formation inside its deployment zone.";
                break;
            }
            var facing = Vector2.Up.Rotated(-group.GlobalRotation.Y);
            foreach (var position in group.Positions(catalog[type].Footprint))
            {
                if (campaignRoster != null && enemies.Count == Config.MaxSoldiers)
                {
                    campaignMapError = "The authored enemy army exceeds the simulation's soldier capacity.";
                    break;
                }
                enemies.Add(new SoldierPlacement(0, 0, (byte)group.Faction, type) { AuthoredPosition = position, AuthoredFacing = facing });
            }
        }
        autoBattlerEnemies = enemies.ToArray();
        paintedRedReserveCount = (int)Math.Min(int.MaxValue,
            RedReserveFormation.Groups(map).Sum(group => (long)group.SoldierCount));

        if (map.GetNodeOrNull<Node3D>("StartingDefenses") is Node3D defenses)
            foreach (var child in defenses.GetChildren())
                if (child is CommandLaserPlacement tower && (tower.Red || IsDefense))
                {
                    if (!buildings.TryResolve(tower.EffectiveDefinition?.Id, out int type))
                    {
                        if (campaignRoster != null) campaignMapError = "The map contains an unrecognized Red defense.";
                        continue;
                    }
                    if (campaignRoster != null && autoBattlerDefenses.Count == DeploymentLayout.MaxBuildings)
                    {
                        campaignMapError = "The authored Red defenses exceed the simulation's defense capacity.";
                        break;
                    }
                    var area = tower.Footprint(tower.GlobalPosition);
                    if (HasCitadelObjective && tower.Red != IsDefense && tower.EffectiveDefinition.Id == "citadel")
                    {
                        if (offenseCitadelSlot >= 0) campaignMapError = "This battle requires exactly one objective Citadel.";
                        offenseCitadelSlot = autoBattlerDefenses.Count;
                    }
                    autoBattlerDefenses.Add(new BuildingPlacement(area.X, area.Z, tower.Red ? Factions.Red : Factions.Blue, type,
                        campaignRoster != null ? area.GridSize : DeploymentLayout.CellSize));
                }

        if (HasCitadelObjective && offenseCitadelSlot < 0) campaignMapError = "This battle requires exactly one objective Citadel.";
        autoBattlerTrenchBlockers = map.GetNodeOrNull<CommandTerrain>("Terrain")?.TrenchBlockers ?? System.Array.Empty<ObstacleRectangle>();
        autoBattlerPaintCollision = BuildAutoBattlerField(autoBattlerCover.Concat(autoBattlerWater).Concat(autoBattlerTrenchBlockers).Concat(autoBattlerSlopeBlockers)
            .Concat(autoBattlerPaint?.DenseForestBlockers ?? System.Array.Empty<ObstacleRectangle>())
            .Concat(autoBattlerDefenses.Where(defense => !buildings[defense.Type].ProximityMine).Select(defense => defense.Footprint(buildings)))
            .Concat(BuildingRuin.AuthoredOn(map).Select(ruin => new ObstacleRectangle
                { WorldBounds = ruin.BoundsAt(ruin.GlobalPosition) })));
        painter.BrushFaction = Factions.Blue;
        painter.InitialFacing = placement => placement.Faction == Factions.Blue
            ? map.AutoBattlerRules.BlueDeploymentFacing(placement.Position()) : placement.AuthoredFacing;
        if (campaignRoster == null) painter.PaintRestriction = CanDeployBlue;
        painter.SetPreviewTerrain(terrain);
        autoBattlerPlaytestPreview = LevelLayoutPreview.Build(map, redOnly: campaignRoster != null && !IsDefense, holographicDeployment: true, concealMines: true);
        if (campaignRoster != null) PrepareCampaignDeployment();
    }

    private bool CanDeployBlue(SoldierPlacement placement)
    {
        if (placement.Faction != Factions.Blue) return false;
        Vector3 position = placement.Position();
        float radius = catalog[placement.Type].Footprint;
        float half = autoBattlerPlaytestMap.MapSize * 0.5f;
        var rules = autoBattlerPlaytestMap.AutoBattlerRules;
        bool hasZone = rules.MultiFactionDeployment || rules.LineAxis != AutoBattlerRules.DeploymentAxis.Disabled || rules.BlueDeploymentCells.Count > 0;
        return Mathf.Abs(position.X) + radius <= half && Mathf.Abs(position.Z) + radius <= half &&
            (!hasZone || (rules.MultiFactionDeployment
                ? AutoBattlerRules.InsideZone(position, radius, campaignZoneCells ??= new HashSet<Vector2I>(rules.BlueDeploymentCells))
                : rules.AllowsBlueDeployment(position, radius))) &&
            autoBattlerPaintCollision?.ForUnit(catalog[placement.Type]).IntersectsCircle(ObstacleField.Xz(position), radius) != true;
    }

    private ObstacleField BuildAutoBattlerField(IEnumerable<ObstacleRectangle> areas, Rect2[] bridges = null)
    {
        var rectangles = areas.ToArray();
        return rectangles.Length == 0 ? null : new ObstacleField(rectangles, autoBattlerPlaytestMap.MapSize * 0.5f, bridges);
    }

    private void RefreshAutoBattlerFields(bool profileStartup = false)
    {
        long fieldStart = recording == null ? 0 : Stamp();
        long phase = profileStartup ? LoadingStamp() : 0;
        var survivingDefenses = defenseSystem?.Structures.Where(structure => structure?.Destroyed == false)
            .Select(structure => structure.Area with { Source = ObstacleSource.Structure }) ?? Enumerable.Empty<ObstacleRectangle>();
        var cover = autoBattlerCover.Concat(survivingDefenses).ToArray();
        var forest = units?.ForestCrushing;
        var denseSight = forest?.DenseEnabled == true ? forest.DenseSight : autoBattlerPaint?.DenseForestSight;
        var denseMovement = forest?.DenseMovement ?? autoBattlerPaint?.DenseForestBlockers ?? System.Array.Empty<ObstacleRectangle>();
        autoBattlerSight = ObstacleField.WithDenseForest(BuildAutoBattlerField(cover), denseSight);
        LoadingPhase("Cover assembly and sight field / BVH", phase);
        phase = profileStartup ? LoadingStamp() : 0;
        SetBattleObstacles(BuildAutoBattlerField(cover.Concat(autoBattlerPaint?.MovementWater ?? autoBattlerWater).Concat(autoBattlerTrenchBlockers)
            .Concat(denseMovement).Concat(autoBattlerSlopeBlockers), autoBattlerPaint?.BridgeAreas), null, measureField: false);
        LoadingPhase("Base movement field / BVH (water, bridges, trenches, slopes, dense forest)", phase);
        if (fieldStart != 0) recording.Details.FieldMs += Elapsed(fieldStart);
    }
}
