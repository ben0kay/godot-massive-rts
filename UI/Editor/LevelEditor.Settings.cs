// Edits level metadata and mode-specific deployment or wave rules as one undoable change.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Waves = Godot.Collections.Array<MassiveRts.WaveDefinition>;

namespace MassiveRts;

public partial class LevelEditor
{
    // =========================================================
    private void ShowMapSettings()
    {
        if (map == null || runningTest != null) return;
        EndPaint();
        settingsDialog?.QueueFree();
        var theme = new Theme();
        theme.SetStylebox("panel", "AcceptDialog", UIButtonFactory.Box(new Color("101d2b"), new Color("41677e"), 16));
        settingsDialog = new AcceptDialog { Title = $"{campaign.DisplayName} · Map Settings",
            DialogHideOnOk = false, Theme = theme };
        interfaceRoot.AddChild(settingsDialog);
        var dialogContent = new VBoxContainer();
        dialogContent.AddThemeConstantOverride("separation", 10);
        settingsDialog.AddChild(dialogContent);
        Vector2 viewport = GetViewport().GetVisibleRect().Size;
        int width = Mathf.Clamp((int)viewport.X - 64, 320, 790);
        int height = Mathf.Clamp((int)viewport.Y - 170, 180, 560);
        var tabs = new TabContainer { CustomMinimumSize = new Vector2(width, height),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        dialogContent.AddChild(tabs);

        VBoxContainer Page(string title)
        {
            var scroll = new ScrollContainer { Name = title, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
            tabs.AddChild(scroll);
            var inset = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            foreach (string edge in new[] { "left", "right", "top", "bottom" })
                inset.AddThemeConstantOverride("margin_" + edge, 12);
            scroll.AddChild(inset);
            var page = new VBoxContainer();
            page.AddThemeConstantOverride("separation", 8);
            inset.AddChild(page);
            return page;
        }

        var form = Page("Map");
        mapSize = Number(form, "Map width and depth", metadata.MapSize, 64, LevelDefinition.DefaultMapSize, 4);
        var slopeMovement = new CheckButton
        {
            Text = "Use unit slope limits on this map",
            ButtonPressed = metadata.EnableNaturalSlopeMovement,
            TooltipText = "Requires Enable Natural Slope Movement in the shared simulation settings."
        };
        form.AddChild(slopeMovement);
        Heading(form, "Base Terrain", 15);
        var baseTerrain = new OptionButton();
        TerrainCatalog.PopulateBaseOptions(baseTerrain, TerrainCatalog.All, map.BaseTerrain, snowySuffix: true);
        form.AddChild(baseTerrain);
        var snowFields = new VBoxContainer();
        form.AddChild(snowFields);
        var snowCoverage = Number(snowFields, "Ground snow coverage (%)", map.SnowCoverage * 100f, 0, 100);
        snowFields.Visible = map.SnowyClimate;
        baseTerrain.ItemSelected += _ => snowFields.Visible = CommandSandbox.IsSnowy((CommandSandbox.BaseTerrainStyle)baseTerrain.GetSelectedId());
        Heading(form, "Custom name (optional)", 15);
        levelTitle = new LineEdit { Text = metadata.CustomName };
        form.AddChild(levelTitle);
        Heading(form, "Description", 15);
        levelDescription = new TextEdit { Text = metadata.Description, CustomMinimumSize = new Vector2(0, 70), WrapMode = TextEdit.LineWrappingMode.Boundary };
        form.AddChild(levelDescription);
        LineEdit dialoguePath = null;
        CheckButton previewDialogue = null;
        if (CampaignCatalog.IsMission(campaign.Id))
        {
            var dialogueForm = Page("Dialogue");
            Heading(dialogueForm, "Mission dialogue sequence resource", 15);
            dialoguePath = new LineEdit { Text = metadata.MissionDialoguePath ?? "", PlaceholderText = "res://LEVELS/…/Dialogue/MissionDialogue.tres" };
            dialogueForm.AddChild(dialoguePath);
            previewDialogue = new CheckButton { Text = "Use mission dialogue in this editor’s playtests",
                ButtonPressed = previewMissionDialogue };
            dialogueForm.AddChild(previewDialogue);
        }
        var environment = Page("Environment");
        var darknessSetting = Number(environment, "Darkness (%)", metadata.DarknessPercent, 0, 100, 1);
        var detectionSetting = new CheckButton { Text = "Darkness Affects Detection", ButtonPressed = metadata.DarknessAffectsDetection };
        environment.AddChild(detectionSetting);
        darknessSetting.ValueChanged += value => PreviewEditorDarkness((float)value);
        var dialog = settingsDialog;
        var editedMap = map;
        dialog.VisibilityChanged += () =>
        {
            if (!dialog.Visible && map == editedMap && runningTest == null)
                PreviewEditorDarkness(metadata.DarknessPercent);
        };
        var cameraForm = Page("Opening Camera");
        var zoom = Number(cameraForm, "Opening camera zoom", map.OpeningCameraSize, 30, 1800);
        var cameraMarker = map.GetNode<Marker3D>("CameraStart");
        var x = Number(cameraForm, "Camera focus X", cameraMarker.Position.X, -2500, 2500, 0.25);
        var z = Number(cameraForm, "Camera focus Z", cameraMarker.Position.Z, -2500, 2500, 0.25);
        var yawDegrees = Number(cameraForm, "Camera yaw", cameraMarker.RotationDegrees.Y, -180, 360, 0.25);
        var rulesForm = Page(CampaignCatalog.IsSkirmish(campaign.Id) ? "Skirmish Army" : mode.IsAutoBattler ? "Deployment" : "Fortress");
        Func<(Action Undo, Action Redo)> readRules = mode.IsAutoBattler ? AutoBattlerForm(rulesForm) : FortressForm(rulesForm);
        var errorLabel = Heading(dialogContent, "", 15);
        errorLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        errorLabel.Hide();
        settingsDialog.Confirmed += () =>
        {
            try
            {
                string title = levelTitle.Text.Trim(), description = levelDescription.Text;
                var before = (metadata.DisplayName, metadata.Description, metadata.MapSize, map.OpeningCameraSize, cameraMarker.Transform, map.BaseTerrain, metadata.DarknessPercent, metadata.DarknessAffectsDetection, map.SnowCoverage, metadata.EnableNaturalSlopeMovement);
                var after = (title, description, (float)mapSize.Value, (float)zoom.Value,
                    new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad((float)yawDegrees.Value)),
                        new Vector3((float)x.Value, cameraMarker.Position.Y, (float)z.Value)),
                    (CommandSandbox.BaseTerrainStyle)baseTerrain.GetSelectedId(), (int)darknessSetting.Value, detectionSetting.ButtonPressed, (float)snowCoverage.Value / 100f, slopeMovement.ButtonPressed);
                string previousDialogue = metadata.MissionDialoguePath ?? "";
                string nextDialogue = dialoguePath?.Text.Trim() ?? previousDialogue;
                if (nextDialogue != previousDialogue && nextDialogue.Length > 0 &&
                    (!nextDialogue.StartsWith("res://", StringComparison.Ordinal) || !ResourceLoader.Exists(nextDialogue) ||
                     ResourceLoader.Load(nextDialogue) is not MissionDialogueSequence))
                    throw new InvalidOperationException("Choose an existing res:// MissionDialogueSequence resource.");
                var rules = readRules();
                void Apply((string Title, string Description, float Size, float Zoom, Transform3D Camera, CommandSandbox.BaseTerrainStyle Terrain, int Darkness, bool Detection, float SnowCoverage, bool SlopeMovement) values, Action rulesAction, string dialogue)
                {
                    metadata.DisplayName = values.Title;
                    metadata.Description = values.Description;
                    metadata.MapSize = values.Size;
                    metadata.EnableNaturalSlopeMovement = values.SlopeMovement;
                    map.OpeningCameraSize = values.Zoom;
                    cameraMarker.Transform = values.Camera;
                    map.BaseTerrain = values.Terrain;
                    map.SnowCoverage = values.SnowCoverage;
                    metadata.DarknessPercent = values.Darkness;
                    metadata.DarknessAffectsDetection = values.Detection;
                    metadata.MissionDialoguePath = dialogue;
                    PreviewEditorDarkness(values.Darkness);
                    rulesAction();
                    RefreshMap(terrainChanged: before.Item3 != after.Item3);
                    FrameEditor();
                }
                Apply(after, rules.Redo, nextDialogue);
                Remember(() => Apply(before, rules.Undo, previousDialogue), () => Apply(after, rules.Redo, nextDialogue));
                if (previewDialogue != null) previewMissionDialogue = previewDialogue.ButtonPressed;
                settingsDialog.Hide();
                if (after.Item3 < before.Item3) SetStatus("Map size reduced. Content outside the new boundary is retained.");
            }
            catch (Exception error)
            {
                errorLabel.Text = error.Message;
                errorLabel.Show();
            }
        };
        settingsDialog.GetOkButton().Text = "Apply Settings";
        UIButtonFactory.Apply(settingsDialog.GetOkButton(), UIButtonStyle.Primary);
        UIButtonFactory.Apply(settingsDialog.AddCancelButton("Cancel"), UIButtonStyle.Secondary);
        settingsDialog.PopupCentered();
    }

