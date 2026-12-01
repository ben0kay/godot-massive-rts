// Stores level-authored deployment rules independently from the player's army choices.
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

[GlobalClass]
public partial class AutoBattlerRules : Resource
{
    public enum ObjectiveType { EliminateEnemy, DestroyCitadel, ProtectCitadel }
    [Export] public Godot.Collections.Array<Vector2I> RedDisruptorCells { get; set; } = new();
    public enum DeploymentAxis { Disabled, X, Z }
    [Export] public DeploymentAxis LineAxis { get; set; }
    [Export] public float LineOffset { get; set; }
    [Export] public bool FlipBlueSide { get; set; }
    [Export] public bool MultiFactionDeployment { get; set; }
    [Export] public Godot.Collections.Dictionary<int, Godot.Collections.Array<Vector2I>> EnemyDeploymentCells { get; set; } = new();

    internal Godot.Collections.Array<Vector2I> ZoneCells(byte faction) =>
        faction == Factions.Blue ? BlueDeploymentCells :
        EnemyDeploymentCells.TryGetValue(faction, out var cells) ? cells : new();

    internal void SetZoneCells(byte faction, Godot.Collections.Array<Vector2I> cells)
    {
        if (faction == Factions.Blue) BlueDeploymentCells = cells;
        else if (cells.Count == 0) EnemyDeploymentCells.Remove(faction);
        else EnemyDeploymentCells[faction] = cells;
    }

    internal bool AllowsFormation(Vector3 position, float radius, byte faction, HashSet<Vector2I> zone = null)
    {
        if (!MultiFactionDeployment) return AllowsSide(position, radius, faction == Factions.Blue);
        zone ??= new HashSet<Vector2I>(ZoneCells(faction));
        return InsideZone(position, radius, zone);
    }

    internal static bool InsideZone(Vector3 position, float radius, HashSet<Vector2I> zone)
    {
        if (zone.Count == 0) return false;
        const float size = DeploymentLayout.CellSize;
        Vector2 point = ObstacleField.Xz(position);
        var lower = ((point - Vector2.One * radius) / size).Floor();
        var upper = ((point + Vector2.One * radius) / size).Floor();
        if (!zone.Contains(new Vector2I(Mathf.FloorToInt(point.X / size), Mathf.FloorToInt(point.Y / size)))) return false;
        for (int z = (int)lower.Y; z <= (int)upper.Y; z++)
        for (int x = (int)lower.X; x <= (int)upper.X; x++)
        {
            var cell = new Vector2I(x, z);
            if (zone.Contains(cell)) continue;
            var min = new Vector2(x * size, z * size);
            if (point.DistanceSquaredTo(point.Max(min).Min(min + Vector2.One * size)) < radius * radius) return false;
        }
        return true;
    }

    // =========================================================
    // The normal points from the legal Blue half towards the opposing half.
    // Freeform zones have no single front line, so face the battlefield centre.
    internal Vector2 BlueDeploymentFacing(Vector3 position)
    {
        if (!MultiFactionDeployment && LineAxis != DeploymentAxis.Disabled)
        {
            Vector2 normal = LineAxis == DeploymentAxis.X ? Vector2.Right : Vector2.Down;
            return FlipBlueSide ? -normal : normal;
        }
        Vector2 inward = -ObstacleField.Xz(position);
        return inward.LengthSquared() > 0.000001f ? inward.Normalized() : Vector2.Up;
    }

    public bool AllowsSide(Vector3 position, float clearance, bool blue)
    {
        if (MultiFactionDeployment || LineAxis == DeploymentAxis.Disabled) return true;
        float coordinate = LineAxis == DeploymentAxis.X ? position.X : position.Z;
        return blue != FlipBlueSide ? coordinate + clearance <= LineOffset : coordinate - clearance >= LineOffset;
    }

    public bool AllowsBlueDeployment(Vector3 position, float clearance)
    {
        if (MultiFactionDeployment) return AllowsFormation(position, clearance, Factions.Blue);
        if (!AllowsSide(position, clearance, blue: true)) return false;
        if (LineAxis != DeploymentAxis.Disabled && BlueDeploymentCells.Count == 0) return true;
        const float grid = DeploymentLayout.CellSize;
        return BlueDeploymentCells.Contains(new Vector2I(Mathf.FloorToInt(position.X / grid), Mathf.FloorToInt(position.Z / grid)));
    }

    [Export] public string RedReserveUnitId { get; set; } = "";
    [Export] public int RedFormationEdge { get; set; }
    [Export] public int RedReserveCount { get; set; }
    [Export] public float RedReserveSeconds { get; set; } = 30f;
    [Export(PropertyHint.Range, "-100,100,1")] public float RedReserveEdgeOffset { get; set; }

