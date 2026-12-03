// Steers from a shared position snapshot and relieves significant contact in a separate pass.
using System;
using System.Diagnostics;
using Godot;

namespace MassiveRts.MovementLab;

internal readonly record struct LabSoftRepulsionSettings(float Strength, float Influence, float Smoothing, int Budget, float Contact)
{
    public static LabSoftRepulsionSettings Default => new(.8f, .45f, .65f, 24, .3f);
}

internal sealed class LabSoftRepulsion : ILabSeparation, ILabProposalSeparation, ILabSeparationMetrics
{
    public const string AlgorithmId = "sep.soft-c";
    public string Id => AlgorithmId;

    private readonly LabSpatialIndex index;
    private readonly LabSoftRepulsionSettings settings;
    private readonly float[] radius, mobility;
    private readonly int[] contacts;
    private readonly Vector2[] smoothed, corrections;
    private readonly float maximumRadius;

    public bool Profile { get; set; }
    public double GridMs { get; private set; }
    public double ClearanceMs { get; private set; }
    public double Correction { get; private set; }
    public long Blocked { get; private set; }
    public long Candidates { get; private set; }
    public long Overlaps { get; private set; }
    public long BudgetHits { get; private set; }
    public double PenetrationSum { get; private set; }
    public float PeakPenetration { get; private set; }

    public LabSoftRepulsion(LabUnit[] units, LabUnitDefinition[] catalogue, LabSpatialIndex index,
        LabSoftRepulsionSettings settings)
    {
        this.index = index;
        this.settings = settings;
        radius = new float[units.Length];
        mobility = new float[units.Length];
        smoothed = new Vector2[units.Length];
        if (settings.Contact > 0)
        {
            contacts = new int[units.Length];
            corrections = new Vector2[units.Length];
        }
        for (int id = 0; id < units.Length; id++)
        {
            var definition = catalogue[units[id].Type];
            radius[id] = definition.Radius;
            maximumRadius = Mathf.Max(maximumRadius, definition.Radius);
            mobility[id] = Mathf.Max(.001f, 1 - definition.PushResistance) / definition.Weight;
        }
    }

