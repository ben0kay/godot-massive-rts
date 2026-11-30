// Owns front-end screen actions, campaign mode selection and shared back/error handling.
using System;
using System.Linq;
using System.IO;
using Godot;

namespace MassiveRts;

public partial class FrontMenu : Control
{
    public enum MenuScreen { Boot, Main, Campaign, Options, Skirmishes, FortressDefense, About }
    [Export] public MenuScreen Screen { get; set; }
    internal string ReturnCampaignId { get; set; }
    private VBoxContainer campaignModes;
    private VBoxContainer campaignLevels;
    private static bool startupOptionsApplied;
    private VBoxContainer content;
    private Label status;
    private AcceptDialog createDialog;
    private LineEdit profileName;
    private Label profileError;
    private bool UseSciFi => Screen is MenuScreen.Boot or MenuScreen.Main;

    // =========================================================
    // Build only the active screen and defer redirects until the scene is ready.
    public override void _Ready()
    {
        // Menus opened through OpenMode have no scene-authored anchors.
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        if (Screen != MenuScreen.Boot && ProfileStore.Selected == null)
        {
            Callable.From(() => Run(() => MenuNavigation.Open(this, MenuNavigation.Boot))).CallDeferred();
        }

        string title = Screen switch
        {
            MenuScreen.Boot => "Select Profile",
            MenuScreen.Main => "Godot Massive RTS",
            MenuScreen.Campaign => "Campaign",
            MenuScreen.Skirmishes => "Skirmishes",
            MenuScreen.FortressDefense => "Fortress Defense",
            MenuScreen.About => "About",
            _ => "Options"
        };
        content = MenuLayout.Create(this, title, Screen == MenuScreen.Main ? ProfileStore.Selected?.Name ?? "" : "", wide: Screen == MenuScreen.Skirmishes, sciFi: UseSciFi);
        status = MenuLayout.Label("", muted: true);
        status.Hide();
        if (Screen != MenuScreen.Boot && ProfileStore.Selected == null)
        {
            content.AddChild(status);
            return;
        }

        switch (Screen)
        {
            case MenuScreen.Boot: BuildBoot(); break;
            case MenuScreen.Main: BuildMain(); break;
            case MenuScreen.Campaign:
                Callable.From(() => Run(() => MenuNavigation.OpenHeadquarters(this))).CallDeferred();
                break;
            case MenuScreen.FortressDefense: BuildCampaign(); break;
            case MenuScreen.Skirmishes: BuildSkirmishes(); break;
            case MenuScreen.About:
                content.AddChild(MenuLayout.Label("Godot Massive RTS · A large-scale tactical strategy game built with Godot and C#."));
                AddButton("Back", Back).GrabFocus();
                break;
            case MenuScreen.Options: BuildOptions(); break;
        }
        content.AddChild(status);
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (Screen == MenuScreen.Boot || !input.IsActionPressed("ui_cancel")) return;
        GetViewport().SetInputAsHandled();
        Run(Back);
    }

    // =========================================================
    // Keep profile selection explicit and show validation errors within the creation dialog.
    private void BuildBoot()
    {
        if (!startupOptionsApplied)
        {
            startupOptionsApplied = true;
            Run(() =>
            {
                OptionsStore.Apply(OptionsStore.Load(out bool recovered));
                if (recovered) Report("Recovered options from the previous backup.");
            });
        }

        content.AddChild(MenuLayout.Label("COMMAND ACCESS // Choose your commander profile", muted: true));
        Button first = null;
        Run(() =>
        {
            var profiles = ProfileStore.Load(out bool recovered);
            if (recovered) Report("Recovered profiles from the previous backup.");
            if (profiles.Count == 0)
                content.AddChild(MenuLayout.Label("Create a profile to start a campaign.", muted: true));
            else
            {
                var list = MenuLayout.ScrollList(content);
                foreach (var profile in profiles)
                {
                    var button = UIButtonFactory.Create(profile.Name, () => Run(() =>
                    {
                        ProfileStore.Select(profile.Id);
                        MenuNavigation.Open(this, MenuNavigation.Main);
                    }));
                    list.AddChild(button);
                    SciFiUI.StyleButton(button, SciFiButtonStyle.Secondary);
                    first ??= button;
                }
            }
        });
        var create = AddButton("Create Profile", ShowCreateDialog, UIButtonStyle.Primary);
        AddButton("Exit Game", () => GetTree().Quit(), UIButtonStyle.Danger);
        (first ?? create).GrabFocus();
    }

