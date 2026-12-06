// Owns the robot-only deployment, controls, render batch and timed capture.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Godot;
using static MassiveRts.RobotBattle;

namespace MassiveRts;

internal partial class RobotSession : Node3D
{
    internal delegate bool GroundPick(Vector2 screen, out Vector3 position);
    private const int MaxRobots = 10000, MaxStepsPerFrame = 8, CaptureTicks = 600;
    private static readonly Color[] TeamColors = { new(.30f, .65f, 1f), new(1f, .32f, .23f) };

    private List<Placement> layout;
    private CheckButton master, erase;
    private CheckButton[] switches;
    private OptionButton team, navigation, resolution, overlayTeam;
    private CheckButton showFlow;
    private RobotFlowOverlay flowOverlay;
    private SpinBox brushRadius, brushCount;
    private Label summary;
    private Button copy;
    private MultiMeshInstance3D batch;
    private float[] instanceBuffer;
    private RobotBattle battle;
    private CommandSandbox map;
    private Func<IEnumerable<ObstacleRectangle>> staticObstacles;
    private Func<bool> canPaint;
    private Func<uint> seed;
    private GroundPick pick;
    private Vector2? lastStamp;
    private bool canFight;
    private double accumulator, hudElapsed, updateHz;
    private int hudTicks;
    private uint battleSeed;
    private long dropped, captureDropped, captureStart;
    private Counts captureBase;
    private int captureBlue, captureRed;
    private string captured;