    // =========================================================
    // Proposals are outputs only. Every query reads the same pre-movement unit positions.
    public void Steer(ReadOnlySpan<LabUnit> units, Span<Vector2> proposals, bool indexReady)
    {
        Candidates = BudgetHits = Overlaps = Blocked = 0;
        GridMs = ClearanceMs = Correction = PenetrationSum = 0;
        PeakPenetration = 0;
        if (settings.Strength <= 0 && contacts == null) return;
        if (!indexReady)
        {
            long start = Profile ? Stopwatch.GetTimestamp() : 0;
            index.Rebuild(units);
            if (Profile) GridMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
        for (int id = 0; id < units.Length; id++)
        {
            if (units[id].Health <= 0) continue;
            var proposal = proposals[id];
            bool steer = settings.Strength > 0 && proposal != Vector2.Zero;
            if (!steer) smoothed[id] = Vector2.Zero;
            if (!steer && contacts == null) continue;

            var pressure = Sample(units, id, steer, out int deepest);
            if (contacts != null) contacts[id] = deepest;
            if (!steer) continue;

            var forward = proposal.Normalized();
            var tangent = new Vector2(-forward.Y, forward.X);
            // Cap reverse pressure independently of sideways pressure to preserve useful motion.
            Vector2 blend = smoothed[id].Lerp(pressure * settings.Strength, 1 - settings.Smoothing);
            smoothed[id] = blend.LimitLength(1.5f);
            float along = Mathf.Clamp(smoothed[id].Dot(forward), -.45f, .2f);
            float across = Mathf.Clamp(smoothed[id].Dot(tangent), -.85f, .85f);
            // In a symmetric head-on encounter a stable local side bias breaks the tie.
            if (along < -.2f && Mathf.Abs(across) < .1f)
            {
                across += .22f;
            }
            var direction = (forward * (1 + along) + tangent * across).Normalized();
            proposals[id] = direction * proposal.Length();
        }
    }

    private Vector2 Sample(ReadOnlySpan<LabUnit> units, int id, bool steer, out int deepest)
    {
        var origin = units[id].Position;
        float ownRadius = radius[id];
        float range = ownRadius + maximumRadius + (steer ? settings.Influence : 0);
        int cx = index.Coordinate(origin.X), cy = index.Coordinate(origin.Y);
        int minX = index.Coordinate(origin.X - range), maxX = index.Coordinate(origin.X + range);
        int minY = index.Coordinate(origin.Y - range), maxY = index.Coordinate(origin.Y + range);
        int rings = Math.Max(Math.Max(cx - minX, maxX - cx), Math.Max(cy - minY, maxY - cy));
        int remaining = settings.Budget;
        deepest = -1;
        float bestDepth = 0, weight = 0;
        Vector2 sum = Vector2.Zero;
        for (int ring = 0; ring <= rings && remaining > 0; ring++)
            for (int y = Math.Max(minY, cy - ring); y <= Math.Min(maxY, cy + ring) && remaining > 0; y++)
                for (int x = Math.Max(minX, cx - ring); x <= Math.Min(maxX, cx + ring) && remaining > 0; x++)
                {
                    if (Math.Max(Math.Abs(x - cx), Math.Abs(y - cy)) != ring) continue;
                    for (int other = index.Head(x, y); other >= 0 && remaining > 0; other = index.Next[other])
                    {
                        if (id == other) continue;
                        remaining--;
                        float touch = ownRadius + radius[other];
                        float influence = touch + (steer ? settings.Influence : 0);
                        Vector2 offset = origin - units[other].Position;
                        float squared = offset.LengthSquared();
                        if (squared >= influence * influence) continue;

                        float distance = Mathf.Sqrt(squared);
                        float depth = touch - distance;
                        if (depth > bestDepth)
                        {
                            bestDepth = depth;
                            deepest = other;
                        }
                        if (!steer) continue;
                        float force = Mathf.Clamp((influence - distance) / settings.Influence, 0, 2);
                        float share = mobility[id] / (mobility[id] + mobility[other]);
                        sum += Away(id, other, offset, distance) * force * share;
                        weight += force;
                    }
                }
        if (Profile)
        {
            Candidates += settings.Budget - remaining;
            if (remaining == 0) BudgetHits++;
        }
        // Average multiple influences without weakening a lone, deeply overlapping contact.
        return sum / Mathf.Max(1, weight * .5f);
    }

    // =========================================================
    // Check one previously observed contact per unit against the final movement positions.
    // All corrections are derived before any are applied.
    public void Step(LabUnit[] units, ILabTerrain terrain, LabUnitDefinition[] catalogue)
    {
        if (contacts == null) return;
        for (int id = 0; id < units.Length; id++)
        {
            if (units[id].Health <= 0) continue;
            corrections[id] = Vector2.Zero;
            int other = contacts[id];
            if (other < 0) continue;
            Vector2 offset = units[id].Position - units[other].Position;
            float touch = radius[id] + radius[other];
            float threshold = .1f * Mathf.Min(radius[id], radius[other]);
            float significant = touch - threshold;
            float squared = offset.LengthSquared();
            if (squared >= significant * significant) continue;
            float distance = Mathf.Sqrt(squared);
            float depth = touch - distance;
            bool holding = units[id].Proposed == Vector2.Zero;
            float ownMobility = mobility[id] * (holding ? .35f : 1);
            float otherMobility = mobility[other] * (units[other].Proposed == Vector2.Zero ? .35f : 1);
            float share = ownMobility / (ownMobility + otherMobility);
            float cap = holding ? .018f : .05f;
            var push = Away(id, other, offset, distance) *
                Mathf.Min(cap, (depth - threshold) * settings.Contact * share);
            float advance = units[id].Accepted.Dot(units[id].Intention);
            float reverse = -push.Dot(units[id].Intention);
            if (advance > 0 && reverse > advance * .5f)
                push *= advance * .5f / reverse;
            corrections[id] = push;
            if (!Profile) continue;
            Overlaps++;
            PenetrationSum += depth;
            PeakPenetration = Mathf.Max(PeakPenetration, depth);
        }

        long start = Profile ? Stopwatch.GetTimestamp() : 0;
        for (int id = 0; id < units.Length; id++)
        {
            if (units[id].Health <= 0 || corrections[id] == Vector2.Zero) continue;
            ref var unit = ref units[id];
            Vector2 accepted = terrain.Accept(unit.Position, corrections[id], catalogue[unit.Type]);
            unit.Position += accepted;
            unit.SeparationDisplacement += accepted;
            if (!Profile) continue;
            Correction += accepted.Length();
            if (accepted != corrections[id]) Blocked++;
        }
        if (Profile) ClearanceMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    private static Vector2 Away(int id, int other, Vector2 offset, float distance)
    {
        if (distance > .00001f) return offset / distance;
        var axis = ((id ^ other) & 1) == 0 ? Vector2.Right : Vector2.Down;
        return id < other ? axis : -axis;
    }
}
