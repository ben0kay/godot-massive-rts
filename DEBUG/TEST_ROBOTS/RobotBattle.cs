// Runs the isolated fixed-step debug robot battle.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Godot;

namespace MassiveRts;

internal sealed class RobotBattle
{
    internal const float Dt = 1f / 60f, Radius = .4f, Reach = .88f;
    private const float Speed = 4f, CellSize = 1.6f, PushLimit = .175f;
    private const int AttackTicks = 54, DecisionTicks = 30, Damage = 5, HitPoints = 50, CandidateLimit = 64;

    internal readonly record struct Placement(Vector2 Position, int Team);
    internal readonly record struct Rules(bool Movement, bool Targeting, bool Combat, bool Separation, bool Terrain, bool Slopes)
    {
        internal static Rules Default => new(true, true, true, true, true, true);
    }

    internal struct Counts
    {
        internal long Ticks, TargetTime, MoveTime, SeparationTime, CombatTime, TotalTime, Searches, Blocked, Overlaps, Attacks, Deaths;
        internal long FlowTime, FlowRefreshes, FlowMaxRefresh;
        internal int Unreachable;
    }

    private struct Robot
    {
        internal Vector2 Position;
        internal int Team, Health, Target, NextAttack, FlowCell, NextAttach;
        internal bool FlowAtSeed;
    }

    private struct Cell
    {
        internal int Blue, Red;
    }

    private readonly Robot[] robots;
    private readonly int[] living, next, incoming;
    private readonly Vector2[] pushes;
    private readonly Dictionary<Vector2I, Cell> cells;
    private readonly int[] fallback = new int[2];
    private readonly TerrainHeightField terrain;
    private readonly ObstacleField field;
    private readonly float edge;
    private int aliveCount, tick;
    internal readonly Rules Settings;
    internal readonly int[] Alive = new int[2];
    internal Counts Metrics;
    internal RobotFlow Flow { get; }

    internal RobotBattle(IReadOnlyList<Placement> layout, Rules rules, TerrainHeightField terrain, ObstacleField field, float boundary, float flowPitch = 0f)
    {
        Settings = rules;
        this.terrain = terrain;
        this.field = field;
        edge = boundary - Radius;
        robots = new Robot[layout.Count];
        living = new int[robots.Length];
        next = rules.Targeting || rules.Separation ? new int[robots.Length] : null;
        cells = next == null ? null : new Dictionary<Vector2I, Cell>(robots.Length);
        incoming = rules.Combat ? new int[robots.Length] : null;
        pushes = rules.Separation ? new Vector2[robots.Length] : null;
        foreach (var mark in layout)
        {
            if (Mathf.Abs(mark.Position.X) > edge || Mathf.Abs(mark.Position.Y) > edge ||
                field?.IntersectsCircleUnprofiled(mark.Position, Radius) == true) continue;
            int id = aliveCount;
            robots[id] = new Robot { Position = mark.Position, Team = mark.Team, Health = HitPoints, Target = -1, FlowCell = -1 };
            living[aliveCount++] = id;
            Alive[mark.Team]++;
        }
        if (flowPitch > 0f && aliveCount != 0) Flow = new RobotFlow(flowPitch, edge, field);
    }

    internal int Count => aliveCount;

    internal Placement At(int slot)
    {
        ref readonly var robot = ref robots[living[slot]];
        return new Placement(robot.Position, robot.Team);
    }

    internal void Step()
    {
        long total = Stopwatch.GetTimestamp();
        if (Flow != null && Settings.Targeting) RefreshFlow();
        if (Settings.Targeting && Alive[0] != 0 && Alive[1] != 0)
        {
            long start = Stopwatch.GetTimestamp();
            Rebuild();
            Acquire();
            Metrics.TargetTime += Stopwatch.GetTimestamp() - start;
        }
        if (Settings.Movement && Settings.Targeting)
        {
            long start = Stopwatch.GetTimestamp();
            if (Flow == null) Move();
            else MoveWithFlow();
            Metrics.MoveTime += Stopwatch.GetTimestamp() - start;
        }
        if (Settings.Separation && aliveCount > 1)
        {
            long start = Stopwatch.GetTimestamp();
            Rebuild();
            Separate();
            Metrics.SeparationTime += Stopwatch.GetTimestamp() - start;
        }
        if (Settings.Combat && Settings.Targeting)
        {
            long start = Stopwatch.GetTimestamp();
            Fight();
            Metrics.CombatTime += Stopwatch.GetTimestamp() - start;
        }
        tick++;
        Metrics.Ticks++;
        Metrics.TotalTime += Stopwatch.GetTimestamp() - total;
    }

    private static Vector2I Key(Vector2 position) =>
        new(Mathf.FloorToInt(position.X / CellSize), Mathf.FloorToInt(position.Y / CellSize));

