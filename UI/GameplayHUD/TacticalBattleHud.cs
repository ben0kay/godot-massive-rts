// Presents player battle telemetry and controls without owning the simulation.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal sealed partial class TacticalBattleHud : Control
{
    private sealed class FactionReadout
    {
        internal Label Count, Strength;
        internal readonly Label[] Overview = new Label[4];
        internal (int Count, long Strength, int Health, int Deaths) Previous = (-1, -1, -1, -1);
    }

    private static bool overviewExpanded = true;
    private readonly FactionReadout[] readouts = new FactionReadout[Factions.Count];
    private readonly List<byte> factions = new();
    private VBoxContainer command, scenario, controls, overview, mapDock, eventsDock;
    private HBoxContainer commandRow, objectiveDock;
    private GridContainer overviewGrid;
    private Label clock, objectiveText, arrivals, eventEmpty;
    private const double EventLifetime = 8;
    private readonly Label[] eventRows = new Label[4];
    private readonly (double Time, byte Faction, string Unit, int Rank)[] promotions = new (double, byte, string, int)[4];
    private int eventCount, nextEvent;
    private bool eventsChanged;
    private Button pauseButton, speedButton, overviewToggle, withdrawButton;
    private ProgressBar objectiveBar;
    private UnitState units;
    private AirSquadron air;
    private StructureHealth objective;
    private TacticalMinimap minimap;
    private TacticalSelectionDock selectionDock;
    private Control selectionCommandBar;

    internal TacticalSelectionDock AddSelectionDock(Control commandBar)
    {
        selectionCommandBar = commandBar;
        selectionDock = new TacticalSelectionDock();
        selectionDock.MinimumSizeChanged += () => Callable.From(Arrange).CallDeferred();
        AddChild(selectionDock);
        return selectionDock;
    }

    internal void RemoveSelectionDock()
    {
        selectionDock?.QueueFree();
        selectionDock = null;
        selectionCommandBar = null;
    }
    private Label fpsCounter, triangleCounter;
    private StrengthStrip strengthStrip;
    private IsometricCamera battleCamera;
    private HSlider cameraYaw, cameraTilt, darknessSlider;
    private Label darknessValue;
    internal event Action<float> DarknessChanged;

    internal void SetDarkness(float percent)
    {
        darknessSlider.SetValueNoSignal(percent);
        darknessValue.Text = $"{percent:0}%";
    }
    private Label cameraYawValue, cameraTiltValue;
    private Button cameraView;
    private int previousSecond = -1, page;
    private float previousObjective = -1f;
    private bool protect, cinematic;

    internal void Build(string mode, string level, string goal, Action pause, Action speed, Action withdraw,
        IsometricCamera view)
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        scenario = Dock();
        var info = TacticalHudStyle.Panel(scenario, TacticalHudStyle.Silver);
        info.AddChild(TacticalHudStyle.Label(mode, 13, TacticalHudStyle.Text));
        info.AddChild(TacticalHudStyle.Label(level, 14, TacticalHudStyle.Text));
        info.AddChild(TacticalHudStyle.Label(goal, 12, TacticalHudStyle.Silver));
        arrivals = TacticalHudStyle.Label("", 12, TacticalHudStyle.Silver);
        info.AddChild(arrivals);

        command = Dock();
        command.AddThemeConstantOverride("separation", 4);
        strengthStrip = new StrengthStrip();
        command.AddChild(strengthStrip);
        commandRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
        command.AddChild(commandRow);
        objectiveDock = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
        command.AddChild(objectiveDock);
        var objectivePanel = TacticalHudStyle.Panel(objectiveDock, TacticalHudStyle.Silver);
        objectiveText = TacticalHudStyle.Label("", 13, TacticalHudStyle.Text);
        objectivePanel.AddChild(objectiveText);
        objectiveBar = new ProgressBar { ShowPercentage = false, MaxValue = 1, MouseFilter = MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(258, 4) };
        objectivePanel.AddChild(objectiveBar);

        controls = Dock();
        var controlRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        controls.AddChild(controlRow);
        fpsCounter = TacticalHudStyle.Label($"{Engine.GetFramesPerSecond()} FPS", 12, TacticalHudStyle.Silver, HorizontalAlignment.Right);
        fpsCounter.CustomMinimumSize = new Vector2(58, 0);
        var telemetry = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        telemetry.AddThemeConstantOverride("separation", 0);
        telemetry.AddChild(fpsCounter);
        triangleCounter = TacticalHudStyle.Label("Tris: —", 12, TacticalHudStyle.Silver, HorizontalAlignment.Right);
        triangleCounter.CustomMinimumSize = new Vector2(132, 0);
        triangleCounter.ClipText = true;
        telemetry.AddChild(triangleCounter);
        controlRow.AddChild(telemetry);
        pauseButton = TacticalHudStyle.Button("Ⅱ", "Pause or resume", pause);
        speedButton = TacticalHudStyle.Button("1×", "Cycle simulation speed", speed);
        controlRow.AddChild(pauseButton);
        controlRow.AddChild(speedButton);
        withdrawButton = TacticalHudStyle.Button("Withdraw", "End the current battle", withdraw);
        controlRow.AddChild(withdrawButton);

        eventsDock = Dock();
        var eventsPanel = TacticalHudStyle.Panel(eventsDock, TacticalHudStyle.Silver);
        eventsPanel.CustomMinimumSize = new Vector2(292, 0);
        eventsPanel.AddChild(TacticalHudStyle.Label("BATTLEFIELD EVENTS", 11, TacticalHudStyle.Silver));
        eventEmpty = TacticalHudStyle.Label("No recent events", 12, TacticalHudStyle.Silver);
        eventsPanel.AddChild(eventEmpty);
        for (int i = 0; i < eventRows.Length; i++)
        {
            var row = TacticalHudStyle.Label("", 12, TacticalHudStyle.Text);
            row.ClipText = true;
            row.Hide();
            eventsPanel.AddChild(row);
            eventRows[i] = row;
        }

        overview = Dock();
        var sheet = TacticalHudStyle.Panel(overview, TacticalHudStyle.Silver);
        overviewToggle = TacticalHudStyle.Button("", "Toggle battle overview", () =>
        {
            overviewExpanded = !overviewExpanded;
            RefreshOverview();
        });
        sheet.AddChild(overviewToggle);
        overviewGrid = new GridContainer { MouseFilter = MouseFilterEnum.Ignore };
        overviewGrid.AddThemeConstantOverride("h_separation", 12);
        sheet.AddChild(overviewGrid);
        RefreshOverview();

        mapDock = Dock();
        mapDock.AddThemeConstantOverride("separation", 4);
        battleCamera = view;
        BuildCameraControls();
        minimap = new TacticalMinimap();
        mapDock.AddChild(minimap);
        Resized += Arrange;
        Reset();
    }

    internal TacticalMinimap Minimap => minimap;

    // =========================================================
    // Reuse the actual battle camera; no duplicate camera, frame polling or input capture.
    private void BuildCameraControls()
    {
        var panel = TacticalHudStyle.Panel(mapDock, TacticalHudStyle.Silver);
        var heading = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        panel.AddChild(heading);
        var title = TacticalHudStyle.Label("CAMERA", 11, TacticalHudStyle.Silver);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        heading.AddChild(title);
        cameraView = TacticalHudStyle.Button("TOP", "Switch between top-down and angled isometric view", () =>
        {
            battleCamera.TopDown = !battleCamera.TopDown;
            RefreshCameraControls();
        });
        heading.AddChild(cameraView);

        (cameraYaw, cameraYawValue) = AddCameraSlider(panel, "Yaw", 0, 360, 1,
            "Rotate the camera around the battlefield · Shift + arrows/WASD pans 3× faster.");
        (cameraTilt, cameraTiltValue) = AddCameraSlider(panel, "Tilt", 15, 85, .1,
            "Adjust the isometric viewing angle · Shift + arrows/WASD pans 3× faster.");
        cameraYaw.ValueChanged += degrees =>
        {
            battleCamera.SetYawDegrees((float)degrees);
            cameraYawValue.Text = $"{degrees:0}°";
        };
        cameraTilt.ValueChanged += degrees =>
        {
            battleCamera.SetTiltDegrees((float)degrees);
            cameraTiltValue.Text = $"{degrees:0.#}°";
        };
        (darknessSlider, darknessValue) = AddCameraSlider(panel, "Darkness", 0, 100, 1,
            "Adjust battlefield lighting for this attempt");
        darknessSlider.ValueChanged += percent =>
        {
            darknessValue.Text = $"{percent:0}%";
            DarknessChanged?.Invoke((float)percent);
        };
        RefreshCameraControls();
    }

    private static (HSlider Slider, Label Value) AddCameraSlider(Container parent, string name,
        double minimum, double maximum, double step, string tooltip)
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 5);
        parent.AddChild(row);
        var label = TacticalHudStyle.Label(name, 12, TacticalHudStyle.Silver);
        label.CustomMinimumSize = new Vector2(27, 0);
        row.AddChild(label);
        var slider = new HSlider
        {
            MinValue = minimum, MaxValue = maximum, Step = step,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(78, 0),
            FocusMode = FocusModeEnum.None, Scrollable = false,
            TooltipText = tooltip
        };
        row.AddChild(slider);
        var value = TacticalHudStyle.Label("", 12, TacticalHudStyle.Text, HorizontalAlignment.Right);
        value.CustomMinimumSize = new Vector2(40, 0);
        row.AddChild(value);
        return (slider, value);
    }

    // =========================================================
    // Sync from the authored opening camera when the battle begins, and on mode changes.
    private void RefreshCameraControls()
    {
        cameraYaw.SetValueNoSignal(battleCamera.YawDegrees);
        cameraYawValue.Text = $"{battleCamera.YawDegrees:0}°";
        cameraTilt.SetValueNoSignal(battleCamera.TiltDegrees);
        cameraTilt.Editable = !battleCamera.TopDown;
        cameraTiltValue.Text = battleCamera.TopDown ? "90°" : $"{battleCamera.TiltDegrees:0.#}°";
        cameraView.Text = battleCamera.TopDown ? "ISO" : "TOP";
        cameraView.TooltipText = battleCamera.TopDown ? "Switch to isometric view" : "Switch to top-down view";
    }

    private VBoxContainer Dock()
    {
        var dock = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        dock.MinimumSizeChanged += () => Callable.From(Arrange).CallDeferred();
        AddChild(dock);
        return dock;
    }

    // =========================================================
    private void Arrange()
    {
        if (mapDock == null) return;
        foreach (var dock in new[] { command, scenario, controls, overview, mapDock, eventsDock }) dock.ResetSize();
        const float margin = 12;
        scenario.Position = new Vector2(margin, margin);
        controls.Position = new Vector2(Size.X - controls.Size.X - margin, margin);
        float top = margin;
        if (Size.X * .5f - command.Size.X * .5f < scenario.Size.X + 2 * margin ||
            Size.X * .5f + command.Size.X * .5f > controls.Position.X - margin)
            top += Mathf.Max(scenario.Size.Y, controls.Size.Y) + margin;
        command.Position = new Vector2((Size.X - command.Size.X) * .5f, top);
        overview.Position = new Vector2(margin, Size.Y - overview.Size.Y - margin);
        // Stack the event feed directly above the overview. Both docks already
        // request a deferred Arrange when their minimum size changes.
        eventsDock.Position = new Vector2(margin, overview.Position.Y - eventsDock.Size.Y - 8f);
        mapDock.Position = Size - mapDock.Size - Vector2.One * margin;
        ArrangeSelectionDock();
    }

    internal void ArrangeSelectionDock()
    {
        if (selectionDock?.Visible != true || mapDock == null) return;
        selectionDock.ResetSize();
        float left = mapDock.Position.X - selectionDock.Size.X - 8;
        float bottom = Size.Y - 12;
        if (selectionCommandBar.Visible && left < selectionCommandBar.Position.X + selectionCommandBar.Size.X + 8)
            bottom = selectionCommandBar.Position.Y - 8;
        selectionDock.Position = new Vector2(Mathf.Max(8, left), bottom - selectionDock.Size.Y);
    }

    private void RefreshOverview()
    {
        overviewGrid.Visible = overviewExpanded;
        overviewToggle.Text = overviewExpanded ? "▥  BATTLE OVERVIEW  ▴" : "▥  BATTLE OVERVIEW  ▾";
        overview.ResetSize();
    }

    internal void Begin(UnitState source, AirSquadron aircraft, StructureHealth citadel, bool defend, bool[] expected)
    {
        units = source;
        air = aircraft;
        objective = citadel;
        protect = defend;
        RefreshCameraControls();
        factions.Clear();
        foreach (byte faction in Factions.DisplayOrder)
            if (expected[faction] || Factions.ShowWhenEmpty(faction) || source.FactionAlive[faction] > 0 || (air?.Alive(faction) ?? 0) > 0)
                factions.Add(faction);
        page = 0;
        BuildFactionReadouts();
        objectiveDock.Visible = citadel != null;
        if (citadel != null)
        {
            Color color = Factions.Color(citadel.Faction);
            objectiveBar.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = color });
            objectiveText.AddThemeColorOverride("font_color", color);
        }
        Visible = !cinematic;
        Refresh();
        Arrange();
    }

    private static void ClearChildren(Container parent)
    {
        foreach (Node child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }

    private void BuildFactionReadouts()
    {
        ClearChildren(commandRow);
        ClearChildren(overviewGrid);
        Array.Clear(readouts);
        const int perPage = 4;
        int first = page * perPage, count = Math.Min(perPage, factions.Count - first);
        overviewGrid.Columns = count + 1;
        overviewGrid.AddChild(TacticalHudStyle.Label("", 12, TacticalHudStyle.Silver));
        for (int i = 0; i <= count; i++)
        {
            if (i == (count + 1) / 2)
            {
                var center = TacticalHudStyle.Panel(commandRow, TacticalHudStyle.Silver);
                center.GetParent<Control>().SizeFlagsVertical = SizeFlags.ShrinkBegin;
                clock = TacticalHudStyle.Label("", 24, TacticalHudStyle.Text, HorizontalAlignment.Center);
                clock.ClipText = true;
                clock.CustomMinimumSize = new Vector2(116, 0);
                center.AddChild(clock);
                if (factions.Count > perPage)
                    center.AddChild(TacticalHudStyle.Button($"Factions {page + 1}/{(factions.Count + perPage - 1) / perPage}",
                        "Next faction page", () =>
                        {
                            page = (page + 1) % ((factions.Count + perPage - 1) / perPage);
                            BuildFactionReadouts();
                            Refresh();
                        }));
                previousSecond = -1;
            }
            if (i == count) break;
            byte faction = factions[first + i];
            Color accent = Factions.Color(faction);
            var side = TacticalHudStyle.Panel(commandRow, accent);
            // Fixed inner width; text changes never change the faction panel's minimum width.
            side.CustomMinimumSize = new Vector2(150, 0);
            Label Centered(string text, int size, Color color)
            {
                var label = TacticalHudStyle.Label(text, size, color, HorizontalAlignment.Center);
                label.ClipText = true;
                return label;
            }
            side.AddChild(Centered($"◆  {Factions.Name(faction).ToUpperInvariant()}", 11, accent));
            var countLabel = Centered("", 24, accent);
            var strengthLabel = Centered("", 12, accent);
            side.AddChild(countLabel);
            side.AddChild(Centered("UNITS REMAINING", 10, TacticalHudStyle.Silver));
            side.AddChild(strengthLabel);
            readouts[faction] = new FactionReadout { Count = countLabel, Strength = strengthLabel };
            overviewGrid.AddChild(TacticalHudStyle.Label(Factions.Name(faction), 12, accent));
        }
        string[] names = { "◆  Units", "▥  Strength", "+  Army health", "×  Casualties" };
        for (int row = 0; row < names.Length; row++)
        {
            overviewGrid.AddChild(TacticalHudStyle.Label(names[row], 12, TacticalHudStyle.Text));
            for (int i = 0; i < count; i++)
            {
                byte faction = factions[first + i];
                var cell = TacticalHudStyle.Label("", 12, Factions.Color(faction), HorizontalAlignment.Right);
                readouts[faction].Overview[row] = cell;
                overviewGrid.AddChild(cell);
            }
        }
        commandRow.ResetSize();
        command.ResetSize();
        overview.ResetSize();
        SetClock(elapsed);
    }

    // =========================================================
    internal void RecordPromotion(double time, byte faction, string unit, int rank)
    {
        promotions[nextEvent] = (time, faction, unit, rank);
        nextEvent = (nextEvent + 1) % promotions.Length;
        eventCount = Math.Min(eventCount + 1, promotions.Length);
        eventsChanged = true;
    }

    private void RefreshBattleEvents(double seconds)
    {
        if (eventCount == 0) return;
        int visibleCount = eventCount;
        for (int i = 0; i < eventCount; i++)
        {
            var entry = promotions[(nextEvent + promotions.Length - 1 - i) % promotions.Length];
            double remaining = EventLifetime - (seconds - entry.Time);
            if (remaining <= 0)
            {
                visibleCount = i;
                break;
            }
            var row = eventRows[i];
            if (eventsChanged)
            {
                int time = (int)entry.Time;
                row.Text = $"{time / 60:00}:{time % 60:00}   ☆  {Factions.Name(entry.Faction)} {entry.Unit} → Rank {entry.Rank}";
                row.AddThemeColorOverride("font_color", Factions.Color(entry.Faction).Lightened(.35f));
                row.Show();
            }
            row.Modulate = new Color(1f, 1f, 1f, (float)Math.Min(1d, remaining / 2));
        }
        if (visibleCount != eventCount)
            for (int i = visibleCount; i < eventCount; i++) eventRows[i].Hide();
        eventCount = visibleCount;
        eventEmpty.Visible = eventCount == 0;
        eventsChanged = false;
    }

    private double elapsed;

    internal void SetClock(double seconds)
    {
        elapsed = seconds;
        RefreshBattleEvents(seconds);
        int whole = (int)seconds;
        if (clock == null || whole == previousSecond) return;
        previousSecond = whole;
        clock.Text = whole >= 3600 ? $"{whole / 3600}:{whole / 60 % 60:00}:{whole % 60:00}" :
            $"{whole / 60:00}:{whole % 60:00}";
    }

    internal void SetControls(bool paused, float speed, bool ended)
    {
        pauseButton.Text = paused ? "▶" : "Ⅱ";
        pauseButton.Disabled = speedButton.Disabled = withdrawButton.Disabled = ended;
        speedButton.Text = $"{speed:0.##}×";
    }

    internal void SetArrivals(string value)
    {
        TacticalHudStyle.Set(arrivals, value);
        arrivals.Visible = value.Length > 0;
    }

    internal void Refresh()
    {
        if (units == null || cinematic) return;
        TacticalHudStyle.Set(fpsCounter, $"{Engine.GetFramesPerSecond()} FPS");
        // The visible pass reports rendered primitives, without traversing scene meshes.
        var primitives = GetViewport().GetRenderInfo(Viewport.RenderInfoType.Visible, Viewport.RenderInfo.PrimitivesInFrame);
        TacticalHudStyle.Set(triangleCounter, $"Tris: {primitives:N0}");
        strengthStrip.Refresh(units, air);
        foreach (byte faction in factions)
        {
            var readout = readouts[faction];
            if (readout == null) continue;
            var ground = units.ArmyStatistics[faction];
            var airborne = air?.ArmyStatistics(faction) ?? default;
            double maximum = ground.DeployedMaxHealth + airborne.DeployedMaxHealth;
            int health = maximum > 0 ? Mathf.RoundToInt((float)Math.Clamp((ground.Health + airborne.Health) * 100d / maximum, 0d, 100d)) : 0;
            var next = (Count: units.FactionAlive[faction] + (air?.Alive(faction) ?? 0),
                Strength: ground.Strength + airborne.Strength, Health: health,
                Deaths: ground.Casualties + airborne.Casualties);
            var previous = readout.Previous;
            if (next.Count != previous.Count) readout.Count.Text = readout.Overview[0].Text = $"{next.Count:N0}";
            if (next.Strength != previous.Strength)
            {
                readout.Overview[1].Text = $"{next.Strength:N0}";
                readout.Strength.Text = next.Strength >= 1000 ? $"STRENGTH {next.Strength / 1000d:0.#}K" : $"STRENGTH {next.Strength}";
            }
            if (next.Health != previous.Health) readout.Overview[2].Text = $"{next.Health}%";
            if (next.Deaths != previous.Deaths) readout.Overview[3].Text = $"{next.Deaths:N0}";
            readout.Previous = next;
        }
        if (objective != null && objective.Health != previousObjective)
        {
            previousObjective = objective.Health;
            float fraction = objective.Health / objective.MaxHealth;
            objectiveBar.Value = fraction;
            objectiveText.Text = $"▥  {(protect ? "PROTECT CITADEL" : "ENEMY CITADEL")}   {fraction:P0}   {Mathf.CeilToInt(objective.Health):N0}/{objective.MaxHealth:N0} HP";
        }
    }

    // =========================================================
    // Compact strength strip. Like the benchmark balance HUD, animate only while
    // faction shares change; use cached totals, including factions on other pages.
    private sealed partial class StrengthStrip : Control
    {
        private readonly float[] shares = new float[Factions.Count];
        private readonly float[] targets = new float[Factions.Count];
        private readonly long[] ratings = new long[Factions.Count];
        private readonly Color[] colors = new Color[Factions.Count];
        private static readonly Color Backing = new("0b1520"), Border = new("54758b");
        private bool initialized;

        internal StrengthStrip()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            CustomMinimumSize = new Vector2(0, 11);
            SizeFlagsHorizontal = SizeFlags.ExpandFill;
            foreach (byte faction in Factions.DisplayOrder) colors[faction] = Factions.Color(faction);
            Resized += QueueRedraw;
            VisibilityChanged += () => { if (!IsVisibleInTree()) SetProcess(false); };
            SetProcess(false);
        }

        internal void Reset()
        {
            Array.Clear(shares);
            Array.Clear(targets);
            Array.Clear(ratings);
            initialized = false;
            SetProcess(false);
            QueueRedraw();
        }

        internal void Refresh(UnitState units, AirSquadron air)
        {
            long total = 0;
            foreach (byte faction in Factions.DisplayOrder)
            {
                ratings[faction] = Math.Max(0L, units.ArmyStatistics[faction].Strength +
                    (air?.ArmyStatistics(faction).Strength ?? 0L));
                total += ratings[faction];
            }
            bool moving = false;
            foreach (byte faction in Factions.DisplayOrder)
            {
                targets[faction] = total > 0 ? (float)((double)ratings[faction] / total) : 0f;
                moving |= shares[faction] != targets[faction];
            }
            if (!initialized)
            {
                targets.CopyTo(shares, 0);
                initialized = true;
                QueueRedraw();
                return;
            }
            SetProcess(moving && IsVisibleInTree());
        }

        public override void _Process(double delta)
        {
            float blend = 1f - Mathf.Exp(-9f * Mathf.Min((float)delta, .25f));
            bool moving = false;
            foreach (byte faction in Factions.DisplayOrder)
            {
                float next = Mathf.Lerp(shares[faction], targets[faction], blend);
                shares[faction] = Mathf.Abs(next - targets[faction]) < .0005f ? targets[faction] : next;
                moving |= shares[faction] != targets[faction];
            }
            QueueRedraw();
            if (!moving) SetProcess(false);
        }

        public override void _Draw()
        {
            if (Size.X <= 2 || Size.Y <= 2) return;
            var bounds = new Rect2(Vector2.Zero, Size);
            DrawRect(bounds, Backing);
            float x = 1, width = Size.X - 2, height = Size.Y - 2;
            foreach (byte faction in Factions.DisplayOrder)
            {
                float segment = Mathf.Min(width * shares[faction], Size.X - 1 - x);
                if (segment <= 0) continue;
                Color color = colors[faction];
                DrawRect(new Rect2(x, 1, segment, height), color.Darkened(.22f));
                DrawRect(new Rect2(x, 1, segment, 2), color.Lightened(.18f));
                if (x > 1) DrawRect(new Rect2(x, 1, Mathf.Min(1, segment), height), Backing);
                x += segment;
            }
            DrawRect(bounds, Border, false, 1);
            float center = Mathf.Floor(Size.X * .5f);
            DrawLine(new Vector2(center, 1), new Vector2(center, 4), new Color(Colors.White, .65f));
        }
    }

    internal void ToggleCinematic()
    {
        cinematic = !cinematic;
        Visible = units != null && !cinematic;
        if (Visible) Refresh();
    }

    internal void Reset()
    {
        Hide();
        units = null;
        air = null;
        objective = null;
        previousObjective = -1f;
        eventCount = nextEvent = 0;
        eventsChanged = false;
        foreach (var row in eventRows) row.Hide();
        eventEmpty.Show();
        SetClock(0);
        SetArrivals("");
        strengthStrip.Reset();
        minimap.Reset();
    }
}
