// Binds the live Test Clash debug controls to the battle-owned experiment state.
using Godot;

namespace MassiveRts;

public partial class BenchmarkArena
{
    private MovementExperiments movementExperiments;
    private Label movementExperimentStatus;
    private int movementStatusRevision = -1;
    private (int Ready, bool Loading, bool NoField) movementFieldStatus;

    // =========================================================
    private void AddExperimentalMovementControls(VBoxContainer simulation)
    {
        movementExperiments = new MovementExperiments(new(forestSettings.EnableMovementExperiments,
            forestSettings.EnableOpenSpaceClearance, forestSettings.VerifyOpenSpaceClearance));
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
        var verify = Toggle("Verify sampled clearance steps");
        clearance.TooltipText = "Use certified open space for voluntary movement. Requires the master switch.";
        verify.TooltipText = "Compare a bounded sample with Original. Turn off for performance comparisons.";
        section.AddChild(UIButtonFactory.Create("Reset to Original", () =>
        {
            movementExperiments.ResetToOriginal();
            SyncToggles();
        }, UIButtonStyle.Compact));
        master.Toggled += enabled => Request(movementExperiments.Requested with { Master = enabled });
        clearance.Toggled += enabled => Request(movementExperiments.Requested with { Clearance = enabled });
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
            SyncToggles();
        }

        void SyncToggles()
        {
            var requested = movementExperiments.Requested;
            master.SetPressedNoSignal(requested.Master);
            clearance.SetPressedNoSignal(requested.Clearance);
            verify.SetPressedNoSignal(requested.Verify);
            RefreshMovementExperimentStatus();
        }
    }

    private void RefreshMovementExperimentStatus()
    {
        if (movementExperimentStatus == null) return;
        var (revision, field) = movementExperiments.DisplayVersion;
        if (revision == movementStatusRevision && field == movementFieldStatus) return;
        movementStatusRevision = revision;
        movementFieldStatus = field;
        movementExperimentStatus.Text = "Movement · " + movementExperiments.Status;
    }
}
