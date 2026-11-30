// Handles clicks, formation drags, and radial orders for points or drawn formations.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

public partial class BenchmarkArena
{
    private enum RightGesture { None, Pending, Radial, Formation, FormationRadial, Consumed }
    private RightGesture rightGesture;
    private static readonly LiveOrder[] RadialOrders =
    {
        LiveOrder.AttackMove, LiveOrder.Bombard, LiveOrder.StandGround, LiveOrder.GuardArea, LiveOrder.Pincer
    };
    private static readonly string[] RadialLabels =
    {
        "Attack Move", "Bombard", "Stand Ground", "Guard Area", "Pincer"
    };
    private static readonly LiveOrder[] FormationOrders =
    {
        LiveOrder.Move, LiveOrder.AttackMove, LiveOrder.StandGround, LiveOrder.GuardArea
    };
    private static readonly string[] FormationLabels = { "Move", "Attack Move", "Stand Ground", "Guard Area" };
    private Vector2 rightPress, rightPointer, radialCenter, formationRestPoint;
    private ulong formationRestAt;
    private Vector3 rightGround, formationEnd;
    private ulong rightPressedAt;
    private int[] gestureUnits;
    private float formationSpacing;
    private bool formationValid, gestureFreeform, bombardAvailable;
    private static readonly Color LegalSlot = new("91ddffb0"), BlockedSlot = new("f07777b0");
    private readonly FreeformFormation gestureStroke = new();

    private bool HandleRightGesture(InputEventMouseButton mouse)
    {
        if (mouse.Pressed)
        {
            if (liveSelection.Count == 0 || liveDrag.HasValue) return false;
            if (liveTool != null)
            {
                CancelLivePreview();
                RefreshLiveSelection();
                rightGesture = RightGesture.Consumed;
                return true;
            }
            if (!painter.TryGround(mouse.Position, out rightGround) || !InsideLiveMap(rightGround)) return false;
            rightPress = rightPointer = mouse.Position;
            rightPressedAt = Time.GetTicksMsec();
            gestureFreeform = mouse.ShiftPressed;
            rightGesture = RightGesture.Pending;
            return true;
        }
        if (rightGesture == RightGesture.None) return false;
        UpdateRightGesture(mouse.Position);
        if (rightGesture == RightGesture.Pending && !gestureFreeform && HeldLongEnough()) OpenRadial();
        switch (rightGesture)
        {
            case RightGesture.Pending:
                if (gestureFreeform) AppendLiveWaypoint(rightGround);
                else ContextClick(rightPress);
                break;
            case RightGesture.Radial:
                int sector = RadialSector(RadialOrders.Length);
                if (sector >= 0) IssueRadial(RadialOrders[sector]);
                break;
            case RightGesture.Formation:
                if (formationValid)
                    IssueFormation(Input.IsPhysicalKeyPressed(Key.K) ? LiveOrder.AttackMove : LiveOrder.Move);
                break;
            case RightGesture.FormationRadial:
                int formationSector = RadialSector(FormationOrders.Length);
                if (formationSector >= 0) IssueFormation(FormationOrders[formationSector]);
                break;
        }
        CancelRightGesture();
        return true;
    }

    private void AdvanceRightGesture()
    {
        if (rightGesture == RightGesture.None) return;
        if (!Input.IsMouseButtonPressed(MouseButton.Right) || !GetWindow().HasFocus() ||
            !campaignBattleRunning || tacticalHud?.Visible != true || camera.FreeRoam || liveSelection.Count == 0)
        {
            CancelRightGesture();
            return;
        }
        if (rightGesture == RightGesture.Pending && !gestureFreeform && HeldLongEnough()) OpenRadial();
        if (rightGesture == RightGesture.Formation && formationValid &&
            Time.GetTicksMsec() - formationRestAt >= Config.LiveRadialHoldSeconds * 1000)
        {
            rightGesture = RightGesture.FormationRadial;
            radialCenter = rightPointer;
        }
    }

    private bool HeldLongEnough() => Time.GetTicksMsec() - rightPressedAt >= Config.LiveRadialHoldSeconds * 1000;