    private void ShowCreateDialog()
    {
        if (createDialog == null)
        {
            createDialog = new AcceptDialog
            {
                Title = "Create Profile",
                DialogHideOnOk = false,
                Exclusive = true,
                Unresizable = true
            };
            AddChild(createDialog);
            createDialog.GetOkButton().Text = "Create";
            UIButtonFactory.Apply(createDialog.GetOkButton(), UIButtonStyle.Primary);
            var cancel = createDialog.AddCancelButton("Cancel");
            UIButtonFactory.Apply(cancel, UIButtonStyle.Compact);
            SciFiUI.StyleButton(createDialog.GetOkButton(), SciFiButtonStyle.Primary);
            SciFiUI.StyleButton(cancel, SciFiButtonStyle.Compact);
            var form = new VBoxContainer { CustomMinimumSize = new Vector2(360, 0) };
            createDialog.AddChild(form);
            profileName = new LineEdit { PlaceholderText = "Commander name (1–32 characters)" };
            profileError = MenuLayout.Label("", muted: true);
            form.AddChild(profileName);
            form.AddChild(profileError);
            void Submit() => Run(() =>
            {
                ProfileStore.Create(profileName.Text);
                MenuNavigation.Open(this, MenuNavigation.Main);
            }, profileError);
            createDialog.Confirmed += Submit;
            profileName.TextSubmitted += _ => Submit();
        }
        profileName.Clear();
        profileError.Hide();
        createDialog.PopupCentered(new Vector2I(460, 210));
        profileName.GrabFocus();
    }

    private void BuildMain()
    {
        content.AddChild(MenuLayout.Label("OPERATIONS // Select game mode", muted: true));
        AddMode("Campaign", "Authored missions and permanent army progression", () => MenuNavigation.OpenHeadquarters(this)).GrabFocus();
        AddMode("Conquest", "Territorial warfare", () => MenuNavigation.Open(this, MenuNavigation.Conquest));
        AddMode("Skirmishes", "Instant Action · Standalone battles", () => MenuNavigation.OpenMode(this, MenuScreen.Skirmishes));
        content.AddChild(new HSeparator());
        AddButton("Options", () => MenuNavigation.Open(this, MenuNavigation.Options));
        AddButton("Switch Profile", Back);
        AddButton("About", () => MenuNavigation.OpenMode(this, MenuScreen.About));
        AddButton("Exit", () => GetTree().Quit(), UIButtonStyle.Danger);
        content.AddChild(new HSeparator());
        AddButton("Fortress Defense", () => MenuNavigation.OpenMode(this, MenuScreen.FortressDefense));

        Button AddMode(string title, string subtitle, Action open)
        {
            var mode = new VBoxContainer();
            mode.AddThemeConstantOverride("separation", 3);
            var card = new PanelContainer();
            card.AddThemeStyleboxOverride("panel", MenuLayout.PanelStyle);
            content.AddChild(card);
            SciFiUI.AttachFrame(card, SciFiFrameStyle.Card, showFill: false);
            card.AddChild(mode);
            var button = UIButtonFactory.Create(title, () => Run(open), UIButtonStyle.Primary);
            mode.AddChild(button);
            SciFiUI.StyleButton(button, SciFiButtonStyle.Primary);
            var label = MenuLayout.Label(subtitle, muted: true);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            mode.AddChild(label);
            return button;
        }
    }

    private void BuildSkirmishes()
    {
        var columns = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", UIMasterConfig.Current.Spacing);
        content.AddChild(columns);
        AddButton("Back", Back).GrabFocus();
        Run(() =>
        {
            var catalog = CampaignCatalog.Load();
            foreach (string id in CampaignCatalog.SkirmishIds)
            {
                var campaign = catalog.Campaigns.First(entry => entry.Id == id);
                var panel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
                panel.AddThemeStyleboxOverride("panel", MenuLayout.PanelStyle);
                columns.AddChild(panel);
                var column = new VBoxContainer();
                panel.AddChild(column);
                column.AddChild(MenuLayout.Label(campaign.DisplayName));
                var list = MenuLayout.ScrollList(column, expand: true);
                if (campaign.Levels.Count == 0) list.AddChild(MenuLayout.Label("No levels yet", muted: true));
                foreach (var level in CampaignCatalog.OrderedLevels(campaign))
                {
                    var button = UIButtonFactory.Create(level.CustomName.Length == 0 ? level.Id : $"{level.Id} · {level.MenuName}",
                        () => Run(() => LevelLauncher.Brief(this, id, level.Id)), UIButtonStyle.Primary);
                    button.Disabled = !level.Enabled || !MenuNavigation.SceneExists(level.ScenePath);
                    list.AddChild(button);
                }
            }
        });
    }

