// Connects battle-local selection and commands to the tactical HUD and shared simulation.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

public partial class BenchmarkArena
{
    private readonly HashSet<int> liveSelection = new();
    private LiveCommandOverlay liveOverlay;
    private Control liveBar;
    private TacticalSelectionDock liveSelectionDock;
    private Label liveStatus, liveCount;
    private Control unitDebugBox;
    private Label unitDebugText, firingDestinationMarker;
    private bool showUnitDebug;
    private CheckButton unitDebugToggle;
    private int unitDebugId = -1;
    private double unitDebugSampleClock;
    private Vector2 unitDebugLastPosition;
    private readonly Dictionary<LiveOrder, Button> liveButtons = new();
    private LiveOrder? liveTool;
    private bool movementCommandsEnabled;
    private Vector2? liveDrag;
    private bool liveAdd;
    private Vector3? liveDestination;
    private (LiveTacticalOrders.Route Route, int[] Ids)[] livePreview;
    private LiveTacticalOrders.Route[] livePreviewRoutes;

    private void ApplyLiveTagTargeting(TagTargetingMode? mode = null,
        UnitTags? tag = null, bool exclusion = false, bool enabled = false)
    {
        bool changed = false;
        foreach (int id in liveSelection)
        {
            if (!units.LiveOrders.Controls(id)) continue;
            TagTargeting settings = units.TagTargetingFor(id);
            if (mode.HasValue) settings = settings with { Mode = mode.Value };
            if (tag is UnitTags bit)
            {
                UnitTags mask = exclusion ? settings.Excluded : settings.Selected;
                mask = bit == UnitTags.None ? UnitTags.None : enabled ? mask | bit : mask & ~bit;
                settings = exclusion ? settings with { Excluded = mask } : settings with { Selected = mask };
            }
            changed |= units.SetTagTargeting(id, settings);
        }
        if (changed) RecordAcceptedMedalCommand();
        RefreshLiveSelection();
    }

    private void StartLiveCommands()
    {
        bool skirmish = CampaignCatalog.IsSkirmish(battleCampaignId);
        movementCommandsEnabled = skirmish ? Config.SkirmishLiveCommands : Config.MissionLiveCommands;
        bool priority = skirmish ? Config.SkirmishLiveTargetPriority : Config.MissionLiveTargetPriority;
        if (tacticalHud == null || (!movementCommandsEnabled && !priority)) return;
        units.LiveOrders = new LiveTacticalOrders(units);
        var dock = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        tacticalHud.AddChild(dock);
        dock.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom);
        dock.GrowHorizontal = Control.GrowDirection.Both;
        dock.GrowVertical = Control.GrowDirection.Begin;
        dock.Position -= new Vector2(0, 12);
        liveBar = dock;
        liveSelectionDock = tacticalHud.AddSelectionDock(dock);
        if (priority) liveSelectionDock.AddTargetPriority(catalog, value =>
        {
            bool changed = false;
            foreach (int id in liveSelection)
            {
                if (!units.LiveOrders.Controls(id) || units.TargetPriority(id) == value) continue;
                units.SetTargetPriority(id, value);
                changed = true;
            }
            if (changed) RecordAcceptedMedalCommand();
            RefreshLiveSelection();
        }, mode => ApplyLiveTagTargeting(mode: mode),
            (tag, exclusion, enabled) => ApplyLiveTagTargeting(tag: tag, exclusion: exclusion, enabled: enabled));
        liveSelectionDock.FilterRequested += type =>
        {
            liveSelection.RemoveWhere(id => !units.LiveOrders.Controls(id) || units.Type[id] != type);
            CancelRightGesture();
            CancelLivePreview();
            RefreshLiveSelection();
        };
        var panel = TacticalHudStyle.Panel(dock, TacticalHudStyle.Silver);
        liveCount = TacticalHudStyle.Label("", 12, TacticalHudStyle.Silver);
        panel.AddChild(liveCount);
        var row = new GridContainer { Columns = 5, MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddChild(row);
        Add(LiveOrder.Move, "↑ Move", "Click a destination. Quick right-click moves; Shift + right-click appends a waypoint; right-drag lays out a formation.");
        Add(LiveOrder.AttackMove, "↗ Attack Move", "Engage nearby enemies along the route, then resume movement.");
        Add(LiveOrder.Halt, "■ Halt", "Stop and fight only within weapon reach.");
        Add(LiveOrder.Guard, "◇ Guard", "Engage enemies near the current post.");
        Add(LiveOrder.Return, "↶ Guard & Return", "Return to the post after each engagement.");
        Add(LiveOrder.Counterattack, "⇥ Counterattack", "Guard until the first engagement ends, then auto attack.");
        Add(LiveOrder.Pincer, "⇉ Pincer", "Click a destination to preview both wings, then click again to confirm.");
        Add(LiveOrder.Focus, "⊕ Focus Target", "Click an enemy ground unit or structure to focus it.");
        Add(LiveOrder.Auto, "Auto Attack", "Clear orders and resume autonomous combat.");
        liveStatus = TacticalHudStyle.Label("", 13, TacticalHudStyle.Text);
        panel.AddChild(liveStatus);
        dock.Hide();

        showUnitDebug = IsEditorClashTest;
        liveOverlay = new LiveCommandOverlay(units, camera, Config, liveSelection,
            () => (liveDrag, livePreviewRoutes, campaignBattleRunning));
        tacticalHud.AddChild(liveOverlay);
        liveOverlay.Gesture = DrawLiveGesture;
        liveOverlay.CurrentStructureTarget = id => HasDefenseAttackers ? defenseCombat?.Target(id) : null;
        liveOverlay.SelectionSeparationGap = () => (this.panel.Separation != SeparationMode.Off || this.panel.StrongEnemySeparation) && units.Alive > 1
            ? Config.SeparationGap : 0f;

        void Add(LiveOrder order, string label, string hint)
        {
            var button = TacticalHudStyle.Button(label, hint, () =>
            {
                CancelRightGesture();
                CancelLivePreview();
                if (order is LiveOrder.Halt or LiveOrder.Guard or LiveOrder.Return or LiveOrder.Counterattack or LiveOrder.Auto)
                    IssueLive(order);
                else
                {
                    liveTool = order;
                    liveStatus.Text = hint;
                    HighlightLiveTool();
                }
            });
            row.AddChild(button);
            liveButtons.Add(order, button);
        }
    }

