// Reserves safe movement against current occupancy, then lightly corrects existing overlaps.
using System;
using System.Diagnostics;
using Godot;

namespace MassiveRts.MovementLab;

internal sealed class LabDirectionalSeparation : ILabSeparation, ILabMovementSeparation, ILabSeparationMetrics
{
    public string Id => "sep.directional-b";
    private readonly LabSeparationSettings settings;
    private readonly LabOccupancy occupancy;
    private readonly float[] radius, mobility, speedScale;
    private readonly sbyte[] sidePreference;
    private readonly float maxRadius;
    private readonly int budget;
    private int firstUnit;

    public bool Profile { get; set; }
    public double GridMs { get; private set; }
    public double ClearanceMs { get; private set; }
    public double Correction { get; private set; }
    public long Blocked { get; private set; }
    public long Candidates { get; private set; }
    public long Overlaps => 0;
    public long BudgetHits { get; private set; }
    public double PenetrationSum => 0;
    public float PeakPenetration => 0;
    public long Probes { get; private set; }
    public long BlockedForward { get; private set; }
    public long Steered { get; private set; }

    public LabDirectionalSeparation(LabUnit[] units, LabUnitDefinition[] catalogue, LabSeparationSettings settings)
    {
        this.settings = settings;
        int count = units.Length;
        budget = Math.Min(settings.Budget, 32);
        radius = new float[count];
        mobility = new float[count];
        speedScale = new float[count];
        sidePreference = new sbyte[count];
        for (int i = 0; i < count; i++)
        {
            var unit = catalogue[units[i].Type];
            radius[i] = unit.Radius;
            maxRadius = Mathf.Max(maxRadius, unit.Radius);
            mobility[i] = Mathf.Max(.001f, 1 - unit.PushResistance) / unit.Weight;
            speedScale[i] = 1;
        }
        occupancy = new LabOccupancy(count, maxRadius * 2 + settings.Gap);
    }

    // =========================================================
    // Later movers see earlier reservations. Stationary units occupy cells throughout the tick.
    public void Move(LabUnit[] units, ILabTerrain terrain, LabUnitDefinition[] catalogue, bool combat)
    {
        Blocked = Candidates = BudgetHits = Probes = BlockedForward = Steered = 0;
        GridMs = ClearanceMs = Correction = 0;
        long start = Profile ? Stopwatch.GetTimestamp() : 0;
        occupancy.Rebuild(units);
        if (Profile) GridMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        firstUnit = (firstUnit + 1) % units.Length;
        for (int offset = 0, id = firstUnit; offset < units.Length; offset++, id = id + 1 == units.Length ? 0 : id + 1)
        {
            ref var unit = ref units[id];
            if (unit.Health <= 0) continue;
            if (unit.Proposed == Vector2.Zero)
            {
                speedScale[id] = 1;
                continue;
            }

            ref readonly var definition = ref catalogue[unit.Type];
            Vector2 forward = unit.Proposed.Normalized();
            Vector2 straight = Legal(terrain, unit.Position, unit.Proposed, definition);
            float length = straight.Length();
            Vector2 direction = length > 0 ? straight / length : forward;
            // One sweep returns clearance at both the proposed step and a short lookahead.
            float peek = length == 0 ? 0 : length + radius[id] * .75f;
            float clearance = peek > 0 ? Probe(units, id, direction, peek, settings.Gap) : 0;
            bool obstructed = clearance < length - .00001f;
            if (Profile && obstructed) BlockedForward++;
            float desiredScale = clearance < peek ? .65f : 1;
            speedScale[id] = Mathf.Lerp(speedScale[id], desiredScale, .3f);
            var accepted = direction * Mathf.Min(length * speedScale[id], clearance);

            if ((obstructed || length < .00001f) && !AtWeaponRange(units, id, catalogue, combat))
            {
                Vector2 lateral = new(-forward.Y, forward.X);
                float step = unit.Proposed.Length();
                Vector2 left = Side(units, id, (forward + lateral).Normalized() * step, terrain, definition);
                Vector2 right = Side(units, id, (forward - lateral).Normalized() * step, terrain, definition);
                float leftScore = left.Dot(forward), rightScore = right.Dot(forward);
                int preferred = sidePreference[id] != 0 ? sidePreference[id] : (id & 1) == 0 ? 1 : -1;
                int side = preferred;
                if (Mathf.Abs(leftScore - rightScore) > step * .15f) side = leftScore > rightScore ? 1 : -1;
                if (side > 0 ? leftScore <= .00001f : rightScore <= .00001f) side = -side;
                var alternative = side > 0 ? left : right;
                if (alternative.Dot(forward) > accepted.Dot(forward) + step * .05f)
                {
                    accepted = alternative * speedScale[id];
                    sidePreference[id] = (sbyte)side;
                    if (Profile) Steered++;
                }
            }

            unit.Accepted = accepted;
            if (accepted == Vector2.Zero) continue;
            unit.Position += accepted;
            occupancy.Move(id, unit.Position);
        }
    }

