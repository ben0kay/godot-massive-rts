// Deployment-only selection and editable attack-move routes.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

internal sealed partial class DeploymentOrderOverlay : Node2D
{
    internal DeploymentPainter Painter { get; init; }
    internal IReadOnlyList<SoldierPlacement> AuthoredSoldiers { get; init; }
    internal Camera3D EditorCamera { get; init; }
    internal System.Func<Vector3, Vector3> EditorSurface { get; init; }
    internal delegate bool GroundPicker(Vector2 screen, out Vector3 point);
    internal GroundPicker EditorGround { get; init; }
    internal bool OffenseEditor { get; init; }
    internal enum AfterCombat { StayStill, ReturnToSpawn, AutoFight }
    private OptionButton afterCombat;
    private TacticalSelectionDock targetingDock;
    private ScrollContainer targetingScroll;
    private RuntimeUnitCatalog targetingCatalog;
    private bool refreshPriority = true;
    internal enum Behavior { OpeningOrder, Guard, HardGuard, AutoAttack }
    internal System.Action OrdersChanged { get; init; }
    private IReadOnlyList<SoldierPlacement> Soldiers => Painter?.Layout.Placements ?? AuthoredSoldiers;
    private byte Faction => Painter == null ? Factions.Red : Factions.Blue;
    internal bool Selecting { get; private set; }
    private readonly HashSet<SoldierPlacement> selected = new();
    private readonly Dictionary<SoldierPlacement, Order> orders = new();
    private readonly HashSet<Order> drawn = new();
    private Vector2I? anchor;
    private Vector2I selectionEnd;
    private float SelectionGridSize => Painter?.Layout.GridSize ?? DeploymentLayout.CellSize;
    private Order editing;
    internal sealed class Order
    {
        internal Vector3 Start, End, Bend;
        internal float Hold;
        internal Behavior Mode;
        internal AfterCombat After;
        internal bool Bent, Patrol;
        internal Vector3 Point(float t) => Bent
            ? Start.Lerp(Bend, t).Lerp(Bend.Lerp(End, t), t)
            : Start.Lerp(End, t);
    }

    private PanelContainer orderPopup;
    private Button move;
    private bool placingRoute, repositioning;
    private bool patrolDestination;
    private Button patrol, reposition;

