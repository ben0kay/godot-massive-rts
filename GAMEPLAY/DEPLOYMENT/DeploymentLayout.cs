// Editable starting placements on a grid independent of the combat index.
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

public readonly record struct SoldierPlacement(int X, int Z, byte Faction, byte Type, float GridSize = DeploymentLayout.CellSize)
{
    internal Vector3? AuthoredPosition { get; init; }
    internal Vector2 AuthoredFacing { get; init; }

    public Vector3 Position() => AuthoredPosition ?? new Vector3(
        (X / (float)DeploymentLayout.SoldierSubdivisions + 0.5f) * GridSize, 0,
        (Z / (float)DeploymentLayout.SoldierSubdivisions + 0.5f) * GridSize);
}

public sealed class DeploymentLayout
{
    public const float CellSize = 2f;
    public const float LegacyCellSize = 2.1f;
    public const float WorldHalfWidth = 2500f;
    public static int CellHalfWidth(float gridSize) => (int)(WorldHalfWidth / gridSize);
    public const int SoldierSubdivisions = 40;
    public float GridSize { get; }
    public float SoldierStep => GridSize / SoldierSubdivisions;
    public int HalfWidth => CellHalfWidth(GridSize);
    private int SoldierBoundary => HalfWidth * SoldierSubdivisions;
    private readonly List<SoldierPlacement> placements = new();
    private readonly long[] factionStrength = new long[Factions.Count];
    private readonly int[] factionCounts = new int[Factions.Count];

    private readonly int[] typeCounts;

    internal int CountForType(byte type) => typeCounts[type];
    internal long StrengthOf(int faction) => factionStrength[faction];
    internal int CountForFaction(int faction) => factionCounts[faction];

    private void Tally(SoldierPlacement placement, int change)
    {
        factionCounts[placement.Faction] += change;
        typeCounts[placement.Type] += change;
        factionStrength[placement.Faction] += change * (long)catalog.BattleRating(placement.Type);
    }
    private readonly Dictionary<Vector2I, int> slots = new();
    private readonly Dictionary<Vector2I, List<Vector2I>> soldierBuckets = new();
    private readonly RuntimeUnitCatalog catalog;

    private static Vector2I Bucket(Vector2I point) => new(
        Mathf.FloorToInt(point.X / (float)SoldierSubdivisions + 0.5f),
        Mathf.FloorToInt(point.Y / (float)SoldierSubdivisions + 0.5f));
    public ObstacleLayout Obstacles { get; private set; }

    // =========================================================
    internal static IEnumerable<Vector2I> RectangleSoldierSlots(ObstacleRectangle area, float spread, float footprint,
        bool evenlySpaced = false, long placementLimit = long.MaxValue) =>
        RectangleSoldierSlots(area, spread, footprint, evenlySpaced, placementLimit, out _, int.MaxValue);

