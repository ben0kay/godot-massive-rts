// Builds experiment settings and manages configuration files and matched fixed-tick runs.
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;

namespace MassiveRts.MovementLab;

public partial class MovementLabController
{
    private OptionButton targeting, planning, separationChoice, navigation, avoidance, terrainChoice, attributeType, debugOverlay;
    private SpinBox targetInterval, passes, budget, gap, strength, cap, columns, spacing, density, distance, terrainPenalty, fixedTicks;
    private VBoxContainer contactSettings, repulsionSettings, predictiveSettings, predictiveTuning;
    private CheckBox predictiveEnabled;
    private SpinBox predictionHorizon, predictionStrength, predictionInterval, predictionBudget, predictionSmoothing;
    private SpinBox repulsionStrength, repulsionInfluence, repulsionSmoothing, repulsionBudget, repulsionContact;
    private CheckBox profileEnabled, debugEnabled, overlapQuality;
    private LineEdit configName;
    private float[][] attributeValues;
    private SpinBox[] attributeFields;
    private LabUnits benchmark;
    private LabRun benchmarkRun;
    private LabCapture benchmarkCapture;
    private string comparisonA, signatureA, algorithmsA;
    private bool writingAttributes, predictiveEnabledA;

    private OptionButton Choose(Container parent, string title, params string[] options) =>
        Choose(parent, title, options, true);

    private OptionButton Choose(Container parent, string title, string[] options, bool requiresReset)
    {
        var row = new HBoxContainer();
        parent.AddChild(row);
        row.AddChild(new Label { Text = title });
        var choice = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        row.AddChild(choice);
        foreach (string option in options) choice.AddItem(option);
        choice.Select(0);
        if (requiresReset) choice.ItemSelected += _ => configurationChanged = true;
        return choice;
    }

    private void BuildAlgorithms(VBoxContainer settings)
    {
        targeting = Choose(settings, "Targeting", LabAlgorithms.Targeting.Select(x => x.Name).ToArray());
        targetInterval = Number(settings, "Refresh interval (ticks)", 1, 120, 12);
        targetInterval.GetParent<Control>().Hide();
        targeting.ItemSelected += index => targetInterval.GetParent<Control>().Visible = index == 1;
        planning = Choose(settings, "Movement", LabAlgorithms.Movement.Select(x => x.Name).ToArray());
        navigation = Choose(settings, "Navigation", LabAlgorithms.Navigation.Select(x => x.Name).ToArray());
        navigation.Disabled = navigation.ItemCount == 1;
        avoidance = Choose(settings, "Avoidance", LabAlgorithms.Avoidance.Select(x => x.Name).ToArray());
        avoidance.Disabled = avoidance.ItemCount == 1;
        terrainChoice = Choose(settings, "Terrain", Enum.GetNames<LabTerrainKind>());
        terrainPenalty = DecimalNumber(settings, "Slope movement penalty", 0, 4, .5, .05);
        separationChoice = Choose(settings, "Physical separation", LabAlgorithms.Separation.Select(x => x.Name).ToArray());
        contactSettings = new VBoxContainer { Visible = false };
        settings.AddChild(contactSettings);
        separationChoice.ItemSelected += _ => UpdateSeparationSettings();
        passes = Number(contactSettings, "Separation passes", 1, 4, 2);
        budget = Number(contactSettings, "Candidate budget", 8, 256, 64);
        gap = DecimalNumber(contactSettings, "Desired gap", 0, 1, 0, .01);
        strength = DecimalNumber(contactSettings, "Push strength", .05, 1, .8, .05);
        cap = DecimalNumber(contactSettings, "Tick correction cap", .01, 1, .30, .01);
        repulsionSettings = new VBoxContainer { Visible = false };
        settings.AddChild(repulsionSettings);
        var soft = LabSoftRepulsionSettings.Default;
        repulsionStrength = DecimalNumber(repulsionSettings, "Repulsion strength", 0, 2, soft.Strength, .05);
        repulsionInfluence = DecimalNumber(repulsionSettings, "Influence beyond contact", .05, 2, soft.Influence, .05);
        repulsionSmoothing = DecimalNumber(repulsionSettings, "Direction smoothing", 0, .95, soft.Smoothing, .05);
        repulsionBudget = Number(repulsionSettings, "Neighbor candidates", 4, 64, soft.Budget);
        repulsionContact = DecimalNumber(repulsionSettings, "Contact correction", 0, 1, soft.Contact, .05);
        predictiveSettings = new VBoxContainer { Visible = false };
        settings.AddChild(predictiveSettings);
        var predictive = LabPredictiveSettings.Default;
        predictiveEnabled = new CheckBox { Text = "Predictive avoidance", ButtonPressed = predictive.Enabled };
        predictiveSettings.AddChild(predictiveEnabled);
        predictiveTuning = new VBoxContainer { Visible = predictive.Enabled };
        predictiveSettings.AddChild(predictiveTuning);
        predictiveEnabled.Toggled += enabled =>
        {
            predictiveTuning.Visible = enabled;
            configurationChanged = true;
        };
        predictionHorizon = DecimalNumber(predictiveTuning, "Prediction horizon (seconds)", .05, .75, predictive.Horizon, .05);
        predictionStrength = DecimalNumber(predictiveTuning, "Avoidance strength", 0, 1, predictive.Strength, .05);
        predictionInterval = Number(predictiveTuning, "Avoidance update interval (ticks)", 1, 12, predictive.Interval);
        predictionBudget = Number(predictiveTuning, "Avoidance candidates", 4, 64, predictive.Budget);
        predictionSmoothing = DecimalNumber(predictiveTuning, "Direction smoothing", 0, .95, predictive.Smoothing, .05);
        columns = Number(settings, "Formation width (0 auto)", 0, 300, 0);
        spacing = DecimalNumber(settings, "Unit spacing", .3, 8, 3, .1);
        density = DecimalNumber(settings, "Deployment density", .25, 4, 1, .05);
        distance = DecimalNumber(settings, "Initial army distance", 2, 160, 36, 1);
    }

