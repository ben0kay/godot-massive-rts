// Draws a single selected ground unit's terrain-aware nominal weapon reach.
using Godot;

namespace MassiveRts;

internal sealed class SelectedUnitRange
{
    private const int Segments = 64, MaxRadialSamples = 64, RefinementSteps = 8;
    private const float GroundLift = .06f;
    private static readonly Vector2[] Directions = BuildDirections();
    private readonly Vector2[] fill = new Vector2[Segments];
    private readonly Vector2[] edge = new Vector2[Segments + 1];
    private readonly Vector3[] boundary = new Vector3[Segments];
    private TerrainHeightField cachedTerrain;
    private Vector3 cachedOrigin;
    private float cachedRadius;
    private bool hasBoundary;

    private static Vector2[] BuildDirections()
    {
        var directions = new Vector2[Segments];
        for (int i = 0; i < Segments; i++)
        {
            float angle = i * Mathf.Tau / Segments;
            directions[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }
        return directions;
    }

    // =========================================================
    // Nominal distance only, not a line-of-sight or weapon-specific coverage map.
    internal void Draw(CanvasItem canvas, Camera3D camera, UnitState units, int id, float separationGap)
    {
        if ((uint)id >= (uint)units.Count || units.Health[id] <= 0f) return;
        int typeId = units.Type[id];
        ref readonly var type = ref units.Catalog[units.Type[id]];
        Vector3 origin = units.OnTerrain(units.Position[id]);
        Vector3 center = origin + Vector3.Up * GroundLift;
        if (camera.IsPositionBehind(center)) return;

        float radius = 0f;
        bool dense = units.InDenseForest(units.Position[id]);
        if (type.TargetsUnits || type.TargetsStructures)
        {
            if (type.Ranged || type.PrismBeam.Enabled)
            {
                if (!dense) radius = units.RangedReach(id, type);
            }
            else
            {
                int target = units.Target[id];
                float defender = (uint)target < (uint)units.Count && units.Health[target] > 0f
                    ? units.Catalog[units.Type[target]].Footprint : units.Catalog[RuntimeUnitCatalog.Circle].Footprint;
                if (!type.TargetsUnits) defender = 0f;
                radius = CombatSystem.MeleeContact(type.MeleeAttackRadius, defender, separationGap) + CombatSystem.MeleeContactTolerance;
            }
        }
        if (!dense)
        {
            float multiplier = units.ForestRangeMultiplier(units.Position[id]) * units.AttackMultiplier(id);
            foreach (var mount in units.Catalog.IndependentRockets(typeId))
                radius = Mathf.Max(radius, mount.MaximumRange * multiplier);
            if (units.Catalog.RoofWeaponFor(typeId) is { } roof)
                radius = Mathf.Max(radius, roof.Weapon.MaximumRange * multiplier);
            if (typeId == RuntimeUnitCatalog.Dreadnaught && units.Catalog.Definition(typeId).UseLegacyMiniguns)
            {
                var ranges = units.Catalog.DreadnaughtGuns.Max;
                for (int i = 0; i < 4; i++)
                    radius = Mathf.Max(radius, (float.IsFinite(ranges[i]) ? Mathf.Clamp(ranges[i], 1f, 100f) : 30f) * multiplier);
            }
        }
        if (!float.IsFinite(radius) || radius <= 0f) return;

        var terrain = units.Grounding?.Field;
        bool elevated = terrain?.HasElevation == true;
        if (elevated && (!hasBoundary || cachedTerrain != terrain || cachedOrigin != origin || cachedRadius != radius))
        {
            for (int i = 0; i < Segments; i++)
                boundary[i] = FindBoundary(terrain, origin, Directions[i], radius) + Vector3.Up * GroundLift;
            cachedTerrain = terrain;
            cachedOrigin = origin;
            cachedRadius = radius;
            hasBoundary = true;
        }

        for (int i = 0; i < Segments; i++)
        {
            Vector2 offset = Directions[i] * radius;
            Vector3 point = elevated ? boundary[i] : center + new Vector3(offset.X, 0f, offset.Y);
            if (camera.IsPositionBehind(point)) return;
            fill[i] = edge[i] = camera.UnprojectPosition(point);
        }
        edge[Segments] = edge[0];
        Color ink = Factions.Color(units.Faction[id]).Lightened(.35f);
        // A cliff or low camera angle can fold the projected boundary. Keep the
        // outline but avoid sending an invalid polygon to the canvas triangulator.
        if (!elevated || Geometry2D.TriangulatePolygon(fill).Length != 0)
            canvas.DrawColoredPolygon(fill, new Color(ink, .055f));
        canvas.DrawPolyline(edge, new Color(ink, .48f), 1.5f, true);
    }

    // =========================================================
    // Search inward from the maximum horizontal radius to find the outermost
    // sampled ground point inside the same 3D distance used for unit combat.
    // This also handles a hill followed by a lower, in-range valley.
    private static Vector3 FindBoundary(TerrainHeightField terrain, Vector3 origin, Vector2 direction, float radius)
    {
        float radiusSquared = radius * radius;
        Vector3 Point(float distance)
        {
            float x = origin.X + direction.X * distance, z = origin.Z + direction.Y * distance;
            return new Vector3(x, terrain.At(x, z), z);
        }

        Vector3 outer = Point(radius);
        // Allow tiny floating-point error at the nominal horizontal boundary.
        if (outer.DistanceSquaredTo(origin) <= radiusSquared + .0001f) return outer;
        int samples = Mathf.Clamp(Mathf.CeilToInt(radius / (TerrainHeightField.Spacing * .5f)), 1, MaxRadialSamples);
        float high = radius;
        float low = 0f;
        Vector3 inside = origin;
        for (int sample = 1; sample <= samples; sample++)
        {
            float distance = radius * (1f - sample / (float)samples);
            Vector3 point = Point(distance);
            if (point.DistanceSquaredTo(origin) <= radiusSquared)
            {
                low = distance;
                inside = point;
                break;
            }
            high = distance;
        }
        // Refine the bracket, always retaining an in-range ground point.
        for (int i = 0; i < RefinementSteps; i++)
        {
            float middle = (low + high) * .5f;
            Vector3 point = Point(middle);
            if (point.DistanceSquaredTo(origin) <= radiusSquared)
            {
                low = middle;
                inside = point;
            }
            else high = middle;
        }
        return inside;
    }
}
