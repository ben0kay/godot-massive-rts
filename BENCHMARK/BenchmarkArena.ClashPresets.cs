// Captures and restores Test Clash deployment through the existing arena lifecycle.
using System;
using System.Linq;
using Godot;

namespace MassiveRts;

public partial class BenchmarkArena
{
    private const int DefaultCampaignBattleSeed = 12345;
    private PackedScene clashPresetBattlefield;
    private ClashPresetMaps.Loaded loadedClashPreset;
    private Button saveClashPreset;
    private Label clashPresetStatus;
    private bool CanSaveClashPreset => painter?.Visible == true && !BattleLoading && !clashPresetRestoreFailed;
    private bool clashPresetRestoreFailed;

    // Test Clash UI choices are session preferences and never part of a map preset.
    private sealed record ClashDebugPreferences(MovementExperiments.Settings Movement, SeparationBackend Separation,
        int Workers, bool WalkerPassOver, bool NavigationPreparation, bool PrepareAll, bool Connectivity,
        bool SmoothMotion, bool DamageNumbers, BattleSimulationFrequency Frequency);
    private static ClashDebugPreferences lastClashDebugPreferences;
    private ClashDebugPreferences PresetDebugPreferences => IsEditorClashTest ? lastClashDebugPreferences : null;

    private void RememberClashDebugPreferences()
    {
        if (!IsEditorClashTest || movementExperiments == null || panel == null) return;
        lastClashDebugPreferences = new(movementExperiments.Requested, panel.RequestedSeparationBackend,
            panel.RequestedSeparationWorkers, panel.RequestedWalkerPassOver, navigationPreparationRequested,
            navigationPreparationAll, terrainConnectivityRequested, panel.SmoothMotion, panel.ProjectileDamageNumbers.ButtonPressed, requestedFrequency);
    }

    internal static BenchmarkArena CreateEditorPlaytestArena()
    {
        var arena = MenuNavigation.LoadScene("res://BENCHMARK/BenchmarkArena.tscn").Instantiate<BenchmarkArena>();
        arena.Config = (BenchmarkConfig)arena.Config.Duplicate();
        return arena;
    }

    internal void SetClashPresetBattlefield(PackedScene battlefield) => clashPresetBattlefield = battlefield;

    internal void ConfigureClashPreset(ClashPresetMaps.Loaded loaded, Action leave)
    {
        loadedClashPreset = loaded;
        SetClashPresetBattlefield(loaded.Scene);
        EnableSupportTest = true;
        ConfigureEditorClashTest(loaded.Map, ClashPresetMaps.CampaignId, leave);
    }

    // =========================================================
    private void AddClashPresetControls(VBoxContainer parent)
    {
        if (clashPresetBattlefield == null) return;
        var section = BenchmarkPanel.Section(parent, "Preset Maps", false, out _, compact: true);
        saveClashPreset = UIButtonFactory.Create("Save Preset Map", RequestClashPresetSave, UIButtonStyle.Compact);
        section.AddChild(saveClashPreset);
        clashPresetStatus = MenuLayout.Label("", muted: true);
        section.AddChild(clashPresetStatus);
        RefreshClashPresetControls();
    }

    private void RefreshClashPresetControls()
    {
        if (saveClashPreset == null) return;
        saveClashPreset.Disabled = !CanSaveClashPreset;
        clashPresetStatus.Text = clashPresetRestoreFailed ? "This preset could not be restored." :
            CanSaveClashPreset ? "" : "Return to deployment to save the starting scenario.";
        clashPresetStatus.Visible = !CanSaveClashPreset;
    }

    private void RequestClashPresetSave()
    {
        if (!CanSaveClashPreset) return;
        var map = autoBattlerPlaytestMap;
        int blue = painter.Layout.Placements.Count + BlueAircraftCount;
        int red = autoBattlerEnemies.Count(unit => unit.Faction == Factions.Red) + RedAircraftCount;
        var dialog = new ConfirmationDialog { Title = "Save Preset Map" };
        var fields = new VBoxContainer { CustomMinimumSize = new Vector2(350, 0) };
        dialog.AddChild(fields);
        fields.AddChild(MenuLayout.Label($"{map.MapSize:0} × {map.MapSize:0}  ·  Blue {blue:N0}  ·  Red {red:N0}"));
        var name = new LineEdit { PlaceholderText = "Preset name", MaxLength = 80 };
        var description = new LineEdit { PlaceholderText = "Description (optional)", MaxLength = 500 };
        var feedback = MenuLayout.Label("", muted: true);
        fields.AddChild(name);
        fields.AddChild(description);
        fields.AddChild(feedback);
        AddChild(dialog);
        dialog.GetOkButton().Text = "Save";
        dialog.DialogHideOnOk = false;
        dialog.Canceled += dialog.QueueFree;
        dialog.Confirmed += () =>
        {
            if (!CanSaveClashPreset)
            {
                feedback.Text = "Return to deployment before saving.";
                return;
            }
            try
            {
                ClashPresetMaps.Save(name.Text, description.Text, clashPresetBattlefield, map.LevelSettings,
                    painter, CaptureClashPresetSetup(), blue, red);
                clashPresetStatus.Text = $"Saved {name.Text.Trim()}.";
                clashPresetStatus.Show();
                dialog.Hide();
                dialog.QueueFree();
            }
            catch (Exception error) { feedback.Text = error.Message; }
        };
        dialog.PopupCentered();
        name.GrabFocus();
    }

