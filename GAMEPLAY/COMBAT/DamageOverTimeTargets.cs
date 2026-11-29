// Advances non-stacking typed damage-over-time effects on active targets on fixed simulation ticks.
using System;
using System.Collections.Generic;

namespace MassiveRts;

internal sealed class DamageOverTimeTargets
{
    private struct Burn
    {
        internal int Unit, Attacker;
        internal WeaponEffectKind Kind;
        internal StructureHealth Source, Structure;
        internal float Remaining, Pending, TickInterval, DamagePerSecond;
    }

    private readonly List<Burn> active = new();
    private readonly Dictionary<(int Unit, StructureHealth Structure, WeaponEffectKind Kind), int> slots = new();
    private readonly Random random = new(12345);
    private readonly Random legacyRandom = new(12345);

    internal bool Roll(float chance, bool legacy = false) => chance >= 1f ||
        (chance > 0f && (legacy ? legacyRandom : random).NextDouble() < chance);

    internal void Apply(int id, in CompiledWeaponEffect stats, StructureHealth source, int attacker = -1, StructureHealth structure = null)
    {
        var key = (id, structure, stats.Kind);
        if (slots.TryGetValue(key, out int slot))
        {
            if (stats.Refresh == WeaponEffectRefresh.KeepExisting) return;
            var current = active[slot];
            current.Remaining = stats.Duration;
            current.Source = source;
            current.Attacker = attacker;
            current.DamagePerSecond = stats.DamagePerSecond;
            active[slot] = current;
            return;
        }

        slots.Add(key, active.Count);
        active.Add(new Burn { Unit = id, Kind = stats.Kind, Source = source, Structure = structure, Attacker = attacker, Remaining = stats.Duration,
            TickInterval = stats.Interval, DamagePerSecond = stats.DamagePerSecond });
    }

    internal void Step(UnitState units, float dt) => Step(units, null, dt);
    internal void Step(AirSquadron air, float dt) => Step(null, air, dt);

    private void Step(UnitState units, AirSquadron air, float dt)
    {
        for (int i = active.Count - 1; i >= 0; i--)
        {
            var burn = active[i];
            if (Alive(burn, units, air))
            {
                float elapsed = Mathf.Min(dt, burn.Remaining);
                burn.Remaining -= elapsed;
                burn.Pending += elapsed;
                while (burn.Pending >= burn.TickInterval || (burn.Remaining <= 0f && burn.Pending > 0f))
                {
                    float period = Mathf.Min(burn.Pending, burn.TickInterval);
                    burn.Pending -= period;
                    int type = (int)(burn.Kind == WeaponEffectKind.Burning ? WeaponDamageType.Thermal : WeaponDamageType.Corrosive);
                    float amount = burn.DamagePerSecond * period;
                    if (burn.Structure != null) burn.Structure.Damage(amount, type);
                    else if (air != null) air.ApplyDamage(burn.Unit, amount, type);
                    else units.Damage(burn.Unit, amount, type, attacker: burn.Attacker, creditInactiveAttacker: true);
                    if (!Alive(burn, units, air))
                    {
                        if (burn.Source != null) burn.Source.Kills++;
                        break;
                    }
                }
                if (burn.Remaining > 0f && Alive(burn, units, air))
                {
                    active[i] = burn;
                    continue;
                }
            }
            slots.Remove((burn.Unit, burn.Structure, burn.Kind));
            int last = active.Count - 1;
            if (i < last)
            {
                active[i] = active[last];
                slots[(active[i].Unit, active[i].Structure, active[i].Kind)] = i;
            }
            active.RemoveAt(last);
        }
    }
    internal int CopyBurnPositions(UnitState units, Span<Godot.Vector3> positions)
    {
        int count = 0;
        // Bound the visual sample independently of the combat workload.
        for (int i = 0; i < active.Count && i < 128 && count < positions.Length; i++)
        {
            var burn = active[i];
            if (burn.Kind != WeaponEffectKind.Burning || !Alive(burn, units, null)) continue;
            if (burn.Structure is { } structure)
            {
                var center = (structure.Area.Min + structure.Area.Max) * .5f;
                positions[count++] = units.OnTerrain(new Godot.Vector3(center.X, 0, center.Y)) + Godot.Vector3.Up * .6f;
            }
            else positions[count++] = units.Position[burn.Unit] + Godot.Vector3.Up * .35f;
        }
        return count;
    }

    private static bool Alive(in Burn burn, UnitState units, AirSquadron air) => burn.Structure != null
        ? !burn.Structure.Destroyed : air != null ? air.IsAlive(burn.Unit) : units.IsCombatant(burn.Unit);
}