    private void ClearLiveCommands()
    {
        CancelRightGesture();
        navigation?.ObserveUnit(-1);
        ClearUnitClearance();
        firingDestinationMarker?.QueueFree();
        firingDestinationMarker = null;
        unitDebugBox?.QueueFree();
        unitDebugBox = null;
        unitDebugText = null;
        unitDebugId = -1;
        liveBar?.QueueFree();
        tacticalHud?.RemoveSelectionDock();
        liveSelectionDock = null;
        liveOverlay?.QueueFree();
        liveBar = null;
        liveButtons.Clear();
        liveOverlay = null;
        liveSelection.Clear();
        liveDrag = null;
        CancelLivePreview();
        if (units != null) units.LiveOrders = null;
    }

    private void AdvanceLiveCommandUi(double delta)
    {
        if (liveBar == null) return;
        AdvanceUnitDebug(delta);
        AdvanceRightGesture();
        if (liveDrag.HasValue && !Input.IsMouseButtonPressed(MouseButton.Left)) liveDrag = null;
        if (liveSelection.Count == 0 || Engine.GetProcessFrames() % 24 != 0) return;
        int before = liveSelection.Count;
        liveSelection.RemoveWhere(id => !units.LiveOrders.Controls(id));
        if (before != liveSelection.Count) RefreshLiveSelection();
        else if (tacticalHud?.Visible == true) liveSelectionDock?.Refresh(units, liveSelection);
    }

    private bool ToggleUnitDebug()
    {
        if (liveBar == null) return false;
        SetUnitDebugVisuals(!showUnitDebug);
        return true;
    }

    private void SetUnitDebugVisuals(bool enabled)
    {
        showUnitDebug = enabled;
        unitDebugToggle?.SetPressedNoSignal(enabled);
        AdvanceUnitDebug(0);
    }