    // Preview and commit share the same grid. Large previews sample the actual slots
    // across the rectangle rather than taking only the first few rows.
    internal static IEnumerable<Vector2I> RectangleSoldierSlots(ObstacleRectangle area, float spread, float footprint,
        bool evenlySpaced, long placementLimit, out long slotCount, int sampleLimit)
    {
        int subdivisions = SoldierSubdivisions;
        float step = area.GridSize / subdivisions;
        int stride = Mathf.Max(1, Mathf.Max(Mathf.RoundToInt(spread * subdivisions),
            Mathf.CeilToInt(footprint * 2f / step)));
        int spanX = area.Width * subdivisions - subdivisions / 2;
        int spanZ = area.Depth * subdivisions - subdivisions / 2;
        int startX = area.X * subdivisions, startZ = area.Z * subdivisions;
        int countX = (spanX + stride - 1) / stride, countZ = (spanZ + stride - 1) / stride;
        if (evenlySpaced)
        {
            // Soldier coordinates are measured from cell centers. Fit the full footprint
            // inside the dragged rectangle before distributing the slots across it.
            int inset = Mathf.CeilToInt(footprint / step);
            stride = Mathf.Max(subdivisions, 2 * inset);
            startX += inset - subdivisions / 2;
            startZ += inset - subdivisions / 2;
            spanX = area.Width * subdivisions - 2 * inset;
            spanZ = area.Depth * subdivisions - 2 * inset;
            countX = spanX < 0 ? 0 : spanX / stride + 1;
            countZ = spanZ < 0 ? 0 : spanZ / stride + 1;
        }
        long capacity = (long)countX * countZ;
        long total = evenlySpaced ? System.Math.Min(capacity, placementLimit) : capacity;
        if (total > 100_000)
            throw new System.InvalidOperationException("Rectangle exceeds 100,000 placement positions. Use a smaller area or wider spacing.");
        slotCount = System.Math.Max(0, total);
        if (total <= 0) return System.Array.Empty<Vector2I>();

        int rows = countZ;
        if (total < capacity)
        {
            // Choose enough rows to fit the roster, with a row count proportional to
            // the rectangle's aspect ratio. Each row spans its full usable width.
            int minimumRows = (int)((total + countX - 1) / countX);
            int preferredRows = Mathf.RoundToInt(Mathf.Sqrt((float)total * countZ / countX));
            rows = Mathf.Clamp(preferredRows, minimumRows, (int)System.Math.Min(countZ, total));
        }
        return Enumerate();

        IEnumerable<Vector2I> Enumerate()
        {
            int samples = (int)System.Math.Min(total, System.Math.Max(1, sampleLimit));
            int sample = 0;
            long next = SampleIndex(0);
            for (int z = 0; z < rows && sample < samples; z++)
            {
                long first = z * total / rows, end = (z + 1L) * total / rows;
                int columns = (int)(end - first);
                while (sample < samples && next < end)
                {
                    int x = (int)(next - first);
                    yield return new Vector2I(startX + Offset(x, columns, spanX), startZ + Offset(z, rows, spanZ));
                    if (++sample < samples) next = SampleIndex(sample);
                }
            }

            long SampleIndex(int index)
            {
                if (samples == total) return index;
                long first = index * total / samples, end = (index + 1L) * total / samples;
                // A deterministic offset within each stratum avoids column aliasing.
                uint hash = unchecked((uint)(index + 1) * 2654435761u);
                return first + (long)(hash % (uint)(end - first));
            }
        }

        int Offset(int index, int count, int span) => !evenlySpaced ? index * stride :
            count == 1 ? span / 2 : (int)((long)index * span / (count - 1));
    }

    public const int MaxBuildings = 64;
    private readonly RuntimeBuildingCatalog buildings;
    private readonly List<BuildingPlacement> defenses = new();
    public IReadOnlyList<BuildingPlacement> Defenses => defenses;
    public ObstacleField CollisionField { get; private set; }

    public DeploymentLayout(RuntimeUnitCatalog catalog, RuntimeBuildingCatalog buildings, float gridSize = CellSize)
    {
        GridSize = gridSize;
        Obstacles = new ObstacleLayout(gridSize);
        this.catalog = catalog;
        typeCounts = new int[catalog.Count];
        this.buildings = buildings;
    }

    // =========================================================
    // Walls and buildings keep separate authoring records and share the compiled navigation index.
    public void RebuildCollision()
    {
        if (defenses.Count == 0) { CollisionField = Obstacles.Field; return; }
        var walls = Obstacles.Field;
        int count = walls?.RectangleCount ?? 0;
        int solids = 0;
        foreach (var defense in defenses) if (!buildings[defense.Type].ProximityMine) solids++;
        if (solids == 0) { CollisionField = walls; return; }
        var rectangles = new ObstacleRectangle[count + solids];
        if (walls != null) walls.Rectangles.CopyTo(rectangles);
        foreach (var defense in defenses)
            if (!buildings[defense.Type].ProximityMine) rectangles[count++] = defense.Footprint(buildings) with { Source = ObstacleSource.Structure };
        CollisionField = new ObstacleField(rectangles);
    }

