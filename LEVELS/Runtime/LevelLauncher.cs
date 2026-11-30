// Validates campaign launch requests and attaches session controls to that scene instance.
using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal static class LevelLauncher
{
    public static void Brief(Node source, string campaignId, string levelId)
    {
        var (_, campaign, level, _) = Resolve(campaignId, levelId);
        var scene = MenuNavigation.LoadScene(level.ScenePath);
        MenuNavigation.Change(source, new LevelBriefing { Campaign = campaign, Level = level, MapScene = scene });
    }

    public static void Launch(Node source, string campaignId, string levelId, IReadOnlyDictionary<string, int> selection = null)
    {
        if (!source.IsInsideTree()) return;
        var (catalog, _, level, profile) = Resolve(campaignId, levelId);
        if (CampaignCatalog.IsTactical(campaignId))
        {
            LaunchAutoBattler(source, level, profile.Id, campaignId, selection);
            return;
        }

        var scene = MenuNavigation.LoadScene(level.ScenePath).Instantiate();
        if (scene is CommandSandbox fortress) fortress.LevelSettings = level;
        var session = new LevelSession(profile.Id, campaignId, levelId);
        scene.AddChild(new LevelExitInput(session, catalog.AllowDevelopmentCompletion && OS.IsDebugBuild()));
        MenuNavigation.Change(source, scene);
    }

    private static void LaunchAutoBattler(Node source, LevelDefinition level, string profileId, string campaignId, IReadOnlyDictionary<string, int> selection)
    {
        AutoBattlerCampaignState state;
        try { state = CampaignCatalog.IsSkirmish(campaignId) ? null : AutoBattlerCampaignStore.Open(profileId, out _); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException(error.Message, error);
        }

        var arenaScene = MenuNavigation.LoadScene("res://BENCHMARK/BenchmarkArena.tscn");
        var instance = MenuNavigation.LoadScene(level.ScenePath).Instantiate();
        if (instance is not CommandSandbox { AutoBattlerRules: not null } map)
        {
            instance.Free();
            throw new InvalidOperationException("This level needs an authored tactical map.");
        }

        var arena = arenaScene.Instantiate<BenchmarkArena>();
        arena.Config = (BenchmarkConfig)arena.Config.Duplicate();
        map.LevelSettings = level;
        if (CampaignCatalog.IsMission(campaignId))
            map.AutoBattlerRules = (AutoBattlerRules)map.AutoBattlerRules.Duplicate();
        if (campaignId == AutoBattlerCampaignStore.CampaignId)
            map.AutoBattlerRules.Objective = AutoBattlerRules.ObjectiveType.EliminateEnemy;
        if (CampaignCatalog.IsOffense(campaignId)) map.AutoBattlerRules.Objective = AutoBattlerRules.ObjectiveType.DestroyCitadel;
        if (CampaignCatalog.IsDefense(campaignId)) map.AutoBattlerRules.Objective = AutoBattlerRules.ObjectiveType.ProtectCitadel;
        if (CampaignCatalog.IsSkirmish(campaignId))
        {
            var rules = map.AutoBattlerRules;
            var roster = new Dictionary<string, int>(rules.SkirmishArmy);
            if (rules.SkirmishMode == AutoBattlerRules.ArmySelectionMode.CreditBudget)
            {
                try
                {
                    var budget = new SkirmishArmyBudget(map, Math.Clamp(arena.Config.MaxSoldiers, 1000, 100000));
                    budget.ValidateMap();
                    if (selection == null || selection.Count == 0)
                        throw new InvalidOperationException("Choose at least one unit before deploying.");
                    foreach (var entry in selection) budget.SetQuantity(entry.Key, entry.Value);
                    if (budget.Selected == 0) throw new InvalidOperationException("Choose at least one unit before deploying.");
                    roster = budget.CopySelection();
                }
                catch
                {
                    arena.Free();
                    map.Free();
                    throw;
                }
            }
            state = new AutoBattlerCampaignState { OwnedUnits = roster };
        }
        arena.ConfigureCampaignBattle(map, state, campaignId,
            CampaignCatalog.IsMission(campaignId) ? new LevelSession(profileId, campaignId, level.Id) : null);
        MenuNavigation.Change(source, arena);
    }

    // =========================================================
    // Check the selected profile at both briefing and deploy entry points.
    private static (CampaignCatalog Catalog, CampaignDefinition Campaign, LevelDefinition Level, PlayerProfile Profile)
        Resolve(string campaignId, string levelId)
    {
        var profile = ProfileStore.Selected
            ?? throw new InvalidOperationException("Choose a profile before starting a campaign.");
        var catalog = CampaignCatalog.Load();
        var campaign = catalog.Campaigns.FirstOrDefault(entry => entry.Id == campaignId)
            ?? throw new InvalidOperationException("Campaign unavailable.");
        var level = campaign.Levels.FirstOrDefault(entry => entry.Id == levelId);
        if (level == null || !level.Enabled)
            throw new InvalidOperationException("This level is unavailable or locked.");
        bool available;
        if (CampaignCatalog.IsMission(campaignId))
        {
            var link = catalog.LinkedMissions().First(entry => entry.Campaign == campaign && entry.Level == level);
            var progress = CampaignProgressStore.Load(profile.Id, out _);
            var army = AutoBattlerCampaignStore.Open(profile.Id, out _);
            bool Complete(string id, string mission) => progress.IsComplete(id, mission) ||
                (id == AutoBattlerCampaignStore.CampaignId && army.CompletedLevelIds.Contains(mission));
            available = CampaignCatalog.IsMissionAvailable(level, profile, Complete(campaignId, levelId),
                link.PreviousLevel == null || Complete(link.PreviousCampaign.Id, link.PreviousLevel.Id));
        }
        else available = CampaignCatalog.IsSkirmish(campaignId) || CampaignCatalog.IsUnlocked(level, profile);
        if (!available)
            throw new InvalidOperationException("This level is unavailable or locked.");
        return (catalog, campaign, level, profile);
    }
}
