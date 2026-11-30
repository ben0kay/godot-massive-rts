// Validates authored campaign metadata and resolves unlocks from profile completion.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using Godot;

namespace MassiveRts;

[GlobalClass]
public partial class CampaignCatalog : Resource
{
    private const string CatalogPath = "res://LEVELS/Catalog/DefaultCampaignCatalog.tres";
    [Export] public Godot.Collections.Array<CampaignDefinition> Campaigns { get; set; } = new();
    [Export] public Godot.Collections.Array<string> MissionSequence { get; set; } = new();
    [Export] public bool AllowDevelopmentCompletion { get; set; }

    // =========================================================
    // Load metadata only. Packed scenes are opened when the player launches a level.
    public static CampaignCatalog Load(bool fresh = false)
    {
        var catalog = fresh
            ? ResourceLoader.Load<CampaignCatalog>(CatalogPath, cacheMode: ResourceLoader.CacheMode.IgnoreDeep)
            : GD.Load<CampaignCatalog>(CatalogPath);
        if (catalog == null || catalog.Campaigns == null || catalog.Campaigns.Count == 0)
            throw new InvalidOperationException("The campaign catalog is missing or empty.");

        var campaigns = new HashSet<string>(StringComparer.Ordinal);
        foreach (var campaign in catalog.Campaigns)
        {
            if (campaign == null || !ValidId(campaign.Id) || !campaigns.Add(campaign.Id) ||
                string.IsNullOrWhiteSpace(campaign.DisplayName) || campaign.Levels == null)
                throw new InvalidOperationException("The campaign catalog has an invalid or duplicate campaign.");

            var ids = new HashSet<string>(StringComparer.Ordinal);
            var orders = new Dictionary<int, string>();
            foreach (var level in campaign.Levels)
            {
                if (level == null || !ValidId(level.Id) || !ids.Add(level.Id) ||
                    level.Order < 1 || string.IsNullOrWhiteSpace(level.DisplayName))
                    throw new InvalidOperationException($"Campaign {campaign.DisplayName} has an invalid or duplicate level entry ({level?.Id ?? "missing level"}).");
                if (!orders.TryAdd(level.Order, level.Id))
                    throw new InvalidOperationException(
                        $"Campaign {campaign.DisplayName} has duplicate Order {level.Order} on {orders[level.Order]} and {level.Id}.");
            }
        }

        return catalog;
    }

    public static bool ValidId(string id) =>
        id != null && id.Length is >= 1 and <= 64 &&
        id.All(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '-');

    internal const int NumberedLevelLimit = 100;

    internal static string NumberedLevelId(int number) =>
        "Level" + number.ToString("D3", CultureInfo.InvariantCulture);

    private static int NumberedLevelOrder(string id)
    {
        if (id.Length == 8 && id.StartsWith("Level", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(id.AsSpan(5), NumberStyles.None, CultureInfo.InvariantCulture, out int number) &&
            number is >= 1 and <= NumberedLevelLimit)
            return number;
        return int.MaxValue;
    }

    public static LevelDefinition[] OrderedLevels(CampaignDefinition campaign) =>
        campaign.Levels.OrderBy(level => NumberedLevelOrder(level.Id)).ThenBy(level => level.Order).ToArray();

    internal static readonly string[] SkirmishIds = { "SkirmishClash", "Offense", "SkirmishDefense" };
    internal static bool IsSkirmish(string id) => Array.IndexOf(SkirmishIds, id) >= 0;
    internal static bool IsOffense(string id) => id is "Offense" or "CampaignOffense";
    internal static bool IsDefense(string id) => id is "SkirmishDefense" or "CampaignDefense";
    internal static bool IsMission(string id) => id == AutoBattlerCampaignStore.CampaignId ||
        id is "CampaignOffense" or "CampaignDefense";

    internal (CampaignDefinition Campaign, LevelDefinition Level)[] OrderedMissions()
    {
        var entries = Campaigns.Where(campaign => IsMission(campaign.Id))
            .SelectMany(campaign => campaign.Levels.Select(level => (Campaign: campaign, Level: level)))
            .OrderBy(entry => entry.Level.Order).ToArray();
        var remaining = entries.ToDictionary(entry => $"{entry.Campaign.Id}/{entry.Level.Id}", StringComparer.Ordinal);
        var ordered = new List<(CampaignDefinition Campaign, LevelDefinition Level)>();
        foreach (string key in MissionSequence)
        {
            if (key == null || !remaining.Remove(key, out var entry))
                throw new InvalidOperationException($"Unknown or duplicate Missions sequence entry ({key}).");
            ordered.Add(entry);
        }
        ordered.AddRange(entries.Where(entry => remaining.ContainsKey($"{entry.Campaign.Id}/{entry.Level.Id}")));
        return ordered.ToArray();
    }

    // =========================================================
    // Use the same prerequisite for the graph link and the launch guard.
    internal IEnumerable<(CampaignDefinition Campaign, LevelDefinition Level,
        CampaignDefinition PreviousCampaign, LevelDefinition PreviousLevel)> LinkedMissions()
    {
        CampaignDefinition previousCampaign = null;
        LevelDefinition previousLevel = null;
        foreach (var (campaign, level) in OrderedMissions())
        {
            yield return (campaign, level, previousCampaign, previousLevel);
            if (!level.Enabled) continue;
            previousCampaign = campaign;
            previousLevel = level;
        }
    }

    internal static bool IsMissionAvailable(LevelDefinition level, PlayerProfile profile,
        bool completed, bool prerequisiteMet) => level.Enabled && profile != null &&
        (completed || prerequisiteMet || string.Equals(profile.Name, "debug", StringComparison.OrdinalIgnoreCase));

    internal static bool IsTactical(string id) => IsMission(id) || IsSkirmish(id);
    internal static string BattleType(string id) => IsOffense(id) ? "Offense" : IsDefense(id) ? "Defense" : "Clash";

    internal static bool IsUnlocked(LevelDefinition level, PlayerProfile profile) =>
        profile != null && (string.Equals(profile.Name, "debug", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(level.Id, NumberedLevelId(1), StringComparison.OrdinalIgnoreCase));
}
