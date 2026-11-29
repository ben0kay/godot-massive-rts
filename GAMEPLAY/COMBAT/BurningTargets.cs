// Advances one non-stacking burn per affected soldier on fixed simulation ticks.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal sealed class BurningTargets
{
    private struct Burn
    {
        internal int Unit;
        internal StructureHealth Source;
        internal float Remaining, Pending, TickInterval, DamagePerSecond;
    }

    private readonly List<Burn> active = new();
    private readonly Dictionary<int, int> slots = new();
    private readonly Random random = new(12345);

    internal void Apply(int id, BurningStats stats, StructureHealth source)
    {
        if (stats.Chance <= 0f || (stats.Chance < 1f && random.NextDouble() >= stats.Chance)) return;
        if (slots.TryGetValue(id, out int slot))
        {
            var current = active[slot];
            current.Remaining = stats.Duration;
            current.Source = source;
            current.DamagePerSecond = stats.DamagePerSecond;
            active[slot] = current;
            return;
        }

        slots.Add(id, active.Count);
        active.Add(new Burn { Unit = id, Source = source, Remaining = stats.Duration,
            TickInterval = stats.Interval, DamagePerSecond = stats.DamagePerSecond });
    }

    internal void Step(UnitState units, float dt)
    {
        for (int i = active.Count - 1; i >= 0; i--)
        {
            var burn = active[i];
            if (units.IsCombatant(burn.Unit))
            {
                float elapsed = Mathf.Min(dt, burn.Remaining);
                burn.Remaining -= elapsed;
                burn.Pending += elapsed;
                while (burn.Pending >= burn.TickInterval || (burn.Remaining <= 0f && burn.Pending > 0f))
                {
                    float period = Mathf.Min(burn.Pending, burn.TickInterval);
                    burn.Pending -= period;
                    units.Damage(burn.Unit, burn.DamagePerSecond * period, (int)WeaponDamageType.Thermal);
                    if (units.Health[burn.Unit] <= 0f)
                    {
                        burn.Source.Kills++;
                        break;
                    }
                }
                if (burn.Remaining > 0f && units.IsCombatant(burn.Unit))
                {
                    active[i] = burn;
                    continue;
                }
            }
            slots.Remove(burn.Unit);
            int last = active.Count - 1;
            if (i < last)
            {
                active[i] = active[last];
                slots[active[i].Unit] = i;
            }
            active.RemoveAt(last);
        }
    }
}