    private void Rebuild()
    {
        cells.Clear();
        fallback[0] = fallback[1] = -1;
        for (int slot = aliveCount - 1; slot >= 0; slot--)
        {
            int id = living[slot];
            ref readonly var robot = ref robots[id];
            Vector2I key = Key(robot.Position);
            cells.TryGetValue(key, out var cell);
            if (robot.Team == 0) { next[id] = cell.Blue - 1; cell.Blue = id + 1; }
            else { next[id] = cell.Red - 1; cell.Red = id + 1; }
            cells[key] = cell;
            fallback[robot.Team] = id;
        }
    }

    private void Acquire()
    {
        for (int slot = 0; slot < aliveCount; slot++)
        {
            int id = living[slot];
            if (id % DecisionTicks != tick % DecisionTicks) continue;
            ref var robot = ref robots[id];
            Vector2I center = Key(robot.Position);
            int team = 1 - robot.Team;
            int chosen = Flow == null ? fallback[team] : Flow.Destination(robot.Team, robot.FlowCell);
            if (chosen >= 0 && robots[chosen].Health <= 0) chosen = -1;
            int budget = CandidateLimit;
            float best = float.PositiveInfinity;
            for (int z = -1; z <= 1 && budget > 0; z++)
            for (int x = -1; x <= 1 && budget > 0; x++)
            {
                if (!cells.TryGetValue(center + new Vector2I(x, z), out var cell)) continue;
                for (int other = (team == 0 ? cell.Blue : cell.Red) - 1; other >= 0 && budget > 0; other = next[other])
                {
                    budget--;
                    float distance = robot.Position.DistanceSquaredTo(robots[other].Position);
                    if (distance >= best || Flow != null &&
                        (distance > Reach * Reach || !LegalContact(robot.Position, robots[other].Position, distance))) continue;
                    best = distance;
                    chosen = other;
                }
            }
            robot.Target = chosen;
            Metrics.Searches++;
        }
    }

    private void Move()
    {
        for (int slot = 0; slot < aliveCount; slot++)
        {
            ref var robot = ref robots[living[slot]];
            if (robot.Target < 0 || robots[robot.Target].Health <= 0) continue;
            Vector2 offset = robots[robot.Target].Position - robot.Position;
            float distance = offset.Length();
            float stop = Settings.Combat ? Reach - .02f : Radius * 2f;
            if (distance <= stop) continue;
            Vector2 direction = offset / distance;
            Advance(ref robot, direction, distance - stop);
        }
    }

    private void RefreshFlow()
    {
        for (int team = 0; team < 2; team++)
        {
            long started = Stopwatch.GetTimestamp();
            if (Flow.TryStart(team, tick))
            {
                for (int slot = 0; slot < aliveCount; slot++)
                {
                    int id = living[slot];
                    ref readonly var enemy = ref robots[id];
                    if (enemy.Team != team) Flow.AddSource(team, id, enemy.Position);
                }
                Flow.SetSources(team);
            }
            else if (!Flow.IsBuilding(team)) continue;
            Flow.Advance(team, started, ref Metrics);
        }
    }

    private void MoveWithFlow()
    {
        Metrics.Unreachable = 0;
        for (int slot = 0; slot < aliveCount; slot++)
        {
            ref var robot = ref robots[living[slot]];
            int team = robot.Team;
            if (Alive[1 - team] == 0 || Flow.Version(team) == 0) continue;
            int cell = robot.FlowCell;
            if (cell < 0 || Flow.Next(team, cell) < 0 ||
                robot.Position.DistanceSquaredTo(Flow.Center(cell)) > 4f * Flow.Pitch * Flow.Pitch)
            {
                if (tick >= robot.NextAttach)
                {
                    robot.FlowCell = cell = Flow.Attach(team, robot.Position);
                    robot.FlowAtSeed = false;
                    robot.NextAttach = tick + 6;
                }
                else cell = -1;
                if (cell < 0)
                {
                    Metrics.Unreachable++;
                    continue;
                }
            }

            float stop = Settings.Combat ? Reach - .02f : Radius * 2f;
            if (robot.Target >= 0 && robots[robot.Target].Health > 0)
            {
                Vector2 enemy = robots[robot.Target].Position;
                float squared = robot.Position.DistanceSquaredTo(enemy);
                if (squared <= stop * stop && LegalContact(robot.Position, enemy, squared)) continue;
            }

            Vector2 waypoint = Flow.Center(cell);
            int nextCell = Flow.Next(team, cell);
            if (robot.Position.DistanceSquaredTo(waypoint) <= .000001f ||
                robot.FlowAtSeed && nextCell == cell)
            {
                if (nextCell != cell)
                {
                    robot.FlowCell = nextCell;
                    robot.FlowAtSeed = false;
                    waypoint = Flow.Center(nextCell);
                }
                else
                {
                    robot.FlowAtSeed = true;
                    int enemy = Flow.Destination(team, cell);
                    if (enemy < 0 || robots[enemy].Health <= 0) continue;
                    waypoint = robots[enemy].Position;
                    Vector2 approach = waypoint - robot.Position;
                    float range = approach.Length();
                    if (range > stop && !Advance(ref robot, approach / range, range - stop)) robot.FlowCell = -1;
                    // Keep the current root while approaching its live representative.
                    continue;
                }
            }
            Vector2 offset = waypoint - robot.Position;
            float distance = offset.Length();
            if (distance > 0f && !Advance(ref robot, offset / distance, distance)) robot.FlowCell = -1;
        }
    }