    public bool CanPlaceDefense(BuildingPlacement placement)
    {
        if (placement.Faction >= Factions.Count || (uint)placement.Type >= (uint)buildings.Count ||
            defenses.Count >= MaxBuildings) return false;
        ObstacleRectangle area = placement.Footprint(buildings);
        if (!area.IsValid) return false;
        if (Obstacles.Field != null)
            foreach (var wall in Obstacles.Field.Rectangles)
                if (Overlaps(area, wall)) return false;
        foreach (var defense in defenses)
            if (Overlaps(area, defense.Footprint(buildings))) return false;

        int padding = Mathf.CeilToInt(catalog.MaxFootprint / GridSize);
        for (int z = area.Z - padding; z < area.Z + area.Depth + padding; z++)
        for (int x = area.X - padding; x < area.X + area.Width + padding; x++)
        {
            if (!soldierBuckets.TryGetValue(new Vector2I(x, z), out var bucket)) continue;
            foreach (var key in bucket)
            {
                SoldierPlacement soldier = placements[slots[key]];
                Vector2 point = ObstacleField.Xz(soldier.Position());
                Vector2 closest = point.Max(area.Min).Min(area.Max);
                float radius = catalog[soldier.Type].Footprint;
                if (point.DistanceSquaredTo(closest) <= radius * radius) return false;
            }
        }
        return true;
    }

    public bool TryPlaceDefense(BuildingPlacement placement)
    {
        if (!CanPlaceDefense(placement)) return false;
        defenses.Add(placement);
        RebuildCollision();
        return true;
    }

    public bool TryEraseDefense(Vector2I cell)
    {
        int index = defenses.FindIndex(defense => Overlaps(defense.Footprint(buildings),
            new ObstacleRectangle(cell.X, cell.Y, 1, 1) { GridSize = GridSize }));
        if (index < 0) return false;
        defenses.RemoveAt(index);
        RebuildCollision();
        return true;
    }

    private static bool Overlaps(ObstacleRectangle a, ObstacleRectangle b) =>
        a.X < b.X + b.Width && b.X < a.X + a.Width && a.Z < b.Z + b.Depth && b.Z < a.Z + a.Depth;

    public bool TryGet(Vector2I cell, out SoldierPlacement placement)
    {
        if (slots.TryGetValue(cell, out int slot))
        {
            placement = placements[slot];
            return true;
        }
        placement = default;
        return false;
    }

    private readonly Dictionary<Vector2I, byte> targetPriorities = new();
    private readonly Dictionary<Vector2I, TagTargeting> tagTargeting = new();
    internal TagTargeting TagTargetingFor(SoldierPlacement soldier) =>
        tagTargeting.GetValueOrDefault(new Vector2I(soldier.X, soldier.Z));

    internal void SetTagTargeting(SoldierPlacement soldier, TagTargeting settings)
    {
        var cell = new Vector2I(soldier.X, soldier.Z);
        if (!slots.TryGetValue(cell, out int slot) || placements[slot] != soldier) return;
        if (settings == default) tagTargeting.Remove(cell);
        else tagTargeting[cell] = settings;
    }
    internal byte TargetPriority(SoldierPlacement soldier) => targetPriorities.GetValueOrDefault(new Vector2I(soldier.X, soldier.Z));
    internal void SetTargetPriority(SoldierPlacement soldier, byte priority)
    {
        var cell = new Vector2I(soldier.X, soldier.Z);
        if (!slots.TryGetValue(cell, out int slot) || placements[slot] != soldier) return;
        if (priority == 0) targetPriorities.Remove(cell);
        else targetPriorities[cell] = priority;
    }

    public IReadOnlyList<SoldierPlacement> Placements => placements;

