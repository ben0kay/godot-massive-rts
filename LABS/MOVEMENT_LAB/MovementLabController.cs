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
    private CheckBox combat;
    private Button captureButton;
    private LabCapture capture;
    private Label captureStatus;
    private LabRun activeRun;
    private long stopAtTick = long.MaxValue;
    private Label effective;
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
        ApplyBenchmarkDefaults();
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
        var settingsScroll = new ScrollContainer { CustomMinimumSize = new Vector2(320, 244),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        AddButton(stack, "Settings", () => settingsScroll.Visible = !settingsScroll.Visible);
        stack.AddChild(settingsScroll);
        var settings = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        settingsScroll.AddChild(settings);

        scenario = new OptionButton();
        foreach (var name in LabScenarios.Names) scenario.AddItem(name);
        scenario.Select(0);
        scenario.ItemSelected += index => ApplyPreset((LabScenario)index);
        settings.AddChild(scenario);

        movement = Choose(settings, "Engagement", LabAlgorithms.Engagement.Select(x => x.Name).ToArray());
        BuildAlgorithms(settings);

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
        var weights = new GridContainer { Columns = 3 };
        settings.AddChild(weights);
        weights.AddChild(new Label { Text = "Spawn weights" });
        weights.AddChild(new Label { Text = "Blue" });
        weights.AddChild(new Label { Text = "Red" });
        mixture = new SpinBox[2, LabUnits.Defaults.Length];
        for (int type = 0; type < LabUnits.Defaults.Length; type++)
        {
            weights.AddChild(new Label { Text = LabUnits.Defaults[type].Name });
            for (int faction = 0; faction < 2; faction++)
            {
                var weight = NewNumber(0, 100, type == 0 ? 100 : 0);
                weight.CustomMinimumSize = new Vector2(66, 0);
                mixture[faction, type] = weight;
                weights.AddChild(weight);
            }
        }

        BuildExperimentTools(settings);

        var playback = new HBoxContainer();
        stack.AddChild(playback);
        startButton = AddButton(playback, "Start", StartSimulation);
        pauseButton = AddButton(playback, "Pause", () => SetRunning(false));
        AddButton(playback, "Reset", () => ResetSimulation());
        speed = new OptionButton();
        foreach (double value in Speeds) speed.AddItem($"{value:g}×");
        speed.Select(1);
        playback.AddChild(speed);
        var stepping = new HBoxContainer();
        stack.AddChild(stepping);
        AddButton(stepping, "+1 tick", () => Advance(1));
        AddButton(stepping, "+10 ticks", () => Advance(10));
        AddButton(stepping, "Timed run", StartTimed);
        effective = new Label();
        stack.AddChild(effective);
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

    private bool ResetSimulation()
    {
        FinishCapture();
        SetRunning(false);
        stopAtTick = long.MaxValue;
        var run = ReadRun();
        try
        {
            simulation = new LabUnits(run, run.BuildCatalogue());
        }
        catch (InvalidOperationException error)
        {
            captureStatus.Text = error.Message;
            return false;
        }
        activeRun = run;
        configurationChanged = false;
        renderer.Reset(simulation);
        selected = -1;
        skipped = 0;
        sampleTime = sampleCpu = 0;
        sampleTicks = 0;
        FrameArena();
        RefreshReadouts(0, 0);
        return true;
    }

    private void StartSimulation()
    {
        if (benchmark != null) return;
        if ((configurationChanged || simulation == null || simulation.Finished) && !ResetSimulation()) return;
        SetRunning(true);
    }

    private void Advance(int ticks)
    {
        if (running || benchmark != null) return;
        if ((configurationChanged || simulation == null || simulation.Finished) && !ResetSimulation()) return;
        FinishCapture();
        for (int i = 0; i < ticks && !simulation.Finished; i++) simulation.Step();
        renderer.Sync(simulation, selected, debugEnabled.ButtonPressed, debugOverlay.Selected);
        RefreshReadouts(0, 0);
        if (simulation.Finished) FinishCapture();
    }

    private void StartTimed()
    {
        if (benchmark != null || !ResetSimulation()) return;
        stopAtTick = activeRun.RunTicks;
        ToggleCapture();
        SetRunning(true);
    }

    private void SetRunning(bool active)
    {
        if (!active && running) FinishCapture();
        if (active && !running) capture?.StartRendered();
        running = active;
        accumulator = 0;
        startButton.Disabled = active;
        pauseButton.Disabled = !active;
    }

    // =========================================================
    public override void _Process(double delta)
    {
        if (simulation == null) return;
        PanCamera((float)delta);
        if (benchmark != null) { PumpBenchmark(); return; }
        if (running)
        {
            double renderMs = 0;
            accumulator += delta * Speeds[speed.Selected];
            int due = (int)(accumulator / LabUnits.StepSeconds);
            accumulator -= due * LabUnits.StepSeconds;
            int scheduled = (int)Math.Min(due, stopAtTick - simulation.Ticks);
            int steps = Math.Min(scheduled, MaxStepsPerFrame);
            if (steps > 0)
            {
                var measured = LabCapture.RunTicks(simulation, steps, stopAtTick, stopOnFinish: true, capture: capture);
                if (!simulation.Finished && simulation.Ticks < stopAtTick) skipped += scheduled - steps;
                sampleCpu += measured.Ms;
                sampleTicks += measured.Ticks;
                long start = capture == null ? 0 : Stopwatch.GetTimestamp();
                renderer.Sync(simulation, selected, debugEnabled.ButtonPressed, debugOverlay.Selected);
                if (capture != null) renderMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }
            capture?.RenderedFrame(renderMs);
            if (simulation.Finished || simulation.Ticks >= stopAtTick)
            {
                stopAtTick = long.MaxValue;
                SetRunning(false);
            }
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
        effective.Text = $"{simulation.Targeting.Id} · {simulation.Engagement.Id}\n" +
            $"{simulation.Movement.Id} · {simulation.Solver.Id}\n" +
            $"{simulation.Navigation.Id} · {simulation.Avoidance.Id} · {simulation.Terrain.Kind}" +
            (configurationChanged ? "\nSettings changed · Reset to apply" : "");
        if (selected < 0)
        {
            selection.Text = "No unit selected";
            return;
        }
        ref readonly var unit = ref simulation.Units[selected];
        string faction = unit.Faction == 0 ? "Blue" : "Red";
        string state = unit.Health <= 0 ? "Defeated" : unit.Engagement.ToString();
        selection.Text = $"{faction} #{selected + 1} · {simulation.Catalogue[unit.Type].Name}\n{state} · {Mathf.Max(0, unit.Health):F0} HP\n" +
            $"Idle {unit.StationaryDuration:F1}s · obstructed {unit.ObstructedDuration:F1}s · stuck {unit.StuckDuration:F1}s";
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
        float height = Math.Max(60, simulation.HalfExtent * 1.7f);
        camera.Far = height * 3 + 60;
        camera.Position = focus + new Vector3(0, height, height * .58f);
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
        if (benchmark != null) return;
        if (!running && (configurationChanged || simulation == null || simulation.Finished) && !ResetSimulation()) return;
        capture = new LabCapture(Describe(activeRun, simulation) + $" · {Speeds[speed.Selected]:g}×",
            simulation, skipped, activeRun.Profile, overlapQuality: activeRun.OverlapQuality);
        if (running) capture.StartRendered();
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
        if (simulation == null) return;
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

        float nearest = float.PositiveInfinity;
        selected = -1;
        for (int id = 0; id < simulation.Units.Length; id++)
        {
            ref readonly var unit = ref simulation.Units[id];
            if (unit.Health <= 0) continue;
            float radius = simulation.Catalogue[unit.Type].Radius;
            float height = simulation.Terrain.Height(unit.Position) + .22f;
            var hit = origin - ray * ((origin.Y - height) / ray.Y);
            float distance = new Vector2(hit.X, hit.Z).DistanceSquaredTo(unit.Position);
            if (distance > radius * radius || distance >= nearest) continue;
            nearest = distance;
            selected = id;
        }
        renderer.Select(simulation, selected, debugEnabled.ButtonPressed, debugOverlay.Selected);
    }
}
