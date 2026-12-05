// Builds shared per-angle movement occupancy once for a finalized battlefield.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

internal static class NaturalSlopeMovement
{
    // Keep the aggregate safety budget proportional to the per-angle ceiling.
    internal const int MaxSharedRectangles = NaturalSlopeOccupancy.MaxRectangles * 4;

    internal static bool Enabled(CommandSandbox map, SimulationSettings settings) =>
        map.LevelSettings?.EnableNaturalSlopeMovement == true && settings.EnableNaturalSlopeMovement;

    internal static void ValidateAuthored(CommandSandbox map, RuntimeUnitCatalog catalog, ObstacleField field)
    {
        if (field == null) return;
        var startingUnits = map.GetNodeOrNull<Node3D>("StartingUnits");
        if (startingUnits != null)
            foreach (Node child in startingUnits.GetChildren())
            {
                if (child is not CommandUnitPlacement group || !catalog.TryResolve(group.Unit?.Id, out byte type)) continue;
                var unit = catalog[type];
                var profile = field.ForUnit(unit);
                foreach (var point in group.Positions(unit.Footprint))
                    if (profile.IntersectsCircle(ObstacleField.Xz(point), unit.Footprint))
                        throw new InvalidOperationException($"Starting formation '{group.Name}' overlaps a slope too steep for {unit.Name}. Move the formation or adjust its terrain.");
            }

        if (map.GetNodeOrNull<Node3D>("StartingDefenses") is Node3D defenses)
            foreach (Node child in defenses.GetChildren())
                if (child is CommandLaserPlacement defense && Overlaps(field.Rectangles, defense.Footprint(defense.GlobalPosition)))
                    throw new InvalidOperationException($"Starting defense '{defense.Name}' overlaps a restricted natural slope. Move it or flatten its foundation.");

        if (map.AutoBattlerRules != null)
        {
            var reserves = RedReserveFormation.Groups(map)
                .Select(group => (Group: group, Type: catalog.TryResolve(group.Unit?.Id, out byte type) ? (int)type : -1))
                .Where(entry => entry.Type >= 0).ToArray();
            float widest = reserves.Select(entry => catalog[entry.Type].Footprint).DefaultIfEmpty(0f).Max();
            foreach (var (group, type) in reserves)
            {
                var unit = catalog[type];
                var profile = field.ForUnit(unit);
                var staging = group.GetParent<Node3D>();
                foreach (var point in group.Positions(unit.Footprint))
                {
                    var lane = RedReserveFormation.Project(staging.ToLocal(point), unit.Footprint, map, profile, 0f, widest);
                    if (!lane.Clear)
                        throw new InvalidOperationException($"Staged Red formation '{group.Name}' has a blocked or invalid entry lane. Check Red entry preview.");
                }
            }
            return;
        }
        var citadel = map.GetNodeOrNull<Node3D>("Citadel");
        Vector3 center = citadel?.GlobalPosition ?? new Vector3(-3, 0, -13);
        float grid = DeploymentLayout.CellSize;
        if (Overlaps(field.Rectangles, new ObstacleRectangle(Mathf.RoundToInt(center.X / grid - 2.5f),
            Mathf.RoundToInt(center.Z / grid - 2.5f), 5, 5)))
            throw new InvalidOperationException("The Citadel overlaps a restricted natural slope. Move it or flatten its foundation.");

        var fabricators = map.GetNodeOrNull<Node3D>("StartingFabricators");
        if (fabricators != null)
            foreach (Node child in fabricators.GetChildren())
                if (child is Node3D marker) ValidateFabricator(marker);
        if (map.GetNodeOrNull<Marker3D>("HostileFabricator") is Marker3D hostile) ValidateFabricator(hostile);

        void ValidateFabricator(Node3D marker)
        {
            int cells = CommandStructure.FabricatorCells;
            Vector3 position = marker.GlobalPosition;
            var footprint = new ObstacleRectangle(Mathf.RoundToInt(position.X / grid - cells * .5f),
                Mathf.RoundToInt(position.Z / grid - cells * .5f), cells, cells);
            if (Overlaps(field.Rectangles, footprint))
                throw new InvalidOperationException($"Starting fabricator '{marker.Name}' overlaps a restricted natural slope. Move it or flatten its foundation.");
        }

        if (map.SpawnDefaultBlueSquad)
        {
            var unit = catalog[RuntimeUnitCatalog.Circle];
            var spawn = map.GetNodeOrNull<Marker3D>("BlueSpawn");
            float spacing = 2f * unit.Footprint + .3f;
            Vector3 start = spawn?.GlobalPosition ?? Vector3.Back * -1.5f * spacing;
            Vector3 front = new Basis(Vector3.Up, spawn?.GlobalRotation.Y ?? 0f).X;
            var profile = field.ForUnit(unit);
            for (int i = 0; i < CommandMovement.SquadSize; i++)
            {
                Vector3 point = CommandMovement.Slot(start, front, CommandMovement.DefaultColumns,
                    i, CommandMovement.SquadSize, spacing);
                if (profile.IntersectsCircle(ObstacleField.Xz(point), unit.Footprint))
                    throw new InvalidOperationException("The default Blue squad overlaps a restricted natural slope. Move BlueSpawn or flatten the spawn area.");
            }
        }
    }

    internal static bool Overlaps(ReadOnlySpan<ObstacleRectangle> rectangles, ObstacleRectangle area)
    {
        Vector2 min = area.Min, max = area.Max;
        var bounds = new Rect2(min, max - min);
        foreach (var rectangle in rectangles)
            if (bounds.Intersects(new Rect2(rectangle.Min, rectangle.Max - rectangle.Min))) return true;
        return false;
    }

    internal static ObstacleRectangle[] Compile(CommandTerrain terrain, WorldPaint paint,
        RuntimeUnitCatalog catalog, float halfWidth)
    {
        if (terrain?.Field == null)
            return Array.Empty<ObstacleRectangle>();

        var crossings = new List<Rect2>(paint?.BridgeAreas ?? Array.Empty<Rect2>());
        // Heavy-only trench blockers describe the authored floor and ramp corridors.
        // The original tier rules and solid trench walls stay in the movement field.
        foreach (var trench in terrain.TrenchBlockers)
            if (trench.MinimumBlockingTier > 0f && trench.WorldBounds is Rect2 corridor)
                crossings.Add(corridor);

        var bounds = new Rect2(-halfWidth, -halfWidth, halfWidth * 2f, halfWidth * 2f);
        var overrides = crossings.ToArray();
        var compiledAngles = new HashSet<float>();
        var rectangles = new List<ObstacleRectangle>();
        for (int i = 0; i < catalog.Count; i++)
        {
            float angle = catalog[i].MaximumSlopeDegrees;
            if (angle >= 90f || !compiledAngles.Add(angle)) continue;
            var result = NaturalSlopeOccupancy.Compile(terrain.Field, bounds, angle, overrides);
            if (!result.IsValid)
                throw new InvalidOperationException($"Ground unit slope profile {angle:g}°. {result.Error}");
            if (rectangles.Count + result.Rectangles.Length > MaxSharedRectangles)
                throw new InvalidOperationException($"Natural slopes exceed the shared {MaxSharedRectangles:N0}-rectangle limit. Use fewer distinct unit slope limits or simplify the terrain.");
            foreach (var rectangle in result.Rectangles)
                rectangles.Add(rectangle with { SlopeProfileDegrees = angle });
        }
        return rectangles.ToArray();
    }
}