    private void UpdateSeparationSettings()
    {
        string solver = LabAlgorithms.Separation[separationChoice.Selected].Id;
        bool soft = solver == LabSoftRepulsion.AlgorithmId;
        contactSettings.Visible = separationChoice.Selected != 0 && !soft;
        repulsionSettings.Visible = soft;
        predictiveSettings.Visible = solver == LabPredictiveSeparation.AlgorithmId;
    }

    private SpinBox DecimalNumber(VBoxContainer parent, string label, double min, double max, double value, double step)
    {
        var editor = Number(parent, label, 0, 10000, 0);
        editor.MinValue = min; editor.MaxValue = max; editor.Step = step; editor.Value = value;
        return editor;
    }

    private void BuildExperimentTools(VBoxContainer settings)
    {
        var attributes = new VBoxContainer { Visible = false };
        AddButton(settings, "Unit attributes", () => attributes.Visible = !attributes.Visible);
        settings.AddChild(attributes);
        attributeType = Choose(attributes, "Type", LabUnits.Defaults.Select(x => x.Name).ToArray());
        attributeValues = LabUnits.Defaults.Select(x => LabRun.Values(x)).ToArray();
        attributeType.ItemSelected += _ => ShowAttributes();
        (string Name, double Min, double Max, double Step)[] fields =
        {
            ("Footprint", .1, 4, .01), ("Speed", 0, 30, .05), ("Weight", .1, 100, .05),
            ("Push resistance", 0, 1, .01), ("Attack range", 0, 80, .01), ("Preferred range", 0, 80, .01),
            ("Turn speed", 0, 25, .1), ("Health", 1, 5000, 1), ("Attack damage", 0, 1000, .1),
            ("Attack cooldown", .02, 20, .01), ("Maximum slope °", 0, 80, 1)
        };
        attributeFields = new SpinBox[fields.Length];
        for (int i = 0; i < fields.Length; i++)
        {
            int slot = i;
            var field = fields[i];
            var control = DecimalNumber(attributes, field.Name, field.Min, field.Max, attributeValues[0][i], field.Step);
            control.ValueChanged += value =>
            {
                if (!writingAttributes) attributeValues[attributeType.Selected][slot] = (float)value;
            };
            attributeFields[i] = control;
        }
        AddButton(attributes, "Reset unit attributes", () =>
        {
            attributeValues = LabUnits.Defaults.Select(x => LabRun.Values(x)).ToArray();
            configurationChanged = true;
            ShowAttributes();
        });

        fixedTicks = Number(settings, "Fixed run ticks", 1, 3600, 600);
        profileEnabled = new CheckBox { Text = "Detailed profiling (captures)", ButtonPressed = true };
        settings.AddChild(profileEnabled);
        profileEnabled.Toggled += _ => configurationChanged = true;
        overlapQuality = new CheckBox { Text = "Sample final overlaps (captures)" };
        settings.AddChild(overlapQuality);
        overlapQuality.Toggled += _ => configurationChanged = true;
        debugEnabled = new CheckBox { Text = "Debug visualization" };
        settings.AddChild(debugEnabled);
        debugOverlay = Choose(settings, "Global overlay",
            new[] { "None", "Spatial grid", "Overlap checks", "Moving", "Stationary", "Stuck", "Non-traversable" }, false);
        debugEnabled.Toggled += _ => RefreshDebug();
        debugOverlay.ItemSelected += _ => RefreshDebug();

        configName = new LineEdit { Text = "default", PlaceholderText = "Experiment name", MaxLength = 40 };
        settings.AddChild(configName);
        var configs = new HBoxContainer();
        settings.AddChild(configs);
        AddButton(configs, "Save", () => ConfigFile(false, false));
        AddButton(configs, "Load", () => ConfigFile(true, false));
        AddButton(configs, "Duplicate", () => ConfigFile(false, true));
        var comparisons = new HBoxContainer();
        settings.AddChild(comparisons);
        AddButton(comparisons, "Fixed-tick A", () => BeginBenchmark(false));
        AddButton(comparisons, "Fixed-tick B", () => BeginBenchmark(true));
        AddButton(comparisons, "Cancel", () =>
        {
            if (benchmark == null) return;
            benchmark = null;
            benchmarkCapture = null;
            captureStatus.Text = "Fixed-tick run cancelled";
        });
    }