    private ClashPresetMaps.Setup CaptureClashPresetSetup()
    {
        Vector3 current = playtestSun.Basis.Z;
        Vector3 baseline = clashPresetSunBasis.Z;
        float direction = Mathf.PosMod(Mathf.RadToDeg(Mathf.Atan2(current.X, current.Z) -
            Mathf.Atan2(baseline.X, baseline.Z)), 360f);
        var environment = new ClashPresetMaps.Environment(darkness, lightingSettings.DayStrength, lightingSettings.DayFill,
            lightingSettings.NightFill, lightingSettings.MoonScale, direction, darknessAffectsDetection,
            weather.CapturePresetWeather());
        return new ClashPresetMaps.Setup(loadedClashPreset?.Setup.Seed ?? DefaultCampaignBattleSeed,
            blueReserve.Select(pair => new ClashPresetMaps.Reserve(catalog[pair.Key].Id, pair.Value)).ToArray(),
            blueReserveSeconds, testBlueAircraft.Select(pair => new ClashPresetMaps.Aircraft(pair.Key,
                pair.Value.Select(point => new ClashPresetPoint(point)).ToArray())).ToArray(),
            testBombOrderEdited, testBombOrder is Vector2 point ? new ClashPresetPoint(point) : null,
            painter.Orders.CapturePresetOrders(), camera.CapturePresetView(), environment);
    }

    private Basis clashPresetSunBasis;

    private void RestoreClashPresetEnvironment(Basis defaultBasis)
    {
        clashPresetSunBasis = defaultBasis;
        if (loadedClashPreset?.Setup.Environment is not { } starting) return;
        lightingSettings.DayStrength = starting.DayStrength;
        lightingSettings.DayFill = starting.DayFill;
        lightingSettings.NightFill = starting.NightFill;
        lightingSettings.MoonScale = starting.MoonScale;
        playtestSun.Basis = defaultBasis.Rotated(Vector3.Up, Mathf.DegToRad(starting.LightDirection));
        ApplyBattlefieldLight();
        weather.RestorePresetWeather(starting.Weather);
    }

    // =========================================================
    private void RestoreClashPresetDeployment()
    {
        if (loadedClashPreset == null) return;
        var starting = loadedClashPreset.Setup;
        try
        {
            string status = painter.ReadDeployment(loadedClashPreset.DeploymentPath, out var layout, out _);
            if (layout == null) throw new InvalidOperationException(status);
            foreach (var unit in layout.Placements)
            {
                if (unit.Faction != Factions.Blue)
                    throw new InvalidOperationException("The preset's deployment contains a non-Blue ground unit.");
                if (CampaignPlacementGeometryError(unit) is string error)
                    throw new InvalidOperationException($"Invalid Blue placement for '{catalog[unit.Type].Id}'. {error}");
            }
            var reserves = starting.Reserves.ToDictionary(reserve =>
            {
                if (!catalog.TryResolve(reserve.UnitId, out byte type) || reserve.Count is < 1 or > 100000)
                    throw new InvalidOperationException($"Invalid Blue reserve for '{reserve.UnitId}'.");
                return type;
            }, reserve => reserve.Count);
            if ((long)layout.Placements.Count + autoBattlerEnemies.Length + AuthoredRedReserve +
                reserves.Values.Sum(count => (long)count) > Config.MaxSoldiers)
                throw new InvalidOperationException("The preset exceeds the current simulation's ground unit capacity.");

            var aircraft = starting.Aircraft.ToDictionary(flight => flight.UnitId, flight =>
            {
                if (flight.Starts == null || flight.Starts.Length > AirSquadron.MaxPerFaction ||
                    flight.Starts.Any(start => !BattleContainsPresetPoint(start.Vector)))
                    throw new InvalidOperationException($"Invalid aircraft placements for '{flight.UnitId}'.");
                return flight.Starts.Select(start => start.Xz).ToArray();
            });
            if (starting.BombTarget is { } target && !BattleContainsPresetPoint(target.Vector))
                throw new InvalidOperationException("The preset contains an invalid aircraft opening target.");

            var orders = DeploymentOrderOverlay.ReadPresetOrders(starting.Orders, layout.Placements);
            painter.ReplaceLayout(layout);
            painter.Orders.RestorePresetOrders(orders);
            foreach (var pair in reserves) blueReserve.Add(pair.Key, pair.Value);
            blueReserveCount = blueReserve.Values.Sum(count => (long)count);
            blueReserveSeconds = starting.ReserveSeconds;
            foreach (var pair in aircraft) testBlueAircraft.Add(pair.Key, pair.Value);
            testBombOrderEdited = starting.BombOrderEdited;
            testBombOrder = starting.BombTarget?.Xz;
            RefreshAircraftFlights();
        }
        catch (Exception error)
        {
            clashPresetRestoreFailed = true;
            campaignMapError = $"Could not restore preset. {error.Message}";
        }
    }

    private bool BattleContainsPresetPoint(Vector3 point) => point.IsFinite() &&
        Mathf.Abs(point.X) <= BattleBoundary && Mathf.Abs(point.Z) <= BattleBoundary;
}
