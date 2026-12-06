// Binds orbit and top-down controls directly to the shared battlefield camera.
using Godot;

namespace MassiveRts;

internal sealed class BattlefieldCameraControls
{
    private readonly IsometricCamera camera;
    private readonly HSlider cameraYaw, cameraTilt;
    private readonly Label cameraYawValue, cameraTiltValue, cameraZoomValue;
    private int displayedZoom = int.MinValue;
    private readonly Button cameraView;

    // =========================================================
    internal BattlefieldCameraControls(Container panel, IsometricCamera camera)
    {
        this.camera = camera;
        var heading = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddChild(heading);
        var title = TacticalHudStyle.Label("CAMERA", 11, TacticalHudStyle.Silver);
        title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        heading.AddChild(title);
        cameraView = TacticalHudStyle.Button("TOP", "Switch between top-down and angled isometric view", () =>
        {
            camera.TopDown = !camera.TopDown;
            Refresh();
        });
        heading.AddChild(cameraView);

        (cameraYaw, cameraYawValue) = AddSlider(panel, "Yaw", 0, 360, 1,
            "Rotate the camera around the battlefield · Shift + arrows/WASD pans 3× faster.");
        (cameraTilt, cameraTiltValue) = AddSlider(panel, "Tilt", 15, 85, .1,
            "Adjust the isometric viewing angle · Shift + arrows/WASD pans 3× faster.");
        var zoomRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddChild(zoomRow);
        var zoomLabel = TacticalHudStyle.Label("Zoom", 12, TacticalHudStyle.Silver);
        zoomLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        zoomRow.AddChild(zoomLabel);
        cameraZoomValue = TacticalHudStyle.Label("", 12, TacticalHudStyle.Text, HorizontalAlignment.Right);
        cameraZoomValue.MouseFilter = Control.MouseFilterEnum.Pass;
        cameraZoomValue.TooltipText = "Current orthographic camera size, matching the performance capture zoom value. Larger values show more of the map.";
        zoomRow.AddChild(cameraZoomValue);
        camera.ZoomChanged += RefreshZoom;
        panel.TreeExiting += () => camera.ZoomChanged -= RefreshZoom;
        cameraYaw.ValueChanged += degrees =>
        {
            camera.SetYawDegrees((float)degrees);
            cameraYawValue.Text = $"{degrees:0}°";
        };
        cameraTilt.ValueChanged += degrees =>
        {
            camera.SetTiltDegrees((float)degrees);
            cameraTiltValue.Text = $"{degrees:0.#}°";
        };
        Refresh();
    }

    internal static (HSlider Slider, Label Value) AddSlider(Container parent, string name,
        double minimum, double maximum, double step, string tooltip)
    {
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 5);
        parent.AddChild(row);
        var label = TacticalHudStyle.Label(name, 12, TacticalHudStyle.Silver);
        label.CustomMinimumSize = new Vector2(27, 0);
        row.AddChild(label);
        var slider = new HSlider
        {
            MinValue = minimum, MaxValue = maximum, Step = step,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(78, 0),
            FocusMode = Control.FocusModeEnum.None, Scrollable = false,
            TooltipText = tooltip
        };
        row.AddChild(slider);
        var value = TacticalHudStyle.Label("", 12, TacticalHudStyle.Text, HorizontalAlignment.Right);
        value.CustomMinimumSize = new Vector2(40, 0);
        row.AddChild(value);
        return (slider, value);
    }

    private void RefreshZoom()
    {
        bool orthographic = camera.Projection == Camera3D.ProjectionType.Orthogonal;
        int zoom = orthographic ? Mathf.RoundToInt(camera.Size * 10f) : -1;
        if (zoom == displayedZoom) return;
        displayedZoom = zoom;
        cameraZoomValue.Text = orthographic ? $"{camera.Size:F1}" : "Perspective";
    }

    // =========================================================
    // Sync from the authored opening camera when the battle begins, and on mode changes.
    internal void Refresh()
    {
        RefreshZoom();
        cameraYaw.SetValueNoSignal(camera.YawDegrees);
        cameraYawValue.Text = $"{camera.YawDegrees:0}°";
        cameraTilt.SetValueNoSignal(camera.TiltDegrees);
        cameraTilt.Editable = !camera.TopDown;
        cameraTiltValue.Text = camera.TopDown ? "90°" : $"{camera.TiltDegrees:0.#}°";
        cameraView.Text = camera.TopDown ? "ISO" : "TOP";
        cameraView.TooltipText = camera.TopDown ? "Switch to isometric view" : "Switch to top-down view";
    }
}