    private void ShowAttributes()
    {
        bool pending = configurationChanged;
        writingAttributes = true;
        for (int i = 0; i < attributeFields.Length; i++) attributeFields[i].Value = attributeValues[attributeType.Selected][i];
        writingAttributes = false;
        configurationChanged = pending;
    }

    private void RefreshDebug()
    {
        if (simulation != null) renderer.Select(simulation, selected, debugEnabled.ButtonPressed, debugOverlay.Selected);
    }

    private LabRun ReadRun() => new()
    {
        Count = (int)total.Value, Seed = (int)seed.Value,
        Weights = Enumerable.Range(0, 2).Select(f => Enumerable.Range(0, LabUnits.Defaults.Length)
            .Select(t => (int)mixture[f, t].Value).ToArray()).ToArray(),
        Attributes = attributeValues.Select(row => (float[])row.Clone()).ToArray(),
        Scenario = (LabScenario)scenario.Selected, Terrain = (LabTerrainKind)terrainChoice.Selected, TerrainPenalty = (float)terrainPenalty.Value,
        Deployment = new((int)columns.Value, (float)spacing.Value, (float)density.Value, (float)distance.Value),
        Separation = new((int)passes.Value, (int)budget.Value, (float)gap.Value, (float)strength.Value, (float)cap.Value),
        PredictiveAvoidance = new(predictiveEnabled.ButtonPressed, (float)predictionHorizon.Value,
            (float)predictionStrength.Value, (int)predictionInterval.Value, (int)predictionBudget.Value,
            (float)predictionSmoothing.Value),
        SoftRepulsion = new((float)repulsionStrength.Value, (float)repulsionInfluence.Value,
            (float)repulsionSmoothing.Value, (int)repulsionBudget.Value, (float)repulsionContact.Value),
        SolverId = LabAlgorithms.Separation[separationChoice.Selected].Id, Combat = combat.ButtonPressed,
        TargetId = LabAlgorithms.Targeting[targeting.Selected].Id, TargetInterval = (int)targetInterval.Value,
        EngagementId = LabAlgorithms.Engagement[movement.Selected].Id, MovementId = LabAlgorithms.Movement[planning.Selected].Id,
        NavigationId = LabAlgorithms.Navigation[navigation.Selected].Id, AvoidanceId = LabAlgorithms.Avoidance[avoidance.Selected].Id,
        Speed = speed.Selected, RunTicks = (int)fixedTicks.Value,
        Profile = profileEnabled.ButtonPressed, OverlapQuality = overlapQuality.ButtonPressed
    };