    internal bool CanPaint(SoldierPlacement placement)
    {
        if (placement.X < -SoldierBoundary - SoldierSubdivisions / 2 || placement.X >= SoldierBoundary - SoldierSubdivisions / 2 ||
            placement.Z < -SoldierBoundary - SoldierSubdivisions / 2 || placement.Z >= SoldierBoundary - SoldierSubdivisions / 2 ||
            placement.Faction >= Factions.Count || placement.Type >= catalog.Count) return false;

        var cell = new Vector2I(placement.X, placement.Z);
        float radius = catalog[placement.Type].Footprint;
        Vector3 position = placement.Position();
        float edge = HalfWidth * GridSize;
        if (Mathf.Abs(position.X) + radius > edge || Mathf.Abs(position.Z) + radius > edge) return false;

        if (CollisionField?.IntersectsCircle(ObstacleField.Xz(position), radius) == true) return false;

        Vector2I center = Bucket(cell);
        int extent = Mathf.CeilToInt((radius + catalog.MaxFootprint) / GridSize);
        for (int z = center.Y - extent; z <= center.Y + extent; z++)
        for (int x = center.X - extent; x <= center.X + extent; x++)
        {
            if (!soldierBuckets.TryGetValue(new Vector2I(x, z), out var neighbors)) continue;
            foreach (var neighbor in neighbors)
            {
                if (neighbor == cell) continue;
                float spacing = radius + catalog[placements[slots[neighbor]].Type].Footprint;
                float dx = (neighbor.X - cell.X) * SoldierStep, dz = (neighbor.Y - cell.Y) * SoldierStep;
                if (dx * dx + dz * dz < spacing * spacing) return false;
            }
        }

        return !TryGet(cell, out var existing) || existing != placement;
    }

    public bool TryPaint(SoldierPlacement placement, out int slot)
    {
        slot = -1;
        if (!CanPaint(placement)) return false;
        var cell = new Vector2I(placement.X, placement.Z);
        Vector2I center = Bucket(cell);
        if (slots.TryGetValue(cell, out slot))
        {
            if (placements[slot] != placement)
            {
                targetPriorities.Remove(cell);
                tagTargeting.Remove(cell);
            }
            Tally(placements[slot], -1);
            Tally(placement, 1);
            placements[slot] = placement;
            return true;
        }

        slot = placements.Count;
        slots.Add(cell, slot);
        if (!soldierBuckets.TryGetValue(center, out var bucket))
            soldierBuckets.Add(center, bucket = new List<Vector2I>());
        bucket.Add(cell);
        placements.Add(placement);
        Tally(placement, 1);
        return true;
    }

    public bool TryErase(Vector2I cell, out int slot)
    {
        if (!slots.Remove(cell, out slot)) return false;
        targetPriorities.Remove(cell);
        tagTargeting.Remove(cell);
        var bucketKey = Bucket(cell);
        var bucket = soldierBuckets[bucketKey];
        bucket.Remove(cell);
        if (bucket.Count == 0) soldierBuckets.Remove(bucketKey);
        Tally(placements[slot], -1);
        int last = placements.Count - 1;
        if (slot != last)
        {
            SoldierPlacement moved = placements[last];
            placements[slot] = moved;
            slots[new Vector2I(moved.X, moved.Z)] = slot;
        }
        placements.RemoveAt(last);
        return true;
    }

    public bool TryEditObstacles(ObstacleRectangle area, bool erase, out string message)
    {
        if (!Obstacles.TryEdit(area, erase, out ObstacleLayout draft))
        {
            message = $"Obstacle edit exceeds battlefield bounds or the {ObstacleLayout.MaxCells:N0}-cell / {ObstacleLayout.MaxRectangles}-rectangle limit.";
            return false;
        }
        message = null;
        if (ReferenceEquals(draft, Obstacles)) return false;
        if (!erase && draft.Field != null)
        {
            foreach (var defense in defenses)
            {
                if (!Overlaps(area, defense.Footprint(buildings))) continue;
                message = "Obstacle overlaps a defense footprint.";
                return false;
            }
            foreach (SoldierPlacement placement in placements)
            {
                if (!draft.Field.IntersectsCircle(ObstacleField.Xz(placement.Position()), catalog[placement.Type].Footprint)) continue;
                message = "Obstacle overlaps a soldier’s footprint.";
                return false;
            }
        }
        Obstacles = draft;
        RebuildCollision();
        return true;
    }

    public void SetLoadedObstacles(ObstacleLayout obstacles)
    {
        Obstacles = obstacles;
        RebuildCollision();
    }

    public void Clear()
    {
        Obstacles = new ObstacleLayout(GridSize);
        CollisionField = null;
        defenses.Clear();
        placements.Clear();
        System.Array.Clear(factionStrength);
        System.Array.Clear(factionCounts);
        System.Array.Clear(typeCounts);
        slots.Clear();
        soldierBuckets.Clear();
        targetPriorities.Clear();
        tagTargeting.Clear();
    }
}
