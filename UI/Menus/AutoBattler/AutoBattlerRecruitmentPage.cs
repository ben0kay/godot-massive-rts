// Stages a permanent Campaign purchase using the same quantity rows as Skirmishes.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

internal sealed partial class AutoBattlerRecruitmentPage : VBoxContainer
{
    private sealed record Row(string Id, int Price, HSlider Slider, Label Count, Label Cost, Label UnitPrice);
    private readonly AutoBattlerRecruitment recruitment;
    private readonly List<Row> rows = new();
    private readonly Dictionary<string, int> selection = new(StringComparer.Ordinal);
    private readonly Label balance, totals, trapStock;
    private readonly Button recruit;
    private AutoBattlerCampaignState state;
    private long spent;

    public AutoBattlerRecruitmentPage(AutoBattlerRecruitment recruitment, Action<Dictionary<string, int>> buy)
    {
        this.recruitment = recruitment;
        AddThemeConstantOverride("separation", 6);
        var content = LevelBriefing.BriefingPanel(this, new Color("35cde9"), sciFi: true, extendGlow: true);
        content.GetParent<Control>().SizeFlagsVertical = SizeFlags.ExpandFill;
        var heading = new HBoxContainer();
        content.AddChild(heading);
        var title = TacticalHudStyle.Label("RECRUITMENT", 16, new Color("35cde9"));
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        heading.AddChild(title);
        balance = TacticalHudStyle.Label("", 17, new Color("79e4a6"));
        heading.AddChild(balance);
        content.AddChild(TacticalHudStyle.Label("Choose quantities with the sliders. Recruits join your permanent army only after purchase.",
            14, new Color("86afc3")));

        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        content.AddChild(scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(list);

        var offers = recruitment.Offers.ToArray();
        AddSection(list, "AVAILABLE TO RECRUIT", offers.Where(offer => offer.Available));
        AddSection(list, "LOCKED UNITS", offers.Where(offer => !offer.Available));
        list.AddChild(TacticalHudStyle.Label("DEFENSES / TRAPS", 15, new Color("35cde9")));
        trapStock = TacticalHudStyle.Label("", 14, new Color("86afc3"));
        list.AddChild(trapStock);
        AddRow(list, DisruptorGrid.Id, null, DisruptorGrid.Name, "Permanent trap inventory", DisruptorGrid.Price, null);

        var footer = new HBoxContainer();
        footer.AddThemeConstantOverride("separation", 12);
        content.AddChild(footer);
        totals = TacticalHudStyle.Label("", 17, TacticalHudStyle.Text);
        totals.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        footer.AddChild(totals);
        var clear = UIButtonFactory.Create("Clear", () => { ClearSelection(); RefreshSummary(); }, UIButtonStyle.Compact);
        footer.AddChild(clear);
        SciFiUI.StyleButton(clear, SciFiButtonStyle.Compact);
        recruit = UIButtonFactory.Create("Recruit", () => buy(new Dictionary<string, int>(selection)), UIButtonStyle.Primary);
        LevelBriefing.StyleBriefingButton(recruit, true, sciFi: true);
        recruit.Disabled = true;
        footer.AddChild(recruit);
    }

    private void AddSection(Container list, string title, IEnumerable<AutoBattlerRecruitment.Offer> offers)
    {
        var entries = offers.ToArray();
        if (entries.Length == 0) return;
        list.AddChild(TacticalHudStyle.Label(title, 15, new Color("35cde9")));
        foreach (var offer in entries)
            AddRow(list, offer.Unit.Id, offer.Unit, offer.Unit.DisplayName, offer.Unit.Role, offer.Price,
                offer.Available ? null : offer.Price <= 0 ? "Price unconfigured" : "Locked for recruitment");
    }

    private void AddRow(Container list, string id, UnitDefinition unit, string name, string role, int price, string unavailable)
    {
        var (_, slider, count, cost, unitPrice) = LevelBriefing.AddArmyOfferRow(list, unit, name, role, price, unavailable, 0, sciFi: true);
        if (slider == null) return;
        var row = new Row(id, price, slider, count, cost, unitPrice);
        rows.Add(row);
        slider.ValueChanged += value =>
        {
            if (state == null) return;
            int previous = selection.GetValueOrDefault(id);
            int quantity = Math.Clamp((int)value, 0, Maximum(row, spent - (long)previous * price));
            slider.SetValueNoSignal(quantity);
            spent += (long)(quantity - previous) * price;
            if (quantity == 0) selection.Remove(id);
            else selection[id] = quantity;
            UpdateRow(row);
            RefreshSummary();
        };
    }

    private int Maximum(Row row, long otherSpent)
    {
        if (state == null || row.Price <= 0) return 0;
        long affordable = Math.Max(0, state.Credits - otherSpent) / row.Price;
        if (row.Id == DisruptorGrid.Id)
            return (int)Math.Min(affordable, DisruptorGrid.MaxTiles - state.OwnedDisruptorTiles);
        if (!state.OwnedUnits.ContainsKey(row.Id) && state.OwnedUnits.Count >= AutoBattlerCampaignState.MaxIds)
            return 0;
        return (int)Math.Min(affordable, int.MaxValue - (long)state.Owned(row.Id));
    }

    private void UpdateRow(Row row)
    {
        int quantity = selection.GetValueOrDefault(row.Id);
        row.Count.Text = $"×{quantity:N0}";
        row.Cost.Text = $"{(long)quantity * row.Price:N0} CR";
        // Match the briefing's aligned columns as the quantity and cost grow.
        foreach (var column in new[] { rows.Select(entry => entry.Count), rows.Select(entry => entry.Cost),
                     rows.Select(entry => entry.UnitPrice) })
        {
            float width = column.Max(label => label.GetCombinedMinimumSize().X);
            foreach (var label in column) label.CustomMinimumSize = new Vector2(width, 0);
        }
    }

    internal void ClearSelection()
    {
        selection.Clear();
        spent = 0;
        foreach (var row in rows)
        {
            row.Slider.SetValueNoSignal(0);
            row.Count.Text = "×0";
            row.Cost.Text = "0 CR";
        }
    }

    internal void Refresh(AutoBattlerCampaignState saved)
    {
        state = saved;
        ClearSelection();
        foreach (var row in rows)
        {
            // Stable full-wallet range, as in Skirmish; clamp live requests separately.
            row.Slider.MaxValue = Maximum(row, 0);
            row.Slider.Editable = row.Slider.MaxValue > 0;
            UpdateRow(row);
        }
        trapStock.Text = $"{state.OwnedDisruptorTiles:N0} Disruptor tiles owned · {DisruptorGrid.Price:N0} CR / tile";
        RefreshSummary();
    }

    private void RefreshSummary()
    {
        if (state == null) return;
        long count = selection.Where(entry => entry.Key != DisruptorGrid.Id).Sum(entry => (long)entry.Value);
        long strength = selection.Where(entry => entry.Key != DisruptorGrid.Id)
            .Sum(entry => (long)entry.Value * recruitment.Rating(entry.Key));
        balance.Text = $"{state.Credits - spent:N0} / {state.Credits:N0} CR left";
        totals.Text = $"{count:N0} recruits · +{strength:N0} strength · {selection.GetValueOrDefault(DisruptorGrid.Id):N0} tiles · {spent:N0} CR total";
        recruit.Disabled = selection.Count == 0 || spent > state.Credits;
    }
}
