// Binds the live Test Clash debug controls to the battle-owned experiment state.
using Godot;

namespace MassiveRts;

public partial class BenchmarkArena
{
    private MovementExperiments movementExperiments;
    private Label movementExperimentStatus;
    private int movementStatusRevision = -1;
    private bool movementStatusArcher;
    private (int Ready, bool Loading, bool NoField) movementFieldStatus;

    // =========================================================
    private void AddExperimentalMovementControls(VBoxContainer simulation)
    {
        // Start Test Clash with the owner's usual comparison baseline; remember later choices for this session.
        var defaults = IsEditorClashTest
            ? new MovementExperiments.Settings(Master: true, Clearance: true, Separation: true, Verify: false, SafeWindow: true)
            : new MovementExperiments.Settings(forestSettings.EnableMovementExperiments, forestSettings.EnableOpenSpaceClearance,
                forestSettings.EnableSeparationClearance, forestSettings.VerifyOpenSpaceClearance,
                forestSettings.EnableDirectPursuitCorridorCertificates, forestSettings.EnableCruiseMovement);
        movementExperiments = new MovementExperiments(PresetDebugPreferences?.Movement ?? defaults);
        movementExperimentStatus = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(180, 0)
        };
        movementExperimentStatus.AddThemeFontSizeOverride("font_size", 12);
        simulation.AddChild(movementExperimentStatus);

        var section = BenchmarkPanel.Section(simulation, "Experimental Movement", false, out _, compact: true);
        var master = Toggle("Enable Movement Experiments");
        var clearance = Toggle("Open-Space Clearance (PROD1)");
        var separationClearance = Toggle("Separation Clearance (PROD4)");
        var corridors = Toggle("Direct Pursuit Corridor Certificates (PROD2)");
        corridors.TooltipText = "Prepare fields at the next Fight. Requires the movement experiments master.";
        var cruise = new OptionButton();
        cruise.AddItem("Movement: Original");
        cruise.AddItem("Movement: CRUISE1");
        cruise.AddItem("Movement: CRUISE2");
        cruise.AddItem("Movement: HORIZON1");
        cruise.AddItem("Movement: MARCH1");
        cruise.AddItem("Movement: BRAIN1");
        cruise.AddItem("Movement: BRAIN2");
        cruise.AddItem("CORE1 — Simplified Autonomous");
        cruise.TooltipText = "Requires the Movement Experiments master. Applies on the next simulation tick.";
        section.AddChild(cruise);
        var coreArcher = Toggle("CORE — Enable Triangle Archer");
        coreArcher.TooltipText = "Applies on the next simulation tick when CORE1 is active in SIM60 Test Clash.";
        var verify = Toggle("Verify sampled clearance steps");
        clearance.TooltipText = "Use certified open space for voluntary movement. Requires the master switch.";
        separationClearance.TooltipText = "Use the shared proof for Normal separation corrections with Original or SEP-A.3.";
        verify.TooltipText = "Compare a bounded sample with Original. Turn off for performance comparisons.";
        section.AddChild(UIButtonFactory.Create("Reset to Original", () =>
        {
            movementExperiments.ResetToOriginal();
            navigation?.CorridorCertificates?.ReleaseFields();
            SyncToggles();
        }, UIButtonStyle.Compact));
        master.Toggled += enabled => Request(movementExperiments.Requested with { Master = enabled });
        clearance.Toggled += enabled => Request(movementExperiments.Requested with { Clearance = enabled });
        separationClearance.Toggled += enabled => Request(movementExperiments.Requested with { Separation = enabled });
        corridors.Toggled += enabled => Request(movementExperiments.Requested with { Corridors = enabled });
        cruise.ItemSelected += index => Request(movementExperiments.Requested with { Cruise = index == 1, Scheduled = index == 2, SafeWindow = index == 3, March = index == 4, Brain = index == 5, UniversalBrain = index == 6, Core = index == 7 });
        coreArcher.Toggled += enabled => Request(movementExperiments.Requested with { CoreArcher = enabled });
        verify.Toggled += enabled => Request(movementExperiments.Requested with { Verify = enabled });
        SyncToggles();

        CheckButton Toggle(string title)
        {
            var toggle = new CheckButton { Text = title, FocusMode = Control.FocusModeEnum.None };
            toggle.AddThemeFontSizeOverride("font_size", 13);
            section.AddChild(toggle);
            return toggle;
        }

        void Request(MovementExperiments.Settings requested)
        {
            movementExperiments.Request(requested);
            if (!movementExperiments.WantsCorridors) navigation?.CorridorCertificates?.ReleaseFields();
            SyncToggles();
        }

        void SyncToggles()
        {
            var requested = movementExperiments.Requested;
            master.SetPressedNoSignal(requested.Master);
            clearance.SetPressedNoSignal(requested.Clearance);
            separationClearance.SetPressedNoSignal(requested.Separation);
            corridors.SetPressedNoSignal(requested.Corridors);
            cruise.Select(requested.Core ? 7 : requested.UniversalBrain ? 6 : requested.Brain ? 5 : requested.March ? 4 : requested.SafeWindow ? 3 : requested.Scheduled ? 2 : requested.Cruise ? 1 : 0);
            coreArcher.SetPressedNoSignal(requested.CoreArcher);
            verify.SetPressedNoSignal(requested.Verify);
            RefreshMovementExperimentStatus();
        }
    }

    private void RefreshMovementExperimentStatus()
    {
        if (movementExperimentStatus == null) return;
        var (revision, field) = movementExperiments.DisplayVersion;
        bool archer = units?.CoreMovement?.CoreArcherEnabled == true;
        if (revision == movementStatusRevision && field == movementFieldStatus && archer == movementStatusArcher) return;
        movementStatusRevision = revision;
        movementStatusArcher = archer;
        movementFieldStatus = field;
        var corridor = navigation?.CorridorCertificates;
        movementExperimentStatus.Text = "Movement · " + movementExperiments.Status + "\nPROD2 · " +
            (movementExperiments.WantsCorridors ? corridor?.Status ?? "requested · exact until prepared at Fight" : "off") +
            "\nMovement backend · " + movementExperiments.Active.Backend + movementExperiments.SafeWindowStatus +
            (movementExperiments.Active.Backend != movementExperiments.Requested.Backend
                ? " · applies on next simulation tick" : "") +
            $"\nCORE Archer · requested {(movementExperiments.Requested.CoreArcher ? "on" : "off")} · " +
            $"effective {(archer ? "on" : "off")}";
    }
}
