// Runs the isolated viewport, fixed simulation clock, camera, and lab controls.
using System;
using System.Diagnostics;
using System.Linq;
using Godot;

namespace MassiveRts.MovementLab;

public partial class MovementLabController : SubViewport
{
    private const int MaxStepsPerFrame = 8;
    private const int MaxUnits = 20000;
    private static readonly double[] Speeds = { .5, 1, 2, 4 };
    private LabUnits simulation;
    private LabRenderer renderer;
    private Camera3D camera;
    private Button pauseButton, startButton;
    private Label performance, selection;
    private OptionButton scenario, movement, speed;
    private SpinBox total, seed;
    private SpinBox[,] mixture;
    private CheckBox combat, separate;
    private Button captureButton;
    private LabCapture capture;
    private Label captureStatus;
    private string separationCaptureSettings;
    private bool running, configurationChanged;
    private int selected = -1;
    private Vector3 focus;
    private double accumulator, sampleTime, sampleCpu;
    private long skipped;
    private int sampleTicks;

    public event Action ReturnRequested;

    // =========================================================
    public override void _Ready()
    {
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("#101821")
            }
        });
        renderer = new LabRenderer(this);
        camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Current = true, Far = 1500 };
        AddChild(camera);
        BuildControls();
        ResetSimulation();
    }

    // =========================================================
    private void BuildControls()
    {
        var layer = new CanvasLayer();
        AddChild(layer);
        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        layer.AddChild(root);
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        SciFiUI.ApplyTheme(root);

        var panel = new PanelContainer();
        root.AddChild(panel);
        panel.Position = new Vector2(12, 12);
        SciFiUI.AttachFrame(panel, SciFiFrameStyle.Panel, extendGlow: false);
        var margin = new MarginContainer();
        panel.AddChild(margin);
        foreach (string side in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride("margin_" + side, 10);
        var stack = new VBoxContainer();
        margin.AddChild(stack);
        stack.AddChild(new Label { Text = "Movement Lab" });
        var settings = new VBoxContainer();
        AddButton(stack, "Settings", () => settings.Visible = !settings.Visible);
        stack.AddChild(settings);

        scenario = new OptionButton();
        scenario.AddItem("Opposing infantry blocks");
        scenario.AddItem("Mixed wide front");
        scenario.AddItem("Dense mixed formations");
        scenario.Select(0);
        scenario.ItemSelected += index => ApplyPreset(index != 0);
        settings.AddChild(scenario);

        var movementRow = new HBoxContainer();
        settings.AddChild(movementRow);
        movementRow.AddChild(new Label { Text = "Movement" });
        movement = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        foreach (var strategy in LabMovement.Options) movement.AddItem(strategy.Name);
        movement.Select(0);
        movement.ItemSelected += _ => configurationChanged = true;
        movementRow.AddChild(movement);

        var counts = new OptionButton();
        foreach (int value in new[] { 100, 500, 1000, 2500, 5000 }) counts.AddItem($"{value:N0} units", value);
        counts.AddItem("Custom count", 0);
        counts.Select(2);
        settings.AddChild(counts);
        total = Number(settings, "Total units", 2, MaxUnits, 1000);
        counts.ItemSelected += index =>
        {
            int value = counts.GetItemId((int)index);
            if (value > 0) total.Value = value;
        };
        total.ValueChanged += value =>
        {
            int index = counts.GetItemIndex((int)value);
            counts.Select(index < 0 ? counts.ItemCount - 1 : index);
        };
        seed = Number(settings, "Seed", int.MinValue, int.MaxValue, 12345);
        combat = new CheckBox { Text = "Combat enabled" };
        combat.Toggled += _ => configurationChanged = true;
        settings.AddChild(combat);
        separate = new CheckBox { Text = "Physical separation" };
        separate.Toggled += _ => configurationChanged = true;
        settings.AddChild(separate);

        var weights = new GridContainer { Columns = 3 };
        settings.AddChild(weights);
        weights.AddChild(new Label { Text = "Spawn weights" });
        weights.AddChild(new Label { Text = "Blue" });
        weights.AddChild(new Label { Text = "Red" });
        mixture = new SpinBox[2, LabUnits.Catalogue.Length];
        for (int type = 0; type < LabUnits.Catalogue.Length; type++)
        {
            weights.AddChild(new Label { Text = LabUnits.Catalogue[type].Name });
            for (int faction = 0; faction < 2; faction++)
            {
                var weight = NewNumber(0, 100, type == 0 ? 100 : 0);
                weight.CustomMinimumSize = new Vector2(66, 0);
                mixture[faction, type] = weight;
                weights.AddChild(weight);
            }
        }

        var playback = new HBoxContainer();
        stack.AddChild(playback);
        startButton = AddButton(playback, "Start", StartSimulation);
        pauseButton = AddButton(playback, "Pause", () => SetRunning(false));
        AddButton(playback, "Reset", ResetSimulation);
        speed = new OptionButton();
        foreach (double value in Speeds) speed.AddItem($"{value:g}×");
        speed.Select(1);
        playback.AddChild(speed);
        speed.ItemSelected += _ => FinishCapture();
        captureButton = AddButton(stack, "Record · Shift+F6", ToggleCapture);
        captureStatus = new Label();
        stack.AddChild(captureStatus);
        stack.AddChild(new Label { Text = "Reset respawns with current settings.\nWASD / arrows · Wheel · Home · Click unit" });
        selection = new Label();
        stack.AddChild(selection);
        AddButton(stack, ReturnRequested == null ? "Exit Lab" : "Return to Editor", () =>
        {
            FinishCapture();
            if (ReturnRequested != null) ReturnRequested.Invoke();
            else GetTree().Quit();
        });

        performance = new Label { HorizontalAlignment = HorizontalAlignment.Right, MouseFilter = Control.MouseFilterEnum.Ignore };
        root.AddChild(performance);
        performance.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        performance.OffsetLeft = -245;
        performance.OffsetRight = -14;
        performance.OffsetTop = 12;
    }

    // =========================================================
    private SpinBox Number(VBoxContainer parent, string label, int min, int max, int value)
    {
        var row = new HBoxContainer();
        parent.AddChild(row);
        row.AddChild(new Label { Text = label, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        var number = NewNumber(min, max, value);
        number.CustomMinimumSize = new Vector2(116, 0);
        row.AddChild(number);
        return number;
    }

    private SpinBox NewNumber(int min, int max, int value)
    {
        var number = new SpinBox { MinValue = min, MaxValue = max, Value = value, Step = 1, Alignment = HorizontalAlignment.Right };
        number.ValueChanged += _ => configurationChanged = true;
        return number;
    }

    private static Button AddButton(Container parent, string title, Action action)
    {
        var button = UIButtonFactory.CreateSciFi(title, action, SciFiButtonStyle.Compact);
        button.CustomMinimumSize = new Vector2(0, 32);
        parent.AddChild(button);
        return button;
    }

    private void ApplyPreset(bool mixed)
    {
        int[] weights = mixed ? new[] { 35, 15, 30, 15, 5 } : new[] { 100, 0, 0, 0, 0 };
        for (int faction = 0; faction < 2; faction++)
            for (int type = 0; type < weights.Length; type++)
                mixture[faction, type].Value = weights[type];
        ResetSimulation();
    }

    // =========================================================
    private void ResetSimulation()
    {
        FinishCapture();
        var weights = new int[2, LabUnits.Catalogue.Length];
        for (int faction = 0; faction < 2; faction++)
            for (int type = 0; type < LabUnits.Catalogue.Length; type++)
                weights[faction, type] = (int)mixture[faction, type].Value;
        simulation = new LabUnits((int)total.Value, (int)seed.Value, weights, combat.ButtonPressed,
            scenario.Selected == 1, LabMovement.Options[movement.Selected], separate.ButtonPressed, scenario.Selected == 2);
        string Weights(int faction) => string.Join("/", Enumerable.Range(0, LabUnits.Catalogue.Length)
            .Select(type => weights[faction, type]));
        separationCaptureSettings = $"{scenario.GetItemText(scenario.Selected)} · seed {(int)seed.Value} · {simulation.Units.Length:N0} spawned\n" +
            $"{simulation.Movement.Name} · combat {(combat.ButtonPressed ? "on" : "off")} · " +
            $"Blue {Weights(0)} · Red {Weights(1)} (catalogue order)";
        configurationChanged = false;
        renderer.Reset(simulation);
        selected = -1;
        SetRunning(false);
        skipped = 0;
        sampleTime = sampleCpu = 0;
        sampleTicks = 0;
        FrameArena();
        RefreshReadouts(0, 0);
    }

    private void StartSimulation()
    {
        if (configurationChanged || simulation.Finished) ResetSimulation();
        SetRunning(true);
    }

    private void SetRunning(bool active)
    {
        if (!active && running) FinishCapture();
        running = active;
        accumulator = 0;
        startButton.Disabled = active;
        pauseButton.Disabled = !active;
    }

    // =========================================================
    public override void _Process(double delta)
    {
        PanCamera((float)delta);
        if (running)
        {
            double tickCpu = 0;
            accumulator += delta * Speeds[speed.Selected];
            int due = (int)(accumulator / LabUnits.StepSeconds);
            accumulator -= due * LabUnits.StepSeconds;
            int steps = Math.Min(due, MaxStepsPerFrame);
            skipped += due - steps;
            if (steps > 0)
            {
                long start = Stopwatch.GetTimestamp();
                int completed = 0;
                for (; completed < steps && !simulation.Finished; completed++) simulation.Step(capture);
                tickCpu = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                sampleCpu += tickCpu;
                sampleTicks += completed;
                renderer.Sync(simulation, selected);
            }
            capture?.Frame(delta, tickCpu);
            if (simulation.Finished) SetRunning(false);
        }

        sampleTime += delta;
        if (sampleTime < .3) return;
        RefreshReadouts(sampleTicks / sampleTime, sampleCpu / Math.Max(1, sampleTicks));
        sampleTime = sampleCpu = 0;
        sampleTicks = 0;
    }

    private void RefreshReadouts(double hz, double ms)
    {
        long triangles = GetRenderInfo(RenderInfoType.Visible, RenderInfo.PrimitivesInFrame);
        performance.Text = $"{Engine.GetFramesPerSecond()} FPS\nTris: {triangles:N0}\n" +
            $"{simulation.Alive:N0} active · {simulation.Ticks * LabUnits.StepSeconds:F1} s\n" +
            $"SIM60 · {hz:F0} steps/s · {ms:F2} ms/tick\n{skipped:N0} skipped";
        if (selected < 0)
        {
            selection.Text = "No unit selected";
            return;
        }
        ref readonly var unit = ref simulation.Units[selected];
        string faction = unit.Faction == 0 ? "Blue" : "Red";
        string state = unit.Health <= 0 ? "Defeated" : unit.Engagement.ToString();
        selection.Text = $"{faction} #{selected + 1} · {LabUnits.Catalogue[unit.Type].Name}\n{state} · {Mathf.Max(0, unit.Health):F0} HP";
    }

    // =========================================================
    private void FrameArena()
    {
        focus = Vector3.Zero;
        camera.Size = simulation.HalfExtent * 1.8f;
        PositionCamera();
    }

    private void PositionCamera()
    {
        camera.Position = focus + new Vector3(0, 600, 350);
        camera.LookAt(focus);
    }

    private void PanCamera(float delta)
    {
        if (GuiGetFocusOwner() is LineEdit) return;
        float x = Axis(Key.D, Key.Right) - Axis(Key.A, Key.Left);
        float z = Axis(Key.S, Key.Down) - Axis(Key.W, Key.Up);
        if (x == 0 && z == 0) return;
        focus += new Vector3(x, 0, z).Normalized() * camera.Size * .6f * delta;
        float extent = simulation.HalfExtent;
        focus.X = Mathf.Clamp(focus.X, -extent, extent);
        focus.Z = Mathf.Clamp(focus.Z, -extent, extent);
        PositionCamera();
    }

    private static int Axis(Key letter, Key arrow) =>
        Input.IsPhysicalKeyPressed(letter) || Input.IsPhysicalKeyPressed(arrow) ? 1 : 0;

    private void ToggleCapture()
    {
        if (capture != null)
        {
            FinishCapture();
            return;
        }
        if (!running && (configurationChanged || simulation.Finished)) ResetSimulation();
        capture = new LabCapture($"{separationCaptureSettings} · {Speeds[speed.Selected]:g}×", simulation, skipped);
        captureButton.Text = "Stop & copy · Shift+F6";
        captureStatus.Text = running ? "Recording" : "Recording armed. Press Start.";
    }

    private void FinishCapture()
    {
        if (capture == null) return;
        DisplayServer.ClipboardSet(capture.Report(simulation, skipped));
        capture = null;
        captureButton.Text = "Record · Shift+F6";
        captureStatus.Text = "Capture copied";
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is InputEventKey { PhysicalKeycode: Key.F6, ShiftPressed: true, Pressed: true, Echo: false })
        {
            ToggleCapture();
            SetInputAsHandled();
            return;
        }
        if (input is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.Home)
        {
            FrameArena();
            SetInputAsHandled();
        }
        if (input is not InputEventMouseButton mouse || !mouse.Pressed) return;
        switch (mouse.ButtonIndex)
        {
            case MouseButton.WheelUp:
            case MouseButton.WheelDown:
                camera.Size = Mathf.Clamp(camera.Size * (mouse.ButtonIndex == MouseButton.WheelUp ? .83f : 1.2f),
                    5, simulation.HalfExtent * 3);
                break;
            case MouseButton.Left:
                PickUnit(mouse.Position);
                break;
            default:
                return;
        }
        SetInputAsHandled();
    }

    private void PickUnit(Vector2 screen)
    {
        var origin = camera.ProjectRayOrigin(screen);
        var ray = camera.ProjectRayNormal(screen);
        var hit = origin - ray * ((origin.Y - .22f) / ray.Y);
        var point = new Vector2(hit.X, hit.Z);
        float nearest = float.PositiveInfinity;
        selected = -1;
        for (int id = 0; id < simulation.Units.Length; id++)
        {
            ref readonly var unit = ref simulation.Units[id];
            if (unit.Health <= 0) continue;
            float radius = LabUnits.Catalogue[unit.Type].Radius;
            float distance = point.DistanceSquaredTo(unit.Position);
            if (distance > radius * radius || distance >= nearest) continue;
            nearest = distance;
            selected = id;
        }
        renderer.Select(simulation, selected);
    }
}