    private Func<(Action Undo, Action Redo)> AutoBattlerForm(Control parent)
    {
        var rules = map.AutoBattlerRules;
        Heading(parent, CampaignCatalog.BattleType(campaign.Id), 17);
        var presetCounts = new List<(string Id, SpinBox Count)>();
        OptionButton armyMode = null;
        SpinBox credits = null;
        VBoxContainer budgetFields = null;
        if (CampaignCatalog.IsSkirmish(campaign.Id))
        {
            Heading(parent, "Skirmish army", 17);
            armyMode = new OptionButton();
            armyMode.AddItem("Fixed Roster", (int)AutoBattlerRules.ArmySelectionMode.FixedRoster);
            armyMode.AddItem("Credit Budget", (int)AutoBattlerRules.ArmySelectionMode.CreditBudget);
            armyMode.Select((int)rules.SkirmishMode);
            parent.AddChild(armyMode);

            budgetFields = new VBoxContainer();
            parent.AddChild(budgetFields);
            credits = Number(budgetFields, "Starting Credits", rules.SkirmishCredits, 1, int.MaxValue);
            var fixedFields = new VBoxContainer();
            parent.AddChild(fixedFields);
            foreach (var unit in units)
            {
                rules.SkirmishArmy.TryGetValue(unit.Id, out int count);
                presetCounts.Add((unit.Id, Number(fixedFields, unit.DisplayName, count, 0, 100000)));
            }
            void UpdateArmyFields()
            {
                budgetFields.Visible = armyMode.GetSelectedId() == (int)AutoBattlerRules.ArmySelectionMode.CreditBudget;
                fixedFields.Visible = !budgetFields.Visible;
            }
            armyMode.ItemSelected += _ => UpdateArmyFields();
            UpdateArmyFields();
        }
        var allowance = Number(parent, "Blue unit limit", rules.BlueUnitLimit, 0, 50000);
        Heading(parent, "Allowed Blue unit types", 15);
        var allowed = new HashSet<string>(rules.AllowedBlueUnitIds);
        var checks = new List<(string Id, CheckBox Box)>();
        var restrict = new CheckBox { Text = "Restrict unit types", ButtonPressed = allowed.Count > 0 };
        parent.AddChild(restrict);
        var types = new VBoxContainer { Visible = restrict.ButtonPressed };
        parent.AddChild(types);
        restrict.Toggled += on => types.Visible = on;
        foreach (var unit in units)
        {
            var item = new CheckBox { Text = unit.DisplayName, ButtonPressed = allowed.Contains(unit.Id) };
            types.AddChild(item);
            checks.Add((unit.Id, item));
        }
        string[] AllowedDraft() => restrict.ButtonPressed
            ? checks.Where(item => item.Box.ButtonPressed).Select(item => item.Id).ToArray() : Array.Empty<string>();
        if (budgetFields != null)
            AddBudgetEstimator(budgetFields, credits, allowance, AllowedDraft, restrict, checks.Select(item => item.Box));

        return () =>
        {
            string[] chosen = AllowedDraft();
            if (restrict.ButtonPressed && chosen.Length == 0) throw new InvalidOperationException("Select at least one permitted unit type.");
            int oldAllowance = rules.BlueUnitLimit, nextAllowance = (int)allowance.Value;
            string[] oldAllowed = rules.AllowedBlueUnitIds;
            var oldArmy = rules.SkirmishArmy;
            var newArmy = new Godot.Collections.Dictionary<string, int>();
            foreach (var (id, count) in presetCounts)
                if (count.Value > 0) newArmy[id] = (int)count.Value;
            var oldMode = rules.SkirmishMode;
            var nextMode = armyMode == null ? oldMode : (AutoBattlerRules.ArmySelectionMode)armyMode.GetSelectedId();
            int oldCredits = rules.SkirmishCredits, nextCredits = credits == null ? oldCredits : (int)credits.Value;
            void Apply(int limit, string[] allowedIds, AutoBattlerRules.ArmySelectionMode mode, int budget,
                Godot.Collections.Dictionary<string, int> army)
            {
                rules.BlueUnitLimit = limit;
                rules.AllowedBlueUnitIds = allowedIds;
                rules.SkirmishMode = mode;
                rules.SkirmishCredits = budget;
                rules.SkirmishArmy = army;
            }
            return (() => Apply(oldAllowance, oldAllowed, oldMode, oldCredits, oldArmy),
                () => Apply(nextAllowance, chosen, nextMode, nextCredits, armyMode == null ? oldArmy : newArmy));
        };
    }

