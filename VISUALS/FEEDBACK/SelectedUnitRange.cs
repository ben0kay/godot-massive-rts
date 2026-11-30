// Draws a single selected ground unit's nominal weapon reach in the existing command overlay.
using Godot;

namespace MassiveRts;

internal sealed class SelectedUnitRange
{
    private const int Segments = 64;
    private static readonly Vector2[] Directions = BuildDirections();
    private readonly Vector2[] fill = new Vector2[Segments];
    private readonly Vector2[] edge = new Vector2[Segments + 1];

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
    // A horizontal, unit-centered radius rather than a costly LOS/terrain coverage map.
    internal void Draw(CanvasItem canvas, Camera3D camera, UnitState units, int id, float separationGap)
    {
        if ((uint)id >= (uint)units.Count || units.Health[id] <= 0f) return;
        int typeId = units.Type[id];
        ref readonly var type = ref units.Catalog[units.Type[id]];
        Vector3 center = units.OnTerrain(units.Position[id]) + Vector3.Up * .06f;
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

        // Keep the circle planar at the unit's ground height, so projected polygons
        // remain well formed even on abrupt cliffs and under free camera rotation.
        for (int i = 0; i < Segments; i++)
        {
            Vector2 offset = Directions[i] * radius;
            Vector3 point = center + new Vector3(offset.X, 0f, offset.Y);
            if (camera.IsPositionBehind(point)) return;
            fill[i] = edge[i] = camera.UnprojectPosition(point);
        }
        edge[Segments] = edge[0];
        Color ink = Factions.Color(units.Faction[id]).Lightened(.35f);
        canvas.DrawColoredPolygon(fill, new Color(ink, .055f));
        canvas.DrawPolyline(edge, new Color(ink, .48f), 1.5f, true);
    }
}
