// Measures final-state footprint overlap with identical sampling for every solver.
using System;
using Godot;

namespace MassiveRts.MovementLab;

internal static class LabOverlapQuality
{
    private const int SampleLimit = 256, CandidateLimit = 512;

    public static string Measure(LabUnits simulation)
    {
        int samples = Math.Min(simulation.Alive, SampleLimit);
        if (samples == 0) return "Final overlap sample: no surviving units";
        LabUnit[] units = simulation.Units;
        float maxRadius = 0;
        var radii = new float[units.Length];
        for (int id = 0; id < units.Length; id++)
        {
            if (units[id].Health <= 0) continue;
            radii[id] = simulation.Catalogue[units[id].Type].Radius;
            maxRadius = Mathf.Max(maxRadius, radii[id]);
        }
        var index = new LabOccupancy(units.Length, 2 * maxRadius);
        index.Rebuild(units);
        int rank = 0, sampled = 0, incomplete = 0, overlapping = 0, permitted = 0;
        float peak = 0;
        double sum = 0;
        for (int id = 0; id < units.Length && sampled < samples; id++)
        {
            if (units[id].Health <= 0) continue;
            if (rank++ != (int)((long)sampled * simulation.Alive / samples)) continue;
            sampled++;
            if (!TryDeepest(index, units, radii, id, maxRadius, simulation.PassOverPairs, simulation.Catalogue.Length,
                out float depth, out bool permittedOverlap))
            {
                incomplete++;
                continue;
            }
            if (depth > 0) overlapping++;
            if (permittedOverlap) permitted++;
            sum += depth;
            peak = Mathf.Max(peak, depth);
        }
        int complete = sampled - incomplete;
        if (complete == 0) return $"Final overlap sample: {sampled} selected, all exceeded candidate budget";
        return $"Final overlap sample (actual footprints): {overlapping}/{complete} solid overlaps · {permitted}/{complete} permitted overlaps · {incomplete} incomplete\n" +
            $"Mean deepest penetration (all complete samples) {sum / complete:F3} · max {peak:F3}";
    }

    private static bool TryDeepest(LabOccupancy index, LabUnit[] units, float[] radii, int id, float maxRadius,
        bool[] passOverPairs, int typeCount, out float depth, out bool permittedOverlap)
    {
        var origin = units[id].Position;
        var (min, max) = index.Bounds(origin, origin, radii[id] + maxRadius);
        int candidates = 0;
        depth = 0;
        permittedOverlap = false;
        int pairRow = units[id].Type * typeCount;
        for (int y = min.Y; y <= max.Y; y++)
            for (int x = min.X; x <= max.X; x++)
                for (int other = index.Head(x, y); other >= 0; other = index.Next[other])
                {
                    if (other == id) continue;
                    if (candidates++ == CandidateLimit) return false;
                    float reach = radii[id] + radii[other];
                    float squared = origin.DistanceSquaredTo(units[other].Position);
                    if (squared >= reach * reach) continue;
                    if (passOverPairs?[pairRow + units[other].Type] == true) permittedOverlap = true;
                    else depth = Mathf.Max(depth, reach - Mathf.Sqrt(squared));
                }
        return true;
    }
}
