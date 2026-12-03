// Adds snapshot-based predictive steering ahead of the lab's existing physical correction.
using System;
using System.Diagnostics;
using Godot;

namespace MassiveRts.MovementLab;

internal readonly record struct LabPredictiveSettings(bool Enabled, float Horizon, float Strength, int Interval, int Budget, float Smoothing)
{
    public static LabPredictiveSettings Default => new(true, .30f, .45f, 3, 20, .55f);
    public bool Active => Enabled && Strength > 0;
}

internal sealed class LabPredictiveSeparation : ILabSeparation, ILabProposalSeparation, ILabSeparationMetrics
{
    public const string AlgorithmId = "sep.predictive-d";
    public string Id => AlgorithmId;

    private struct AvoidanceCache
    {
        public Vector2 Desired, ThreatVelocity;
        public int Target, Threat;
        public float Lateral;
        public bool Valid, InContact;
    }

    private readonly LabOptimizedSeparation physical;
    private readonly LabSpatialIndex index;
    private readonly LabPredictiveSettings settings;
    private readonly float[] radius, mobility, speedLimit;
    private readonly Vector2[] velocity;
    private readonly AvoidanceCache[] cache;
    private readonly float maxRadius;
    private int phase;

    public bool Profile { get => physical.Profile; set => physical.Profile = value; }
    public double GridMs => physical.GridMs + AvoidanceGridMs;
    public double PhysicalGridMs => physical.GridMs;
    public double AvoidanceGridMs { get; private set; }
    public double ClearanceMs => physical.ClearanceMs;
    public double Correction => physical.Correction;
    public long Blocked => physical.Blocked;
    public long Candidates => physical.Candidates;
    public long Overlaps => physical.Overlaps;
    public long BudgetHits => physical.BudgetHits;
    public double PenetrationSum => physical.PenetrationSum;
    public float PeakPenetration => physical.PeakPenetration;
    public long AvoidanceCandidates { get; private set; }
    public long PredictedCollisions { get; private set; }
    public long CachedReuse { get; private set; }
    public long AvoidanceBudgetHits { get; private set; }

    public LabPredictiveSeparation(LabUnit[] units, LabUnitDefinition[] catalogue, LabSpatialIndex index,
        LabSeparationSettings physicalSettings, LabPredictiveSettings settings)
    {
        physical = new LabOptimizedSeparation(units, catalogue, physicalSettings);
        this.settings = settings;
        this.index = index;
        if (!settings.Active) return;

        radius = new float[units.Length];
        mobility = new float[units.Length];
        speedLimit = new float[units.Length];
        velocity = new Vector2[units.Length];
        cache = new AvoidanceCache[units.Length];
        for (int i = 0; i < units.Length; i++)
        {
            var definition = catalogue[units[i].Type];
            radius[i] = definition.Radius;
            maxRadius = Mathf.Max(maxRadius, radius[i]);
            mobility[i] = Mathf.Max(.001f, 1 - definition.PushResistance) / definition.Weight;
            speedLimit[i] = definition.Speed;
        }
    }

