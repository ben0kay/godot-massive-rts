// Connects the AutoBattler campaign roster and outcome to the shared arena lifecycle.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

public partial class BenchmarkArena
{
    private const float CampaignBattleTimeLimit = 300f;
    private AutoBattlerCampaignState campaignRoster;
    private AutoBattlerHud campaignHud;
    private MissionDialogueController missionDialogue;

    // =========================================================
    // Runtime objective owners can publish an authored mission event by stable ID.
    internal void PublishMissionEvent(string id)
    {
        if (campaignBattleRunning) missionDialogue?.Trigger(MissionDialogueTrigger.MissionEvent, id);
    }
    private HashSet<string> allowedCampaignUnits;
    private HashSet<Vector2I> campaignZoneCells;
    private readonly Dictionary<Vector2I, List<SoldierPlacement>> campaignRedBuckets = new();
    private int campaignInitialBlue, acceptedMedalCommands;
    private long medalBlueStartingRating, medalEnemyStartingRating;
    private long campaignRedStrength;
    private long autoBattlerElapsedTicks;
    private Label autoBattlerClock;
    private double AutoBattlerElapsedSeconds => autoBattlerElapsedTicks * (double)Config.TickSeconds;

    private void AddAutoBattlerClock(CanvasLayer layer)
    {
        autoBattlerClock = new Label
        {
            Visible = false, AnchorLeft = 1, AnchorRight = 1,
            OffsetLeft = -110, OffsetRight = -12, OffsetTop = 12,
            HorizontalAlignment = HorizontalAlignment.Right,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        autoBattlerClock.AddThemeFontSizeOverride("font_size", 24);
        autoBattlerClock.AddThemeColorOverride("font_outline_color", Colors.Black);
        autoBattlerClock.AddThemeConstantOverride("outline_size", 5);
        layer.AddChild(autoBattlerClock);
    }

    private void ShowAutoBattlerClock(bool visible)
    {
        autoBattlerElapsedTicks = 0;
        if (autoBattlerClock == null) return;
        autoBattlerClock.Text = "00:00";
        autoBattlerClock.Visible = visible;
        panel.MakeRoomForBattleClock(visible);
    }

    private void AdvanceAutoBattlerClock(int steps)
    {
        if (steps == 0 || autoBattlerPlaytestMap == null) return;
        tacticalHud?.SetClock(AutoBattlerElapsedSeconds);
        if (campaignBattleRunning) missionDialogue?.AdvanceClock(AutoBattlerElapsedSeconds);
        int seconds = (int)AutoBattlerElapsedSeconds;
        if (autoBattlerClock != null && seconds != (int)((autoBattlerElapsedTicks - steps) * (double)Config.TickSeconds))
            TacticalHudStyle.Set(autoBattlerClock, $"{seconds / 60:00}:{seconds % 60:00}");
    }
    private bool campaignBattleRunning;
    private string campaignMapError;

    private string battleCampaignId;
    private Action returnFromEditorClashTest;
    private bool IsEditorClashTest => returnFromEditorClashTest != null;
    private bool CollectCasualties => CampaignCatalog.IsSkirmish(battleCampaignId)
        ? Config.SkirmishCasualtyReport : Config.MissionCasualtyReport;
    private bool IsBudgetSkirmish => !IsEditorClashTest && CampaignCatalog.IsSkirmish(battleCampaignId) &&
        autoBattlerPlaytestMap?.AutoBattlerRules?.SkirmishMode == AutoBattlerRules.ArmySelectionMode.CreditBudget;

    private LevelSession campaignSession;

    internal void ConfigureCampaignBattle(CommandSandbox map, AutoBattlerCampaignState roster, string campaignId,
        LevelSession session = null)
    {
        campaignSession = session;
        campaignRoster = roster;
        battleCampaignId = campaignId;
        ConfigureAutoBattlerPlaytest(map);
    }

    internal void ConfigureEditorClashTest(CommandSandbox map, string campaignId, Action returnToEditor)
    {
        returnFromEditorClashTest = returnToEditor;
        var roster = GD.Load<UnitCatalog>(UnitCatalogPath).Definitions
            .Where(unit => unit != null).ToDictionary(unit => unit.Id, _ => Config.MaxSoldiers);
        ConfigureCampaignBattle(map, new AutoBattlerCampaignState { OwnedUnits = roster }, campaignId);
    }

    private void PrepareCampaignDeployment()
    {
        var rules = autoBattlerPlaytestMap.AutoBattlerRules;
        allowedCampaignUnits = new HashSet<string>(IsEditorClashTest ? Array.Empty<string>() : rules.AllowedBlueUnitIds ?? Array.Empty<string>(), StringComparer.Ordinal);
        campaignZoneCells = new HashSet<Vector2I>(rules.BlueDeploymentCells);
        foreach (var soldier in autoBattlerEnemies)
        {
            if (soldier.Faction == Factions.Red) campaignRedStrength += catalog.BattleRating(soldier.Type);
            var bucket = DeploymentCell(soldier.Position());
            if (!campaignRedBuckets.TryGetValue(bucket, out var list))
                campaignRedBuckets.Add(bucket, list = new());
            list.Add(soldier);
        }

        painter.PlacementError = CampaignPlacementError;
        painter.PreviewPlacementError = CampaignPlacementGeometryError;
        painter.RemainingPlacementCapacity = CampaignRemainingPlacementCapacity;
        painter.SoldierBrushSize = 1;
        var choices = Enumerable.Range(0, catalog.Count)
            .Select(index => (Type: (byte)index, Unit: catalog[index]))
            .Where(entry => campaignRoster.Owned(entry.Unit.Id) > 0 &&
                (allowedCampaignUnits.Count == 0 || allowedCampaignUnits.Contains(entry.Unit.Id)))
            .Select(entry => (entry.Type, entry.Unit.Name, entry.Unit.Outline)).ToArray();
        if (choices.Length > 0) painter.BrushType = choices[0].Type;

        campaignHud = new AutoBattlerHud(autoBattlerPlaytestMap.LevelSettings.MenuName, choices,
            type => { SelectTestAircraft(null); painter.BrushType = type; }, size => painter.SoldierBrushSize = size,
            () => { painter.Clear(); if (IsEditorClashTest) ClearTestAircraft(); }, StartCampaignBattle, () => EnterDeployment(),
            ReturnFromCampaignBattle, MaxReserve, Reserved, SetReserve, seconds => blueReserveSeconds = seconds,
            spread => painter.SoldierBrushSpread = spread, CreateCircleMeshToggle(), skirmish: CampaignCatalog.IsSkirmish(battleCampaignId), battlefieldReport: CollectCasualties, definitionFor: type => catalog.Definition(type));
        AddChild(campaignHud);
        string dialoguePath = autoBattlerPlaytestMap.LevelSettings.MissionDialoguePath;
        if (CampaignCatalog.IsMission(battleCampaignId) && !string.IsNullOrWhiteSpace(dialoguePath))
        {
            var sequence = ResourceLoader.Exists(dialoguePath)
                ? ResourceLoader.Load(dialoguePath) as MissionDialogueSequence : null;
            if (sequence != null)
            {
                missionDialogue = new MissionDialogueController(sequence);
                AddChild(missionDialogue);
            }
            else GD.PushWarning($"Could not load mission dialogue: {dialoguePath}");
        }
        campaignHud.AddDisruptorControls(campaignRoster.OwnedDisruptorTiles, enabled =>
        {
            painter.CancelDrag();
            CancelBlueDisruptorLine();
            painter.TrapInput = enabled ? HandleBlueDisruptors : null;
        });
        bool priorities = CampaignCatalog.IsSkirmish(battleCampaignId)
            ? Config.SkirmishDeploymentTargetPriority : Config.MissionDeploymentTargetPriority;
        if (campaignHud.DeploymentOrderControls != null)
        {
            painter.Orders.AddControls(campaignHud.DeploymentOrderControls, priorities ? catalog : null);
            if (IsEditorClashTest)
                foreach (var unit in aircraftRoster)
                    campaignHud.DeploymentOrderControls.AddChild(UIButtonFactory.Create(
                        $"Paint {unit.DisplayName}", () => SelectTestAircraft(unit), UIButtonStyle.Compact));
        }
    }

    private static Vector2I DeploymentCell(Vector3 position) => new(
        Mathf.FloorToInt(position.X / DeploymentLayout.CellSize),
        Mathf.FloorToInt(position.Z / DeploymentLayout.CellSize));

    private (long Units, long Slots) CampaignRemainingPlacementCapacity(byte type)
    {
        string id = catalog[type].Id;
        long units = allowedCampaignUnits.Count != 0 && !allowedCampaignUnits.Contains(id)
            ? 0 : (long)campaignRoster.Owned(id) - Reserved(type) - painter.Layout.CountForType(type);
        long slots = (long)Config.MaxSoldiers - autoBattlerEnemies.Length - AuthoredRedReserve -
            blueReserveCount - painter.Layout.Placements.Count;
        return (units, slots);
    }

    private string CampaignPlacementError(SoldierPlacement placement)
    {
        var (units, slots) = CampaignRemainingPlacementCapacity(placement.Type);
        if (units <= 0)
            return "No eligible soldiers of this type are available. Erase placements or recruit more in Headquarters.";
        if (slots <= 0 && !painter.Layout.TryGet(new Vector2I(placement.X, placement.Z), out _))
            return "This placement exceeds the simulation's total soldier capacity.";
        return CampaignPlacementGeometryError(placement);
    }

    private string CampaignPlacementGeometryError(SoldierPlacement placement)
    {
        ref readonly var unit = ref catalog[placement.Type];
        Vector3 position = placement.Position();
        float radius = unit.Footprint;
        float half = autoBattlerPlaytestMap.MapSize * 0.5f;
        if (Mathf.Abs(position.X) + radius > half || Mathf.Abs(position.Z) + radius > half ||
            !autoBattlerPlaytestMap.AutoBattlerRules.AllowsSide(position, radius, blue: true) ||
            !InsideCampaignPaintedZone(position, radius))
            return "Place the entire soldier footprint inside the Blue deployment area.";

        Vector2 point = ObstacleField.Xz(position);
        if (autoBattlerPaintCollision?.ForTier(unit.SizeTier).IntersectsCircle(point, radius) == true)
            return "The soldier footprint overlaps blocked terrain or a defense.";

        var center = DeploymentCell(position);
        int extent = Mathf.CeilToInt((radius + catalog.MaxFootprint) / DeploymentLayout.CellSize);
        for (int z = center.Y - extent; z <= center.Y + extent; z++)
        for (int x = center.X - extent; x <= center.X + extent; x++)
        {
            if (!campaignRedBuckets.TryGetValue(new Vector2I(x, z), out var soldiers)) continue;
            foreach (var enemy in soldiers)
            {
                float spacing = radius + catalog[enemy.Type].Footprint;
                if (point.DistanceSquaredTo(ObstacleField.Xz(enemy.Position())) < spacing * spacing)
                    return "The soldier footprint overlaps an authored enemy.";
            }
        }
        return null;
    }

    private bool InsideCampaignPaintedZone(Vector3 position, float radius)
    {
        var rules = autoBattlerPlaytestMap.AutoBattlerRules;
        if (campaignZoneCells.Count == 0 && !rules.MultiFactionDeployment)
            return IsEditorClashTest || rules.LineAxis != AutoBattlerRules.DeploymentAxis.Disabled;
        return AutoBattlerRules.InsideZone(position, radius, campaignZoneCells);
    }

    private string CampaignStartError()
    {
        if (campaignMapError != null) return campaignMapError;
        if (autoBattlerEnemies.Length == 0 && !autoBattlerDefenses.Any(defense => defense.Faction == Factions.Red) && AuthoredRedReserve == 0 && RedAircraftCount == 0) return "This level has no authored enemy forces.";
        if (campaignZoneCells.Count == 0 && (autoBattlerPlaytestMap.AutoBattlerRules.MultiFactionDeployment ||
            (!IsEditorClashTest && autoBattlerPlaytestMap.AutoBattlerRules.LineAxis == AutoBattlerRules.DeploymentAxis.Disabled)))
            return "This map has no authored Blue deployment area.";
        if (painter.Layout.Placements.Count == 0 && blueReserve.Count == 0 && BlueAircraftCount == 0) return "Deploy or reserve at least one Blue unit.";
        if ((long)painter.Layout.Placements.Count + autoBattlerEnemies.Length + AuthoredRedReserve + blueReserveCount > Config.MaxSoldiers)
            return "Both armies together exceed the simulation's total soldier capacity.";
        return null;
    }

    private void UpdateCampaignDeployment()
    {
        var layout = painter.Layout;
        campaignHud.ShowDeployment(type =>
        {
            int owned = campaignRoster.Owned(catalog[type].Id), deployed = layout.CountForType(type);
            int reserved = Reserved(type);
            if (IsEditorClashTest)
            {
                var (_, slots) = CampaignRemainingPlacementCapacity(type);
                return ((int)Math.Max(0, slots), $"Test roster  ·  Deployed {deployed:N0}  ·  Reserve {reserved:N0}");
            }
            return (owned - deployed - reserved, $"{(IsBudgetSkirmish ? "Purchased" : CampaignCatalog.IsSkirmish(battleCampaignId) ? "Preset" : "Owned")} {owned:N0}  ·  Deployed {deployed:N0}  ·  Reserve {reserved:N0}");
        }, layout.StrengthOf(Factions.Blue), campaignRedStrength, blueReserveCount,
            (IsOffense ? "Destroy the Red Citadel\n" : IsDefense ? "Protect the Blue Citadel\n" : "") +
            $"Red starting defenses: {autoBattlerDefenses.Count(defense => defense.Faction == Factions.Red && !buildings[defense.Type].ProximityMine):N0}" +
            (AuthoredRedReserve > 0 ? $"\nRed reinforcements: {AuthoredRedReserve:N0}" : "") +
            (BlueAircraftCount + RedAircraftCount > 0 ? $"\nAircraft: Blue {BlueAircraftCount} · Red {RedAircraftCount}" : ""),
            CampaignStartError());

        if (IsEditorClashTest)
        {
            // The campaign painter holds only Blue placements; Red is authored separately.
            // Quote cached per-type counts, actual reserves and compiled aircraft flights.
            long credits = 0, unpriced = 0;
            void Quote(long count, UnitDefinition definition)
            {
                if (count <= 0) return;
                if (definition != null && EntityCreditPricing.IsConfigured(definition.CreditPrice))
                    credits += EntityCreditPricing.Cost(count, definition.CreditPrice);
                else unpriced += count;
            }

            for (int i = 0; i < catalog.Count; i++)
            {
                byte type = (byte)i;
                Quote((long)layout.CountForType(type) + Reserved(type), catalog.Definition(type));
            }
            foreach (var flight in aircraftFlights)
                if (flight.Faction == Factions.Blue) Quote(flight.Count, flight.Unit);

            campaignHud.ShowTestArmyCost(credits, unpriced);
        }
    }

    private void StartCampaignBattle()
    {
        string error = CampaignStartError();
        if (error != null) { campaignHud.Report(error); return; }
        campaignInitialBlue = painter.Layout.Placements.Count;
        var settings = new DeploymentPainter.BattleSettings(12345, new GuardOrder[Factions.Count], 0);
        StartPaintedBattle(painter.Layout, settings, painter.ObstacleMesh);
        if (spawning) campaignHud.ShowPreparing();
    }

    private void UpdateCampaignOutcome(int steps)
    {
        if (!campaignBattleRunning || steps == 0 || airSquadron?.HasCrashes == true) return;
        if (HasCitadelObjective && TryFinishOffense()) return;
        if (IsDefense)
        {
            if (AutoBattlerElapsedSeconds >= CampaignBattleTimeLimit) FinishCampaignBattle("Stalemate");
            return;
        }
        bool missilesPending = airSquadron?.HasInterceptorEffects == true;
        if (!missilesPending && units.FactionAlive[Factions.Blue] == 0 && (airSquadron?.Alive(Factions.Blue) ?? 0) == 0 && blueWave?.Pending != true) FinishCampaignBattle("Defeat");
        else if (!missilesPending && !IsOffense && EnemyGroundRemaining == 0 && (airSquadron?.Alive(Factions.Red) ?? 0) == 0 && redWave?.Pending != true && projectiles.Count == 0 &&
            (defenseSystem == null || defenseSystem.Structures.All(tower => tower.Destroyed)))
            FinishCampaignBattle("Victory");
        else if (AutoBattlerElapsedSeconds >= (redWave?.Lanes != null ?
            Mathf.Max(CampaignBattleTimeLimit, redWave.TimeToFinish + 15f) : CampaignBattleTimeLimit)) FinishCampaignBattle("Stalemate");
    }

    // Capture ratings after deployment and before the first simulation step.
    private void CaptureMedalStartingStrength()
    {
        acceptedMedalCommands = 0;
        medalBlueStartingRating = units.ArmyStatistics[Factions.Blue].Strength
            + (airSquadron?.ArmyStatistics(Factions.Blue).Strength ?? 0);
        medalEnemyStartingRating = 0;
        for (byte faction = 0; faction < Factions.Count; faction++)
        {
            if (faction == Factions.Blue) continue;
            medalEnemyStartingRating += units.ArmyStatistics[faction].Strength
                + (airSquadron?.ArmyStatistics(faction).Strength ?? 0);
        }
        AddReserves(blueWave);
        AddReserves(redWave);

        void AddReserves(ReserveWave wave)
        {
            if (wave == null) return;
            foreach (var soldier in wave.Soldiers)
            {
                long rating = catalog.BattleRating(soldier.Type);
                if (soldier.Faction == Factions.Blue) medalBlueStartingRating += rating;
                else medalEnemyStartingRating += rating;
            }
        }
    }

    private void RecordAcceptedMedalCommand()
    {
        if (campaignBattleRunning) acceptedMedalCommands++;
    }

    private double MedalElapsedSeconds()
    {
        // Recover an exact tick rate when TickSeconds is its single-precision reciprocal.
        double rate = Math.Round(1d / Config.TickSeconds);
        return rate > 0d && (float)(1d / rate) == Config.TickSeconds
            ? autoBattlerElapsedTicks / rate : AutoBattlerElapsedSeconds;
    }

    private void FinishCampaignBattle(string result)
    {
        if (!campaignBattleRunning) return;
        campaignBattleRunning = false;
        AudioManager.Instance?.StopOwnedBy(this);
        units.UnitPromoted = null;
        ClearLiveCommands();
        paused = true;
        if (HasCitadelObjective) offenseBattleEnded = true;
        // All original Blue IDs precede Red IDs in the all-auto-attack snapshot.
        int survivors = 0, openingEscaped = 0;
        for (int id = 0; id < campaignInitialBlue; id++)
        {
            if (units.Faction[id] != Factions.Blue) continue;
            if (units.Health[id] > 0f) survivors++;
            else if (units.IsRetreating(id)) openingEscaped++;
        }
        int defenses = defenseSystem?.Structures.Count(tower => tower.Faction == Factions.Red && !tower.Destroyed) ?? 0;
        int arrived = blueWave?.Released ?? 0;
        string reserveResult = blueWave == null ? "" :
            $"\nBlue reserve survivors {units.FactionAlive[Factions.Blue] - survivors + units.Escaped[Factions.Blue] - openingEscaped:N0} / {arrived:N0} arrived";
        string survivorLabel = blueWave == null ? "Blue survivors" : "Blue opening survivors";
        armyBalanceHud?.RefreshCounts();
        tacticalHud?.Refresh();
        tacticalHud?.SetArrivals("");
        UpdateTacticalControls();
        RefreshTacticalMinimap();
        string airResult = airSquadron == null ? "" :
            $"\nAircraft remaining: Blue {airSquadron.Alive(Factions.Blue)} / {BlueAircraftCount} · Red {airSquadron.Alive(Factions.Red)} / {RedAircraftCount}";
        string detail = $"{survivorLabel}: {survivors + openingEscaped:N0} / {campaignInitialBlue:N0}" +
            (campaignInitialBlue > 0 ? $" ({(double)(survivors + openingEscaped) / campaignInitialBlue:P0})" : "") +
            $"\nEnemies remaining: {EnemyGroundRemaining:N0}\nEnemy defenses remaining: {defenses:N0}{reserveResult}{airResult}";
        bool skirmish = CampaignCatalog.IsSkirmish(battleCampaignId);
        var battlefield = units.CasualtyRecorder?.Capture(AutoBattlerElapsedSeconds, tacticalHud?.Minimap.StaticTerrain);
        string reason = result switch
        {
            "Withdrawn" => "Blue withdrew from the battlefield.",
            "Stalemate" when IsDefense => "Blue held the Citadel until time expired.",
            "Stalemate" => "Time expired before Blue completed the objective.",
            "Victory" when IsDefense => "Blue held the Citadel.",
            "Victory" when IsOffense => "Blue destroyed the Red Citadel.",
            "Victory" => "Blue eliminated the enemy forces.",
            _ when IsDefense => "The enemy destroyed the Blue Citadel.",
            _ => "Blue's fighting force was eliminated."
        };
        bool victory = result == "Victory" || (result == "Stalemate" && IsDefense);
        if (victory && campaignSession != null)
        {
            try { campaignSession.CompleteCurrentLevel(true); }
            catch (Exception error) when (error is System.IO.IOException or UnauthorizedAccessException or
                InvalidOperationException or ArgumentException)
            {
                detail += $"\nMission completion could not be saved: {error.Message}";
            }
        }
        int seconds = (int)AutoBattlerElapsedSeconds;
        int Casualties(byte faction) => units.ArmyStatistics[faction].Casualties +
            (airSquadron?.ArmyStatistics(faction).Casualties ?? 0);
        var performers = MissionTopPerformers(out var unitBreakdown, out var composition);
        int committed = composition.Values.Sum();
        int blueCasualties = Casualties(Factions.Blue);
        var medalStats = new BattleMedalStatistics(victory, MedalElapsedSeconds(), committed, blueCasualties,
            units.FactionAlive[Factions.Blue] + units.Escaped[Factions.Blue] + (airSquadron?.Alive(Factions.Blue) ?? 0),
            medalBlueStartingRating, medalEnemyStartingRating, composition, acceptedMedalCommands);
        var medals = MedalEvaluator.Evaluate(medalStats);
        campaignHud.ShowMissionReport(skirmish ? result : victory ? "Victory" : "Defeat", reason, seconds,
            blueCasualties, Enumerable.Range(1, Factions.Count - 1).Sum(faction => Casualties((byte)faction)),
            detail, performers, unitBreakdown, battlefield, medals, IsEditorClashTest);
        missionDialogue?.EndAttempt(result == "Withdrawn" ? null : victory);
    }

    // =========================================================
    private List<(string Name, int Kills)> MissionTopPerformers(
        out List<(string Name, int Deployed, int Alive, long Kills)> unitBreakdown,
        out Dictionary<string, int> composition)
    {
        const int limit = 5;
        var top = new List<(string Name, int Kills)>(limit);
        var byType = new (int Deployed, int Alive, long Kills)[catalog.Count];
        for (int id = 0; id < units.Count; id++)
        {
            if (units.Faction[id] != Factions.Blue) continue;
            int kills = units.KillCount(id);
            ref var tally = ref byType[units.Type[id]];
            tally.Deployed++;
            if (units.Health[id] > 0f) tally.Alive++;
            tally.Kills += kills;
            if (kills == 0 || (top.Count == limit && kills <= top[^1].Kills)) continue;
            int rank = 0;
            while (rank < top.Count && kills <= top[rank].Kills) rank++;
            if (top.Count == limit) top.RemoveAt(limit - 1);
            top.Insert(rank, (catalog[units.Type[id]].Name, kills));
        }
        composition = new Dictionary<string, int>(StringComparer.Ordinal);
        unitBreakdown = new List<(string Name, int Deployed, int Alive, long Kills)>();
        for (int type = 0; type < byType.Length; type++)
        {
            var tally = byType[type];
            if (tally.Deployed == 0) continue;
            composition[catalog[type].Id] = tally.Deployed;
            unitBreakdown.Add((catalog[type].Name, tally.Deployed, tally.Alive, tally.Kills));
        }
        if (airSquadron != null)
            foreach (var flight in aircraftFlights)
                if (flight.Faction == Factions.Blue)
                    composition[flight.Unit.Id] = composition.GetValueOrDefault(flight.Unit.Id) + flight.Count;
        return top;
    }

    private void ReturnFromCampaignBattle()
    {
        if (returnFromEditorClashTest != null)
        {
            Callable.From(returnFromEditorClashTest).CallDeferred();
            return;
        }
        try { MenuNavigation.ReturnToCampaign(this, battleCampaignId); }
        catch (InvalidOperationException error) { campaignHud.Report(error.Message); }
    }
}