    // =========================================================
    // Relieve the deepest existing contact with a small, weighted, legal push.
    public void Step(LabUnit[] units, ILabTerrain terrain, LabUnitDefinition[] catalogue)
    {
        for (int pass = 0; pass < settings.Passes; pass++)
            for (int offset = 0, id = firstUnit; offset < units.Length; offset++, id = id + 1 == units.Length ? 0 : id + 1)
            {
                ref var unit = ref units[id];
                if (unit.Health <= 0) continue;
                int blocker = Deepest(units, id, out float penetration);
                if (blocker < 0) continue;
                float share = mobility[id] / (mobility[id] + mobility[blocker]);
                Vector2 away = unit.Position - units[blocker].Position;
                Vector2 direction = away.LengthSquared() > 0 ? away.Normalized() :
                    ((id ^ blocker) & 1) == 0 ? Vector2.Right : Vector2.Down;
                if (away == Vector2.Zero && id > blocker) direction = -direction;
                float cap = .5f * settings.Cap / settings.Passes;
                Vector2 push = direction * Mathf.Min(cap, penetration * settings.Strength * share);
                Vector2 legal = Legal(terrain, unit.Position, push, catalogue[unit.Type]);
                if (Profile && legal != push) Blocked++;
                float length = legal.Length();
                if (length <= 0) continue;
                var axis = legal / length;
                var accepted = axis * Probe(units, id, axis, length, 0);
                if (accepted == Vector2.Zero) continue;
                unit.Position += accepted;
                unit.SeparationDisplacement += accepted;
                occupancy.Move(id, unit.Position);
                if (Profile) Correction += accepted.Length();
            }
    }

    private Vector2 Side(LabUnit[] units, int id, Vector2 proposed, ILabTerrain terrain, in LabUnitDefinition unit)
    {
        var legal = Legal(terrain, units[id].Position, proposed, unit);
        float length = legal.Length();
        if (length <= 0) return Vector2.Zero;
        var axis = legal / length;
        return axis * Probe(units, id, axis, length, settings.Gap);
    }

    private Vector2 Legal(ILabTerrain terrain, Vector2 position, Vector2 proposed, in LabUnitDefinition unit)
    {
        long start = Profile ? Stopwatch.GetTimestamp() : 0;
        Vector2 accepted = terrain.Accept(position, proposed, unit);
        if (Profile) ClearanceMs += Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        return accepted;
    }

    private static bool AtWeaponRange(LabUnit[] units, int id, LabUnitDefinition[] catalogue, bool combat)
    {
        ref readonly var unit = ref units[id];
        if (!combat || unit.Target < 0 || unit.HasDestination) return false;
        ref readonly var target = ref units[unit.Target];
        float reach = LabEngagementRule.Reach(catalogue[unit.Type], catalogue[target.Type]) + LabEngagementRule.Tolerance;
        return unit.Position.DistanceSquaredTo(target.Position) <= reach * reach;
    }

    // =========================================================
    // Sweep a circle against all occupants in nearby cells up to the probe budget.
    // An unknown crowded suffix is treated as blocked, never as empty.
    private float Probe(LabUnit[] units, int id, Vector2 axis, float length, float gap)
    {
        if (Profile) Probes++;
        var origin = units[id].Position;
        float ownReach = radius[id] + gap;
        var (min, max) = occupancy.Bounds(origin, origin + axis * length, ownReach + maxRadius);
        int examined = 0;
        float clear = length;
        for (int y = min.Y; y <= max.Y; y++)
            for (int x = min.X; x <= max.X; x++)
                for (int other = occupancy.Head(x, y); other >= 0; other = occupancy.Next[other])
                {
                    if (other == id) continue;
                    if (examined == budget)
                    {
                        if (Profile) { Candidates += examined; BudgetHits++; }
                        return 0;
                    }
                    examined++;
                    float reach = ownReach + radius[other];
                    Vector2 offset = units[other].Position - origin;
                    float projection = offset.Dot(axis);
                    if (projection <= 0) continue; // Already moving away; any initial overlap decreases.
                    float outside = offset.LengthSquared() - reach * reach;
                    float discriminant = projection * projection - outside;
                    if (discriminant <= 0) continue;
                    clear = Mathf.Min(clear, Mathf.Max(0, projection - Mathf.Sqrt(discriminant) - .00002f));
                    if (clear == 0)
                    {
                        if (Profile) Candidates += examined;
                        return 0;
                    }
                }
        if (Profile) Candidates += examined;
        return clear;
    }

    private int Deepest(LabUnit[] units, int id, out float penetration)
    {
        var point = units[id].Position;
        var (min, max) = occupancy.Bounds(point, point, radius[id] + maxRadius);
        int best = -1, examined = 0;
        penetration = 0;
        if (Profile) Probes++;
        for (int y = min.Y; y <= max.Y; y++)
            for (int x = min.X; x <= max.X; x++)
                for (int other = occupancy.Head(x, y); other >= 0; other = occupancy.Next[other])
                {
                    if (other == id) continue;
                    if (examined == budget)
                    {
                        if (Profile) { Candidates += examined; BudgetHits++; }
                        return best;
                    }
                    examined++;
                    float reach = radius[id] + radius[other];
                    float squared = point.DistanceSquaredTo(units[other].Position);
                    // Ignore the square root for candidates that cannot beat the incumbent.
                    float limit = reach - penetration;
                    if (limit <= 0 || squared >= limit * limit) continue;
                    penetration = reach - Mathf.Sqrt(squared);
                    best = other;
                }
        if (Profile) Candidates += examined;
        return best;
    }
}
