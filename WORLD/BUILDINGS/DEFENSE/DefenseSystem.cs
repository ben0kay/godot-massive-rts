// Updates stationary defenses against the shared soldier grid and damage pipeline.
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal sealed class DefenseSystem
{

    private struct Tower
    {
        public BuildingStats Stats;
        public byte Faction;
        public Vector3 Pivot;
        public ObstacleRectangle Footprint;
        public int Target;
        public float Yaw, Cooldown, BeamRemaining, BeamSlope, LeftRecoil, RightRecoil;
        public byte NextGroundMuzzle;
        public int AirAmmo, AirSocket;
        public float AirCooldown, BaseHeight, MineRemaining;
        public bool MineTriggered, MineSpent;
    }

    private readonly Tower[] towers;
    private readonly DefenseRenderer renderer;
    private readonly StructureHealth[] structures;
    private readonly ObstacleField staticWalls;
    private readonly bool[] removed;
    private readonly bool reusableSlots;
    private int activeMines;
    internal bool HasMines => activeMines > 0;
    public IReadOnlyList<StructureHealth> Structures => structures;
    public int ActiveCount { get; private set; }

    internal bool TryGetTower(int index, out StructureHealth structure, out BuildingStats stats, out Vector3 pivot)
    {
        structure = structures[index];
        stats = towers[index].Stats;
        pivot = towers[index].Pivot;
        return structure is { Destroyed: false };
    }

    // Command mode registers and removes individual towers in bounded, reusable slots.
    public DefenseSystem(DefenseRenderer renderer, int capacity)
    {
        this.renderer = renderer;
        reusableSlots = true;
        structures = new StructureHealth[capacity];
        towers = new Tower[capacity];
        removed = new bool[capacity];
    }

    public void AddTower(StructureHealth structure, BuildingStats stats, float height, float ground, UnitState units = null)
    {
        int slot = System.Array.IndexOf(structures, null);
        structures[slot] = structure;
        towers[slot] = CreateTower(structure, stats, height, ground);
        renderer.ShowTower(slot, structure.Area, structure.Faction, height, ground, stats.Model,
            stats.ShieldEmitter.Enabled ? stats.ShieldEmitter.Radius : 0f, mine: stats.ProximityMine, concealMine: true);
        renderer.SetAirAmmo(slot, stats.AirDefense.Magazine, 0);
        ActiveCount++;
        if (stats.ProximityMine) activeMines++;
        if (units != null) RegisterDome(units, slot);
    }

    // Authored mines reserve a renderer slot but never enter the attackable building list.
    internal void AddMine(ObstacleRectangle area, byte faction, BuildingStats stats, float height, float ground)
    {
        var slot = new StructureHealth(area, faction, stats.Health, stats.Resistances, inert: true);
        AddTower(slot, stats, height, ground);
    }

    internal void RegisterStructureDomes(UnitState units)
    {
        for (int i = 0; i < towers.Length; i++)
            RegisterDome(units, i);
    }

    private void RegisterDome(UnitState units, int slot)
    {
        if (structures[slot] is not { Destroyed: false } structure) return;
        var tower = towers[slot];
        if (!tower.Stats.ShieldEmitter.Enabled) return;
        Vector3 center = tower.Pivot - Vector3.Up * (tower.BaseHeight + 0.25f);
        units.StructureDomes.Add(structure, center, tower.Stats.ShieldEmitter,
            dome => renderer.RefreshStructureDome(slot, dome));
    }

    public void RemoveTower(StructureHealth structure)
    {
        int slot = System.Array.IndexOf(structures, structure);
        if (slot < 0) return;
        renderer.HideTower(slot);
        structures[slot] = null;
        ActiveCount--;
    }

    public DefenseSystem(IReadOnlyList<BuildingPlacement> placements, RuntimeBuildingCatalog catalog,
        float height, DefenseRenderer renderer, DamageRules rules, ObstacleField staticWalls, TerrainHeightField terrain = null)
    {
        this.renderer = renderer;
        this.staticWalls = staticWalls;
        structures = new StructureHealth[placements.Count];
        removed = new bool[placements.Count];
        towers = new Tower[placements.Count];
        for (int i = 0; i < towers.Length; i++)
        {
            var placement = placements[i];
            var area = placement.Footprint(catalog);
            var stats = catalog[placement.Type];
            structures[i] = new StructureHealth(area, placement.Faction, stats.Health, stats.Resistances, inert: stats.ProximityMine) { IsTower = !stats.ProximityMine, DamageSmoke = stats.DamageSmoke };
            if (stats.ProximityMine) { removed[i] = true; activeMines++; }
            float ground = terrain?.FootprintHeight(area.Min, area.Max, out _) ?? 0f;
            towers[i] = CreateTower(structures[i], stats, height, ground);
            renderer.SetAirAmmo(i, stats.AirDefense.Magazine, 0);
        }
    }

    private static Tower CreateTower(StructureHealth structure, BuildingStats stats, float height, float ground) =>
        new() { Stats = stats, Faction = structure.Faction, Footprint = structure.Area,
            Pivot = DefenseRenderer.Pivot(structure.Area, height) + Vector3.Up * ground, Target = -1,
            BaseHeight = height, AirAmmo = stats.AirDefense.Magazine };

    public bool RemoveDestroyed(out ObstacleField field, ShockwaveRenderer effects = null, TerrainHeightField terrain = null, WreckField wrecks = null)
    {
        field = null;
        bool changed = false;
        int alive = 0;
        for (int i = 0; i < structures.Length; i++)
        {
            if (!structures[i].Destroyed) { alive++; continue; }
            if (removed[i]) continue;
            removed[i] = true;
            effects?.EmitBuildingDestruction(structures[i], terrain);
            if (wrecks != null)
            {
                var tower = towers[i];
                Vector3 ground = tower.Pivot - Vector3.Up * (tower.BaseHeight + 0.25f);
                wrecks.AddTowerWreck(structures[i], renderer.CaptureTowerWreck(i, ground, tower.BaseHeight));
            }
            renderer.HideTower(i);
            changed = true;
        }
        if (!changed) return false;
        field = staticWalls;
        if (alive == 0) return true;

        int wallCount = staticWalls?.RectangleCount ?? 0;
        var rectangles = new ObstacleRectangle[wallCount + alive];
        if (staticWalls != null) staticWalls.Rectangles.CopyTo(rectangles);
        foreach (var structure in structures)
            if (!structure.Destroyed) rectangles[wallCount++] = structure.Area;
        field = new ObstacleField(rectangles);
        return true;
    }

    // =========================================================
    // Run before soldiers move so range queries use the positions indexed this tick.
    public void Step(UnitState units, SpatialGrid grid, ObstacleField obstacles, ProjectileSystem projectiles, float dt, int acquisitionStep, float acquisitionSeconds, ShockwaveRenderer effects = null)
    {
        int refreshInterval = Mathf.Max(1, Mathf.RoundToInt(0.2f / acquisitionSeconds));
        for (int i = 0; i < towers.Length; i++)
        {
            ref Tower tower = ref towers[i];
            TowerWeapon weapon = tower.Stats.Weapon;
            if (weapon == TowerWeapon.ProximityMine)
            {
                if (!tower.MineSpent && grid != null) StepMine(i, ref tower, units, grid, dt, effects);
                continue;
            }
            if (structures[i] is not { Destroyed: false } structure) continue;
            renderer.SetDamageCracks(i, structure.Health / structure.MaxHealth);
            if (weapon == TowerWeapon.None || weapon == TowerWeapon.AntiAir) continue;
            if (units.InDenseForest(tower.Pivot))
            {
                tower.Target = -1;
                if (tower.BeamRemaining > 0f) renderer.HideBeam(i);
                tower.BeamRemaining = 0f;
                continue;
            }
            bool directProjectile = tower.Stats.DirectProjectile && weapon == TowerWeapon.Projectile;
            bool rocket = weapon == TowerWeapon.Projectile && !directProjectile;
            float oldYaw = tower.Yaw, oldSlope = tower.BeamSlope, left = tower.LeftRecoil, right = tower.RightRecoil;
            float returnSpeed = rocket ? 1.25f : 1.8f;
            tower.LeftRecoil = Mathf.MoveToward(left, 0f, returnSpeed * dt);
            tower.RightRecoil = Mathf.MoveToward(right, 0f, returnSpeed * dt);
            if (tower.BeamRemaining <= 0f && tower.Cooldown > 0f) tower.Cooldown -= dt;

            if (grid == null || tower.Target < 0 || !Valid(in tower, units, tower.Target, obstacles))
            {
                tower.Target = -1;
                tower.Cooldown = Mathf.Max(0f, tower.Cooldown);
                if (grid != null && acquisitionStep >= 0 && i % refreshInterval == acquisitionStep % refreshInterval)
                    Acquire(ref tower, units, grid, obstacles);
            }

            bool aligned = false;
            if (tower.Target >= 0)
            {
                Vector3 offset = units.Position[tower.Target] - tower.Pivot;
                float desired = Mathf.Atan2(-offset.X, -offset.Z);
                float error = Mathf.Wrap(desired - tower.Yaw, -Mathf.Pi, Mathf.Pi);
                float step = tower.Stats.TurnRate * dt;
                tower.Yaw = Mathf.Wrap(tower.Yaw + Mathf.Clamp(error, -step, step), -Mathf.Pi, Mathf.Pi);
                aligned = Mathf.Abs(error) <= step;
                if (!rocket)
                {
                    Vector3 target = units.Position[tower.Target] + Vector3.Up * (units.Catalog[units.Type[tower.Target]].Height * 0.5f);
                    float slope = (target.Y - tower.Pivot.Y) / Mathf.Max(1f, ObstacleField.Xz(offset).Length());
                    tower.BeamSlope = Mathf.MoveToward(tower.BeamSlope, Mathf.Clamp(slope, -1f, 1f), step);
                    if (tower.BeamRemaining <= 0f) tower.BeamSlope = Mathf.Clamp(slope, -1f, 1f);
                }
            }

            if (aligned && tower.Cooldown <= 0f && tower.BeamRemaining <= 0f)
            {
                if (directProjectile)
                {
                    var mounts = tower.Stats.DirectMounts;
                    var mount = mounts[tower.NextGroundMuzzle];
                    Basis yaw = new(Vector3.Up, tower.Yaw);
                    Vector3 muzzle = tower.Stats.Model.WeaponPose(tower.Pivot, yaw, tower.BeamSlope, 0, 0f) * mount.Muzzle;
                    Vector3 aim = units.Position[tower.Target] + Vector3.Up *
                        (units.Catalog[units.Type[tower.Target]].Height * 0.5f);
                    // The short barrels sit inside the tower footprint. Ignore only
                    // that rectangle; direct rounds still stop at cover and terrain.
                    if (projectiles?.LaunchFrom(muzzle, aim, tower.Faction, tower.Stats.ProjectileType,
                        tower.Stats.Damage, tower.Stats.DamageType, tower.Footprint, structure, extras: tower.Stats.Extras) == true)
                    {
                        renderer.EmitFlash(muzzle, tower.Yaw, 1.0f, tower.Stats.MuzzleFlash);
                        if (tower.Stats.LaunchGroundGlow is { } glow)
                            renderer.EmitGroundFlash(muzzle, tower.Faction, units.Grounding?.Field, glow);
                        if (tower.Stats.EjectShellCasings)
                            projectiles.EmitShellCasing(tower.Pivot + yaw * mount.CasingPort,
                                yaw * mount.CasingDirection, tower.Stats.ShellCasingScale);
                        tower.NextGroundMuzzle = (byte)((tower.NextGroundMuzzle + 1) % mounts.Length);
                        tower.Cooldown = Mathf.Max(0f, tower.Cooldown + tower.Stats.Interval);
                    }
                }
                else if (rocket)
                {
                    var visual = tower.Stats.Model;
                    bool useLeft = tower.NextGroundMuzzle == 0;
                    Vector3 muzzle = visual.WeaponMuzzle(tower.Pivot, tower.Yaw, 0f,
                        tower.NextGroundMuzzle, useLeft ? tower.LeftRecoil : tower.RightRecoil);
                    if (projectiles?.LaunchFrom(muzzle,
                        units.Position[tower.Target], tower.Faction, tower.Stats.ProjectileType,
                        tower.Stats.Damage, tower.Stats.DamageType, firingTower: structure, extras: tower.Stats.Extras,
                        impactDispersionRadius: tower.Stats.ImpactDispersionRadius, impactTerrain: units.Grounding?.Field) == true)
                    {
                        renderer.EmitFlash(muzzle, tower.Yaw, 2.6f, tower.Stats.MuzzleFlash);
                        EjectRocketCasing(in tower, projectiles, tower.NextGroundMuzzle);
                        renderer.EmitGroundFlash(muzzle, tower.Faction, units.Grounding?.Field, tower.Stats.LaunchGroundGlow ?? GroundGlowVisual.Legacy);
                        if (useLeft) tower.LeftRecoil = 0.30f;
                        else tower.RightRecoil = 0.30f;
                        if (visual.IndependentBarrels) tower.NextGroundMuzzle ^= 1;
                        tower.Cooldown = Mathf.Max(0f, tower.Cooldown + tower.Stats.Interval);
                    }
                }
                else
                {
                    tower.LeftRecoil = 0.64f;
                    tower.BeamRemaining = tower.Stats.BeamSeconds;
                    tower.Cooldown = tower.Stats.Interval;
                    renderer.EmitFlash(tower.Stats.Model.WeaponMuzzle(tower.Pivot, tower.Yaw, tower.BeamSlope, 0, tower.LeftRecoil), tower.Yaw, 1.9f, tower.Stats.MuzzleFlash);
                }
            }

            if (oldYaw != tower.Yaw || oldSlope != tower.BeamSlope || left != tower.LeftRecoil || right != tower.RightRecoil)
                renderer.Aim(i, tower.Pivot, tower.Yaw, tower.LeftRecoil, tower.RightRecoil, tower.BeamSlope);
            if (weapon == TowerWeapon.DirectBeam)
                renderer.SetRailCharge(i, tower.BeamRemaining > 0f ? 1f : 1f - tower.Cooldown / Mathf.Max(0.01f, tower.Stats.Interval));
            if (tower.BeamRemaining <= 0f) continue;
            float firingSeconds = Mathf.Min(dt, tower.BeamRemaining);
            TraceBeam(i, in tower, units, grid, obstacles, firingSeconds);
            tower.BeamRemaining -= firingSeconds;
            if (tower.BeamRemaining <= 0f) renderer.HideBeam(i);
        }
    }

    // =========================================================
    // Mines use the current ground grid, not target acquisition or physics bodies.
    private void StepMine(int index, ref Tower mine, UnitState units, SpatialGrid grid, float dt, ShockwaveRenderer effects)
    {
        Vector3 center = units.OnTerrain(mine.Pivot - Vector3.Up * (mine.BaseHeight + 0.25f));
        if (!mine.MineTriggered)
        {
            float radius = mine.Stats.MaximumRange;
            var candidates = grid.GetCandidates(center, radius, mine.Faction);
            while (candidates.MoveNext())
            {
                int id = candidates.Current;
                if (units.Health[id] <= 0f || units.Faction[id] == mine.Faction || units.IsAirborne(id) ||
                    ObstacleField.Xz(units.Position[id] - center).LengthSquared() > radius * radius) continue;
                mine.MineTriggered = true;
                mine.MineRemaining = mine.Stats.MineActivationDelay;
                break;
            }
            return;
        }
        mine.MineRemaining -= dt;
        if (mine.MineRemaining > 0.00001f) return;
        mine.MineSpent = true;
        activeMines--;
        float blast = mine.Stats.MineBlastRadius;
        AreaDamage.Radial(units, grid, mine.Faction, center, blast, mine.Stats.Damage,
            mine.Stats.MineEdgeDamageFraction, 0f, damageType: mine.Stats.DamageType, extras: mine.Stats.Extras);
        effects?.Emit(center, blast, center + Vector3.Up * 0.3f, mine.Faction);
        effects?.EmitScorch(center, blast, units.Grounding?.Field);
        renderer.HideTower(index);
        // Mines never leave a blocking wreck or invalidate the navigation graph.
        if (reusableSlots)
        {
            structures[index] = null;
            towers[index] = default;
            ActiveCount--;
        }
    }

    // =========================================================
    // Fixed-step magazine scheduler; failed launches do not consume ammunition.
    internal void StepAir(AirSquadron air, ProjectileSystem effects, float dt)
    {
        if (air == null) return;
        for (int i = 0; i < towers.Length; i++)
        {
            ref Tower tower = ref towers[i];
            if (tower.Stats.Weapon != TowerWeapon.AntiAir || structures[i] is not { Destroyed: false } source) continue;
            tower.AirCooldown -= dt;
            if (tower.AirCooldown > 0f) continue;
            if (tower.AirAmmo == 0)
            {
                tower.AirAmmo = tower.Stats.AirDefense.Magazine;
                renderer.SetAirAmmo(i, tower.AirAmmo, tower.AirSocket);
            }
            var visual = tower.Stats.Model;
            Vector3 muzzle = visual.AirMuzzle(tower.Pivot, tower.Footprint, tower.BaseHeight, tower.AirSocket);
            if (!air.TryLaunchTowerMissile(tower.Pivot, muzzle, source, in tower.Stats))
            {
                tower.AirCooldown = 0.2f;
                continue;
            }
            effects?.EmitMuzzleSmoke(muzzle, visual.AirSmokeScale, tower.Stats.WeaponSmoke);
            tower.AirSocket = (tower.AirSocket + 1) % visual.AirSocketCount;
            tower.AirAmmo--;
            renderer.SetAirAmmo(i, tower.AirAmmo, tower.AirSocket);
            tower.AirCooldown = tower.AirAmmo == 0
                ? Mathf.Max(tower.Stats.Interval, tower.Stats.AirDefense.ReloadSeconds) : tower.Stats.Interval;
        }
    }

    // =========================================================
    // Use the rotating receiver side, not the projectile muzzle. Only successful
    // projectile launches reach this hook. Each alternating barrel has its own side.
    private static void EjectRocketCasing(in Tower tower, ProjectileSystem projectiles, int barrel)
    {
        if (!tower.Stats.EjectShellCasings) return;
        var visual = tower.Stats.Model;
        Basis yaw = new(Vector3.Up, tower.Yaw);
        projectiles.EmitShellCasing(tower.Pivot + yaw * visual.CasingPort(barrel),
            yaw * visual.CasingDirection(barrel), tower.Stats.ShellCasingScale);
    }

    private static void Acquire(ref Tower tower, UnitState units, SpatialGrid grid, ObstacleField obstacles)
    {
        float nearest = float.PositiveInfinity;
        var candidates = grid.GetCandidates(tower.Pivot, tower.Stats.MaximumRange, tower.Faction);
        while (candidates.MoveNext())
        {
            int id = candidates.Current;
            if (!InRange(in tower, units, id, out float distance) || distance >= nearest ||
                !Visible(in tower, units, units.Position[id], obstacles)) continue;
            tower.Target = id;
            nearest = distance;
        }
    }

    // =========================================================
    // Check every hostile footprint intersected by the current beam segment.
    // Soldiers do not occlude one another, but cover and terrain stop the segment.
    private void TraceBeam(int index, in Tower tower, UnitState units, SpatialGrid grid, ObstacleField obstacles, float firingSeconds)
    {
        float damage = tower.Stats.Damage * firingSeconds;
        Vector3 from = tower.Stats.Model.WeaponMuzzle(tower.Pivot, tower.Yaw, tower.BeamSlope, 0, tower.LeftRecoil);
        Vector3 forward = Vector3.Forward.Rotated(Vector3.Up, tower.Yaw);
        float length = Mathf.Max(0f, tower.Stats.MaximumRange - (from - tower.Pivot).Dot(forward));
        Vector3 segment = (forward + Vector3.Up * tower.BeamSlope) * length;
        float end = obstacles?.FirstSightHitExcept(from, segment, tower.Footprint) ?? 1f;
        end = PiercingBeam.ClipTerrain(units.Grounding?.Field, from, segment, end);
        segment *= end;
        Vector3 to = from + segment;
        Vector3? impact = end < 1f ? to : null;

        Vector2 flat = ObstacleField.Xz(segment);
        float reach = flat.Length();
        if (grid == null || reach <= 0.001f)
        {
            renderer.ShowBeam(index, from, to, tower.Faction, impact, units.Grounding?.Field);
            return;
        }
        const float beamRadius = 0.14f;
        Vector2 along = flat / reach;
        float slope = segment.Y / reach;
        float nearest = float.PositiveInfinity;
        var candidates = grid.GetSegmentCandidates(from, segment, units.MaxFootprint + beamRadius, tower.Faction);
        while (candidates.MoveNext())
        {
            int id = candidates.Current;
            if (units.Health[id] <= 0f) continue;
            ref readonly var type = ref units.Catalog[units.Type[id]];
            if (!PiercingBeam.Intersect(units.Position[id] - from, along, reach, slope,
                type.Footprint, type.Height, beamRadius, out float entry)) continue;
            nearest = Mathf.Min(nearest, entry);
            float previous = units.Health[id];
            units.WeaponHit(id, damage, tower.Stats.DamageType, tower.Stats.Extras,
                firingSeconds, direction: ObstacleField.Xz(segment),
                source: structures[index]);
            if (units.Health[id] <= 0f) structures[index].Kills++;
            else if (units.Health[id] < previous && tower.Stats.Burning.DamagePerSecond > 0f)
                units.ApplyLegacyBurn(id, tower.Stats.Burning, structures[index]);
        }
        if (!impact.HasValue && float.IsFinite(nearest)) impact = from + segment * (nearest / reach);
        renderer.ShowBeam(index, from, to, tower.Faction, impact, units.Grounding?.Field);
    }

    private static bool Valid(in Tower tower, UnitState units, int id, ObstacleField obstacles) =>
        InRange(in tower, units, id, out _) && Visible(in tower, units, units.Position[id], obstacles);

    private static bool InRange(in Tower tower, UnitState units, int id, out float distance)
    {
        distance = ObstacleField.Xz(units.Position[id] - tower.Pivot).LengthSquared();
        return units.Health[id] > 0f && units.Faction[id] != tower.Faction && units.CanDetectGroundTarget(tower.Pivot, id) &&
            distance >= tower.Stats.MinimumRange * tower.Stats.MinimumRange &&
            distance <= tower.Stats.MaximumRange * tower.Stats.MaximumRange;
    }

    private static bool Visible(in Tower tower, UnitState units, Vector3 target, ObstacleField obstacles)
    {
        if (obstacles == null) return true;
        bool indirect = tower.Stats.ProjectileType >= 0 &&
            units.Catalog.Projectiles.Flight(tower.Stats.ProjectileType).ObstacleFire == ObstacleFireMode.IndirectFire;
        var sight = tower.Stats.RequiresLineOfSight
            ? (indirect ? obstacles.WithoutDenseForest : obstacles)
            : (indirect ? null : obstacles.DenseForestSight);
        return sight?.BlocksSightExcept(tower.Pivot, target, tower.Footprint) != true;
    }
}
