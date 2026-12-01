// Derives overlapping habitat tags from the resolved procedural terrain in bounded grid passes.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal static class HabitatAnalyzer
{
    // =========================================================
    // Four-neighbour distance fields use Manhattan distance in paint-cell units.
    // Each pass enqueues each grid cell at most once; no searches per asset.
    internal static HabitatMap Analyze(int edge, float cellSize, ISet<Vector2I> forest,
        ISet<Vector2I> water, ISet<Vector2I> rocks, ISet<Vector2I> marsh,
        TerrainHeightField surface, HabitatAnalysisSettings settings = null)
    {
        settings ??= new HabitatAnalysisSettings();
        int width = edge * 2, count = width * width;
        var forestMask = new bool[count];
        var waterMask = new bool[count];
        var rockMask = new bool[count];
        var marshMask = new bool[count];
        var heights = new float[count];
        var queue = new int[count];
        float minHeight = float.PositiveInfinity, maxHeight = float.NegativeInfinity;
        for (int z = 0; z < width; z++)
        for (int x = 0; x < width; x++)
        {
            int i = z * width + x;
            var cell = new Vector2I(x - edge, z - edge);
            forestMask[i] = forest.Contains(cell);
            waterMask[i] = water.Contains(cell);
            rockMask[i] = rocks.Contains(cell);
            marshMask[i] = marsh != null && marsh.Contains(cell);
            float height = surface.At((cell.X + .5f) * cellSize, (cell.Y + .5f) * cellSize);
            heights[i] = height;
            minHeight = Math.Min(minHeight, height);
            maxHeight = Math.Max(maxHeight, height);
        }

        var toForest = Distances(forestMask, true);
        var toOpen = Distances(forestMask, false);
        var toWater = Distances(waterMask, true);
        var toRock = Distances(rockMask, true);
        var samples = new HabitatCell[count];
        for (int z = 0; z < width; z++)
        for (int x = 0; x < width; x++)
        {
            int i = z * width + x;
            float forestDistance = WorldDistance(forestMask[i] ? toOpen[i] : toForest[i]);
            float waterDistance = WorldDistance(toWater[i]), rockDistance = WorldDistance(toRock[i]);
            int left = Math.Max(0, x - 1), right = Math.Min(width - 1, x + 1);
            int top = Math.Max(0, z - 1), bottom = Math.Min(width - 1, z + 1);
            float dx = (heights[z * width + right] - heights[z * width + left]) /
                (Math.Max(1, right - left) * cellSize);
            float dz = (heights[bottom * width + x] - heights[top * width + x]) /
                (Math.Max(1, bottom - top) * cellSize);
            float slope = Mathf.RadToDeg(Mathf.Atan(Mathf.Sqrt(dx * dx + dz * dz)));
            var tags = slope >= settings.SteepSlopeDegrees ? HabitatTags.SteepSlope :
                slope >= settings.FlatSlopeDegrees ? HabitatTags.GentleSlope : HabitatTags.FlatGround;

            if (!waterMask[i] && !rockMask[i])
            {
                bool woodlandEdge = forestDistance <= settings.WoodlandEdgeWidth;
                if (forestMask[i]) tags |= HabitatTags.Woodland;
                if (woodlandEdge) tags |= HabitatTags.WoodlandEdge;
                else if (forestMask[i]) tags |= HabitatTags.WoodlandInterior;
                if (waterDistance <= settings.WaterEdgeWidth) tags |= HabitatTags.WaterEdge;
                if (rockDistance <= settings.RockProximity) tags |= HabitatTags.RockyGround;
                if (marshMask[i]) tags |= HabitatTags.Marshland;
                if (!forestMask[i] && !woodlandEdge && !marshMask[i])
                    tags |= HabitatTags.OpenGround;
            }
            samples[i] = new HabitatCell(tags, forestDistance, waterDistance, rockDistance, heights[i], slope);
        }
        return new HabitatMap(edge, samples, minHeight, maxHeight);

        float WorldDistance(int distance) => distance < 0 ? float.PositiveInfinity : distance * cellSize;

        int[] Distances(bool[] mask, bool source)
        {
            var distances = new int[count];
            Array.Fill(distances, -1);
            int head = 0, tail = 0;
            for (int i = 0; i < count; i++)
            {
                if (mask[i] != source) continue;
                distances[i] = 0;
                queue[tail++] = i;
            }
            while (head < tail)
            {
                int i = queue[head++], x = i % width, z = i / width;
                int nextDistance = distances[i] + 1;
                if (x > 0) Visit(i - 1, nextDistance);
                if (x + 1 < width) Visit(i + 1, nextDistance);
                if (z > 0) Visit(i - width, nextDistance);
                if (z + 1 < width) Visit(i + width, nextDistance);
            }
            return distances;

            void Visit(int i, int distance)
            {
                if (distances[i] >= 0) return;
                distances[i] = distance;
                queue[tail++] = i;
            }
        }
    }
}