    // Start with the owner's repeatable dense-melee benchmark, leaving separation Off.
    private void ApplyBenchmarkDefaults()
    {
        scenario.Select((int)LabScenario.DenseMelee);
        ApplyPreset(LabScenario.DenseMelee);
        combat.ButtonPressed = true;
        targeting.Select(LabAlgorithms.IndexOf(LabAlgorithms.Targeting, "target.nearest-local"));
        targetInterval.GetParent<Control>().Show();
        movement.Select(LabAlgorithms.IndexOf(LabAlgorithms.Engagement, "engage.preferred"));
        planning.Select(LabAlgorithms.IndexOf(LabAlgorithms.Movement, "move.clamped"));
    }

    private void ApplyPreset(LabScenario preset)
    {
        int[] infantry = { 100, 0, 0, 0, 0 }, ranged = { 0, 0, 100, 0, 0 }, mix = { 45, 15, 15, 15, 10 };
        int[] blue = preset == LabScenario.RangedDuel ? ranged : preset == LabScenario.MixedTanks ? mix : infantry;
        int[] red = (preset is LabScenario.RangedDuel or LabScenario.InfantryVsRanged) ? ranged : blue;
        for (int i = 0; i < blue.Length; i++)
        {
            mixture[0, i].Value = blue[i];
            mixture[1, i].Value = red[i];
        }
        spacing.Value = preset == LabScenario.DenseMelee ? .8 : 3;
        distance.Value = preset == LabScenario.DenseMelee ? 10 : 36;
        columns.Value = preset is LabScenario.NarrowPassage or LabScenario.TwoWayPassage ? 2 : 0;
        terrainChoice.Select(preset switch
        {
            LabScenario.NarrowPassage => (int)LabTerrainKind.NarrowPassage,
            LabScenario.TwoWayPassage => (int)LabTerrainKind.TwoWayPassage,
            _ => (int)LabTerrainKind.Flat
        });
        configurationChanged = true;
    }

    private void ConfigFile(bool load, bool duplicate)
    {
        string name = configName.Text.Trim();
        if (name.Length == 0 || name.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-' && c != '_'))
        {
            captureStatus.Text = "Use letters, numbers, hyphens or underscores.";
            return;
        }
        try
        {
            string dir = ProjectSettings.GlobalizePath("user://movement-lab");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, name + ".json");
            if (load)
            {
                var run = JsonSerializer.Deserialize<LabRun>(File.ReadAllText(path));
                LoadSettings(run ?? throw new InvalidDataException("Empty configuration."));
            }
            else
            {
                if (duplicate)
                {
                    int copy = 1;
                    string original = name.Length > 32 ? name[..32] : name;
                    do { name = $"{original}-{copy++}"; path = Path.Combine(dir, name + ".json"); }
                    while (File.Exists(path));
                }
                File.WriteAllText(path, JsonSerializer.Serialize(ReadRun(), new JsonSerializerOptions { WriteIndented = true }));
                configName.Text = name;
            }
            captureStatus.Text = load ? $"Loaded {name} · Reset to apply" : $"Saved {name}";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            captureStatus.Text = error.Message;
        }
    }