    private bool Advance(ref Robot robot, Vector2 direction, float distance)
    {
        float grade = terrain?.Grade(new Vector3(robot.Position.X, 0, robot.Position.Y), direction) ?? 0f;
        float factor = grade < -.02f ? 1f + Mathf.Min(1f, (-grade - .02f) / .33f) * .1f :
            grade <= .02f ? 1f : 1f - .2f * Mathf.Clamp(
                (Mathf.Atan(grade) - Mathf.Atan(.02f)) / (Mathf.DegToRad(20f) - Mathf.Atan(.02f)), 0f, 1f);
        Vector2 desired = robot.Position + direction * Mathf.Min(distance, Speed * Dt * factor);
        robot.Position = Accept(robot.Position, desired);
        return robot.Position == desired;
    }

    private Vector2 Accept(Vector2 from, Vector2 desired)
    {
        desired = new Vector2(Mathf.Clamp(desired.X, -edge, edge), Mathf.Clamp(desired.Y, -edge, edge));
        Vector2 result = field?.ClipMove(from, desired, Radius) ?? desired;
        if (result != desired) Metrics.Blocked++;
        return result;
    }

    private void Separate()
    {
        Array.Clear(pushes);
        const float diameter = Radius * 2;
        for (int slot = 0; slot < aliveCount; slot++)
        {
            int id = living[slot], budget = CandidateLimit;
            Vector2 position = robots[id].Position;
            Vector2I center = Key(position);
            for (int z = -1; z <= 1 && budget > 0; z++)
            for (int x = -1; x <= 1 && budget > 0; x++)
            {
                if (!cells.TryGetValue(center + new Vector2I(x, z), out var cell)) continue;
                for (int team = 0; team < 2 && budget > 0; team++)
                for (int other = (team == 0 ? cell.Blue : cell.Red) - 1; other >= 0 && budget > 0; other = next[other])
                {
                    budget--;
                    if (other <= id) continue;
                    Vector2 offset = robots[other].Position - position;
                    float squared = offset.LengthSquared();
                    if (squared >= diameter * diameter) continue;
                    float distance = Mathf.Sqrt(squared);
                    Vector2 direction = distance > .00001f ? offset / distance :
                        ((id + other) & 1) == 0 ? Vector2.Right : Vector2.Up;
                    Vector2 correction = direction * ((diameter - distance) * .5f);
                    pushes[id] -= correction;
                    pushes[other] += correction;
                    Metrics.Overlaps++;
                }
            }
        }
        for (int slot = 0; slot < aliveCount; slot++)
        {
            int id = living[slot];
            if (pushes[id] == Vector2.Zero) continue;
            ref var robot = ref robots[id];
            robot.Position = Accept(robot.Position, robot.Position + pushes[id].LimitLength(PushLimit));
        }
    }

    private bool LegalContact(Vector2 from, Vector2 to, float squared)
    {
        if (terrain != null)
        {
            float difference = terrain.At(from.X, from.Y) - terrain.At(to.X, to.Y);
            if (squared + difference * difference > Reach * Reach) return false;
        }
        return field?.FirstHit(from, to, 0f, out _) != true;
    }

    private void Fight()
    {
        for (int slot = 0; slot < aliveCount; slot++)
        {
            ref var robot = ref robots[living[slot]];
            if (tick < robot.NextAttack || robot.Target < 0) continue;
            ref readonly var enemy = ref robots[robot.Target];
            float squared = enemy.Position.DistanceSquaredTo(robot.Position);
            if (enemy.Health <= 0 || squared > Reach * Reach) continue;
            if (!LegalContact(robot.Position, enemy.Position, squared)) continue;
            robot.NextAttack = tick + AttackTicks;
            incoming[robot.Target] += Damage;
            Metrics.Attacks++;
        }
        int retained = 0;
        for (int slot = 0; slot < aliveCount; slot++)
        {
            int id = living[slot];
            ref var robot = ref robots[id];
            robot.Health -= incoming[id];
            incoming[id] = 0;
            if (robot.Health > 0) living[retained++] = id;
            else { Alive[robot.Team]--; Metrics.Deaths++; }
        }
        aliveCount = retained;
    }
}
