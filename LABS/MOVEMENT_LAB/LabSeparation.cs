// Resolves lab-only footprint overlaps using deterministic, bounded grid passes.
using System;
using Godot;

namespace MassiveRts.MovementLab;

internal sealed class LabSeparation
{
    public const int Passes = 2, CandidateBudget = 64;
    public const float PushStrength = .8f, TickPushCap = .30f;
    private readonly float halfExtent, cellWidth;
    private readonly int side;
    private readonly int[] heads, next, cells;
    private readonly Vector2[] corrections;
    private readonly float[] radius, mobility;
    // Forward half of the 3x3 stencil. Same-cell pairs use the remainder of the linked list.
    private static readonly Vector2I[] Forward = { new(1, 0), new(-1, 1), new(0, 1), new(1, 1) };

    public long Candidates { get; private set; }
    public long Overlaps { get; private set; }
    public long BudgetHits { get; private set; }
    public double PenetrationSum { get; private set; }
    public float PeakPenetration { get; private set; }

    public LabSeparation(LabUnit[] units, float halfExtent)
    {
        this.halfExtent = halfExtent;
        radius = new float[units.Length];
        mobility = new float[units.Length];
        float maxRadius = 0;
        for (int i = 0; i < units.Length; i++)
        {
            var definition = LabUnits.Catalogue[units[i].Type];
            radius[i] = definition.Radius;
            mobility[i] = (1 - definition.PushResistance) / definition.Weight;
            maxRadius = Mathf.Max(maxRadius, radius[i]);
        }
        cellWidth = maxRadius * 2;
        side = Mathf.CeilToInt(halfExtent * 2 / cellWidth) + 1;
        heads = new int[side * side];
        next = new int[units.Length];
        cells = new int[units.Length];
        corrections = new Vector2[units.Length];
    }

    // =========================================================
    public void Step(LabUnit[] units)
    {
        Candidates = Overlaps = BudgetHits = 0;
        PenetrationSum = PeakPenetration = 0;
        for (int pass = 0; pass < Passes; pass++)
        {
            Rebuild(units);
            Array.Clear(corrections);
            for (int i = 0; i < units.Length; i++)
            {
                if (units[i].Health <= 0) continue;
                int remaining = CandidateBudget;
                Scan(units, i, next[i], ref remaining);
                int x = cells[i] % side, y = cells[i] / side;
                foreach (var offset in Forward)
                {
                    if (remaining == 0) break;
                    int nx = x + offset.X, ny = y + offset.Y;
                    if ((uint)nx < (uint)side && (uint)ny < (uint)side)
                        Scan(units, i, heads[ny * side + nx], ref remaining);
                }
                if (remaining == 0) BudgetHits++;
            }

            for (int i = 0; i < units.Length; i++)
            {
                if (units[i].Health <= 0) continue;
                var push = corrections[i].LimitLength(TickPushCap / Passes);
                units[i].Position += push;
                units[i].SeparationDisplacement += push;
            }
        }
    }

    private void Rebuild(LabUnit[] units)
    {
        Array.Fill(heads, -1);
        for (int i = units.Length - 1; i >= 0; i--)
        {
            if (units[i].Health <= 0) continue;
            Vector2 p = units[i].Position;
            int x = Mathf.Clamp(Mathf.FloorToInt((p.X + halfExtent) / cellWidth), 0, side - 1);
            int y = Mathf.Clamp(Mathf.FloorToInt((p.Y + halfExtent) / cellWidth), 0, side - 1);
            int cell = y * side + x;
            cells[i] = cell;
            next[i] = heads[cell];
            heads[cell] = i;
        }
    }

    private void Scan(LabUnit[] units, int i, int other, ref int remaining)
    {
        for (int j = other; j >= 0 && remaining > 0; j = next[j])
        {
            remaining--;
            Candidates++;
            Vector2 delta = units[j].Position - units[i].Position;
            float distanceSquared = delta.LengthSquared();
            float contact = radius[i] + radius[j];
            if (distanceSquared >= contact * contact) continue;

            float distance = Mathf.Sqrt(distanceSquared);
            float penetration = contact - distance;
            Overlaps++;
            PenetrationSum += penetration;
            PeakPenetration = Mathf.Max(PeakPenetration, penetration);
            // Coincident centres need a stable axis that does not depend on random state.
            Vector2 direction = distance > .00001f ? delta / distance :
                ((i ^ j) & 1) == 0 ? Vector2.Right : Vector2.Down;
            Vector2 push = direction * (penetration * PushStrength);
            float mobilitySum = mobility[i] + mobility[j];
            corrections[i] -= push * (mobility[i] / mobilitySum);
            corrections[j] += push * (mobility[j] / mobilitySum);
        }
    }
}