    private void UpdateRightGesture(Vector2 pointer)
    {
        rightPointer = pointer;
        if (rightGesture == RightGesture.Pending &&
            pointer.DistanceSquaredTo(rightPress) > Config.LiveFormationDragPixels * Config.LiveFormationDragPixels)
        {
            rightGesture = RightGesture.Formation;
            CaptureFormation();
            formationRestAt = Time.GetTicksMsec();
            formationRestPoint = pointer;
            if (gestureFreeform) gestureStroke.Begin(rightGround);
        }
        if (rightGesture != RightGesture.Formation) return;
        formationValid = gestureUnits.Length > 0 && painter.TryGround(pointer, out formationEnd) && InsideLiveMap(formationEnd) &&
            ObstacleField.Xz(formationEnd - rightGround).LengthSquared() > .0001f;
        if (!formationValid || pointer.DistanceSquaredTo(formationRestPoint) > 9f)
        {
            formationRestAt = Time.GetTicksMsec();
            formationRestPoint = pointer;
        }
        if (formationValid && gestureFreeform) gestureStroke.Add(formationEnd);
    }

    private void OpenRadial()
    {
        rightGesture = RightGesture.Radial;
        radialCenter = rightPress;
        bombardAvailable = liveSelection.Any(id => units.LiveOrders.Controls(id) && ProjectileSystem.CanBombard(units, id));
    }

    private int RadialSector(int sectors)
    {
        Vector2 delta = rightPointer - radialCenter;
        if (delta.LengthSquared() < 29 * 29) return -1;
        int sector = Mathf.RoundToInt((delta.Angle() + Mathf.Pi / 2) / (Mathf.Tau / sectors));
        return (sector + sectors) % sectors;
    }

    private string RadialBlocked(LiveOrder kind) => kind switch
    {
        LiveOrder.Bombard when !bombardAvailable => "Select a unit with an indirect explosive primary weapon.",
        LiveOrder.Pincer when liveSelection.Count < 2 => "Pincer needs at least two units.",
        _ => null
    };

    private void IssueRadial(LiveOrder kind)
    {
        if (RadialBlocked(kind) is { } reason) { RefreshLiveSelection(reason); return; }
        if (kind == LiveOrder.Pincer)
        {
            liveTool = kind;
            PreviewLive(kind, rightGround);
        }
        else if (kind is LiveOrder.StandGround or LiveOrder.GuardArea)
            IssuePostFormation(kind, rightGround);
        else IssueCluster(kind, rightGround);
    }

    private void ContextClick(Vector2 screen)
    {
        var structure = PickStructure(screen);
        if (structure != null && structure.Faction != Factions.Blue)
        {
            IssueLive(LiveOrder.Focus, structure: structure);
            return;
        }
        int target = PickSoldier(screen, friendly: false);
        if (target >= 0) IssueLive(LiveOrder.Focus, target: target);
        else IssueCluster(LiveOrder.Move, rightGround);
    }

    // =========================================================
    // Append once per distinct shared route, preserving current legs and formation offsets.
    private void AppendLiveWaypoint(Vector3 target)
    {
        if (!InsideLiveMap(target)) return;
        target = units.OnTerrain(target);
        var extended = new Dictionary<LiveTacticalOrders.Route, LiveTacticalOrders.Route>();
        var fresh = new List<int>();
        int added = 0, excluded = 0;
        foreach (int id in liveSelection)
        {
            if (!units.LiveOrders.Controls(id)) continue;
            if (!units.LiveOrders.TryWaypointRoute(id, out var route, out var offset))
            {
                fresh.Add(id);
                continue;
            }
            if (route.Points.Length >= LiveTacticalOrders.MaxWaypoints ||
                !ValidGroundPoint(target + offset, catalog[units.Type[id]]))
            { excluded++; continue; }
            if (!extended.TryGetValue(route, out var next))
            {
                var points = new Vector3[route.Points.Length + 1];
                route.Points.CopyTo(points, 0);
                points[^1] = target;
                extended.Add(route, next = route with { Points = points });
            }
            units.LiveOrders.ExtendWaypointRoute(id, next);
            added++;
        }
        // Units without an existing move/attack-move begin a shared ordinary move.
        if (fresh.Count > 0)
        {
            fresh.Sort();
            float area = 0;
            foreach (int id in fresh)
            {
                float radius = catalog[units.Type[id]].Footprint + .15f;
                area += radius * radius;
            }
            float arrival = fresh.Count > 1 ? Mathf.Sqrt(area / .68f) : 0;
            var route = new LiveTacticalOrders.Route(new[] { target }, LiveCenter(fresh.ToArray()), arrival);
            float filled = 0;
            foreach (int id in fresh)
            {
                var stats = catalog[units.Type[id]];
                if (!ValidGroundPoint(target, stats)) { excluded++; continue; }
                float radius = stats.Footprint + .15f;
                filled += radius * radius;
                float stop = arrival > 0 ? Mathf.Max(0, Mathf.Sqrt(filled / .68f) - radius) : 0;
                units.LiveOrders.Queue(id, LiveOrder.Move, route, -1, null, Vector3.Zero, stop);
                added++;
            }
        }
        if (added > 0)
        {
            RecordAcceptedMedalCommand();
            liveOverlay.Ping(target);
        }
        RefreshLiveSelection($"Waypoint · {added:N0} ordered" +
            (excluded > 0 ? $" · {excluded:N0} blocked or route full" : ""));
    }

