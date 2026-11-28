// Resolves commander-death morale checks and advances only the units that are retreating.
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal sealed class BattleMorale(uint seed)
{
    private const float Radius = RallyPulse.Radius;
    private const float BlockedRetrySeconds = 3f;
    private const int ExitAttempts = 5;
    private readonly List<int> deaths = new();
    private readonly List<Retreat> retreating = new();
    private readonly RandomNumberGenerator random = new() { Seed = seed };
    private readonly record struct Retreat(int Id, Vector2 Exit, float Stalled = 0, int Attempts = 0, bool Crossing = false);

    internal void CommanderDied(int id) => deaths.Add(id);

    internal bool Resolve(UnitState units, SpatialGrid grid, AirSquadron aircraft, AutoBattlerRules rules, float boundary)
    {
        int previous = retreating.Count;
        foreach (int commander in deaths)
        {
            byte faction = units.Faction[commander];
            long Strength(byte team) => units.ArmyStatistics[team].Strength +
                (aircraft?.ArmyStatistics(team).Strength ?? 0);
            long own = Strength(faction), opposition = 0;
            foreach (byte team in Factions.DisplayOrder)
                if (team != faction) opposition = System.Math.Max(opposition, Strength(team));

            if (opposition <= 0) continue;
            Vector2 origin = ObstacleField.Xz(units.Position[commander]);
            var nearby = grid.GetNearbyAllies(origin, Radius, faction);
            while (nearby.MoveNext())
            {
                int id = nearby.Current;
                Vector2 position = ObstacleField.Xz(units.Position[id]);
                if (!units.IsCombatant(id) || units.IsAirborne(id) || position.DistanceSquaredTo(origin) > Radius * Radius) continue;
                ref readonly var type = ref units.Catalog[units.Type[id]];
                if (units.Type[id] == RuntimeUnitCatalog.RallyCommander || type.Speed <= 0) continue;

                float tier = Mathf.Clamp((type.SizeTier - 1f) / 3f, 0f, 1f);
                float chance = own > opposition ? Mathf.Lerp(.01f, .0025f, tier)
                    : own < opposition ? Mathf.Lerp(.05f, .02f, tier)
                    : Mathf.Lerp(.03f, .01f, tier);
                if (random.Randf() >= chance) continue;

                bool alongZ = rules?.LineAxis == AutoBattlerRules.DeploymentAxis.Z;
                bool lowSide = faction == Factions.Blue || faction == Factions.Red
                    ? (faction == Factions.Blue) != (rules?.FlipBlueSide == true)
                    : (alongZ ? origin.Y : origin.X) < 0f;
                float edge = (lowSide ? -1f : 1f) * boundary;
                float lateral = Mathf.Clamp(alongZ ? position.X : position.Y, -boundary + type.Footprint, boundary - type.Footprint);
                units.BeginRetreat(id);
                retreating.Add(new Retreat(id, alongZ ? new Vector2(lateral, edge) : new Vector2(edge, lateral)));
            }
        }
        deaths.Clear();
        return retreating.Count > previous;
    }

    internal void Move(UnitState units, ObstacleNavigation navigation, ObstacleField obstacles, AutoBattlerRules rules, float boundary, float dt)
    {
        bool alongZ = rules?.LineAxis == AutoBattlerRules.DeploymentAxis.Z;
        for (int i = retreating.Count - 1; i >= 0; i--)
        {
            Retreat retreat = retreating[i];
            int id = retreat.Id;
            if (units.IsAirborne(id)) continue;
            Vector2 from = ObstacleField.Xz(units.Position[id]);
            if (from.DistanceSquaredTo(retreat.Exit) < .0025f || retreat.Attempts == ExitAttempts)
            {
                units.FinishRetreat(id);
                retreating[i] = retreating[^1];
                retreating.RemoveAt(retreating.Count - 1);
                continue;
            }
            byte type = units.Type[id];
            ref readonly var stats = ref units.Catalog[type];
            // Navigate to a point one footprint inside the edge, then run through the exit.
            float inside = boundary - stats.Footprint - .06f;
            Vector2 approach = alongZ ? new Vector2(retreat.Exit.X, Mathf.Sign(retreat.Exit.Y) * inside)
                : new Vector2(Mathf.Sign(retreat.Exit.X) * inside, retreat.Exit.Y);
            bool crossing = retreat.Crossing || from.DistanceSquaredTo(approach) < .01f;
            Vector2 waypoint = crossing ? retreat.Exit : navigation == null ? approach :
                navigation.Steer(id, type, from, approach, 0f, out _, out _);
            Vector2 next = from.MoveToward(waypoint, stats.Speed * dt);
            var field = obstacles?.ForTier(stats.SizeTier);
            if (field != null && !crossing) next = field.ClipMove(from, next, stats.Footprint);
            Vector2 movement = next - from;
            if (movement.LengthSquared() > 0.00000001f)
            {
                units.Position[id] = units.OnTerrain(new Vector3(next.X, units.Position[id].Y, next.Y));
                units.Facing[id] = movement.Normalized();
                units.MoveSpeed[id] = stats.Speed;
                units.Dirty[id] = true;
                retreating[i] = retreat with { Stalled = 0, Crossing = crossing };
                continue;
            }
            float stalled = retreat.Stalled + dt;
            if (stalled < BlockedRetrySeconds)
            {
                retreating[i] = retreat with { Stalled = stalled };
                continue;
            }
            // Probe alternates along this faction's edge using the existing route budget.
            int attempt = retreat.Attempts + 1;
            float lateral = Mathf.Clamp((alongZ ? from.X : from.Y) + (attempt % 2 == 0 ? -1 : 1) *
                ((attempt + 1) / 2) * boundary * .4f, -boundary + stats.Footprint, boundary - stats.Footprint);
            Vector2 exit = alongZ ? new Vector2(lateral, retreat.Exit.Y) : new Vector2(retreat.Exit.X, lateral);
            retreating[i] = new Retreat(id, exit, Attempts: attempt);
        }
    }
}