    private void LoadSettings(LabRun run)
    {
        if (run.Version != 1 || !Enum.IsDefined(run.Scenario) || !Enum.IsDefined(run.Terrain) ||
            run.Weights == null || run.Weights.Length != 2 ||
            run.Weights.Any(row => row == null || row.Length != LabUnits.Defaults.Length) ||
            run.Attributes == null || run.Attributes.Length != LabUnits.Defaults.Length ||
            run.Attributes.Any(row => row == null || row.Length != attributeFields.Length || row.Any(x => !float.IsFinite(x))))
            throw new InvalidDataException("Invalid experiment configuration.");
        total.Value = run.Count; seed.Value = run.Seed; scenario.Select((int)run.Scenario);
        terrainChoice.Select((int)run.Terrain);
        terrainPenalty.Value = run.TerrainPenalty;
        for (int f = 0; f < 2; f++)
            for (int i = 0; i < LabUnits.Defaults.Length; i++) mixture[f, i].Value = run.Weights[f][i];
        attributeValues = run.Attributes;
        for (int i = 0; i < attributeValues.Length; i++)
            for (int j = 0; j < attributeFields.Length; j++)
                attributeValues[i][j] = Mathf.Clamp(attributeValues[i][j], (float)attributeFields[j].MinValue, (float)attributeFields[j].MaxValue);
        ShowAttributes();
        combat.ButtonPressed = run.Combat;
        targeting.Select(Math.Max(0, LabAlgorithms.IndexOf(LabAlgorithms.Targeting, run.TargetId)));
        targetInterval.GetParent<Control>().Visible = targeting.Selected == 1;
        targetInterval.Value = run.TargetInterval;
        movement.Select(Math.Max(0, LabAlgorithms.IndexOf(LabAlgorithms.Engagement, run.EngagementId)));
        planning.Select(Math.Max(0, LabAlgorithms.IndexOf(LabAlgorithms.Movement, run.MovementId)));
        separationChoice.Select(Math.Max(0, LabAlgorithms.IndexOf(LabAlgorithms.Separation, run.SolverId)));
        navigation.Select(Math.Max(0, LabAlgorithms.IndexOf(LabAlgorithms.Navigation, run.NavigationId)));
        avoidance.Select(Math.Max(0, LabAlgorithms.IndexOf(LabAlgorithms.Avoidance, run.AvoidanceId)));
        UpdateSeparationSettings();
        predictiveEnabled.ButtonPressed = run.PredictiveAvoidance.Enabled;
        predictionHorizon.Value = run.PredictiveAvoidance.Horizon;
        predictionStrength.Value = run.PredictiveAvoidance.Strength;
        predictionInterval.Value = run.PredictiveAvoidance.Interval;
        predictionBudget.Value = run.PredictiveAvoidance.Budget;
        predictionSmoothing.Value = run.PredictiveAvoidance.Smoothing;
        repulsionStrength.Value = run.SoftRepulsion.Strength;
        repulsionInfluence.Value = run.SoftRepulsion.Influence;
        repulsionSmoothing.Value = run.SoftRepulsion.Smoothing;
        repulsionBudget.Value = run.SoftRepulsion.Budget;
        repulsionContact.Value = run.SoftRepulsion.Contact;
        passes.Value = run.Separation.Passes; budget.Value = run.Separation.Budget; gap.Value = run.Separation.Gap;
        strength.Value = run.Separation.Strength; cap.Value = run.Separation.Cap;
        columns.Value = run.Deployment.Columns; spacing.Value = run.Deployment.Spacing;
        density.Value = run.Deployment.Density; distance.Value = run.Deployment.Distance;
        fixedTicks.Value = run.RunTicks; profileEnabled.ButtonPressed = run.Profile;
        overlapQuality.ButtonPressed = run.OverlapQuality;
        FinishCapture();
        speed.Select(Math.Clamp(run.Speed, 0, Speeds.Length - 1));
        configurationChanged = true;
    }

