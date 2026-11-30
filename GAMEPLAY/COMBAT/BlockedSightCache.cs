// Reuses short-lived blocked ground-unit sightlines across movement and attack checks.
using System;
using Godot;

namespace MassiveRts;

internal sealed class BlockedSightCache
{
    private const float EndpointToleranceSquared = .1f * .1f;
    private record struct Entry(ObstacleField Field, int Target, Vector2 From, Vector2 To, int Expires);
    private Entry[] entries;
    private ObstacleField movementField, sightField;
    private int lifetime, tick;

    internal int Queries { get; private set; }
    internal int Hits { get; private set; }

    internal void BeginTick(int currentTick, int cacheTicks, ObstacleField movement, ObstacleField sight)
    {
        if (entries != null && (cacheTicks != lifetime || movement != movementField || sight != sightField))
            Array.Clear(entries);
        tick = currentTick;
        lifetime = cacheTicks;
        movementField = movement;
        sightField = sight;
    }

    internal void ResetCounters() => Queries = Hits = 0;

    internal bool Blocks(UnitState units, int attacker, int target, ObstacleField field)
    {
        Vector3 from = units.Position[attacker], to = units.Position[target];
        Vector2 fromXZ = ObstacleField.Xz(from), toXZ = ObstacleField.Xz(to);
        if (lifetime > 0 && entries != null)
        {
            ref var entry = ref entries[attacker];
            if (entry.Field == field && entry.Target == target && tick < entry.Expires &&
                fromXZ.DistanceSquaredTo(entry.From) < EndpointToleranceSquared &&
                toXZ.DistanceSquaredTo(entry.To) < EndpointToleranceSquared)
            {
                Hits++;
                return true;
            }
            entry = default;
        }

        Queries++;
        bool blocked = field.BlocksSight(from, to);
        if (blocked && lifetime > 0)
        {
            entries ??= new Entry[units.Position.Length];
            entries[attacker] = new Entry(field, target, fromXZ, toXZ, tick + lifetime);
        }
        return blocked;
    }
}