    // =========================================================
    // Build mode choices in catalog order and open a level list only after selection or return.
    private void BuildCampaign()
    {
        campaignModes = new VBoxContainer();
        campaignLevels = new VBoxContainer { Visible = false };
        int spacing = UIMasterConfig.Current.Spacing;
        campaignModes.AddThemeConstantOverride("separation", spacing);
        campaignLevels.AddThemeConstantOverride("separation", spacing);
        content.AddChild(campaignModes);
        content.AddChild(campaignLevels);
        var modes = MenuLayout.ScrollList(campaignModes);
        var back = AddButton("Back", Back);
        back.GrabFocus();

        Run(() =>
        {
            Button first = null;
            CampaignDefinition returning = null;
            foreach (var campaign in CampaignCatalog.Load().Campaigns.Where(entry =>
                entry.Id == "OpenRTS"))
            {
                var button = new Button { Text = campaign.DisplayName };
                UIButtonFactory.Apply(button, UIButtonStyle.Primary);
                button.Pressed += () => Run(() =>
                {
                    ShowCampaignLevels(campaign, back);
                });
                button.TooltipText = campaign.Description ?? "";
                modes.AddChild(button);
                first ??= button;
                if (campaign.Id == ReturnCampaignId)
                {
                    returning = campaign;
                }
            }

            if (Screen == MenuScreen.FortressDefense && returning == null)
                returning = CampaignCatalog.Load().Campaigns.First(entry => entry.Id == "OpenRTS");
            if (returning != null) ShowCampaignLevels(returning, back);
            else first?.GrabFocus();
        });
    }

    // =========================================================
    // Reload progress for the active profile when showing a mode, including after a level.
    private void ShowCampaignLevels(CampaignDefinition campaign, Button back)
    {
        foreach (Node child in campaignLevels.GetChildren())
        {
            campaignLevels.RemoveChild(child);
            child.QueueFree();
        }

        campaignModes.Hide();
        campaignLevels.Show();
        Report("");
        campaignLevels.AddChild(MenuLayout.Label(campaign.DisplayName));
        if (!string.IsNullOrWhiteSpace(campaign.Description))
            campaignLevels.AddChild(MenuLayout.Label(campaign.Description, muted: true));
        back.GrabFocus();
        if (campaign.Levels.Count == 0)
        {
            campaignLevels.AddChild(MenuLayout.Label("Coming Soon", muted: true));
            return;
        }

        var progress = CampaignProgressStore.Load(ProfileStore.Selected.Id, out bool recovered);
        if (recovered) Report("Recovered campaign progress from the previous backup.");
        var list = MenuLayout.ScrollList(campaignLevels);
        Button firstPlayable = null;
        foreach (var level in CampaignCatalog.OrderedLevels(campaign))
        {
            bool unlocked = CampaignCatalog.IsUnlocked(level, ProfileStore.Selected);
            bool missing = level.Enabled && !MenuNavigation.SceneExists(level.ScenePath);
            string suffix = !level.Enabled ? " (Coming Soon)" : missing ? " (Scene Unavailable)" : !unlocked ? " (Locked)" :
                progress.IsComplete(campaign.Id, level.Id) ? " (Complete)" : "";
            var button = UIButtonFactory.Create(level.MenuName + suffix, () => Run(
                () => LevelLauncher.Brief(this, campaign.Id, level.Id)), UIButtonStyle.Primary);
            button.Disabled = !level.Enabled || missing || !unlocked;
            button.TooltipText = missing ? $"Scene unavailable: {level.ScenePath}" : level.Description ?? "";
            list.AddChild(button);
            if (!button.Disabled) firstPlayable ??= button;
        }

        firstPlayable?.GrabFocus();
    }

