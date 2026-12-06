// Browses and manages local Test Clash presets from the Game Editor.
using System;
using Godot;

namespace MassiveRts;

internal sealed partial class ClashPresetBrowser : Control
{
    private VBoxContainer entries;
    private Label status;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var content = MenuLayout.Create(this, "Preset Maps");
        status = MenuLayout.Label("", muted: true);
        content.AddChild(status);
        entries = MenuLayout.ScrollList(content);
        content.AddChild(UIButtonFactory.Create("Back to Game Editor",
            () => MenuNavigation.Open(this, GameEditor.ScenePath), UIButtonStyle.Secondary));
        Refresh();
    }

    // =========================================================
    private void Refresh()
    {
        foreach (Node old in entries.GetChildren())
        {
            entries.RemoveChild(old);
            old.QueueFree();
        }
        TryOperation(() =>
        {
            var presets = ClashPresetMaps.List(out int unreadable);
            status.Text = unreadable > 0 ? $"{unreadable} preset(s) could not be read." :
                presets.Length == 0 ? "Save a scenario from DEBUG → Preset Maps during Test Clash deployment." : "";
            status.Visible = status.Text.Length > 0;
            foreach (var preset in presets) AddEntry(preset);
        });
    }

    private void AddEntry(ClashPresetMaps.Entry preset)
    {
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", MenuLayout.PanelStyle);
        entries.AddChild(panel);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        panel.AddChild(row);
        var item = new VBoxContainer { CustomMinimumSize = new Vector2(225, 0) };
        row.AddChild(item);
        long total = (long)preset.Blue + preset.Red;
        item.AddChild(MenuLayout.Label(preset.Name));
        item.AddChild(MenuLayout.Label($"{preset.MapSize:0} × {preset.MapSize:0}  ·  Total units {total:N0}\n" +
            $"Blue {preset.Blue:N0}  ·  Red {preset.Red:N0}\nSaved {preset.SavedAt.ToLocalTime():g}", muted: true));
        if (!string.IsNullOrWhiteSpace(preset.Description))
        {
            var description = MenuLayout.Label(preset.Description, muted: true);
            description.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            description.SizeFlagsVertical = SizeFlags.ShrinkBegin;
            row.AddChild(description);
        }
        var actions = new HBoxContainer();
        item.AddChild(actions);
        actions.AddChild(UIButtonFactory.Create("Open", () => TryOperation(() => Open(preset.Id)), UIButtonStyle.Primary));
        actions.AddChild(UIButtonFactory.Create("Rename", () => Rename(preset), UIButtonStyle.Compact));
        actions.AddChild(UIButtonFactory.Create("Delete", () => ConfirmDelete(preset), UIButtonStyle.Compact));
    }

    private void Open(string id)
    {
        var loaded = ClashPresetMaps.Open(id);
        BenchmarkArena arena = null;
        try
        {
            arena = BenchmarkArena.CreateEditorPlaytestArena();
            arena.ConfigureClashPreset(loaded, () => MenuNavigation.Change(arena, new ClashPresetBrowser()));
        }
        catch
        {
            if (loaded.Map.GetParent() == null) loaded.Map.Free();
            arena?.Free();
            throw;
        }
        MenuNavigation.Change(this, arena);
    }

    private void Rename(ClashPresetMaps.Entry preset)
    {
        var dialog = new ConfirmationDialog { Title = "Rename Preset Map", DialogHideOnOk = false };
        var fields = new VBoxContainer { CustomMinimumSize = new Vector2(340, 0) };
        var name = new LineEdit { Text = preset.Name, MaxLength = 80 };
        var feedback = MenuLayout.Label("", muted: true);
        fields.AddChild(name);
        fields.AddChild(feedback);
        dialog.AddChild(fields);
        AddChild(dialog);
        dialog.GetOkButton().Text = "Rename";
        dialog.Canceled += dialog.QueueFree;
        dialog.Confirmed += () =>
        {
            try
            {
                ClashPresetMaps.Rename(preset.Id, name.Text);
                dialog.Hide();
                dialog.QueueFree();
                Refresh();
            }
            catch (Exception error) { feedback.Text = error.Message; }
        };
        dialog.PopupCentered();
        name.GrabFocus();
        name.SelectAll();
    }

    private void ConfirmDelete(ClashPresetMaps.Entry preset)
    {
        var dialog = new ConfirmationDialog { Title = "Delete Preset Map?", DialogText = $"Delete “{preset.Name}”?" };
        AddChild(dialog);
        dialog.GetOkButton().Text = "Delete";
        dialog.Canceled += dialog.QueueFree;
        dialog.Confirmed += () =>
        {
            dialog.QueueFree();
            TryOperation(() => { ClashPresetMaps.Delete(preset.Id); Refresh(); });
        };
        dialog.PopupCentered();
    }

    private void TryOperation(Action operation)
    {
        try { operation(); }
        catch (Exception error)
        {
            status.Text = error.Message;
            status.Show();
        }
    }
}