    private static string Describe(LabRun run, LabUnits units) =>
        $"{LabScenarios.Names[(int)run.Scenario]} · {units.Terrain.Id} · seed {run.Seed} · {run.Count:N0} units\n" +
        $"{units.Targeting.Id}, {units.Engagement.Id}, {units.Navigation.Id}, {units.Movement.Id}, {units.Avoidance.Id}, {units.Solver.Id}\n" +
        $"Combat {run.Combat} · slope penalty {run.TerrainPenalty:F2} · target interval {run.TargetInterval} · {run.Deployment}\n" +
        (run.SolverId == LabSoftRepulsion.AlgorithmId ? $"{run.SoftRepulsion}\n" : $"{run.Separation}\n") +
        (run.SolverId == LabPredictiveSeparation.AlgorithmId ? $"{run.PredictiveAvoidance}\n" : "") +
        $"Blue {string.Join("/", run.Weights[0])} · Red {string.Join("/", run.Weights[1])}\n" +
        "Unit attributes (radius/speed/weight/resistance/range/preferred/turn/HP/damage/cooldown/slope):\n" +
        string.Join("\n", units.Catalogue.Select(type => $"{type.Name}: " +
            string.Join("/", LabRun.Values(type).Select(value => value.ToString("G6", System.Globalization.CultureInfo.InvariantCulture)))));

    private void BeginBenchmark(bool second)
    {
        if (benchmark != null) return;
        SetRunning(false);
        FinishCapture();
        var run = ReadRun();
        LabUnits tested;
        try { tested = new LabUnits(run, run.BuildCatalogue()); }
        catch (InvalidOperationException error) { captureStatus.Text = error.Message; return; }
        var tuning = run.PredictiveAvoidance with { Enabled = true };
        string signature = $"{tested.Fingerprint}/{run.RunTicks}/{run.Combat}/{run.Profile}/{run.OverlapQuality}/{run.Speed}/" +
            $"{run.TargetInterval}/{run.Separation}/{run.SoftRepulsion}/{tuning}/{run.Scenario}/{run.TerrainPenalty:R}";
        if (second)
        {
            int changes = algorithmsA == null ? 0 :
                run.AlgorithmChoices.Split('/').Zip(algorithmsA.Split('/')).Count(pair => pair.First != pair.Second);
            bool toggledPrediction = predictiveEnabledA != run.PredictiveAvoidance.Enabled;
            bool diagnostic = changes == 0 && run.SolverId == LabPredictiveSeparation.AlgorithmId && toggledPrediction;
            if (comparisonA == null || signature != signatureA || !(diagnostic || (changes == 1 && !toggledPrediction)))
            {
                captureStatus.Text = "Run A first. For B, change one algorithm or toggle SEP-D prediction.";
                return;
            }
        }
        else
        {
            comparisonA = null;
            signatureA = signature;
            algorithmsA = run.AlgorithmChoices;
            predictiveEnabledA = run.PredictiveAvoidance.Enabled;
        }
        benchmark = tested;
        benchmarkRun = run;
        benchmarkCapture = new LabCapture(Describe(run, tested), tested, 0, run.Profile, simOnly: true, overlapQuality: run.OverlapQuality);
        captureStatus.Text = second ? "Running B" : "Running A";
    }

    private void PumpBenchmark()
    {
        // Batch a few simulation-only ticks per UI frame so large experiments remain interruptible.
        LabCapture.RunTicks(benchmark, 8, benchmarkRun.RunTicks, stopOnFinish: false, capture: benchmarkCapture);
        if (benchmark.Ticks < benchmarkRun.RunTicks) return;
        string report = benchmarkCapture.Report(benchmark, 0);
        if (comparisonA == null)
        {
            comparisonA = report;
            captureStatus.Text = "A complete · change one algorithm for B";
        }
        else
        {
            report = $"RUN A\n{comparisonA}\n\nRUN B\n{report}";
            captureStatus.Text = "A/B report copied";
        }
        DisplayServer.ClipboardSet(report);
        benchmark = null;
        benchmarkCapture = null;
    }
}