    private void AdvanceUnitDebug(double delta)
    {
        int id = -1;
        if (showUnitDebug && campaignBattleRunning && tacticalHud?.Visible == true && liveSelection.Count == 1)
        {
            foreach (int selected in liveSelection) id = selected;
            if ((uint)id >= (uint)units.Count || !units.IsCombatant(id)) id = -1;
        }
        navigation?.ObserveUnit(id);
        UpdateUnitClearance(id);
        if (id < 0)
        {
            firingDestinationMarker?.Hide();
            unitDebugBox?.Hide();
            unitDebugId = -1;
            return;
        }

        Vector2 screen = ProjectSoldier(id);
        Rect2 viewport = GetViewport().GetVisibleRect();
        if (camera.IsPositionBehind(units.Position[id]) || !viewport.HasPoint(screen))
        {
            firingDestinationMarker?.Hide();
            unitDebugBox?.Hide();
            unitDebugId = -1;
            return;
        }

        if (unitDebugBox == null)
        {
            var box = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            box.AddThemeStyleboxOverride("panel", UIButtonFactory.Box(new Color(.04f, .08f, .13f, .94f),
                TacticalHudStyle.Silver.Darkened(.4f), 5));
            unitDebugBox = box;
            unitDebugText = TacticalHudStyle.Label("", 12, TacticalHudStyle.Text);
            box.AddChild(unitDebugText);
            tacticalHud.AddChild(box);
        }

        bool changed = unitDebugId != id;
        unitDebugSampleClock += delta;
        if (changed || unitDebugSampleClock >= .25)
        {
            int target = units.Target[id];
            string targetText = (uint)target < (uint)units.Count && units.IsCombatant(target)
                ? $"Enemy acquired · #{target} {catalog[units.Type[target]].Name}"
                : HasDefenseAttackers && defenseCombat?.Target(id) != null ? "Structure acquired" : "No enemy acquired";
            Vector2 position = ObstacleField.Xz(units.Position[id]);
            string moved = changed ? "—" : position.DistanceTo(unitDebugLastPosition).ToString("0.00");
            string route = navigation?.DescribeObservedRoute() ?? "No obstacle router";
            string queue = navigation == null ? "" : $"Queue {navigation.QueueDepth:N0}/{navigation.QueueCapacity:N0} · oldest {navigation.OldestPendingUpdates:N0} updates\n";
            ref readonly UnitStats type = ref catalog[units.Type[id]];
            unitDebugText.Text = $"DEBUG · #{id} {catalog[units.Type[id]].Name}\n{targetText}\n" +
                $"Order · {units.LiveOrders?.Kind(id)?.ToString() ?? "Auto"}\n{queue}{route}\n" +
                $"Footprint radius {type.Footprint:F2} · authored max slope {type.MaximumSlopeDegrees:F0}°\n" +
                $"Speed {units.MoveSpeed[id]:0.00} · moved {moved} u / sample{navigation?.DescribeObservedEngagement()}{units.Engagement?.DescribeUnit(id, target)}";
            unitDebugLastPosition = position;
            unitDebugId = id;
            unitDebugSampleClock = 0;
            unitDebugBox.ResetSize();
        }

        Vector2 offset = screen + new Vector2(16, -10);
        if (offset.X + unitDebugBox.Size.X > viewport.End.X - 8)
            offset.X = screen.X - unitDebugBox.Size.X - 16;
        offset.X = Mathf.Max(viewport.Position.X + 8, offset.X);
        offset.Y = Mathf.Clamp(offset.Y, viewport.Position.Y + 8,
            Mathf.Max(viewport.Position.Y + 8, viewport.End.Y - unitDebugBox.Size.Y - 8));
        unitDebugBox.Position = offset;
        unitDebugBox.Show();
        UpdateFiringDestinationMarker(id, viewport);
    }

    private void UpdateFiringDestinationMarker(int id, Rect2 viewport)
    {
        if (units.Engagement == null ||
            !units.Engagement.TryGetFiringDestination(id, units.Target[id], out var point) ||
            camera.IsPositionBehind(point))
        {
            firingDestinationMarker?.Hide();
            return;
        }

        Vector2 screen = camera.UnprojectPosition(point);
        if (!viewport.HasPoint(screen))
        {
            firingDestinationMarker?.Hide();
            return;
        }
        if (firingDestinationMarker == null)
        {
            firingDestinationMarker = TacticalHudStyle.Label("◆", 14, new Color(1f, .77f, .25f));
            firingDestinationMarker.MouseFilter = Control.MouseFilterEnum.Ignore;
            tacticalHud.AddChild(firingDestinationMarker);
        }
        firingDestinationMarker.Position = screen - firingDestinationMarker.Size * .5f;
        firingDestinationMarker.Show();
    }

