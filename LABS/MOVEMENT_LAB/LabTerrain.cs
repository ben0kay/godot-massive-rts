// Owns lab geometry and one swept legality rule shared by movement and separation.
using System;
using Godot;

namespace MassiveRts.MovementLab;

internal enum LabTerrainKind { Flat, Rolling, SteepHill, Walls, Water, River, NarrowPassage, TwoWayPassage }

internal interface ILabTerrain
{
    string Id { get; }
    float Extent { get; }
    float Height(Vector2 point);
    bool CanStand(Vector2 point, in LabUnitDefinition unit);
    Vector2 Accept(Vector2 from, Vector2 proposed, in LabUnitDefinition unit);
}

internal sealed class LabTerrain : ILabTerrain
{
    public readonly LabTerrainKind Kind;
    public readonly Rect2[] Barriers;
    private readonly Rect2[] slopeRegions;
    private readonly float slope, slopeAngle;
    private readonly float hillRadius, movementPenalty;
    public float Extent { get; }
    public string Id => $"terrain.{Kind}";

    public LabTerrain(LabTerrainKind kind, float extent, float movementPenalty)
    {
        Kind = kind;
        Extent = extent;
        this.movementPenalty = movementPenalty;
        hillRadius = Math.Min(extent * .5f, 24);
        Barriers = kind switch
        {
            LabTerrainKind.Walls => new[] { new Rect2(-extent * .4f, -1, extent * .8f, 2) },
            LabTerrainKind.Water => new[] { new Rect2(-extent * .72f, -5, extent * 1.44f, 10) },
            LabTerrainKind.River => Split(extent, 5, 3),
            LabTerrainKind.NarrowPassage => Split(extent, 2.3f, 2),
            LabTerrainKind.TwoWayPassage => Split(extent, 3, 3),
            _ => Array.Empty<Rect2>()
        };
        if (kind == LabTerrainKind.SteepHill)
        {
            // Square hill with a flat summit, four constant-angle faces and no discontinuities.
            float r = hillRadius, i = r * .35f;
            slopeRegions = new[] { new Rect2(-r, -r, r - i, 2 * r), new Rect2(i, -r, r - i, 2 * r),
                new Rect2(-i, -r, 2 * i, r - i), new Rect2(-i, i, 2 * i, r - i) };
            slope = 1.25f;
        }
        else if (kind == LabTerrainKind.Rolling)
        {
            slopeRegions = new[] { new Rect2(-extent, -extent, extent * 2, extent * 2) };
            slope = .24f;
        }
        else slopeRegions = Array.Empty<Rect2>();
        slopeAngle = Mathf.RadToDeg(Mathf.Atan(slope));
    }

    private static Rect2[] Split(float extent, float gap, float depth) =>
        new[] { new Rect2(-extent, -depth, extent - gap, depth * 2), new Rect2(gap, -depth, extent - gap, depth * 2) };

    public float Height(Vector2 point) => Kind switch
    {
        LabTerrainKind.Rolling => .24f * (6 - Mathf.Abs(Mathf.PosMod(point.X + 6, 24) - 12)),
        LabTerrainKind.SteepHill => slope * Mathf.Clamp(hillRadius - Mathf.Max(Mathf.Abs(point.X), Mathf.Abs(point.Y)),
            0, hillRadius * .65f),
        _ => 0
    };

    public bool CanStand(Vector2 point, in LabUnitDefinition unit) =>
        Mathf.Abs(point.X) <= Extent - unit.Radius && Mathf.Abs(point.Y) <= Extent - unit.Radius &&
        Sweep(point, Vector2.Zero, unit) == 1;

    // =========================================================
    public Vector2 Accept(Vector2 from, Vector2 proposed, in LabUnitDefinition unit)
    {
        float limit = Extent - unit.Radius;
        Vector2 end = from + proposed;
        // Preserve exact proposals on ordinary flat-ground moves.
        Vector2 delta = Mathf.Abs(end.X) <= limit && Mathf.Abs(end.Y) <= limit ? proposed :
            new Vector2(Mathf.Clamp(end.X, -limit, limit), Mathf.Clamp(end.Y, -limit, limit)) - from;
        if (slopeRegions.Length != 0 && delta != Vector2.Zero)
        {
            float rise = Mathf.Abs(Height(from + delta) - Height(from));
            delta *= 1 / (1 + rise / delta.Length() * movementPenalty);
        }
        return delta * Sweep(from, delta, unit);
    }

    private float Sweep(Vector2 from, Vector2 delta, in LabUnitDefinition unit)
    {
        float first = 1;
        foreach (var barrier in Barriers) first = Hit(from, delta, barrier.Grow(unit.Radius), first);
        if (slopeRegions.Length != 0 && slopeAngle > unit.MaxSlope)
            foreach (var region in slopeRegions) first = Hit(from, delta, region.Grow(unit.Radius), first);
        return first < 1 ? Math.Max(0, first - .0001f / Math.Max(.001f, delta.Length())) : 1;
    }

    private static float Hit(Vector2 from, Vector2 delta, Rect2 box, float limit)
    {
        float enter = 0, leave = limit;
        if (!Slab(from.X, delta.X, box.Position.X, box.End.X, ref enter, ref leave) ||
            !Slab(from.Y, delta.Y, box.Position.Y, box.End.Y, ref enter, ref leave)) return limit;
        // A hit exactly at the endpoint still gets a small clearance inset.
        return Math.Min(enter, .999999f);
    }

    private static bool Slab(float position, float delta, float min, float max, ref float enter, ref float leave)
    {
        if (Mathf.Abs(delta) < .000001f) return position >= min && position <= max;
        float a = (min - position) / delta, b = (max - position) / delta;
        enter = Math.Max(enter, Math.Min(a, b));
        leave = Math.Min(leave, Math.Max(a, b));
        return enter <= leave;
    }
}