    private void AddBudgetEstimator(VBoxContainer parent, SpinBox credits, SpinBox allowance, Func<string[]> allowed,
        CheckBox restrict, IEnumerable<CheckBox> unitFilters)
    {
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", UIButtonFactory.Box(new Color("142638"), new Color("41677e"), 12));
        parent.AddChild(panel);
        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 8);
        panel.AddChild(content);
        parent = content;
        Heading(parent, "Skirmish Budget Estimator", 19);
        var authored = Heading(parent, $"Current authored allowance  {map.AutoBattlerRules.SkirmishCredits:N0} CR", 15);
        var report = Heading(parent, "", 14);
        report.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var pricing = Heading(parent, "", 13);
        pricing.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var difficulty = new OptionButton();
        parent.AddChild(difficulty);
        foreach (var (title, percent) in new[] { ("Very Easy", 150), ("Easy", 125), ("Balanced", 100),
                     ("Hard", 80), ("Very Hard", 60), ("Extreme", 40), ("Custom", 0) })
            difficulty.AddItem(percent == 0 ? title : $"{title} · {percent}%", percent);
        difficulty.Select(2);
        var custom = new HSlider { MinValue = 25, MaxValue = 200, Step = 1, Value = 100, Scrollable = false };
        var customLabel = Heading(parent, "", 14);
        parent.AddChild(custom);
        var adjustment = Number(parent, "Map adjustment (% of estimated budget)", 100, 25, 200);
        var suggestion = Heading(parent, "", 16);
        suggestion.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        suggestion.AddThemeColorOverride("font_color", new Color("85e5b2"));