    private bool InsideLiveMap(Vector3 point) => Mathf.Abs(point.X) <= BattleBoundary && Mathf.Abs(point.Z) <= BattleBoundary;

    private void CaptureFormation()
    {
        gestureUnits = liveSelection.Where(units.LiveOrders.Controls).OrderBy(id => id).ToArray();
        formationSpacing = gestureUnits.Length == 0 ? 1 : gestureUnits.Max(id => catalog[units.Type[id]].Footprint) * 2 + .3f;
    }

    private void CancelRightGesture()
    {
        rightGesture = RightGesture.None;
        gestureUnits = null;
        formationValid = false;
        gestureStroke.Clear();
    }

    private (Vector3 Front, Vector3 Right, int Columns) CurrentFormation() =>
        CommandMovement.DragFormation(rightGround, formationEnd, gestureUnits.Length, formationSpacing);

    private void IssueFormation(LiveOrder kind)
    {
        var (front, right, columns) = CurrentFormation();
        bool useStroke = gestureFreeform && gestureStroke.Length >= formationSpacing * .5f;
        if (useStroke) { gestureStroke.Add(formationEnd, final: true); gestureStroke.BuildSlots(gestureUnits.Length, formationSpacing); }
        var route = new LiveTacticalOrders.Route(new[] { front }, LiveCenter(gestureUnits));
        int issued = 0;
        // Sort by the frontage axis to reduce crossings while filling the new ranks.
        Array.Sort(gestureUnits, (a, b) => CompareFormationUnits(a, b, right, columns));
        for (int i = 0; i < gestureUnits.Length; i++)
        {
            int id = gestureUnits[i];
            Vector3 slot = useStroke ? gestureStroke.Slots[i] :
                CommandMovement.Slot(front, right, columns, i, gestureUnits.Length, formationSpacing);
            if (!units.LiveOrders.Controls(id) || !ValidGroundPoint(slot, catalog[units.Type[id]])) continue;
            units.LiveOrders.Queue(id, kind, route, -1, null, slot - front);
            issued++;
        }
        if (issued > 0)
        {
            RecordAcceptedMedalCommand();
            liveOverlay.Ping(units.OnTerrain(front));
        }
        RefreshLiveSelection($"{issued:N0} formation orders · {gestureUnits.Length - issued:N0} blocked");
    }

    private void IssuePostFormation(LiveOrder kind, Vector3 point)
    {
        CaptureFormation();
        if (gestureUnits.Length == 0) return;
        Vector3 viewRight = camera.GlobalTransform.Basis.X;
        Vector3 right = new Vector3(viewRight.X, 0, viewRight.Z).Normalized();
        int columns = Mathf.CeilToInt(Mathf.Sqrt(gestureUnits.Length));
        int lastRow = (gestureUnits.Length - 1) / columns;
        Vector3 front = point - right.Cross(Vector3.Up) * (lastRow * .5f * formationSpacing);
        var route = new LiveTacticalOrders.Route(new[] { front }, LiveCenter(gestureUnits));
        int count = 0;
        for (int i = 0; i < gestureUnits.Length; i++)
        {
            int id = gestureUnits[i];
            Vector3 slot = CommandMovement.Slot(front, right, columns, i, gestureUnits.Length, formationSpacing);
            if (!ValidGroundPoint(slot, catalog[units.Type[id]])) continue;
            units.LiveOrders.Queue(id, kind, route, -1, null, slot - front);
            count++;
        }
        if (count > 0)
        {
            RecordAcceptedMedalCommand();
            liveOverlay.Ping(units.OnTerrain(point));
        }
        RefreshLiveSelection($"{kind} · {count:N0} ordered · {gestureUnits.Length - count:N0} blocked");
    }

    private int CompareFormationUnits(int a, int b, Vector3 right, int columns)
    {
        Vector3 depth = right.Cross(Vector3.Up);
        float rankSpacing = formationSpacing * Mathf.Max(1, columns / 3);
        int rank = Mathf.FloorToInt(units.Position[a].Dot(depth) / rankSpacing)
            .CompareTo(Mathf.FloorToInt(units.Position[b].Dot(depth) / rankSpacing));
        if (rank != 0) return rank;
        int side = units.Position[a].Dot(right).CompareTo(units.Position[b].Dot(right));
        return side != 0 ? side : a.CompareTo(b);
    }