    // =========================================================
    // Snapshot velocities before modifying any proposal. A bounded blend of actual and
    // desired speed avoids treating last tick's contact correction as sustained velocity.
    public void Steer(ReadOnlySpan<LabUnit> units, Span<Vector2> proposals, bool indexReady)
    {
        if (!settings.Active) return;
        AvoidanceCandidates = PredictedCollisions = CachedReuse = AvoidanceBudgetHits = 0;
        AvoidanceGridMs = 0;
        phase = (phase + 1) % settings.Interval;
        float maximumSpeedSq = 0;
        const float ticksPerSecond = (float)(1 / LabUnits.StepSeconds);
        for (int id = 0; id < units.Length; id++)
        {
            if (units[id].Health <= 0) continue;
            Vector2 desired = proposals[id] * ticksPerSecond;
            Vector2 actual = units[id].Velocity.LimitLength(speedLimit[id]);
            velocity[id] = actual.Lerp(desired, .75f);
            maximumSpeedSq = Mathf.Max(maximumSpeedSq, velocity[id].LengthSquared());
        }
        if (!indexReady)
        {
            long start = Profile ? Stopwatch.GetTimestamp() : 0;
            index.Rebuild(units);
            if (Profile) AvoidanceGridMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
        float maxSpeed = Mathf.Sqrt(maximumSpeedSq);
        for (int id = 0; id < units.Length; id++)
        {
            ref var state = ref cache[id];
            var proposal = proposals[id];
            if (units[id].Health <= 0 || proposal == Vector2.Zero)
            {
                state = default;
                continue;
            }

            var desired = proposal * ticksPerSecond;
            float speed = desired.Length();
            Vector2 forward = desired / speed;
            Vector2 lateral = new(-forward.Y, forward.X);
            float contactThreshold = radius[id] * .12f;
            bool inContact = units[id].SeparationDisplacement.LengthSquared() > contactThreshold * contactThreshold;
            if (state.Valid && (state.Target != units[id].Target || state.InContact != inContact ||
                state.Desired.DistanceSquaredTo(desired) > Mathf.Max(.04f, speed * speed * .09f) ||
                ThreatChanged(units, id, state)))
                state = default;

            if (id % settings.Interval == phase)
            {
                float suggested = FindAvoidance(units, id, forward, lateral, maxSpeed, state.Lateral, out int threat);
                state.Lateral = Mathf.Lerp(suggested, state.Lateral, settings.Smoothing);
                state.Valid = true;
                state.Target = units[id].Target;
                state.Desired = desired;
                state.InContact = inContact;
                state.Threat = threat;
                state.ThreatVelocity = threat >= 0 ? velocity[threat] : Vector2.Zero;
            }
            else if (Profile && state.Valid && Mathf.Abs(state.Lateral) > .001f)
                CachedReuse++;

            // Preserve travel length and a positive forward component. Terrain still owns acceptance.
            if (Mathf.Abs(state.Lateral) > .001f)
                proposals[id] = (forward + lateral * state.Lateral).Normalized() * (speed / ticksPerSecond);
        }
    }

    private bool ThreatChanged(ReadOnlySpan<LabUnit> units, int id, in AvoidanceCache state)
    {
        int threat = state.Threat;
        if (threat < 0) return false;
        if (units[threat].Health <= 0 || velocity[threat].DistanceSquaredTo(state.ThreatVelocity) > 1)
            return true;
        Vector2 offset = units[threat].Position - units[id].Position;
        float contact = radius[id] + radius[threat];
        return offset.LengthSquared() > contact * contact && offset.Dot(velocity[id] - velocity[threat]) <= 0;
    }

    // =========================================================
    // Keep the strongest predicted contact. No query blocks or reserves movement.
    private float FindAvoidance(ReadOnlySpan<LabUnit> units, int id, Vector2 forward, Vector2 lateral,
        float maxSpeed, float previous, out int threat)
    {
        var origin = units[id].Position;
        float reach = radius[id] + maxRadius + settings.Horizon * (velocity[id].Length() + maxSpeed);
        int cx = index.Coordinate(origin.X), cy = index.Coordinate(origin.Y);
        int minX = index.Coordinate(origin.X - reach), maxX = index.Coordinate(origin.X + reach);
        int minY = index.Coordinate(origin.Y - reach), maxY = index.Coordinate(origin.Y + reach);
        int rings = Math.Max(Math.Max(cx - minX, maxX - cx), Math.Max(cy - minY, maxY - cy));
        int remaining = settings.Budget;
        threat = -1;
        float best = 0, turn = 0;
        int pursuitTarget = units[id].HasDestination ? -1 : units[id].Target;

        for (int ring = 0; ring <= rings && remaining > 0; ring++)
            for (int y = Math.Max(minY, cy - ring); y <= Math.Min(maxY, cy + ring) && remaining > 0; y++)
                for (int x = Math.Max(minX, cx - ring); x <= Math.Min(maxX, cx + ring) && remaining > 0; x++)
                {
                    if (Math.Max(Math.Abs(x - cx), Math.Abs(y - cy)) != ring) continue;
                    for (int other = index.Head(x, y); other >= 0 && remaining > 0; other = index.Next[other])
                    {
                        if (other == id) continue;
                        remaining--;
                        // Desired engagement distance is owned by the movement planner.
                        if (other == pursuitTarget) continue;
                        float contact = radius[id] + radius[other];
                        Vector2 offset = units[other].Position - origin;
                        if (offset.Dot(forward) < -contact) continue;
                        Vector2 relative = velocity[id] - velocity[other];
                        float speedSq = relative.LengthSquared();
                        float closing = offset.Dot(relative);
                        if (speedSq < .0001f || closing <= 0) continue;

                        float time = Mathf.Min(closing / speedSq, settings.Horizon);
                        var closest = offset - relative * time;
                        float closestSq = closest.LengthSquared();
                        if (closestSq >= contact * contact) continue;
                        if (Profile) PredictedCollisions++;

                        float depth = 1 - Mathf.Sqrt(closestSq) / contact;
                        float urgency = 1 - .75f * (time / settings.Horizon);
                        float share = mobility[id] / (mobility[id] + mobility[other]);
                        float pressure = depth * urgency * share;
                        if (pressure <= best) continue;
                        float side = closest.Dot(lateral);
                        float sign = Mathf.Abs(side) > contact * .18f ? -Mathf.Sign(side) :
                            Mathf.Abs(previous) > .02f ? Mathf.Sign(previous) : 1;
                        turn = sign * pressure;
                        best = pressure;
                        threat = other;
                    }
                }
        if (Profile)
        {
            AvoidanceCandidates += settings.Budget - remaining;
            if (remaining == 0) AvoidanceBudgetHits++;
        }
        return Mathf.Clamp(turn * settings.Strength, -.55f, .55f);
    }

    public void Step(LabUnit[] units, ILabTerrain terrain, LabUnitDefinition[] catalogue) =>
        physical.Step(units, terrain, catalogue);
}