    internal void Install(VBoxContainer parent, bool test, GroundPick picker, Func<bool> deployment,
        Func<uint> currentSeed, Func<IEnumerable<ObstacleRectangle>> geometry = null)
    {
        canFight = test;
        pick = picker;
        canPaint = deployment;
        seed = currentSeed;
        staticObstacles = geometry;
        SetProcess(false);
        var section = BenchmarkPanel.Section(parent, "Debug Robots", false, out _, compact: true);
        master = Toggle(section, "Enable Debug Robots", false);
        master.Toggled += enabled =>
        {
            if (enabled) { layout ??= new List<Placement>(); Render(); }
            else Stop(releaseBatch: true);
            UpdateSummary();
        };
        team = new OptionButton();
        team.AddItem("Blue robots");
        team.AddItem("Red robots");
        team.Select(test ? 0 : 1);
        section.AddChild(team);
        erase = Toggle(section, "Erase selected faction", false);
        brushCount = Number(section, "Robots per stamp", 1, 512, 32);
        brushRadius = Number(section, "Brush radius", 1, 96, 12);
        section.AddChild(new Label
        {
            Text = "Alt + left click or drag to paint. Robot layout is temporary.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        var presets = new OptionButton();
        foreach (string item in new[] { "Melee battle", "Movement only", "Collision only", "Stationary separation" })
            presets.AddItem(item);
        presets.Select(0);
        section.AddChild(presets);
        switches = new[]
        {
            Toggle(section, "Movement", true), Toggle(section, "Auto Target", true),
            Toggle(section, "Combat", true), Toggle(section, "Robot Separation", true),
            Toggle(section, "Terrain Collision", true), Toggle(section, "Slope Restrictions", true)
        };
        navigation = AddChoices(section, 0, "Direct — Original", "Flow Field — Experimental");
        resolution = AddChoices(section, 1, "0.5 world units", "1.0 world units", "2.0 world units");
        resolution.TooltipText = "Flow field grid resolution";
        navigation.ItemSelected += index => resolution.Disabled = index == 0;
        resolution.Disabled = true;
        section.AddChild(new Label { Text = "Rules and navigation apply at Fight or Reset." });
        presets.ItemSelected += index => SetRules(index switch
        {
            1 => new Rules(true, true, false, false, true, true),
            2 => new Rules(true, true, false, true, true, true),
            3 => new Rules(false, false, false, true, true, true),
            _ => Rules.Default
        });
        AddButton(section, "Clear robots", () =>
        {
            layout?.Clear();
            Stop();
            RefreshPreview();
        });
        if (test)
        {
            AddButton(section, "Fight / Reset robots", Fight);
            AddButton(section, "Return robots to deployment", () => { Stop(); RefreshPreview(); });
            AddButton(section, "Capture next 10 simulation seconds", StartCapture);
            copy = AddButton(section, "Copy robot capture", () => DisplayServer.ClipboardSet(captured ?? ""));
            copy.Disabled = true;
            showFlow = Toggle(section, "Show Flow Field", false);
            showFlow.TooltipText = "Cyan: reachable · orange: blocked · purple: unreachable · white: next step";
            overlayTeam = AddChoices(section, 0, "Blue flow field", "Red flow field");
            showFlow.Toggled += _ => UpdateFlowOverlay();
            overlayTeam.ItemSelected += _ => UpdateFlowOverlay();
        }
        summary = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        section.AddChild(summary);
        UpdateSummary();
    }

    internal void SetMap(CommandSandbox value)
    {
        if (map == value) return;
        map = value;
        layout?.Clear();
        Stop(releaseBatch: true);
        UpdateSummary();
    }

    internal void CopyDeployment(RobotSession source)
    {
        if (source?.master?.ButtonPressed != true) return;
        layout = source.layout == null ? new List<Placement>() : new List<Placement>(source.layout);
        brushCount.Value = source.brushCount.Value;
        brushRadius.Value = source.brushRadius.Value;
        SetRules(source.RequestedRules());
        navigation.Select(source.navigation.Selected);
        resolution.Select(source.resolution.Selected);
        resolution.Disabled = navigation.Selected == 0;
        master.ButtonPressed = true;
    }

    internal bool HandlePaint(InputEvent input)
    {
        if (master?.ButtonPressed != true || battle != null || map == null || !canPaint()) return false;
        Vector2 screen;
        if (input is InputEventMouseButton { AltPressed: true, ButtonIndex: MouseButton.Left, Pressed: true } click)
        {
            lastStamp = null;
            screen = click.Position;
        }
        else if (input is InputEventMouseMotion { AltPressed: true } motion && (motion.ButtonMask & MouseButtonMask.Left) != 0)
            screen = motion.Position;
        else return false;
        if (!pick(screen, out var position)) return true;

        var center = new Vector2(position.X, position.Z);
        float radius = (float)brushRadius.Value;
        if (lastStamp is Vector2 previous && previous.DistanceSquaredTo(center) < radius * radius * .25f) return true;
        lastStamp = center;
        int faction = team.Selected;
        if (erase.ButtonPressed)
            layout.RemoveAll(mark => mark.Team == faction && mark.Position.DistanceSquaredTo(center) <= radius * radius);
        else
        {
            int limit = Mathf.Min((int)brushCount.Value, MaxRobots - layout.Count);
            float edge = map.MapSize * .5f - Radius;
            for (int i = 0; i < limit; i++)
            {
                float angle = i * 2.3999632f;
                Vector2 point = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) *
                    (radius * Mathf.Sqrt(i / (float)limit));
                if (Mathf.Abs(point.X) <= edge && Mathf.Abs(point.Y) <= edge)
                    layout.Add(new Placement(point, faction));
            }
        }
        RefreshPreview();
        return true;
    }

    private TerrainHeightField Terrain => map?.GetNodeOrNull<CommandTerrain>("Terrain")?.Field;

    private void Fight()
    {
        if (!canFight || master.ButtonPressed != true || map == null || layout.Count == 0) return;
        Stop();
        captured = null;
        copy.Disabled = true;
        try
        {
            Rules rules = RequestedRules();
            var field = BuildField(rules);
            float pitch = navigation.Selected == 0 ? 0f : resolution.Selected switch { 0 => .5f, 2 => 2f, _ => 1f };
            battle = new RobotBattle(layout, rules, Terrain, field, map.MapSize * .5f, pitch);
            if (battle.Count == 0)
            {
                Stop();
                RefreshPreview();
                summary.Text += "\nAll placements overlap blocked terrain or map edges.";
                return;
            }
            dropped = 0;
            hudTicks = 0;
            accumulator = hudElapsed = updateHz = 0;
            battleSeed = seed();
            Render();
            UpdateSummary();
            SetProcess(true);
        }
        catch (InvalidOperationException error)
        {
            RefreshPreview();
            summary.Text += "\n" + error.Message;
        }
    }

    private ObstacleField BuildField(Rules rules)
    {
        if (!rules.Terrain && !rules.Slopes) return null;
        float half = map.MapSize * .5f;
        var paint = map.GetNodeOrNull<WorldPaint>("WorldPaint");
        var trenches = map.GetNodeOrNull<CommandTerrain>("Terrain")?.TrenchBlockers ?? Array.Empty<ObstacleRectangle>();
        var bridges = paint?.BridgeAreas ?? Array.Empty<Rect2>();
        var rectangles = new List<ObstacleRectangle>();
        if (rules.Terrain && staticObstacles != null)
            foreach (var area in staticObstacles())
                if (area.Source != ObstacleSource.NaturalSlope && area.WreckTier == 0 &&
                    area.MinimumBlockingTier <= 1f && (area.MaximumBlockingTierExclusive <= 0f ||
                    area.MaximumBlockingTierExclusive > 1f))
                    rectangles.Add(area);
        if (rules.Slopes && Terrain is { } surface)
        {
            var crossings = new List<Rect2>(bridges);
            foreach (var trench in trenches)
                if (trench.MinimumBlockingTier > 0 && trench.WorldBounds is Rect2 corridor) crossings.Add(corridor);
            var slopes = NaturalSlopeOccupancy.Compile(surface, new Rect2(-half, -half, half * 2, half * 2),
                50f, crossings.ToArray());
            if (!slopes.IsValid) throw new InvalidOperationException("Robot slope field: " + slopes.Error);
            rectangles.AddRange(slopes.Rectangles);
        }
        return rectangles.Count == 0 ? null : new ObstacleField(rectangles.ToArray(), half, bridges);
    }

    public override void _Process(double delta)
    {
        if (battle == null) return;
        accumulator += delta;
        int due = (int)(accumulator / Dt);
        int count = Math.Min(due, MaxStepsPerFrame);
        accumulator -= due * (double)Dt;
        dropped += due - count;
        for (int i = 0; i < count; i++)
        {
            battle.Step();
            if (captureStart != 0 && battle.Metrics.Ticks - captureBase.Ticks >= CaptureTicks) FinishCapture();
        }
        if (count != 0)
        {
            Render();
            if (showFlow.ButtonPressed) UpdateFlowOverlay();
        }
        hudTicks += count;
        hudElapsed += delta;
        if (hudElapsed >= .25)
        {
            updateHz = hudTicks / hudElapsed;
            hudElapsed = 0;
            hudTicks = 0;
            UpdateSummary();
        }
    }

    private void Stop(bool releaseBatch = false)
    {
        battle = null;
        UpdateFlowOverlay();
        captureStart = 0;
        SetProcess(false);
        if (!releaseBatch || batch == null) return;
        RemoveChild(batch);
        batch.QueueFree();
        batch = null;
        instanceBuffer = null;
    }

    private void RefreshPreview()
    {
        if (master?.ButtonPressed == true) Render();
        else Stop(releaseBatch: true);
        UpdateSummary();
    }

    private void Render()
    {
        if (batch == null)
        {
            batch = new MultiMeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(batch);
            batch.Multimesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true,
                Mesh = new CylinderMesh
                {
                    TopRadius = .26f, BottomRadius = .35f, Height = .72f, RadialSegments = 6, Rings = 1,
                    Material = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = .62f }
                }
            };
        }
        int count = battle?.Count ?? layout?.Count ?? 0;
        var mesh = batch.Multimesh;
        const int stride = 16;
        if (mesh.InstanceCount < count)
        {
            mesh.InstanceCount = Math.Max(count, mesh.InstanceCount * 2);
            instanceBuffer = new float[mesh.InstanceCount * stride];
        }
        var terrain = Terrain;
        for (int i = 0; i < count; i++)
        {
            Placement mark = battle == null ? layout[i] : battle.At(i);
            float height = terrain?.At(mark.Position.X, mark.Position.Y) ?? 0f;
            int offset = i * stride;
            instanceBuffer[offset] = instanceBuffer[offset + 5] = instanceBuffer[offset + 10] = 1f;
            instanceBuffer[offset + 3] = mark.Position.X;
            instanceBuffer[offset + 7] = height + .36f;
            instanceBuffer[offset + 11] = mark.Position.Y;
            Color color = TeamColors[mark.Team];
            instanceBuffer[offset + 12] = color.R;
            instanceBuffer[offset + 13] = color.G;
            instanceBuffer[offset + 14] = color.B;
            instanceBuffer[offset + 15] = 1f;
        }
        if (count > 0) mesh.Buffer = instanceBuffer;
        mesh.VisibleInstanceCount = count;
    }

    private void StartCapture()
    {
        if (battle == null) return;
        battle.Metrics.FlowMaxRefresh = 0;
        captureBase = battle.Metrics;
        captureDropped = dropped;
        captureBlue = battle.Alive[0];
        captureRed = battle.Alive[1];
        captureStart = Stopwatch.GetTimestamp();
        captured = null;
        copy.Disabled = true;
        UpdateSummary();
    }

    private void FinishCapture()
    {
        double seconds = (Stopwatch.GetTimestamp() - captureStart) / (double)Stopwatch.Frequency;
        string mapName = map.LevelSettings?.ResourcePath;
        if (string.IsNullOrEmpty(mapName)) mapName = map.Name.ToString();
        captured = $"TEST-ROBOTS · {mapName} · {map.MapSize:g} world units · seed {battleSeed}\n" +
            $"Rules {battle.Settings}\nStarting Blue {captureBlue:N0} / Red {captureRed:N0} · " +
            $"ending Blue {battle.Alive[0]:N0} / Red {battle.Alive[1]:N0}\n" +
            $"10.0 simulation seconds · {seconds:F2} wall seconds · {CaptureTicks / Math.Max(.001, seconds):F1} achieved SIM Hz · " +
            $"{dropped - captureDropped:N0} skipped · shared FPS at end {Engine.GetFramesPerSecond()}\n" +
            Describe(battle.Metrics, captureBase) + DescribeNavigation();
        captureStart = 0;
        copy.Disabled = false;
    }

    private void UpdateSummary()
    {
        if (summary == null) return;
        int count = layout?.Count ?? 0;
        int blue = layout?.Count(mark => mark.Team == 0) ?? 0;
        summary.Text = $"Painted Blue {blue:N0} / Red {count - blue:N0}";
        if (battle == null) return;
        summary.Text += $"\nAlive Blue {battle.Alive[0]:N0} / Red {battle.Alive[1]:N0} · {updateHz:F1}/60 SIM Hz · skipped {dropped:N0}\n" +
            Describe(battle.Metrics, default) + DescribeNavigation();
        if (captureStart != 0) summary.Text += $"\nCapturing {(battle.Metrics.Ticks - captureBase.Ticks) / 60d:F1} / 10 s";
        else if (captured != null) summary.Text += "\nCapture ready to copy.";
    }

    private static string Describe(Counts end, Counts start)
    {
        double scale = 1000d / (Stopwatch.Frequency * (double)Math.Max(1, end.Ticks - start.Ticks));
        string navigationTime = end.FlowTime > 0 ?
            $" · flow {(end.FlowTime - start.FlowTime) * scale:F3}" : "";
        return $"Robot ms/tick {(end.TotalTime - start.TotalTime) * scale:F3} · target {(end.TargetTime - start.TargetTime) * scale:F3} · " +
            $"move/terrain {(end.MoveTime - start.MoveTime) * scale:F3} · separation {(end.SeparationTime - start.SeparationTime) * scale:F3} · " +
            $"combat {(end.CombatTime - start.CombatTime) * scale:F3}{navigationTime}\nSearches {end.Searches - start.Searches:N0} · " +
            $"blocked {end.Blocked - start.Blocked:N0} · overlaps {end.Overlaps - start.Overlaps:N0} · " +
            $"attacks {end.Attacks - start.Attacks:N0} · deaths {end.Deaths - start.Deaths:N0}";
    }

    private string DescribeNavigation()
    {
        if (battle.Flow is not { } flow) return "\nNavigation: Direct — Original";
        double ms = 1000d / Stopwatch.Frequency;
        return $"\nNavigation: Flow Field — Experimental · {flow.Pitch:g} resolution · {flow.Width} × {flow.Height}" +
            $"\nTraversable {flow.WalkableCells:N0} · blocked cells {flow.CellCount - flow.WalkableCells:N0} · grid {flow.BuildTime * ms:F3} ms" +
            $"\nCompleted refreshes {battle.Metrics.FlowRefreshes - (captureStart != 0 ? captureBase.FlowRefreshes : 0):N0} · " +
            $"maximum refresh CPU {battle.Metrics.FlowMaxRefresh * ms:F3} ms · unreachable {battle.Metrics.Unreachable:N0}";
    }

    private void UpdateFlowOverlay()
    {
        if (battle?.Flow == null || showFlow?.ButtonPressed != true)
        {
            if (flowOverlay != null)
            {
                RemoveChild(flowOverlay);
                flowOverlay.QueueFree();
                flowOverlay = null;
            }
            return;
        }
        if (flowOverlay == null)
        {
            flowOverlay = new RobotFlowOverlay();
            AddChild(flowOverlay);
        }
        flowOverlay.Refresh(battle.Flow, Terrain, overlayTeam.Selected);
    }

    private static OptionButton AddChoices(VBoxContainer parent, int selected, params string[] choices)
    {
        var option = new OptionButton();
        foreach (string choice in choices) option.AddItem(choice);
        option.Select(selected);
        parent.AddChild(option);
        return option;
    }

    private Rules RequestedRules() => new(switches[0].ButtonPressed, switches[1].ButtonPressed, switches[2].ButtonPressed,
        switches[3].ButtonPressed, switches[4].ButtonPressed, switches[5].ButtonPressed);

    private void SetRules(Rules rules)
    {
        switches[0].ButtonPressed = rules.Movement;
        switches[1].ButtonPressed = rules.Targeting;
        switches[2].ButtonPressed = rules.Combat;
        switches[3].ButtonPressed = rules.Separation;
        switches[4].ButtonPressed = rules.Terrain;
        switches[5].ButtonPressed = rules.Slopes;
    }

    private static CheckButton Toggle(VBoxContainer parent, string title, bool value)
    {
        var button = new CheckButton { Text = title, ButtonPressed = value };
        parent.AddChild(button);
        return button;
    }

    private static SpinBox Number(VBoxContainer parent, string title, int min, int max, int value)
    {
        parent.AddChild(new Label { Text = title });
        var input = new SpinBox { MinValue = min, MaxValue = max, Step = 1, Value = value };
        parent.AddChild(input);
        return input;
    }

    private static Button AddButton(VBoxContainer parent, string title, Action action)
    {
        var button = UIButtonFactory.Create(title, action, UIButtonStyle.Compact);
        parent.AddChild(button);
        return button;
    }
}