    private void CancelLivePreview()
    {
        liveTool = null;
        livePreview = null;
        livePreviewRoutes = null;
        liveDestination = null;
        HighlightLiveTool();
    }

    private void RefreshLiveSelection(string message = null)
    {
        liveSelection.RemoveWhere(id => !units.LiveOrders.Controls(id));
        liveBar.Visible = movementCommandsEnabled && liveSelection.Count > 0 && campaignBattleRunning;
        liveSelectionDock?.Refresh(units, liveSelection);
        tacticalHud?.ArrangeSelectionDock();
        if (!liveBar.Visible) return;
        liveCount.Text = $"{liveSelection.Count:N0} selected";
        liveStatus.Text = message ?? "Shift + right-click · Add waypoint";
    }

    private void HighlightLiveTool()
    {
        foreach (var (order, button) in liveButtons)
            button.Modulate = liveTool == order ? new Color("83e8ff") : Colors.White;
    }

    private bool HandleLiveCommandInput(InputEvent input)
    {
        if (!campaignBattleRunning || units?.LiveOrders == null || tacticalHud?.Visible != true || camera.FreeRoam) return false;
        if (input is InputEventMouseMotion motion && rightGesture != RightGesture.None)
        {
            UpdateRightGesture(motion.Position);
            GetViewport().SetInputAsHandled();
            return true;
        }
        if (input.IsActionPressed("ui_cancel") && (liveSelection.Count > 0 || liveTool != null || rightGesture != RightGesture.None))
        {
            if (liveTool == null && rightGesture == RightGesture.None) liveSelection.Clear();
            CancelRightGesture();
            liveDrag = null;
            CancelLivePreview();
            RefreshLiveSelection();
        }
        else if (input is InputEventMouseButton mouse)
        {
            if (mouse.ButtonIndex == MouseButton.Right)
            {
                if (!movementCommandsEnabled || !HandleRightGesture(mouse)) return false;
            }
            else if (mouse.ButtonIndex == MouseButton.Left)
            {
                if (mouse.Pressed && liveTool is { } tool)
                {
                    if (tool == LiveOrder.Focus) FocusAt(mouse.Position);
                    else if (livePreview != null && liveDestination is { } destination)
                    { if (PreviewLive(tool, destination)) IssueLive(tool, livePreview); }
                    else if (painter.TryGround(mouse.Position, out var target)) IssueGround(tool, target);
                }
                else if (movementCommandsEnabled && mouse.Pressed && Input.IsPhysicalKeyPressed(Key.K) && liveSelection.Count > 0)
                {
                    if (painter.TryGround(mouse.Position, out var destination)) IssueCluster(LiveOrder.AttackMove, destination);
                }
                else if (mouse.Pressed)
                {
                    CancelRightGesture();
                    // Preserve a plain click on a tower for the existing inspection handler.
                    if (PickStructure(mouse.Position) != null && PickSoldier(mouse.Position, friendly: true) < 0) return false;
                    int picked = mouse.DoubleClick ? PickSoldier(mouse.Position, friendly: true) : -1;
                    if (picked >= 0)
                    {
                        SelectVisibleType(units.Type[picked], mouse.ShiftPressed);
                        GetViewport().SetInputAsHandled();
                        return true;
                    }
                    liveDrag = mouse.Position;
                    liveAdd = mouse.ShiftPressed;
                }
                else if (liveDrag is { } start)
                {
                    liveDrag = null;
                    if (!liveAdd) liveSelection.Clear();
                    if (start.DistanceSquaredTo(mouse.Position) <= 36)
                    {
                        int id = PickSoldier(mouse.Position, friendly: true);
                        if (id >= 0 && (!liveSelection.Add(id) && liveAdd)) liveSelection.Remove(id);
                    }
                    else
                    {
                        var rect = new Rect2(start, mouse.Position - start).Abs();
                        for (int id = 0; id < units.Count; id++)
                            if (units.LiveOrders.Controls(id) && rect.HasPoint(ProjectSoldier(id))) liveSelection.Add(id);
                    }
                    RefreshLiveSelection();
                }
                else return false;
            }
            else return false;
        }
        else return false;
        GetViewport().SetInputAsHandled();
        return true;
    }