    [Export] public ObjectiveType Objective { get; set; }
    [Export(PropertyHint.Range, "0,64,1")] public int BlueVWings { get; set; }
    [Export(PropertyHint.Range, "0,64,1")] public int RedVWings { get; set; }
    [Export] public Vector2[] BlueVWingStarts { get; set; } = System.Array.Empty<Vector2>();
    [Export] public Vector2[] RedVWingStarts { get; set; } = System.Array.Empty<Vector2>();
    [Export] public Godot.Collections.Dictionary<string, Vector2[]> BlueAircraftStarts { get; set; } = new();
    [Export] public Godot.Collections.Dictionary<string, Vector2[]> RedAircraftStarts { get; set; } = new();
    [Export] public Godot.Collections.Dictionary<int, Vector2> OpeningBombOrders { get; set; } = new();
    public enum ArmySelectionMode { FixedRoster, CreditBudget }
    internal const int DefaultSkirmishCredits = 1000;
    [Export] public ArmySelectionMode SkirmishMode { get; set; }
    [Export] public int SkirmishCredits { get; set; } = DefaultSkirmishCredits;

    [Export] public Godot.Collections.Dictionary<string, int> SkirmishArmy { get; set; } = new();
    internal void SetDefaultSkirmishArmy()
    {
        SkirmishArmy[RuntimeUnitCatalog.CircleId] = 40;
        SkirmishArmy[RuntimeUnitCatalog.SquareId] = 16;
        SkirmishArmy[RuntimeUnitCatalog.TriangleId] = 12;
        SkirmishArmy[RuntimeUnitCatalog.SiegeRamId] = 2;
        SkirmishArmy[RuntimeUnitCatalog.InterceptorId] = 4;
    }

    [Export] public int BlueUnitLimit { get; set; } = 200;
    [Export] public string[] AllowedBlueUnitIds { get; set; } = System.Array.Empty<string>();
    [Export] public Godot.Collections.Array<Vector2I> BlueDeploymentCells { get; set; } = new();

    // Each group stores its start, end, bend and (hold seconds, bent flag, member count),
    // followed by the authored ground positions of its members.
    [Export] public Vector3[] RedOpeningOrders { get; set; } = System.Array.Empty<Vector3>();

    internal static Vector2 RedOrderKey(Vector3 point) => ObstacleField.Xz(point).Snapped(Vector2.One * 0.001f);

    internal Dictionary<Vector2, DeploymentOrderOverlay.Order> ReadRedOrders()
    {
        var orders = new Dictionary<Vector2, DeploymentOrderOverlay.Order>();
        for (int i = 0; i + 4 <= RedOpeningOrders.Length;)
        {
            var start = RedOpeningOrders[i++];
            var end = RedOpeningOrders[i++];
            var bend = RedOpeningOrders[i++];
            var settings = RedOpeningOrders[i++];
            if (settings.Z < 1 || settings.Z > RedOpeningOrders.Length - i || !float.IsFinite(settings.Z)) break;
            var order = new DeploymentOrderOverlay.Order
                { Start = start, End = end, Bend = bend, Hold = settings.X, Bent = ((int)settings.Y & 1) != 0, Mode = (DeploymentOrderOverlay.Behavior)(((int)settings.Y >> 1) & 3),
                    After = (DeploymentOrderOverlay.AfterCombat)(((int)settings.Y >> 3) & 3), Patrol = ((int)settings.Y & 32) != 0 };
            for (int n = 0; n < (int)settings.Z; n++)
                orders[RedOrderKey(RedOpeningOrders[i++])] = order;
        }
        return orders;
    }

    internal static Vector3[] WriteRedOrders(Dictionary<SoldierPlacement, DeploymentOrderOverlay.Order> orders)
    {
        var groups = new Dictionary<DeploymentOrderOverlay.Order, List<Vector3>>();
        foreach (var (soldier, order) in orders)
        {
            if (!groups.TryGetValue(order, out var members)) groups.Add(order, members = new());
            members.Add(soldier.Position());
        }

        var data = new List<Vector3>();
        foreach (var (order, members) in groups)
        {
            data.Add(order.Start);
            data.Add(order.End);
            data.Add(order.Bend);
            data.Add(new Vector3(order.Hold, (order.Patrol ? 32 : 0) | ((int)order.After << 3) | ((int)order.Mode << 1) | (order.Bent ? 1 : 0), members.Count));
            data.AddRange(members);
        }
        return data.ToArray();
    }
}
