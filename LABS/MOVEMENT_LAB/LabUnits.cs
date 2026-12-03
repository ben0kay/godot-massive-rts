// Owns the experimental catalogue, seeded deployment and fixed-step unit state.
using System;
using Godot;

namespace MassiveRts.MovementLab;

internal readonly record struct LabUnitDefinition(string Name, Vector2 Size, float Radius, float Speed,
    float Weight, float MaxHealth, float Damage, float Range, float PreferredRange, float Cooldown,
    float TurnSpeed, float PushResistance);

internal enum LabEngagement : byte { Waiting, Moving, InRange, Attacking }

internal struct LabUnit
{
    public Vector2 Position, PreviousPosition, Velocity, Intention, Displacement, SeparationDisplacement;
    public float Facing, Health, ReadyAt, StationaryDuration, StuckDuration;
    public int Faction, Type, Target, AliveSlot;
    public LabEngagement Engagement;
}

internal sealed class LabUnits
{
    public const double StepSeconds = 1.0 / 60;
    private const float Dt = (float)StepSeconds;

    public static readonly LabUnitDefinition[] Catalogue =
    {
        new("Circle", new(.7f, .7f), .35f, 5, 1, 55, 8, .12f, .06f, .6f, 9, .1f),
        new("Square", new(.8f, .8f), .57f, 3.8f, 2, 95, 13, .15f, .08f, .85f, 7, .2f),
        new("Triangle", new(.8f, .9f), .61f, 4.5f, 1, 45, 9, 9, 8, 1.1f, 8, .1f),
        new("Rectangle", new(1.1f, 1.6f), .98f, 5.5f, 5, 150, 18, 7, 6, 1, 4, .55f),
        new("Large rectangle", new(1.6f, 2.4f), 1.45f, 3, 10, 260, 33, 11, 10, 1.5f, 2.5f, .8f)
    };

    public readonly LabUnit[] Units;
    public readonly float HalfExtent;
    private readonly int[][] living;
    private readonly int[] remaining;
    private readonly float[] pendingDamage;
    private readonly bool combat;
    public int Alive => remaining[0] + remaining[1];
    public bool Finished => remaining[0] == 0 || remaining[1] == 0;
    public long Ticks { get; private set; }

    // =========================================================
    public LabUnits(int count, int seed, int[,] weights, bool combat, bool wideFront)
    {
        this.combat = combat;
        Units = new LabUnit[count];
        if (combat) pendingDamage = new float[count];
        remaining = new[] { (count + 1) / 2, count / 2 };
        living = new[] { new int[remaining[0]], new int[remaining[1]] };
        var random = new Random(seed);
        int columns = Mathf.CeilToInt(Mathf.Sqrt(remaining[0] * (wideFront ? 3f : 1f)));
        const float spacing = 3f;
        int rows = (remaining[0] + columns - 1) / columns;
        HalfExtent = Mathf.Max(columns * spacing * .5f, rows * spacing + 24) + 8;
        int id = 0;
        for (int faction = 0; faction < 2; faction++)
        {
            int totalWeight = 0;
            for (int type = 0; type < Catalogue.Length; type++) totalWeight += weights[faction, type];
            for (int slot = 0; slot < remaining[faction]; slot++, id++)
            {
                int type = 0;
                if (totalWeight > 0)
                {
                    int roll = random.Next(totalWeight);
                    while (roll >= weights[faction, type]) roll -= weights[faction, type++];
                }
                int rowWidth = Math.Min(columns, remaining[faction] - (slot / columns) * columns);
                var position = new Vector2((slot % columns - (rowWidth - 1) * .5f) * spacing + (random.NextSingle() - .5f) * .08f,
                    (18 + slot / columns * spacing + random.NextSingle() * .08f) * (faction == 0 ? -1 : 1));
                Units[id] = new LabUnit { Position = position, PreviousPosition = position,
                    Faction = faction, Type = type, Target = -1, Health = Catalogue[type].MaxHealth,
                    AliveSlot = slot, Facing = faction == 0 ? 0 : Mathf.Pi };
                living[faction][slot] = id;
            }
        }
    }

    // =========================================================
    public void Step()
    {
        float time = ++Ticks * Dt;
        // All pursuit and range checks read the same start-of-tick positions.
        for (int id = 0; id < Units.Length; id++)
            if (Units[id].Health > 0) Units[id].PreviousPosition = Units[id].Position;

        for (int id = 0; id < Units.Length; id++)
        {
            ref var unit = ref Units[id];
            if (unit.Health <= 0) continue;
            int enemy = 1 - unit.Faction;
            if (unit.Target < 0 || Units[unit.Target].Health <= 0)
                unit.Target = remaining[enemy] == 0 ? -1 : living[enemy][unit.AliveSlot % remaining[enemy]];

            unit.Intention = unit.Displacement = unit.Velocity = Vector2.Zero;
            unit.Engagement = LabEngagement.Waiting;
            if (unit.Target >= 0)
            {
                ref var target = ref Units[unit.Target];
                var definition = Catalogue[unit.Type];
                var offset = target.PreviousPosition - unit.PreviousPosition;
                float distance = offset.Length();
                float contact = definition.Radius + Catalogue[target.Type].Radius;
                float stop = combat ? contact + definition.Range : contact;
                if (distance > .001f)
                    unit.Facing = Mathf.RotateToward(unit.Facing, Mathf.Atan2(offset.X, offset.Y), definition.TurnSpeed * Dt);
                if (distance > stop + .001f)
                {
                    unit.Engagement = LabEngagement.Moving;
                    unit.Intention = offset / distance;
                    // Limit closure to half the excess distance while both sides can advance.
                    unit.Displacement = unit.Intention * Mathf.Min(definition.Speed * Dt, (distance - stop) * .5f + .0005f);
                    unit.Position += unit.Displacement;
                    unit.Velocity = unit.Displacement / Dt;
                }
                else if (combat)
                {
                    unit.Engagement = LabEngagement.InRange;
                    if (time >= unit.ReadyAt)
                    {
                        unit.ReadyAt = time + definition.Cooldown;
                        unit.Engagement = LabEngagement.Attacking;
                        pendingDamage[unit.Target] += definition.Damage;
                    }
                }
            }

            bool stationary = unit.Displacement.LengthSquared() < .000001f;
            unit.StationaryDuration = stationary ? unit.StationaryDuration + Dt : 0;
            unit.StuckDuration = stationary && unit.Engagement == LabEngagement.Moving ? unit.StuckDuration + Dt : 0;
        }

        if (!combat) return;
        for (int id = 0; id < Units.Length; id++)
        {
            if (pendingDamage[id] == 0) continue;
            ref var unit = ref Units[id];
            unit.Health -= pendingDamage[id];
            pendingDamage[id] = 0;
            if (unit.Health > 0) continue;
            int faction = unit.Faction;
            int replacement = living[faction][--remaining[faction]];
            living[faction][unit.AliveSlot] = replacement;
            Units[replacement].AliveSlot = unit.AliveSlot;
        }
    }
}