    // =========================================================
    // Use the camera projection, so rotation and viewport size define the selection.
    private void SelectVisibleType(byte type, bool additive)
    {
        liveDrag = null;
        if (!additive) liveSelection.Clear();
        Rect2 viewport = GetViewport().GetVisibleRect();
        for (int id = 0; id < units.Count; id++)
        {
            if (units.Type[id] != type || !units.LiveOrders.Controls(id)) continue;
            Vector3 position = units.Position[id] + Vector3.Up * (catalog[type].Height * .52f);
            if (!camera.IsPositionBehind(position) && viewport.HasPoint(camera.UnprojectPosition(position)))
                liveSelection.Add(id);
        }
        RefreshLiveSelection();
    }

    private Vector2 ProjectSoldier(int id) => camera.UnprojectPosition(
        units.Position[id] + Vector3.Up * (catalog[units.Type[id]].Height * .52f));

    private int PickSoldier(Vector2 point, bool friendly)
    {
        int picked = -1;
        float distance = 16 * 16;
        for (int id = 0; id < units.Count; id++)
        {
            if (friendly ? !units.LiveOrders.Controls(id) :
                units.Faction[id] == Factions.Blue || !units.IsCombatant(id) || units.IsAirborne(id) ||
                !units.CanDetectGroundTargetFromOutsideTrench(id)) continue;
            float candidate = ProjectSoldier(id).DistanceSquaredTo(point);
            if (candidate >= distance) continue;
            distance = candidate;
            picked = id;
        }
        return picked;
    }