        SkirmishBudgetEstimator estimate = null;
        int suggested = 0;
        var apply = UIButtonFactory.Create("Apply Suggested Budget", () => credits.Value = suggested, UIButtonStyle.Primary);
        void UpdateSuggestion()
        {
            bool useCustom = difficulty.GetSelectedId() == 0;
            custom.Visible = customLabel.Visible = useCustom;
            customLabel.Text = $"Custom allowance  {custom.Value:0}%";
            suggested = estimate?.Suggested(useCustom ? custom.Value : difficulty.GetSelectedId(), adjustment.Value) ?? 0;
            apply.Disabled = suggested <= 0;
            if (estimate == null) { suggestion.Text = "Enter a budget manually or refresh the estimate."; return; }
            string warning = estimate.Warning(suggested);
            suggestion.Text = suggested > 0
                ? $"{(estimate.Complete ? "Suggested" : "Partial suggested")} Blue allowance  {suggested:N0} CR\nIllustrative Blue mix strength  {estimate.SampleStrength(suggested):N0}"
                : "No usable recommendation. Enter an allowance manually.";
            if (!string.IsNullOrEmpty(warning)) suggestion.Text += "\n" + warning;
        }
        void RefreshEstimate()
        {
            try
            {
                string[] selected = allowed();
                estimate = new SkirmishBudgetEstimator(map, (int)allowance.Value,
                    restrict.ButtonPressed && selected.Length == 0 ? new[] { "" } : selected);
                var red = estimate.Red;
                report.Text = $"Red units  {red.TotalCount:N0}  ·  Defenses  {red.Defenses:N0}\n" +
                    $"Starting strength  {red.StartingStrength:N0}  ·  Reinforcements  {red.ReserveStrength:N0}\n" +
                    $"Ground units  {estimate.GroundCredits:N0} CR\nAircraft  {estimate.AircraftCredits:N0} CR\n" +
                    $"Defensive structures  {estimate.DefenseCredits:N0} CR\nReinforcements  {estimate.ReserveCredits:N0} CR\n" +
                    $"{(estimate.Complete ? "Total" : "Partial")} Red value  {estimate.EquivalentCredits:N0} CR";
                report.Text += "\nRecommendation uses Red cost × difficulty × map adjustment.";
                pricing.Text = string.Join("\n", estimate.PricingNotes);
                pricing.Visible = pricing.Text.Length > 0;
            }
            catch (Exception error) when (error is InvalidOperationException or ArgumentException or OverflowException)
            {
                estimate = null;
                report.Text = error.Message;
                pricing.Hide();
            }
            UpdateSuggestion();
        }
        var estimatorActions = new HFlowContainer();
        parent.AddChild(estimatorActions);
        estimatorActions.AddChild(UIButtonFactory.Create("Refresh Estimate", RefreshEstimate, UIButtonStyle.Compact));
        estimatorActions.AddChild(apply);
        difficulty.ItemSelected += _ => UpdateSuggestion();
        custom.ValueChanged += _ => UpdateSuggestion();
        adjustment.ValueChanged += _ => UpdateSuggestion();
        allowance.ValueChanged += _ => RefreshEstimate();
        restrict.Toggled += _ => RefreshEstimate();
        foreach (var filter in unitFilters) filter.Toggled += _ => RefreshEstimate();
        credits.ValueChanged += value => authored.Text =
            $"Authored {map.AutoBattlerRules.SkirmishCredits:N0} CR  ·  Draft {value:N0} CR";
        RefreshEstimate();
    }

    private void ShowReinforcementSettings()
    {
        EndPaint();
        settingsDialog?.QueueFree();
        settingsDialog = new AcceptDialog { Title = "Red reinforcements" };
        interfaceRoot.AddChild(settingsDialog);
        var parent = new VBoxContainer { CustomMinimumSize = new Vector2(390, 0) };
        settingsDialog.AddChild(parent);
        var rules = map.AutoBattlerRules;
        Heading(parent, "A painted Red staging formation takes precedence over the fallback wave.", 15)
            .AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var reserveType = new OptionButton();
        foreach (var unit in units) reserveType.AddItem(unit.DisplayName);
        reserveType.Select(Math.Max(0, Array.FindIndex(units, unit => unit.Id == rules.RedReserveUnitId)));
        parent.AddChild(reserveType);
        var reserveCount = Number(parent, "Fallback count (0 disables fallback)", rules.RedReserveCount, 0, 100000);
        var reserveSeconds = Number(parent, "Arrival seconds after Fight", rules.RedReserveSeconds, 0, 299, 1);
        var reserveOffset = Number(parent, "Entry offset along Red edge (%)", rules.RedReserveEdgeOffset, -100, 100, 1);
        settingsDialog.GetOkButton().Text = "Apply settings";
        settingsDialog.Confirmed += () =>
        {
            var before = (rules.RedReserveUnitId, rules.RedReserveCount, rules.RedReserveSeconds, rules.RedReserveEdgeOffset);
            var after = (units[reserveType.Selected].Id, (int)reserveCount.Value, (float)reserveSeconds.Value, (float)reserveOffset.Value);
            SetValue(before, after, value =>
                (rules.RedReserveUnitId, rules.RedReserveCount, rules.RedReserveSeconds, rules.RedReserveEdgeOffset) = value);
        };
        settingsDialog.PopupCentered();
    }

    private Func<(Action Undo, Action Redo)> FortressForm(Control parent)
    {
        Heading(parent, "Fortress setup", 17);
        var carbon = Number(parent, "Starting Carbon", map.StartingCarbon, 0, 1000000);
        var health = Number(parent, "Citadel HP (0 uses definition)", map.CitadelHealth, 0, 50000);
        var defaultSquad = new CheckBox { Text = "Spawn default Blue squad", ButtonPressed = map.SpawnDefaultBlueSquad };
        parent.AddChild(defaultSquad);
        int edge = (int)map.EnemySpawnEdge, pattern = (int)map.EnemySpawnPattern;
        Choice(parent, "Spawn edge", Enum.GetNames<WaveSpawnEdge>(), edge, value => edge = value);
        Choice(parent, "Spawn pattern", Enum.GetNames<WaveSpawnPattern>(), pattern, value => pattern = value);
        var width = Number(parent, "Spawn width", map.EnemySpawnWidth, 1, 5000);
        var spawnRate = Number(parent, "Units per second (stream / scatter)", map.EnemySpawnRate, 1, 60, 0.25);
        var rowSize = Number(parent, "Enemies per row", map.EnemiesPerRow, 2, 24);
        var rowDelay = Number(parent, "Row delay (seconds)", map.EnemyRowDelay, 0.25, 10, 0.25);
        var waveDelay = Number(parent, "Time between waves (seconds)", map.BetweenWavesSeconds, 1, 120);
        Heading(parent, "Waves · one per line, e.g. circle_infantry=25, triangle_archer=10", 15).AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var wavesText = new TextEdit
        {
            Text = string.Join("\n", map.WaveDefinitions.Select(wave => string.Join(", ", wave.Enemies.Select(entry => $"{entry.Key}={entry.Value}")))),
            CustomMinimumSize = new Vector2(0, 145)
        };
        parent.AddChild(wavesText);
        var ids = new OptionButton();
        foreach (var unit in units) ids.AddItem(unit.Id);
        parent.AddChild(ids);
        Button(parent, "Insert selected unit ID", () =>
        {
            if (ids.Selected >= 0) wavesText.InsertTextAtCaret(ids.GetItemText(ids.Selected) + "=");
        });

        return () =>
        {
            Waves waves = ParseWaves(wavesText.Text);
            var before = (map.StartingCarbon, map.CitadelHealth, map.SpawnDefaultBlueSquad, map.EnemySpawnEdge, map.EnemySpawnPattern,
                map.EnemySpawnWidth, map.EnemySpawnRate, map.EnemiesPerRow, map.EnemyRowDelay, map.BetweenWavesSeconds, map.WaveDefinitions);
            var after = ((int)carbon.Value, (float)health.Value, defaultSquad.ButtonPressed, (WaveSpawnEdge)edge, (WaveSpawnPattern)pattern,
                (float)width.Value, (float)spawnRate.Value, (int)rowSize.Value, (float)rowDelay.Value, (float)waveDelay.Value, waves);
            void Apply((int Carbon, float Health, bool DefaultSquad, WaveSpawnEdge Edge, WaveSpawnPattern Pattern,
                float Width, float Rate, int RowSize, float RowDelay, float WaveDelay, Waves Waves) values)
            {
                map.StartingCarbon = values.Carbon;
                map.CitadelHealth = values.Health;
                map.SpawnDefaultBlueSquad = values.DefaultSquad;
                map.EnemySpawnEdge = values.Edge;
                map.EnemySpawnPattern = values.Pattern;
                map.EnemySpawnWidth = values.Width;
                map.EnemySpawnRate = values.Rate;
                map.EnemiesPerRow = values.RowSize;
                map.EnemyRowDelay = values.RowDelay;
                map.BetweenWavesSeconds = values.WaveDelay;
                map.WaveDefinitions = values.Waves;
            }
            return (() => Apply(before), () => Apply(after));
        };
    }

    private Waves ParseWaves(string text)
    {
        var waves = new Waves();
        var ids = units.Select(unit => unit.Id).ToHashSet();
        int total = 0;
        foreach (string line in text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var wave = new WaveDefinition();
            foreach (string entry in line.Split(',', StringSplitOptions.TrimEntries))
            {
                string[] pair = entry.Split('=', StringSplitOptions.TrimEntries);
                if (pair.Length != 2 || !ids.Contains(pair[0]) || !int.TryParse(pair[1], out int count) ||
                    count < 1 || wave.Enemies.ContainsKey(pair[0]))
                    throw new InvalidOperationException($"Invalid wave entry '{entry}'. Use a registered unit ID and a positive count once per wave.");
                if (count > CommandSandbox.WaveUnitCapacity - total)
                    throw new InvalidOperationException($"Fortress waves support {CommandSandbox.WaveUnitCapacity} enemies in total.");
                total += count;
                wave.Enemies.Add(pair[0], count);
            }
            waves.Add(wave);
        }
        return waves;
    }

    private void UnitPicker(Control parent, int index, Action<int> changed) =>
        Choice(parent, "Unit type", units.Select(unit => unit.DisplayName).ToArray(), index, changed);

    private static void Choice(Control parent, string title, string[] options, int index, Action<int> changed)
    {
        Heading(parent, title, 15);
        var picker = new OptionButton();
        foreach (string option in options) picker.AddItem(option);
        picker.Select(index);
        picker.ItemSelected += selected => changed((int)selected);
        parent.AddChild(picker);
    }
}
