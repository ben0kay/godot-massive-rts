// Resolves lab-only footprint overlaps using deterministic, bounded grid passes.
using System;
using Godot;

namespace MassiveRts.MovementLab;

internal readonly record struct LabSeparationSettings(int Passes, int Budget, float Gap, float Strength, float Cap);

internal interface ILabSeparation
{
    string Id { get; }
    void Step(LabUnit[] units, ILabTerrain terrain, LabUnitDefinition[] catalogue);
}

// Optional pre-correction phase for a solver that owns legal movement reservations.
internal interface ILabMovementSeparation
{
    void Move(LabUnit[] units, ILabTerrain terrain, LabUnitDefinition[] catalogue, bool combat);
}

// Optional snapshot steering stage. Normal proposal acceptance still owns terrain checks.
internal interface ILabProposalSeparation
{
    void Steer(ReadOnlySpan<LabUnit> units, Span<Vector2> proposals, bool indexReady);
}

internal interface ILabSeparationMetrics
{
    bool Profile { get; set; }
    double GridMs { get; }
    double ClearanceMs { get; }
    double Correction { get; }
    long Blocked { get; }
    long Candidates { get; }
    long Overlaps { get; }
    long BudgetHits { get; }
    double PenetrationSum { get; }
    float PeakPenetration { get; }
}

internal sealed class LabNoSeparation : ILabSeparation
{
    public string Id => "sep.none";
    public void Step(LabUnit[] units, ILabTerrain terrain, LabUnitDefinition[] catalogue) { }
}

internal sealed class LabSeparation : ILabSeparation, ILabSeparationMetrics
{
    public string Id => "sep.baseline";
    private readonly LabSpatialIndex index;
    private readonly LabSeparationSettings settings;
    public double GridMs { get; private set; }
    public double ClearanceMs { get; private set; }
    public bool Profile { get; set; }
    public double Correction { get; private set; }
    public long Blocked { get; private set; }
    private readonly Vector2[] corrections;
    private readonly float[] radius, mobility;
    // Forward half of the 3x3 stencil. Same-cell pairs use the remainder of the linked list.
    private static readonly Vector2I[] Forward = { new(1, 0), new(-1, 1), new(0, 1), new(1, 1) };

    public long Candidates { get; private set; }
    public long Overlaps { get; private set; }
    public long BudgetHits { get; private set; }
    public double PenetrationSum { get; private set; }
    public float PeakPenetration { get; private set; }

    public LabSeparation(LabUnit[] units, LabUnitDefinition[] catalogue, LabSpatialIndex index, LabSeparationSettings settings)
    {
        this.index = index;
        this.settings = settings;
        radius = new float[units.Length];
        mobility = new float[units.Length];
        for (int i = 0; i < units.Length; i++)
        {
            var definition = catalogue[units[i].Type];
            radius[i] = definition.Radius;
            mobility[i] = Mathf.Max(.001f, 1 - definition.PushResistance) / definition.Weight;
        }
        corrections = new Vector2[units.Length];
    }

    // =========================================================
    public void Step(LabUnit[] units, ILabTerrain terrain, LabUnitDefinition[] catalogue)
    {
        Candidates = Overlaps = BudgetHits = Blocked = 0;
        Correction = GridMs = ClearanceMs = 0;
        PenetrationSum = PeakPenetration = 0;
        for (int pass = 0; pass < settings.Passes; pass++)
        {
            long start = Profile ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            index.Rebuild(units);
            if (Profile) GridMs += System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            Array.Clear(corrections);
            for (int i = 0; i < units.Length; i++)
            {
                if (units[i].Health <= 0) continue;
                int remaining = settings.Budget;
                Scan(units, i, index.Next[i], ref remaining);
                int x = index.Cells[i] % index.Side, y = index.Cells[i] / index.Side;
                foreach (var offset in Forward)
                {
                    if (remaining == 0) break;
                    int nx = x + offset.X, ny = y + offset.Y;
                    Scan(units, i, index.Head(nx, ny), ref remaining);
                }
                if (remaining == 0) BudgetHits++;
            }

            if (Profile) start = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int i = 0; i < units.Length; i++)
            {
                if (units[i].Health <= 0) continue;
                var push = corrections[i].LimitLength(settings.Cap / settings.Passes);
                if (push == Vector2.Zero) continue;
                var accepted = terrain.Accept(units[i].Position, push, catalogue[units[i].Type]);
                units[i].Position += accepted;
                units[i].SeparationDisplacement += accepted;
                if (Profile)
                {
                    Correction += accepted.Length();
                    if (accepted != push) Blocked++;
                }
            }
            if (Profile) ClearanceMs += System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
    }

    private void Scan(LabUnit[] units, int i, int other, ref int remaining)
    {
        for (int j = other; j >= 0 && remaining > 0; j = index.Next[j])
        {
            remaining--;
            Candidates++;
            Vector2 delta = units[j].Position - units[i].Position;
            float distanceSquared = delta.LengthSquared();
            float contact = radius[i] + radius[j] + settings.Gap;
            if (distanceSquared >= contact * contact) continue;

            float distance = Mathf.Sqrt(distanceSquared);
            float penetration = contact - distance;
            Overlaps++;
            if (Profile) PenetrationSum += penetration;
            PeakPenetration = Mathf.Max(PeakPenetration, penetration);
            // Coincident centres need a stable axis that does not depend on random state.
            Vector2 direction = distance > .00001f ? delta / distance :
                ((i ^ j) & 1) == 0 ? Vector2.Right : Vector2.Down;
            Vector2 push = direction * (penetration * settings.Strength);
            float mobilitySum = mobility[i] + mobility[j];
            corrections[i] -= push * (mobility[i] / mobilitySum);
            corrections[j] += push * (mobility[j] / mobilitySum);
        }
    }
}