    private StructureHealth PickStructure(Vector2 point)
    {
        if (defenseSystem == null) return null;
        Vector3 from = camera.ProjectRayOrigin(point), direction = camera.ProjectRayNormal(point);
        StructureHealth result = null;
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < defenseSystem.Structures.Count; i++)
        {
            if (!defenseSystem.TryGetTower(i, out var tower, out _, out var center)) continue;
            float enter = 0, exit = nearest;
            var min = tower.Area.Min;
            var max = tower.Area.Max;
            if (!ClipAxis(from.X, direction.X, min.X, max.X, ref enter, ref exit) ||
                !ClipAxis(from.Z, direction.Z, min.Y, max.Y, ref enter, ref exit) ||
                !ClipAxis(from.Y, direction.Y, center.Y - Config.ObstacleHeight - .25f, center.Y + 1, ref enter, ref exit)) continue;
            nearest = enter;
            result = tower;
        }
        return result;
    }

    private void FocusAt(Vector2 point)
    {
        var structure = PickStructure(point);
        if (structure?.Faction == Factions.Blue) structure = null;
        int target = structure == null ? PickSoldier(point, friendly: false) : -1;
        if (target < 0 && structure == null)
        {
            RefreshLiveSelection("Select a visible enemy ground unit or structure.");
            return;
        }
        IssueLive(LiveOrder.Focus, target: target, structure: structure);
    }

    private void IssueGround(LiveOrder kind, Vector3 destination)
    {
        if (!PreviewLive(kind, destination)) return;
        if (kind is LiveOrder.Move or LiveOrder.AttackMove) IssueLive(kind, livePreview);
    }

    // =========================================================
    // Split by geography and certify shared corridors for the lateral orders.
    private bool PreviewLive(LiveOrder kind, Vector3 destination)
    {
        liveDestination = destination;
        livePreview = null;
        livePreviewRoutes = null;
        int[] ids = liveSelection.Where(units.LiveOrders.Controls).ToArray();
        if (ids.Length == 0 || (kind == LiveOrder.Pincer && ids.Length < 2))
        {
            RefreshLiveSelection("Pincer requires at least two living ground units.");
            return false;
        }
        Vector3 center = LiveCenter(ids);
        Vector3 direction = destination - center;
        direction.Y = 0;
        if (direction.LengthSquared() < 1)
        {
            RefreshLiveSelection("Choose a destination away from the formation.");
            return false;
        }
        Vector3 side = direction.Normalized().Cross(Vector3.Up);
        if (kind == LiveOrder.Pincer)
            Array.Sort(ids, (a, b) =>
            {
                int order = units.Position[a].Dot(side).CompareTo(units.Position[b].Dot(side));
                return order == 0 ? a.CompareTo(b) : order;
            });
        int[][] groups = kind == LiveOrder.Pincer ? new[] { ids[..(ids.Length / 2)], ids[(ids.Length / 2)..] } : new[] { ids };
        var preview = new (LiveTacticalOrders.Route Route, int[] Ids)[groups.Length];
        for (int wing = 0; wing < groups.Length; wing++)
        {
            int[] members = groups[wing];
            Vector3 origin = LiveCenter(members);
            bool lateral = kind == LiveOrder.Pincer;
            int sign = wing == 0 ? -1 : 1;
            float width = 0;
            foreach (int id in members)
                width = Mathf.Max(width, Mathf.Abs((units.Position[id] - origin).Dot(side)) * .72f + catalog[units.Type[id]].Footprint);
            Vector3 final = kind == LiveOrder.Pincer ? destination + side * (sign * width) : destination;
            Vector3[] points = lateral ? FindApproach(members, origin, final, side * sign, width) : new[] { final };
            if (points == null)
            {
                RefreshLiveSelection("No clear lateral approach for this formation. Try a different target.");
                return false;
            }
            preview[wing] = (new LiveTacticalOrders.Route(points, origin), members);
        }
        livePreview = preview;
        livePreviewRoutes = preview.Select(wing => wing.Route).ToArray();
        RefreshLiveSelection("Click to confirm both wings");
        return true;
    }

    private Vector3[] FindApproach(int[] ids, Vector3 from, Vector3 to, Vector3 side, float width)
    {
        float radius = 0, tier = 0, slope = 90f;
        foreach (int id in ids)
        {
            var type = catalog[units.Type[id]];
            radius = Mathf.Max(radius, ObstacleField.Xz(units.Position[id] - from).Length() * .72f + type.Footprint);
            tier = Mathf.Max(tier, type.SizeTier);
            slope = Mathf.Min(slope, type.MaximumSlopeDegrees);
        }
        var field = obstacles?.ForMovementProfile(tier, slope);
        Vector2 start = ObstacleField.Xz(from), finish = ObstacleField.Xz(to);
        if (!Inside(finish)) return null;
        for (int i = 0; i < 4; i++)
        {
            Vector3 via = from.Lerp(to, .45f) + side * ((Config.LiveFlankOffset + width) * (1 - i * .18f));
            Vector2 waypoint = ObstacleField.Xz(via);
            if (!Inside(waypoint) || field?.BlocksCorridor(start, waypoint, radius) == true ||
                field?.BlocksCorridor(waypoint, finish, radius) == true) continue;
            return new[] { units.OnTerrain(via), units.OnTerrain(to) };
        }
        return null;
        bool Inside(Vector2 point) => Mathf.Abs(point.X) + radius <= BattleBoundary &&
            Mathf.Abs(point.Y) + radius <= BattleBoundary;
    }

    private Vector3 LiveCenter(int[] ids)
    {
        Vector3 center = Vector3.Zero;
        foreach (int id in ids) center += units.Position[id];
        return center / ids.Length;
    }

    private void IssueLive(LiveOrder kind, (LiveTacticalOrders.Route Route, int[] Ids)[] routes = null,
        int target = -1, StructureHealth structure = null)
    {

        int issued = 0, excluded = 0;
        if (routes != null)
        {
            foreach (var (route, ids) in routes)
                foreach (int id in ids)
                {
                    Vector3 offset = (units.Position[id] - route.Center) * .72f;
                    var stats = catalog[units.Type[id]];
                    if (!units.LiveOrders.Controls(id) || !ValidGroundPoint(route.Points[^1] + offset, stats))
                    { excluded++; continue; }
                    units.LiveOrders.Queue(id, kind, route, -1, null);
                    issued++;
                }
        }
        else
            foreach (int id in liveSelection)
            {
                if (!units.LiveOrders.Controls(id)) continue;
                var stats = catalog[units.Type[id]];
                if (kind == LiveOrder.Focus && (stats.Outline.IsDreadnaught ||
                    (structure != null ? !stats.TargetsStructures || stats.AgainstStructures(stats.Damage) <= 0 : !stats.TargetsUnits)))
                { excluded++; continue; }
                units.LiveOrders.Queue(id, kind, null, target, structure);
                issued++;
            }
        if (issued > 0) RecordAcceptedMedalCommand();
        if (issued > 0 && routes != null)
            liveOverlay.Ping(routes[0].Route.Points[^1]);
        CancelLivePreview();
        RefreshLiveSelection(issued == 0 && kind == LiveOrder.Focus
            ? "The selected units cannot focus this target with their primary weapons."
            : $"{kind} · {issued:N0} ordered" + (excluded == 0 ? "" : $" · {excluded:N0} excluded"));
    }
}