    internal void AddControls(VBoxContainer parent, RuntimeUnitCatalog priorityCatalog = null)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 4);
        parent.AddChild(row);
        var tools = new ButtonGroup();
        AddTool("Brush", 0);
        AddTool("Rectangle", 1);
        AddTool("Select", 2);

        void AddTool(string label, int mode)
        {
            var button = UIButtonFactory.Create(label, () =>
            {
                Selecting = mode == 2;
                placingRoute = repositioning = false;
                anchor = null;
                editing = null;
                if (Selecting) Painter.CancelDrag();
                else Painter.SetSoldierPaintType(mode);
                QueueRedraw();
            }, UIButtonStyle.Compact);
            UIButtonFactory.ApplyDeploymentCompact(button);
            button.ToggleMode = true;
            button.ButtonGroup = tools;
            button.SetPressedNoSignal(mode == 0);
            row.AddChild(button);
        }

        BuildPopup();
        if (priorityCatalog == null) return;
        var rowPriority = new HBoxContainer();
        reposition = UIButtonFactory.Create("Reposition", () =>
        {
            repositioning = !repositioning;
            placingRoute = false;
        }, UIButtonStyle.Compact);
        rowPriority.AddChild(reposition);
        orderPopup.GetChild<VBoxContainer>(0).AddChild(rowPriority);
        targetingCatalog = priorityCatalog;
        targetingScroll = new ScrollContainer
        {
            Visible = false, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        orderPopup.GetParent().AddChild(targetingScroll);
        targetingDock = new TacticalSelectionDock { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        targetingScroll.AddChild(targetingDock);
        targetingDock.AddTargetPriority(priorityCatalog, priority =>
        {
            foreach (var soldier in selected) Painter.Layout.SetTargetPriority(soldier, priority);
            refreshPriority = true;
        }, mode => ChangeTags(mode: mode),
            (tag, exclusion, enabled) => ChangeTags(tag: tag, exclusion: exclusion, enabled: enabled));
        targetingDock.FilterRequested += type =>
        {
            selected.RemoveWhere(soldier => soldier.Type != type);
            refreshPriority = true;
            QueueRedraw();
        };
    }

    private void ChangeTags(TagTargetingMode? mode = null, UnitTags? tag = null, bool exclusion = false, bool enabled = false)
    {
        foreach (var soldier in selected)
        {
            TagTargeting settings = Painter.Layout.TagTargetingFor(soldier);
            if (mode.HasValue) settings = settings with { Mode = mode.Value };
            if (tag is UnitTags bit)
            {
                UnitTags mask = exclusion ? settings.Excluded : settings.Selected;
                mask = bit == UnitTags.None ? UnitTags.None : enabled ? mask | bit : mask & ~bit;
                settings = exclusion ? settings with { Excluded = mask } : settings with { Selected = mask };
            }
            Painter.Layout.SetTagTargeting(soldier, settings);
        }
        refreshPriority = true;
    }

    internal void BuildPopup()
    {
        Selecting = Painter == null || Selecting;
        orderPopup = new PanelContainer { Visible = false };
        orderPopup.AddThemeStyleboxOverride("panel", UIButtonFactory.Box(UIMasterConfig.Current.Panel,
            UIMasterConfig.Current.Accent, 8));
        var layer = new CanvasLayer { Layer = 4 };
        AddChild(layer);
        layer.AddChild(orderPopup);
        var actions = new HBoxContainer();
        var rows = new VBoxContainer();
        orderPopup.AddChild(rows);
        rows.AddChild(actions);
        move = UIButtonFactory.Create("Order move", () => ChooseDestination(false), UIButtonStyle.Compact);
        actions.AddChild(move);
        patrol = UIButtonFactory.Create("Patrol", () => ChooseDestination(true), UIButtonStyle.Compact);
        patrol.TooltipText = "Loop between each unit's spawn and the point you click.";
        actions.AddChild(patrol);
        if (OffenseEditor)
        {
            AddBehavior("Guard", Behavior.Guard);
            AddBehavior("Hard Guard", Behavior.HardGuard);
            AddBehavior("Auto Attack", Behavior.AutoAttack);
            var followUp = new HBoxContainer();
            rows.AddChild(followUp);
            followUp.AddChild(new Label { Text = "After combat" });
            afterCombat = new OptionButton();
            afterCombat.AddItem("Stay Still", (int)AfterCombat.StayStill);
            afterCombat.AddItem("Return to Spawn", (int)AfterCombat.ReturnToSpawn);
            afterCombat.AddItem("Auto Fight", (int)AfterCombat.AutoFight);
            followUp.AddChild(afterCombat);
            afterCombat.ItemSelected += index =>
            {
                var normal = new Order { Mode = Behavior.Guard, After = (AfterCombat)afterCombat.GetItemId((int)index) };
                var hard = new Order { Mode = Behavior.HardGuard, After = normal.After };
                foreach (var soldier in selected)
                {
                    var existing = For(soldier);
                    if (existing != null && existing.Mode is not (Behavior.Guard or Behavior.HardGuard)) continue;
                    orders[soldier] = existing?.Mode == Behavior.HardGuard ? hard : normal;
                }
                OrdersChanged?.Invoke();
            };
        }

        void AddBehavior(string label, Behavior behavior)
        {
            actions.AddChild(UIButtonFactory.Create(label, () =>
            {
                placingRoute = false;
                var byFollowUp = new Dictionary<AfterCombat, Order>();
                foreach (var soldier in selected)
                {
                    var after = For(soldier)?.After ?? AfterCombat.StayStill;
                    if (!byFollowUp.TryGetValue(after, out var order))
                        byFollowUp.Add(after, order = new Order { Mode = behavior, After = after });
                    orders[soldier] = order;
                }
                OrdersChanged?.Invoke();
                QueueRedraw();
            }, UIButtonStyle.Compact));
        }
        var seconds = new SpinBox { MinValue = 1, MaxValue = 299, Value = 5, Suffix = "s" };
        actions.AddChild(seconds);
        actions.AddChild(UIButtonFactory.Create("Wait", () =>
        {
            placingRoute = false;
            var order = new Order { Hold = (float)seconds.Value };
            foreach (var soldier in selected) orders[soldier] = order;
            OrdersChanged?.Invoke();
        }, UIButtonStyle.Compact));
        actions.AddChild(UIButtonFactory.Create("Clear", () =>
        {
            placingRoute = false;
            foreach (var soldier in selected) orders.Remove(soldier);
            OrdersChanged?.Invoke();
        }, UIButtonStyle.Compact));
    }

    private void ChooseDestination(bool patrolMode)
    {
        repositioning = false;
        placingRoute = !placingRoute || patrolDestination != patrolMode;
        patrolDestination = patrolMode;
    }

    private void Reposition(Vector3 destination)
    {
        var original = new SoldierPlacement[selected.Count];
        selected.CopyTo(original);
        Vector2 center = Vector2.Zero;
        foreach (var soldier in original) center += new Vector2(soldier.X, soldier.Z);
        center /= original.Length;
        float spacing = Painter.Layout.GridSize / DeploymentLayout.SoldierSubdivisions;
        Vector2 delta = (ObstacleField.Xz(destination) - Vector2.One * (Painter.Layout.GridSize * .5f)) / spacing - center;
        int dx = Mathf.RoundToInt(delta.X), dz = Mathf.RoundToInt(delta.Y);
        if (dx == 0 && dz == 0) { repositioning = false; return; }
        var moved = new SoldierPlacement[original.Length];
        var previousOrders = new Order[original.Length];
        var shiftedOrders = new Dictionary<Order, Order>();
        var translation = new Vector3(dx * spacing, 0f, dz * spacing);
        for (int i = 0; i < moved.Length; i++)
        {
            var soldier = original[i];
            moved[i] = soldier with { X = soldier.X + dx, Z = soldier.Z + dz,
                AuthoredPosition = soldier.AuthoredPosition is Vector3 world ? world + translation : null };
            var order = For(soldier);
            if (order == null) continue;
            if (!shiftedOrders.TryGetValue(order, out var shifted))
            {
                shifted = new Order { Start = order.Start + translation, End = order.End,
                    Bend = order.Bend + translation * .5f, Hold = order.Hold, Mode = order.Mode,
                    After = order.After, Bent = order.Bent, Patrol = order.Patrol };
                shiftedOrders.Add(order, shifted);
            }
            previousOrders[i] = shifted;
        }
        if (!Painter.TryReposition(original, moved)) return;
        foreach (var soldier in original) orders.Remove(soldier);
        selected.Clear();
        for (int i = 0; i < moved.Length; i++)
        {
            if (previousOrders[i] != null) orders[moved[i]] = previousOrders[i];
            selected.Add(moved[i]);
        }
        repositioning = false;
        Painter.NotifyRepositioned();
        QueueRedraw();
    }

    private void PlaceRoute(Vector3 end)
    {
        Vector3 center = Vector3.Zero;
        foreach (var soldier in selected) center += soldier.Position();
        var order = new Order { Start = center / selected.Count, End = end, Patrol = patrolDestination };
        foreach (var soldier in selected) orders[soldier] = order;
        placingRoute = false;
        OrdersChanged?.Invoke();
    }

    public override void _Ready() { if (Painter != null) Painter.Changed += Prune; }

    public override void _ExitTree() { if (Painter != null) Painter.Changed -= Prune; }

    private void Prune()
    {
        refreshPriority = true;
        selected.RemoveWhere(soldier => !StillPlaced(soldier));
        removed.Clear();
        foreach (var soldier in orders.Keys)
            if (!StillPlaced(soldier)) removed.Add(soldier);
        foreach (var soldier in removed) orders.Remove(soldier);
    }

    private readonly List<SoldierPlacement> removed = new();
    private bool StillPlaced(SoldierPlacement soldier) =>
        Painter.Layout.TryGet(new Vector2I(soldier.X, soldier.Z), out var current) && current == soldier;

    internal void Reset() { placingRoute = repositioning = false; selected.Clear(); orders.Clear(); anchor = null; editing = null; refreshPriority = true; }
    internal void LoadAuthoredOrders(AutoBattlerRules rules)
    {
        orders.Clear();
        var saved = rules.ReadRedOrders();
        foreach (var soldier in Soldiers)
            if (saved.TryGetValue(AutoBattlerRules.RedOrderKey(soldier.Position()), out var order)) orders[soldier] = order;
    }

    internal Vector3[] SaveAuthoredOrders() => AutoBattlerRules.WriteRedOrders(orders);

    // =========================================================
    // Store shared routes once and refer to the ordered deployment by placement index.
    internal sealed record PresetOrder(int[] Members, ClashPresetPoint Start, ClashPresetPoint End,
        ClashPresetPoint Bend, float Hold, Behavior Mode, AfterCombat After, bool Bent, bool Patrol);

    internal PresetOrder[] CapturePresetOrders() => Soldiers.Select((soldier, index) => (index, Order: For(soldier)))
        .Where(entry => entry.Order != null).GroupBy(entry => entry.Order)
        .Select(group => new PresetOrder(group.Select(entry => entry.index).ToArray(),
            new(group.Key.Start), new(group.Key.End), new(group.Key.Bend),
            group.Key.Hold, group.Key.Mode, group.Key.After, group.Key.Bent, group.Key.Patrol)).ToArray();

    internal static Dictionary<SoldierPlacement, Order> ReadPresetOrders(PresetOrder[] saved,
        IReadOnlyList<SoldierPlacement> soldiers)
    {
        var restored = new Dictionary<SoldierPlacement, Order>();
        foreach (var route in saved)
        {
            if (route?.Members is not { Length: > 0 } || !route.Start.Vector.IsFinite() ||
                !route.End.Vector.IsFinite() || !route.Bend.Vector.IsFinite() ||
                !float.IsFinite(route.Hold) || route.Hold < 0f ||
                !Enum.IsDefined(route.Mode) || !Enum.IsDefined(route.After))
                throw new InvalidOperationException("The preset contains an invalid opening order.");
            var order = new Order
            {
                Start = route.Start.Vector, End = route.End.Vector, Bend = route.Bend.Vector, Hold = route.Hold,
                Mode = route.Mode, After = route.After, Bent = route.Bent, Patrol = route.Patrol
            };
            foreach (int index in route.Members)
                if ((uint)index >= (uint)soldiers.Count || !restored.TryAdd(soldiers[index], order))
                    throw new InvalidOperationException("The preset contains an invalid opening order assignment.");
        }
        return restored;
    }

    internal void RestorePresetOrders(Dictionary<SoldierPlacement, Order> restored)
    {
        orders.Clear();
        foreach (var pair in restored) orders.Add(pair.Key, pair.Value);
        QueueRedraw();
    }

    private bool TryGround(Vector2 screen, out Vector3 point) => Painter != null
        ? Painter.TryGround(screen, out point) : EditorGround(screen, out point);

    internal Order For(SoldierPlacement soldier) => orders.GetValueOrDefault(soldier);

    internal bool Handle(InputEvent input)
    {
        if (!Selecting) return false;
        if (input is InputEventMouseMotion motion)
        {
            if (anchor.HasValue && TryGround(motion.Position, out Vector3 hover)) selectionEnd = SelectionCell(hover);
            if (editing != null && TryGround(motion.Position, out Vector3 bend))
            {
                editing.Bent = true;
                editing.Bend = bend * 2f - (editing.Start + editing.End) * 0.5f;
            }
            return true;
        }
        if (input is not InputEventMouseButton mouse) return false;
        if (mouse.ButtonIndex == MouseButton.Right)
        {
            if (mouse.Pressed && repositioning)
            {
                repositioning = false;
                return true;
            }
            if (mouse.Pressed && placingRoute && selected.Count > 0 && TryGround(mouse.Position, out Vector3 end))
                PlaceRoute(end);
            return true;
        }
        if (mouse.ButtonIndex != MouseButton.Left) return false;
        if (mouse.Pressed && repositioning && selected.Count > 0)
        {
            if (TryGround(mouse.Position, out Vector3 destination)) Reposition(destination);
            return true;
        }
        if (mouse.Pressed && placingRoute && selected.Count > 0)
        {
            if (TryGround(mouse.Position, out Vector3 end)) PlaceRoute(end);
            return true;
        }
        if (mouse.Pressed)
        {
            drawn.Clear();
            foreach (var soldier in selected)
            {
                var order = For(soldier);
                if (order == null || order.Mode != Behavior.OpeningOrder || order.Hold > 0f || order.Patrol || !drawn.Add(order)) continue;
                for (int i = 0; i < 16; i++)
                {
                    Vector2 a = Screen(order.Point(i / 16f)), b = Screen(order.Point((i + 1) / 16f));
                    if (Geometry2D.GetClosestPointToSegment(mouse.Position, a, b).DistanceSquaredTo(mouse.Position) > 81f) continue;
                    editing = order;
                    return true;
                }
            }
            if (TryGround(mouse.Position, out Vector3 point)) anchor = selectionEnd = SelectionCell(point);
        }
        else
        {
            if (anchor is Vector2I start && TryGround(mouse.Position, out Vector3 point))
            {
                var area = SelectionArea(start, SelectionCell(point));
                refreshPriority = true;
                selected.Clear();
                foreach (var soldier in Soldiers)
                    if (soldier.Faction == Faction && area.HasPoint(SelectionCell(soldier.Position()))) selected.Add(soldier);
            }
            anchor = null;
            if (editing != null) OrdersChanged?.Invoke();
            editing = null;
        }
        return true;
    }

    private Vector2I SelectionCell(Vector3 point) => new(
        Mathf.FloorToInt(point.X / SelectionGridSize), Mathf.FloorToInt(point.Z / SelectionGridSize));

    private static Rect2I SelectionArea(Vector2I start, Vector2I end)
    {
        var min = new Vector2I(Mathf.Min(start.X, end.X), Mathf.Min(start.Y, end.Y));
        var max = new Vector2I(Mathf.Max(start.X, end.X), Mathf.Max(start.Y, end.Y));
        return new Rect2I(min, max - min + Vector2I.One);
    }

    private Vector2 Screen(Vector3 point) => Painter != null
        ? Painter.Camera.UnprojectPosition(Painter.OnPreviewTerrain(point) + Vector3.Up * 0.1f)
        : EditorCamera.UnprojectPosition(EditorSurface(point) + Vector3.Up * 0.1f);

    public override void _Process(double delta)
    {
        if (Painter != null) Visible = Painter.Visible;
        UpdatePopup();
        if (!Visible || (!Selecting && orders.Count == 0)) return;
        if (!Input.IsMouseButtonPressed(MouseButton.Left))
        {
            anchor = null;
            if (editing != null) OrdersChanged?.Invoke();
            editing = null;
        }
        QueueRedraw();
    }

    private void UpdatePopup()
    {
        if (orderPopup == null) return;
        orderPopup.Visible = Visible && Selecting && selected.Count > 0 && anchor == null && editing == null;
        if (targetingScroll != null)
        {
            targetingScroll.Visible = orderPopup.Visible;
            if (targetingScroll.Visible)
            {
                if (refreshPriority)
                {
                    targetingDock.RefreshDeployment(targetingCatalog, Painter.Layout, selected);
                    refreshPriority = false;
                }
                Vector2 viewport = GetViewportRect().Size;
                float width = Mathf.Max(400f, targetingDock.GetCombinedMinimumSize().X + 18f);
                float height = Mathf.Min(targetingDock.GetCombinedMinimumSize().Y + 2f, Mathf.Max(100f, viewport.Y - 245f));
                targetingScroll.Size = new Vector2(width, height);
                targetingScroll.Position = new Vector2(Mathf.Max(8f, viewport.X - width - 12f),
                    Mathf.Max(8f, viewport.Y - height - 175f));
            }
        }
        if (!orderPopup.Visible) return;
        if (afterCombat != null)
        {
            AfterCombat? value = null;
            bool mixed = false;
            foreach (var soldier in selected)
            {
                var order = For(soldier);
                if (order != null && order.Mode is not (Behavior.Guard or Behavior.HardGuard)) continue;
                var current = order?.After ?? AfterCombat.StayStill;
                mixed |= value.HasValue && value.Value != current;
                value ??= current;
            }
            afterCombat.Disabled = !value.HasValue;
            int index = mixed ? -1 : (int)(value ?? AfterCombat.StayStill);
            if (afterCombat.Selected != index) afterCombat.Select(index);
        }
        if (reposition != null) reposition.Text = repositioning ? "Click new position" : "Reposition";
        move.Text = placingRoute && !patrolDestination ? "Click destination" : "Order move";
        patrol.Text = placingRoute && patrolDestination ? "Click patrol point" : "Patrol";
        Vector2 bounds = GetViewportRect().Size;
        float bottom = float.NegativeInfinity, left = float.PositiveInfinity, right = float.NegativeInfinity;
        foreach (var soldier in selected)
        {
            Vector2 point = Screen(soldier.Position());
            left = Mathf.Min(left, point.X);
            right = Mathf.Max(right, point.X);
            bottom = Mathf.Max(bottom, point.Y);
        }
        float popupY = Mathf.Clamp(bottom + 20f, 8f, Mathf.Max(8f, bounds.Y - orderPopup.Size.Y - 175f));
        float rightLimit = bounds.X - 8f;
        if (targetingScroll?.Visible == true && popupY + orderPopup.Size.Y > targetingScroll.Position.Y)
            rightLimit = Mathf.Min(rightLimit, targetingScroll.Position.X - 8f);
        orderPopup.Position = new Vector2(
            Mathf.Clamp((left + right - orderPopup.Size.X) * 0.5f, 8f, Mathf.Max(8f, rightLimit - orderPopup.Size.X)), popupY);
    }

    public override void _Draw()
    {
        if (!Visible || (Painter != null && (!Painter.Visible || Painter.Camera == null)) || (!Selecting && orders.Count == 0)) return;
        if (anchor is Vector2I start)
        {
            var area = SelectionArea(start, selectionEnd);
            Vector2 min = (Vector2)area.Position * SelectionGridSize;
            Vector2 max = (Vector2)area.End * SelectionGridSize;
            Vector2[] corners =
            {
                Screen(new Vector3(min.X, 0f, min.Y)),
                Screen(new Vector3(max.X, 0f, min.Y)),
                Screen(new Vector3(max.X, 0f, max.Y)),
                Screen(new Vector3(min.X, 0f, max.Y))
            };
            Color tint = Factions.Color(Faction).Lightened(0.4f);
            DrawColoredPolygon(corners, new Color(tint.R, tint.G, tint.B, 0.15f));
            for (int i = 0; i < corners.Length; i++)
                DrawLine(corners[i], corners[(i + 1) % corners.Length], tint, 1f, true);
        }
        drawn.Clear();
        foreach (var soldier in Soldiers)
        {
            if (Selecting && selected.Contains(soldier))
                DrawArc(Screen(soldier.Position()), 6f, 0f, Mathf.Tau, 16, Factions.Color(Faction).Lightened(0.4f), 1.5f, true);
            var order = For(soldier);
            if (OffenseEditor && !EditorCamera.IsPositionBehind(soldier.Position()))
                DrawBehavior(Screen(soldier.Position()), order?.Mode ?? Behavior.Guard);
            if (order == null || order.Mode != Behavior.OpeningOrder || !drawn.Add(order)) continue;
            if (order.Hold > 0f)
                DrawString(ThemeDB.FallbackFont, Screen(soldier.Position()) + new Vector2(8f, -8f), $"Hold {order.Hold:0}s");
            else
            {
                const float spacing = 9f;
                float next = 0f;
                Vector2 a = Screen(order.Start);
                for (int i = 1; i <= 24; i++)
                {
                    Vector2 b = Screen(order.Point(i / 24f));
                    float length = a.DistanceTo(b);
                    if (length > 0.001f)
                    {
                        for (; next < length; next += spacing)
                            DrawCircle(a.Lerp(b, next / length), 1.4f, new Color(0.94f, 0.97f, 1f, 0.84f));
                        next -= length;
                    }
                    a = b;
                }
                DrawCircle(Screen(order.End), 3.5f, Colors.White);
                if (order.Patrol)
                    DrawString(ThemeDB.FallbackFont, Screen(order.End) + new Vector2(7f, -5f), "Patrol");
            }
        }
    }
    private void DrawBehavior(Vector2 center, Behavior behavior)
    {
        if (behavior is Behavior.AutoAttack or Behavior.OpeningOrder)
        {
            DrawLine(center + new Vector2(-2, 3), center + new Vector2(3, -3), Colors.White, 1.4f, true);
            DrawLine(center + new Vector2(-3, 0), center + new Vector2(0, 3), Colors.White, 1.25f, true);
            return;
        }

        Vector2[] shield = { center + new Vector2(-3, -3), center + new Vector2(3, -3),
            center + new Vector2(3, 0), center + new Vector2(0, 4), center + new Vector2(-3, 0) };
        DrawColoredPolygon(shield, behavior == Behavior.HardGuard ? Colors.White : new Color(1f, 1f, 1f, 0.82f));
        if (behavior == Behavior.HardGuard)
            DrawLine(center + new Vector2(-1.5f, -0.5f), center + new Vector2(1.5f, -0.5f), Colors.Black, 1f, true);
    }
}
