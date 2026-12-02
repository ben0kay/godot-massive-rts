// Builds shared per-angle movement occupancy once for a finalized battlefield.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal static class NaturalSlopeMovement
{
    // C supplies the map opt-in and validates authored placement before activation.
    private static bool ActivationReady => false;
    private const int MaxSharedRectangles = 4096;

    internal static ObstacleRectangle[] Compile(CommandTerrain terrain, WorldPaint paint,
        RuntimeUnitCatalog catalog, float halfWidth, SimulationSettings settings)
    {
        if (!ActivationReady || !settings.EnableNaturalSlopeMovement || terrain?.Field == null)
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
