// Builds Vesper's continuous strategic relief and biome materials from its authored outlines.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

internal sealed class ConquestGeography
{
    private readonly ConquestTerritory[] regions = ConquestWorld.Territories.Values.ToArray();
    private readonly FastNoiseLite heightNoise = new() { Seed = 41309, Frequency = .009f };
    private readonly FastNoiseLite detail = new() { Seed = 48611, Frequency = .034f };
    private readonly FastNoiseLite forest = new() { Seed = 61703, Frequency = .019f };
    private readonly List<(Vector2 A, Vector2 B)> coast = new();
    private readonly Dictionary<(Vector2 A, Vector2 B), Vector2[]> boundaries = new();

    // A watershed crosses multiple regions before branching through the Reed Delta.
    private static readonly Vector2[][] Rivers =
    {
        new Vector2[] { new(684, 181), new(648, 257), new(602, 298), new(620, 326),
            new(529, 389), new(508, 434), new(474, 464), new(485, 503), new(457, 545), new(452, 645) },
        new Vector2[] { new(474, 464), new(426, 485), new(422, 520), new(386, 559), new(364, 638) }
    };

    public static (Vector2 A, Vector2 B) EdgeKey(Vector2 a, Vector2 b) =>
        a.X < b.X || (a.X == b.X && a.Y < b.Y) ? (a, b) : (b, a);

    public ConquestGeography(int resolution)
    {
        var edges = new Dictionary<(Vector2 A, Vector2 B), List<(Vector2 Center, bool Forward)>>();
        foreach (var region in regions)
            for (int i = 0; i < region.Outline.Count; i++)
            {
                Vector2 start = region.Outline[i];
                var key = EdgeKey(start, region.Outline[(i + 1) % region.Outline.Count]);
                if (!edges.TryGetValue(key, out var sides)) edges.Add(key, sides = new());
                sides.Add((region.Center, start == key.A));
            }
        foreach (var (edge, sides) in edges)
        {
            var points = BuildEdge(edge.A, edge.B, resolution, sides);
            boundaries.Add(edge, points);
            if (sides.Count == 1)
                for (int i = 1; i < points.Length; i++) coast.Add((points[i - 1], points[i]));
        }
    }

    // =========================================================
    // Both territories consume the same samples. Reduce displacement where a
    // sharp bend would fold a terrain wedge when viewed from either center.
    private Vector2[] BuildEdge(Vector2 a, Vector2 b, int resolution, List<(Vector2 Center, bool Forward)> sides)
    {
        var points = new Vector2[resolution + 1];
        var displacement = new Vector2[resolution + 1];
        Vector2 normal = (b - a).Normalized().Orthogonal();
        for (int i = 1; i < resolution; i++)
        {
            float t = (float)i / resolution;
            Vector2 p = a.Lerp(b, t);
            displacement[i] = normal * (detail.GetNoise2D(p.X, p.Y) * Mathf.Sin(Mathf.Pi * t) * 14);
        }
        points[0] = a;
        points[resolution] = b;
        for (float strength = 1; ; strength = strength > .125f ? strength * .5f : 0)
        {
            for (int i = 1; i < resolution; i++)
                points[i] = a.Lerp(b, (float)i / resolution) + displacement[i] * strength;
            if (sides.All(side => IsValidWedge(points, side.Center, side.Forward))) return points;
            if (strength == 0) throw new InvalidOperationException("A Vesper border folds around a territory center.");
        }
    }

    private static bool IsValidWedge(Vector2[] points, Vector2 center, bool forward)
    {
        float direction = forward ? 1 : -1;
        for (int i = 1; i < points.Length; i++)
            if ((points[i - 1] - center).Cross(points[i] - center) * direction <= 0) return false;
        return true;
    }

    public Vector2[] EdgePoints(Vector2 from, Vector2 to)
    {
        var key = EdgeKey(from, to);
        var points = boundaries[key];
        return from == key.A ? points : points.Reverse().ToArray();
    }

    public Vector3 Point(Vector2 p, float lift = 0) => new(p.X, Elevation(p) + lift, p.Y);

