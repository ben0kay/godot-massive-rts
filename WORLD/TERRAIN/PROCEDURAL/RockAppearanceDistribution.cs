// Assigns climate-compatible rock appearances after obstacle placement.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

internal static class RockAppearanceDistribution
{
    private static readonly Vector2I[] Neighbours = { Vector2I.Up, Vector2I.Left, Vector2I.Right, Vector2I.Down };

    internal static void Assign(WorldPaintData paint, HashSet<Vector2I> rocks, ClimateDefinition climate,
        int seed, string requested, bool mixed)
    {
        if (!mixed && string.IsNullOrEmpty(requested)) return;
        var chosen = SceneryCatalog.ResolveRock(requested);
        if (!ClimateCatalog.Supports(climate, chosen)) chosen = SceneryCatalog.ResolveRock(null);
        paint.DefaultRockType = chosen.Id;
        if (!mixed || rocks.Count == 0) return;

        var options = ClimateCatalog.Eligible(climate, SceneryCategory.Rocks)
            .Where(item => item.Rock is { GenerationWeight: > 0f }).ToArray();
        if (options.Length < 2) return;
        float totalWeight = options.Sum(item => item.Rock.GenerationWeight);
        var random = new Random(seed ^ 0x51A93C7B);
        var remaining = new HashSet<Vector2I>(rocks);
        var pending = new Queue<Vector2I>();
        foreach (var anchor in rocks.OrderBy(cell => cell.Y).ThenBy(cell => cell.X))
        {
            if (!remaining.Remove(anchor)) continue;
            float roll = (float)random.NextDouble() * totalWeight;
            var selected = options[^1];
            foreach (var option in options)
            {
                roll -= option.Rock.GenerationWeight;
                if (roll >= 0f) continue;
                selected = option;
                break;
            }
            pending.Enqueue(anchor);
            while (pending.TryDequeue(out var cell))
            {
                if (selected.Id != paint.DefaultRockType) paint.RockTypes[cell] = selected.Id;
                foreach (var offset in Neighbours)
                {
                    var neighbour = cell + offset;
                    if (remaining.Remove(neighbour)) pending.Enqueue(neighbour);
                }
            }
        }
    }
}