    private void BuildOptions()
    {
        var back = AddButton("Back", Back);
        back.GrabFocus();
        Run(() =>
        {
            var options = OptionsStore.Load(out bool recovered);
            if (recovered) Report("Recovered options from the previous backup.");
            var window = new Button();
            var vsync = new Button();
            UIButtonFactory.Apply(window);
            UIButtonFactory.Apply(vsync);
            content.AddChild(window);
            content.AddChild(vsync);
            void UpdateLabels()
            {
                window.Text = options.Fullscreen ? "Display Mode  ·  Fullscreen" : "Display Mode  ·  Windowed";
                vsync.Text = options.VSync ? "VSync  ·  On" : "VSync  ·  Off";
            }

            void Change(GameOptions updated)
            {
                OptionsStore.Save(updated);
                options = updated;
                UpdateLabels();
                Report("");
            }

            window.Pressed += () => Run(() => Change(options with { Fullscreen = !options.Fullscreen }));
            vsync.Pressed += () => Run(() => Change(options with { VSync = !options.VSync }));
            var categories = new[] { "Master", "Music", "Ambience", "World sound effects", "UI", "Voice" };
            for (int i = 0; i < categories.Length; i++)
            {
                int bus = i;
                var row = new HBoxContainer();
                content.AddChild(row);
                var label = MenuLayout.Label(categories[bus]);
                label.CustomMinimumSize = new Vector2(220, 0);
                row.AddChild(label);
                var slider = new HSlider { MinValue = 0, MaxValue = 100, Step = 5,
                    Value = Mathf.Round(options.Volume(bus) * 100), SizeFlagsHorizontal = SizeFlags.ExpandFill };
                slider.AccessibilityName = categories[bus] + " volume";
                row.AddChild(slider);
                var readout = MenuLayout.Label($"{slider.Value:0}%");
                readout.CustomMinimumSize = new Vector2(60, 0);
                row.AddChild(readout);
                bool dragging = false;
                slider.DragStarted += () => dragging = true;
                slider.ValueChanged += value =>
                {
                    readout.Text = $"{value:0}%";
                    var updated = options.WithVolume(bus, (float)(value / 100));
                    if (dragging)
                        AudioManager.Instance?.ApplyOptions(updated);
                    else Run(() => Change(updated));
                };
                slider.DragEnded += changed =>
                {
                    dragging = false;
                    if (changed) Run(() => Change(options.WithVolume(bus, (float)(slider.Value / 100))));
                };
            }

            var narration = new CheckButton { Text = "Mission narration text", ButtonPressed = options.NarrationText };
            content.AddChild(narration);
            narration.Toggled += enabled => Run(() => Change(options with { NarrationText = enabled }));
            var instant = new CheckButton { Text = "Instant text reveal", ButtonPressed = options.InstantNarration };
            content.AddChild(instant);
            instant.Toggled += enabled => Run(() => Change(options with { InstantNarration = enabled }));
            content.AddChild(MenuLayout.Label("Combat settings"));
            var classification = new CheckButton
            {
                Text = "Damage classification system",
                ButtonPressed = options.DamageClassificationEnabled,
                TooltipText = "Enables damage-type resistances and vulnerabilities. Off uses neutral effectiveness."
            };
            content.AddChild(classification);
            classification.Toggled += enabled => Run(() => Change(options with { DamageClassificationEnabled = enabled }));
            content.MoveChild(back, -1);
            UpdateLabels();
            window.GrabFocus();
        });
    }

    private void Back()
    {
        if (Screen == MenuScreen.Main)
        {
            MenuNavigation.Open(this, MenuNavigation.Boot);
            ProfileStore.ClearSelection();
        }
        else MenuNavigation.Open(this, MenuNavigation.Main);
    }

    private Button AddButton(string text, Action action, UIButtonStyle style = UIButtonStyle.Secondary)
    {
        var button = UIButtonFactory.Create(text, () => Run(action), style);
        content.AddChild(button);
        if (UseSciFi)
            SciFiUI.StyleButton(button, style == UIButtonStyle.Danger ? SciFiButtonStyle.Danger :
                style == UIButtonStyle.Primary ? SciFiButtonStyle.Primary : SciFiButtonStyle.Secondary);
        return button;
    }

    private void Run(Action action, Label errorLabel = null)
    {
        if (!IsInsideTree()) return;
        try { action(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            Report(error.Message, errorLabel);
        }
    }

    private void Report(string message, Label label = null)
    {
        label ??= status;
        label.Text = message;
        label.Visible = message.Length > 0;
    }
}
