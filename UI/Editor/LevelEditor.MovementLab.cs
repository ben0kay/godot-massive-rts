// Suspends the live editor session while the isolated movement lab owns input.
using Godot;
using MassiveRts.MovementLab;

namespace MassiveRts;

public partial class LevelEditor
{
    private SubViewportContainer labView;
    private ProcessModeEnum editorModeBeforeLab;
    private bool mapWasVisibleBeforeLab;

    private void AddMovementLabButton(Container parent)
    {
        var button = UIButtonFactory.CreateSciFi("Movement Lab", () => Callable.From(OpenMovementLab).CallDeferred(),
            SciFiButtonStyle.Secondary);
        button.CustomMinimumSize = new Vector2(132, 36);
        parent.AddChild(button);
    }

    // =========================================================
    private void OpenMovementLab()
    {
        if (labView != null || runningTest != null || previewing || reviewWeather != null) return;
        var scene = GD.Load<PackedScene>("res://LABS/MOVEMENT_LAB/MovementLab.tscn");
        if (scene == null)
        {
            GD.PushError("The Movement Lab scene could not be loaded.");
            return;
        }

        labView = scene.Instantiate<SubViewportContainer>();
        labView.GetNode<MovementLabController>("LabViewport").ReturnRequested +=
            () => Callable.From(CloseMovementLab).CallDeferred();
        EndPaint();
        editorModeBeforeLab = ProcessMode;
        mapWasVisibleBeforeLab = map?.Visible == true;
        ProcessMode = ProcessModeEnum.Disabled;
        interfaceRoot.Hide();
        map?.Hide();

        // Explicitly process the lab even though the editor that owns its lifetime is disabled.
        labView.ProcessMode = ProcessModeEnum.Pausable;
        AddChild(labView);
        labView.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    // =========================================================
    private void CloseMovementLab()
    {
        if (labView == null) return;
        RemoveChild(labView);
        labView.QueueFree();
        labView = null;
        ProcessMode = editorModeBeforeLab;
        if (map != null) map.Visible = mapWasVisibleBeforeLab;
        interfaceRoot.Show();
    }
}