    // =========================================================
    // Clicks share a destination and stagger arrival radii by occupied footprint area.
    private void IssueCluster(LiveOrder kind, Vector3 target)
    {
        int[] ids = liveSelection.Where(units.LiveOrders.Controls).OrderBy(id => id).ToArray();
        if (ids.Length == 0 || !InsideLiveMap(target)) return;
        bool bombard = kind == LiveOrder.Bombard;
        float area = 0;
        foreach (int id in ids)
        {
            float radius = catalog[units.Type[id]].Footprint + .15f;
            area += radius * radius;
        }
        bool cluster = !bombard && ids.Length > 1;
        float arrival = cluster ? Mathf.Sqrt(area / .68f) : 0;
        var shared = new LiveTacticalOrders.Route(new[] { units.OnTerrain(target) }, LiveCenter(ids), arrival);
        var alternate = new LiveTacticalOrders.Route[8];
        var placementByType = new LiveTacticalOrders.Route[catalog.Count];
        var testedType = new bool[catalog.Count];
        int issued = 0;
        float filled = 0;
        foreach (int id in ids)
        {
            var stats = catalog[units.Type[id]];
            float radius = stats.Footprint + .15f;
            filled += radius * radius;
            if (bombard && !ProjectileSystem.CanBombard(units, id)) continue;
            byte type = units.Type[id];
            if (!testedType[type])
            {
                testedType[type] = true;
                placementByType[type] = bombard || ValidGroundPoint(target, stats) ? shared :
                    cluster ? FindClusterSpace(target, shared, stats, alternate) : null;
            }
            var route = placementByType[type];
            if (route == null) continue;
            float stop = cluster ? Mathf.Max(0, Mathf.Sqrt(filled / .68f) - radius) : 0;
            if (!ReferenceEquals(route, shared)) stop *= .65f;
            units.LiveOrders.Queue(id, kind, route, -1, null, Vector3.Zero, stop);
            issued++;
        }
        if (issued > 0)
        {
            RecordAcceptedMedalCommand();
            liveOverlay.Ping(units.OnTerrain(target));
        }
        RefreshLiveSelection(issued == 0 && bombard ? "No selected weapon supports ground bombardment." :
            $"{kind} · {issued:N0} ordered · {ids.Length - issued:N0} excluded");
    }

    private LiveTacticalOrders.Route FindClusterSpace(Vector3 target, LiveTacticalOrders.Route shared,
        in UnitStats stats, LiveTacticalOrders.Route[] alternatives)
    {
        for (int i = 0; i < alternatives.Length; i++)
        {
            float angle = Mathf.Tau * i / alternatives.Length;
            Vector3 point = target + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * shared.ArrivalRadius * .65f;
            if (!ValidGroundPoint(point, stats)) continue;
            return alternatives[i] ??= new LiveTacticalOrders.Route(
                new[] { units.OnTerrain(point) }, shared.Center, shared.ArrivalRadius * .65f);
        }
        return null;
    }

    private void DrawLiveGesture(LiveCommandOverlay overlay)
    {
        if ((rightGesture is RightGesture.Formation or RightGesture.FormationRadial) && formationValid)
        {
            var (front, right, columns) = CurrentFormation();
            bool useStroke = gestureFreeform && gestureStroke.Length >= formationSpacing * .5f;
            if (useStroke) gestureStroke.BuildSlots(gestureUnits.Length, formationSpacing, previewLimit: 160);
            for (int i = 0; i < Math.Min(gestureUnits.Length, 160); i++)
            {
                Vector3 point = useStroke ? gestureStroke.Slots[i] :
                    CommandMovement.Slot(front, right, columns, i, gestureUnits.Length, formationSpacing);
                var stats = catalog[units.Type[gestureUnits[i]]];
                overlay.DrawGroundRing(units.OnTerrain(point), stats.Footprint, ValidGroundPoint(point, stats)
                    ? LegalSlot : BlockedSlot);
            }
        }
        if (rightGesture == RightGesture.Radial)
        {
            int selected = RadialSector(RadialOrders.Length);
            overlay.DrawRadial(radialCenter, RadialLabels, selected, i => RadialBlocked(RadialOrders[i]),
                selected < 0 ? "Release in center to cancel" : RadialBlocked(RadialOrders[selected]) ?? "Release to order");
        }
        else if (rightGesture == RightGesture.FormationRadial)
        {
            int selected = RadialSector(FormationOrders.Length);
            overlay.DrawRadial(radialCenter, FormationLabels, selected, _ => null,
                selected < 0 ? "Release in center to cancel" : "Release to order this formation");
        }
    }
}