    private float Elevation(Vector2 p)
    {
        float shoreDistance = float.PositiveInfinity;
        foreach (var (a, b) in coast)
            shoreDistance = Math.Min(shoreDistance, SegmentDistanceSquared(p, a, b));
        float shore = Mathf.SmoothStep(0, 43, Mathf.Sqrt(shoreDistance));
        float broad = heightNoise.GetNoise2D(p.X, p.Y);
        float rock = detail.GetNoise2D(p.X, p.Y);
        float north = Ridge(p, new(344, 165), new(925, 136), 83);
        float southeast = Ridge(p, new(542, 550), new(851, 478), 47);
        float west = Ridge(p, new(175, 320), new(257, 218), 46);
        float peaks = (north * 132 + southeast * 86 + west * 58) * Mathf.Clamp(.54f + broad + rock * .42f, .12f, 1.25f);
        float volcano = Mathf.Max(0, 1 - p.DistanceTo(new Vector2(433, 146)) / 54);
        peaks += Mathf.Pow(volcano, .65f) * 85 - Mathf.Pow(volcano, 7) * 25;
        float river = Mathf.SmoothStep(4, 30, RiverDistance(p));
        return shore * (Mathf.Max(4, 17 + broad * 21 + rock * 8 + peaks) * river + .6f);
    }

    private static float Ridge(Vector2 p, Vector2 from, Vector2 to, float width)
    {
        float distance = Mathf.Sqrt(SegmentDistanceSquared(p, from, to)) / width;
        return Mathf.Exp(-distance * distance * 2);
    }

    private static float SegmentDistanceSquared(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 span = b - a;
        float t = Mathf.Clamp((p - a).Dot(span) / span.LengthSquared(), 0, 1);
        return p.DistanceSquaredTo(a + span * t);
    }

    private static float RiverDistance(Vector2 p)
    {
        float distance = float.PositiveInfinity;
        foreach (var river in Rivers)
            for (int i = 1; i < river.Length; i++)
                distance = Math.Min(distance, SegmentDistanceSquared(p, river[i - 1], river[i]));
        return Mathf.Sqrt(distance);
    }

    public Color TerrainColor(Vector3 p)
    {
        Vector2 point = new(p.X, p.Z);
        Color result = new(0, 0, 0, 0);
        float sum = 0;
        foreach (var region in regions)
        {
            float weight = 1f / Mathf.Pow(2300 + point.DistanceSquaredTo(region.Center), 2.5f);
            result += BiomeColor(region.Biome) * weight;
            sum += weight;
        }
        result *= 1 / sum;
        float noise = detail.GetNoise2D(p.X, p.Z);
        result = result.Lerp(new Color("62666a"), Mathf.SmoothStep(27, 87, p.Y) * .83f);
        result = result.Lerp(new Color("b0b5b4"), Mathf.SmoothStep(86, 137, p.Y) * .72f);
        result = result.Lerp(new Color("2a575a"), (1 - Mathf.SmoothStep(4, 11, RiverDistance(point))) * .9f);
        result = result.Lerp(new Color("515255"), (1 - Mathf.SmoothStep(0, 7, p.Y)) * .34f);
        if (point.DistanceTo(new Vector2(433, 146)) < 45 && noise > .30f)
            result = result.Lerp(new Color("ac512b"), Mathf.SmoothStep(.30f, .56f, noise) * .75f);
        return new Color(result.R * (1 + noise * .28f), result.G * (1 + noise * .28f), result.B * (1 + noise * .28f));
    }

    public float ForestCover(Vector3 point)
    {
        float woodland = 0, sum = 0;
        foreach (var region in regions)
        {
            float weight = 1f / Mathf.Pow(1700 + new Vector2(point.X, point.Z).DistanceSquaredTo(region.Center), 2);
            woodland += weight * (region.Biome == ConquestBiome.Woodland ? 1 : region.Biome == ConquestBiome.Wetlands ? .36f : .10f);
            sum += weight;
        }
        return point.Y is > 4 and < 61 ? forest.GetNoise2D(point.X, point.Z) + woodland / sum : 0;
    }

    public static Color BiomeColor(ConquestBiome biome) => biome switch
    {
        ConquestBiome.Volcanic => new Color("65504c"),
        ConquestBiome.Woodland => new Color("445246"),
        ConquestBiome.Wetlands => new Color("4e6053"),
        ConquestBiome.Highlands => new Color("66686b"),
        _ => new Color("626655")
    };
}
