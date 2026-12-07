// Adapts Campaign mission state to the shared progression graph and its intel panel.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

internal sealed partial class AutoBattlerCampaignLevelPicker : VBoxContainer
{
    public AutoBattlerCampaignLevelPicker(CampaignCatalog catalog, PlayerProfile profile,
        Func<string, string, bool> isComplete, Action<string, string> brief)
    {
        SizeFlagsVertical = SizeFlags.ExpandFill;
        var cosmetics = SciFiUIConfig.Current;
        var config = UIMasterConfig.Current;
        var entries = catalog.LinkedMissions().Select(entry =>
        {
            var (campaign, level, previousCampaign, previousLevel) = entry;
            bool exists = level.Enabled && MenuNavigation.SceneExists(level.ScenePath);
            bool completed = isComplete(campaign.Id, level.Id);
            bool prerequisiteMet = previousLevel == null || isComplete(previousCampaign.Id, previousLevel.Id);
            bool available = exists && CampaignCatalog.IsMissionAvailable(level, profile, completed, prerequisiteMet);
            string status = !level.Enabled ? "Coming soon" : !exists ? "Scene unavailable" :
                completed ? "Completed" : available ? "Available" : "Locked";
            return (Campaign: campaign, Level: level, PreviousCampaign: previousCampaign, PreviousLevel: previousLevel,
                Complete: completed, Available: available, Status: status);
        }).ToArray();
        if (entries.Length == 0)
        {
            AddChild(MenuLayout.Label("No missions are registered.", muted: true));
            return;
        }

        string Key(CampaignDefinition campaign, LevelDefinition level) => $"{campaign.Id}/{level.Id}";
        var byId = entries.ToDictionary(entry => Key(entry.Campaign, entry.Level), StringComparer.Ordinal);
        var nodes = new List<ProgressionGraph.Vertex>();
        var links = new List<ProgressionGraph.Link>();
        for (int index = 0; index < entries.Length; index++)
        {
            var entry = entries[index];
            string id = Key(entry.Campaign, entry.Level);
            Color color = entry.Available ? (entry.Complete ? new Color("79ca9c") : cosmetics.BorderColor)
                : config.MutedText.Darkened(.24f);
            nodes.Add(new ProgressionGraph.Vertex(id, entry.Level.MenuName, $"Mission {index + 1:D2}",
                new Vector2(index * 184f, index % 2 * 94f), color));
            if (entry.PreviousLevel != null)
                links.Add(new ProgressionGraph.Link(Key(entry.PreviousCampaign, entry.PreviousLevel), id));
        }

        AddChild(MenuLayout.Label("Drag to pan · Scroll to zoom", muted: true));
        var host = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        host.AddThemeStyleboxOverride("panel", MenuLayout.PanelStyle);
        AddChild(host);
        LevelBriefing.AttachBriefingFrame(host, SciFiFrameStyle.Panel, cosmetics.BorderColor);
        var layout = new Control();
        host.AddChild(layout);
        int next = Array.FindIndex(entries, entry => entry.Available && !entry.Complete);
        var graph = new ProgressionGraph(nodes.ToArray(), links, next);
        layout.AddChild(graph);
        graph.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var popup = new PanelContainer();
        popup.AddThemeStyleboxOverride("panel", MenuLayout.PanelStyle);
        layout.AddChild(popup);
        LevelBriefing.AttachBriefingFrame(popup, SciFiFrameStyle.Card, cosmetics.BorderColor);
        var content = new VBoxContainer();
        popup.AddChild(content);
        var title = MenuLayout.Label("");
        var status = MenuLayout.Label("", muted: true);
        var objective = MenuLayout.Label("");
        content.AddChild(title);
        content.AddChild(status);
        content.AddChild(objective);
        var intelligence = MenuLayout.ScrollList(content, expand: true);
        var scroll = intelligence.GetParent<ScrollContainer>();
        scroll.CustomMinimumSize = new Vector2(0, 70);
        var description = MenuLayout.Label("");
        intelligence.AddChild(description);

        var intelCache = new Dictionary<string, string>(StringComparer.Ordinal);
        string selected = null;
        var deploy = UIButtonFactory.CreateSciFi("Deploy", () =>
        {
            if (selected == null || !byId[selected].Available) return;
            var entry = byId[selected];
            brief(entry.Campaign.Id, entry.Level.Id);
        }, SciFiButtonStyle.Primary);
        content.AddChild(deploy);
        popup.Hide();

        void PlacePopup()
        {
            float width = Mathf.Min(340f, layout.Size.X * .44f);
            popup.Size = new Vector2(width, Mathf.Min(280f, graph.Size.Y));
            var node = graph.SelectedBounds;
            float right = node.End.X + 6f;
            float left = node.Position.X - popup.Size.X - 6f;
            float x = right + popup.Size.X <= layout.Size.X ? right : left;
            popup.Position = new Vector2(
                Mathf.Clamp(x, 0f, Mathf.Max(0f, layout.Size.X - popup.Size.X)),
                Mathf.Clamp(node.Position.Y, 0f, Mathf.Max(0f, layout.Size.Y - popup.Size.Y)));
        }

        layout.Resized += PlacePopup;
        graph.SelectionChanged += id =>
        {
            selected = id;
            if (id == null)
            {
                popup.Hide();
                return;
            }
            var entry = byId[id];
            title.Text = entry.Level.MenuName;
            status.Text = $"{CampaignCatalog.BattleType(entry.Campaign.Id)} · {entry.Status}";
            if (entry.Status == "Locked" && entry.PreviousLevel != null)
                status.Text += $" · Complete {entry.PreviousLevel.MenuName}";
            objective.Text = LevelBriefing.ObjectiveText(entry.Campaign.Id);
            if (entry.Available && !intelCache.ContainsKey(id))
                intelCache[id] = ReadIntel(entry.Level);
            description.Text = string.Join("\n\n", new[] { entry.Level.Description, intelCache.GetValueOrDefault(id) }
                .Where(value => !string.IsNullOrWhiteSpace(value)));
            deploy.Disabled = !entry.Available;
            popup.Show();
            scroll.ScrollVertical = 0;
            PlacePopup();
        };
    }

    // =========================================================
    // Inspect each available map at most once, on demand, without adding it to the scene tree.
    private static string ReadIntel(LevelDefinition level)
    {
        var instance = LevelSceneLoader.Load(level.ScenePath)?.Instantiate();
        try
        {
            if (instance is not CommandSandbox map) return "";
            var forces = LevelBriefing.AuthoredGroundGroups(map).Where(group => group.IsAuthoredEnemy)
                .GroupBy(group => group.Faction).OrderBy(group => group.Key)
                .Select(group => $"{Factions.Name((byte)group.Key)} {group.Sum(formation => (long)formation.SoldierCount):N0}");
            string contacts = string.Join(" · ", forces);
            return $"Battlefield {map.MapSize:0} × {map.MapSize:0}" +
                (contacts.Length > 0 ? $"\nEnemy ground forces  {contacts}" : "");
        }
        finally { instance?.Free(); }
    }
}
