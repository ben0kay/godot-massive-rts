// Batches faceted platforms, enlarged rotating turret heads and sustained railgun beams without per-shot nodes.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

public partial class DefenseRenderer : Node3D
{
    // Preserve the existing extended barrel and its laser/muzzle endpoint.
    private const float BarrelLength = 3.8f;
    private const float BarrelCenterForward = BarrelLength * 0.5f;
    private const float FlashSeconds = 0.16f;
    private const float GroundFlashSeconds = 0.32f;
    private const int GroundFlashCapacity = 64;
    private static readonly ShaderMaterial LitTowerMaterial = new()
    {
        Shader = GD.Load<Shader>("res://WORLD/BUILDINGS/RENDERING/TowerArmor.gdshader")
    };
    private static readonly Mesh BaseMesh = RailgunTowerMeshes.CreateBase();
    private static readonly Mesh HeadMesh = RailgunTowerMeshes.CreateHead();
    private static readonly Mesh BarrelMesh = RailgunTowerMeshes.CreateBarrel(BarrelLength);
    // Shared neutral metal / faction paint / emissive trim for authored two-tone towers.
    private static readonly ShaderMaterial TwoToneTowerMaterial = CreateTowerArmor();

    private static readonly ShaderMaterial RailChargeMaterial = CreateTowerArmor(1);
    private static readonly ShaderMaterial BarrageAmmoMaterial = CreateTowerArmor(2);

    private static ShaderMaterial CreateTowerArmor(int statusMode = 0)
    {
        var material = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://WORLD/BUILDINGS/RENDERING/BroadsideArmor.gdshader")
        };
        material.SetShaderParameter("status_mode", statusMode);
        material.SetShaderParameter("crack_mask",
            GD.Load<Texture2D>("res://VISUALS/FEEDBACK/UNIT_HITS/UnitCrackMask.svg"));
        return material;
    }
    private static readonly Mesh RocketBaseMesh = BroadsideTowerMeshes.CreateBase();
    private static readonly Mesh RocketHeadMesh = BroadsideTowerMeshes.CreateHead();
    private static readonly Mesh RocketBarrelMesh = BroadsideTowerMeshes.CreateBarrel();
    private static readonly Mesh BeamMesh = new PlaneMesh { Size = Vector2.One };
    private static readonly Mesh BeamGlowMesh = new QuadMesh();
    private static readonly ShaderMaterial BeamMaterial = new()
    {
        Shader = GD.Load<Shader>("res://WORLD/BUILDINGS/RENDERING/RailgunBeam.gdshader")
    };
    private static readonly Mesh FlashMesh = BuildFlashMesh();
    private static readonly StandardMaterial3D FlashMaterial = new()
    {
        VertexColorUseAsAlbedo = true,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled
    };
    private const int FlashCapacity = 256;
    private readonly float[] flashTime = new float[FlashCapacity];
    private readonly Transform3D[] flashPose = new Transform3D[FlashCapacity];
    private MultiMesh groundFlashes;
    private int liveGroundFlashes;
    private readonly float[] groundFlashTime = new float[GroundFlashCapacity];
    private readonly Transform3D[] groundFlashPose = new Transform3D[GroundFlashCapacity];
    private readonly Color[] groundFlashTint = new Color[GroundFlashCapacity];
    private MultiMesh bases, heads, barrels, rocketBases, rocketHeads, rocketBarrels, rightRocketBarrels, beams, beamGlows, flashes;
    private readonly int[] railChargeSteps = new int[DeploymentLayout.MaxBuildings];
    private readonly int[] crackStages = new int[DeploymentLayout.MaxBuildings];
    private readonly bool[] rocketSlots = new bool[DeploymentLayout.MaxBuildings];
    private readonly int[] beamSlots = new int[DeploymentLayout.MaxBuildings];
    private readonly int[] beamOwners = new int[DeploymentLayout.MaxBuildings];
    private BeamGroundGlow beamGround;
    private int liveBeams, liveFlashes;
    private MultiMesh shieldTowers;
    private sealed record VisualBatch(MultiMesh Base, MultiMesh Head, MultiMesh Weapon);
    private readonly Dictionary<BuildingVisualProvider, VisualBatch> visualBatches = new();
    private readonly VisualBatch[] visualSlots = new VisualBatch[DeploymentLayout.MaxBuildings];
    private readonly int[] airSlots = new int[DeploymentLayout.MaxBuildings];
    private readonly MultiMesh[] airBatches = new MultiMesh[2];
    private static readonly Mesh[] AirMeshes = new Mesh[2];
    private readonly MultiMesh[] shelterBatches = new MultiMesh[PrefabShelterMeshes.VariantCount];
    private static readonly Mesh[] ShelterMeshes = new Mesh[PrefabShelterMeshes.VariantCount];
    private readonly bool[] shelterSlots = new bool[DeploymentLayout.MaxBuildings];
    private readonly int[] shelterVariants = new int[DeploymentLayout.MaxBuildings];
    private ShieldFieldDomeRenderer shieldDomes;
    private bool showShieldDomes = true;
    private static Mesh shieldTowerMesh;
    private MultiMesh mineMarkers;
    private static readonly Transform3D Hidden = new(Basis.Identity.Scaled(Vector3.Zero), Vector3.Zero);

    // =========================================================
    private static Basis RailBarrelBasis(Basis yaw, float slope) =>
        yaw * new Basis(Vector3.Right, Mathf.Atan(slope));

    // Keep the beam origin on the tip as the barrel pitches and recoils.
    public static Vector3 Muzzle(Vector3 pivot, float yaw, float recoil, float slope) =>
        pivot + RailBarrelBasis(new Basis(Vector3.Up, yaw), slope) * new Vector3(0f, 0f, recoil - BarrelLength);

    private static readonly Basis RocketBarrelPitch = new(Vector3.Right, Mathf.DegToRad(15f));

    // Share the barrel transform so the shot and recoil follow the same raised axis.
    private static Transform3D RocketBarrelTransform(Vector3 pivot, Basis yaw, int side, float recoil)
    {
        Basis barrel = yaw * RocketBarrelPitch;
        Vector3 mount = new(side == 0 ? -0.7f : 0.7f, 0.9f, 0f);
        return new Transform3D(barrel, pivot + yaw * mount + barrel * (Vector3.Back * recoil));
    }

    public static Vector3 RocketMuzzle(Vector3 pivot, float yaw, int side, float recoil = 0f) =>
        RocketBarrelTransform(pivot, new Basis(Vector3.Up, yaw), side, recoil) * (Vector3.Forward * 4.7f);

    // A small white-core/cyan-tip starburst inspired by the short flash style in Tower Defense.
    // Geometry is shared, so firing requires no nodes or mesh construction.
    private static Mesh BuildFlashMesh()
    {
        Vector3[] points =
        {
            new(0f, 0f, -0.83f), new(0.12f, 0f, -0.16f),
            new(0.42f, 0f, 0f), new(0.12f, 0f, 0.13f),
            new(0f, 0f, 0.39f), new(-0.12f, 0f, 0.13f),
            new(-0.42f, 0f, 0f), new(-0.12f, 0f, -0.16f)
        };
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < points.Length; i++)
        {
            surface.SetColor(Colors.White);
            surface.AddVertex(new Vector3(0f, 0f, -0.08f));
            surface.SetColor(new Color(0.48f, 0.86f, 1f, 0.7f));
            surface.AddVertex(points[i]);
            surface.AddVertex(points[(i + 1) % points.Length]);
        }
        return surface.Commit();
    }

    private readonly System.Collections.Generic.List<MultiMeshInstance3D> modelViews = new();
    private readonly Transform3D[] strategicPoses = new Transform3D[DeploymentLayout.MaxBuildings];
    private readonly Color[] strategicColors = new Color[DeploymentLayout.MaxBuildings];
    private MultiMesh strategicMarkers;
    private MultiMeshInstance3D strategicView;
    private bool strategic;
    private int markerCount;

    public override void _Process(double delta)
    {
        bool next = StrategicSymbols.Active(GetViewport());
        float margin = next ? StrategicSymbols.CullMargin(GetViewport()) : 0f;
        if (strategicView != null && strategicView.ExtraCullMargin != margin)
            strategicView.ExtraCullMargin = margin;
        if (strategic == next) return;
        strategic = next;
        foreach (var view in modelViews) view.Visible = !strategic;
        if (strategic && strategicMarkers == null)
        {
            strategicMarkers = new MultiMesh
            {
                Mesh = StrategicSymbols.MeshFor(StrategicSymbols.Kind.Structure),
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true,
                InstanceCount = strategicPoses.Length, VisibleInstanceCount = 0
            };
            strategicView = new MultiMeshInstance3D
            {
                Multimesh = strategicMarkers, ExtraCullMargin = margin,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(strategicView);
        }
        if (strategicView == null) return;
        strategicView.Visible = strategic;
        if (!strategic) return;
        for (int i = 0; i < markerCount; i++) WriteStrategicMarker(i);
        strategicMarkers.VisibleInstanceCount = markerCount;
    }

    private void WriteStrategicMarker(int index)
    {
        var transform = strategicPoses[index];
        strategicMarkers.SetInstanceTransform(index, transform.Basis.X == Vector3.Zero ? Hidden : transform);
        strategicMarkers.SetInstanceColor(index, strategicColors[index]);
    }

    private MultiMesh Batch(Mesh mesh, int capacity, Material material = null, bool useCustomData = false)
    {
        var batch = new MultiMesh
        {
            Mesh = mesh, TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true,
            UseCustomData = useCustomData, InstanceCount = capacity
        };
        bool model = mesh != BeamMesh && mesh != BeamGlowMesh && mesh != FlashMesh;
        var view = new MultiMeshInstance3D
        {
            Multimesh = batch, MaterialOverride = material ?? LitTowerMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = !strategic || !model
        };
        if (model) modelViews.Add(view);
        AddChild(view);
        return batch;
    }

    // =========================================================
    public void Initialize(IReadOnlyList<BuildingPlacement> placements, RuntimeBuildingCatalog catalog, float height, bool battle, TerrainHeightField terrain = null)
    {
        InitializeBatches();
        markerCount = 0;
        System.Array.Fill(strategicPoses, Hidden);
        if (strategicMarkers != null) strategicMarkers.VisibleInstanceCount = 0;
        liveGroundFlashes = 0;
        beamGround?.Clear();
        if (groundFlashes != null) groundFlashes.VisibleInstanceCount = 0;
        shieldDomes?.Clear();
        ResetSparseBatch(mineMarkers);
        foreach (var batch in visualBatches.Values)
        {
            ResetSparseBatch(batch.Base);
            ResetSparseBatch(batch.Head);
            ResetSparseBatch(batch.Weapon);
        }
        Array.Clear(visualSlots, 0, visualSlots.Length);
        foreach (var batch in airBatches) ResetSparseBatch(batch);
        foreach (var batch in shelterBatches)
        {
            if (batch == null) continue;
            for (int i = 0; i < batch.VisibleInstanceCount; i++) batch.SetInstanceTransform(i, Hidden);
            batch.VisibleInstanceCount = 0;
        }
        if (shieldTowers != null)
        {
            for (int i = 0; i < shieldTowers.VisibleInstanceCount; i++) shieldTowers.SetInstanceTransform(i, Hidden);
            shieldTowers.VisibleInstanceCount = 0;
        }
        bases.VisibleInstanceCount = heads.VisibleInstanceCount = barrels.VisibleInstanceCount =
            rocketBases.VisibleInstanceCount = rocketHeads.VisibleInstanceCount = rocketBarrels.VisibleInstanceCount = rightRocketBarrels.VisibleInstanceCount = placements.Count;
        for (int i = 0; i < placements.Count; i++)
        {
            var placement = placements[i];
            var area = placement.Footprint(catalog);
            ShowTower(i, area, placement.Faction, height, terrain?.FootprintHeight(area.Min, area.Max, out _) ?? 0f,
                catalog[placement.Type].ProjectileType >= 0, catalog[placement.Type].ShieldEmitter.Enabled,
                catalog[placement.Type].ShieldEmitter.Radius, catalog[placement.Type].Id == PrefabShelterMeshes.Id,
                catalog[placement.Type].Visual, AntiAirTowerMeshes.Variant(catalog[placement.Type].Id),
                mine: catalog[placement.Type].ProximityMine, concealMine: battle, objective: catalog[placement.Type].Id == "citadel");
        }
        if (battle)
        {
            beams ??= Batch(BeamMesh, DeploymentLayout.MaxBuildings, BeamMaterial, useCustomData: true);
            beamGlows ??= Batch(BeamGlowMesh, DeploymentLayout.MaxBuildings * 2, BeamMaterial, useCustomData: true);
            Array.Fill(beamSlots, -1);
            flashes ??= Batch(FlashMesh, FlashCapacity, FlashMaterial);
            beams.VisibleInstanceCount = beamGlows.VisibleInstanceCount = flashes.VisibleInstanceCount = 0;
            liveBeams = liveFlashes = 0;
        }
    }

    private void InitializeBatches()
    {
        bases ??= Batch(BaseMesh, DeploymentLayout.MaxBuildings, TwoToneTowerMaterial, useCustomData: true);
        heads ??= Batch(HeadMesh, DeploymentLayout.MaxBuildings, TwoToneTowerMaterial, useCustomData: true);
        barrels ??= Batch(BarrelMesh, DeploymentLayout.MaxBuildings, RailChargeMaterial, useCustomData: true);
        rocketBases ??= Batch(RocketBaseMesh, DeploymentLayout.MaxBuildings, TwoToneTowerMaterial, useCustomData: true);
        rocketHeads ??= Batch(RocketHeadMesh, DeploymentLayout.MaxBuildings, TwoToneTowerMaterial, useCustomData: true);
        rocketBarrels ??= Batch(RocketBarrelMesh, DeploymentLayout.MaxBuildings, TwoToneTowerMaterial, useCustomData: true);
        rightRocketBarrels ??= Batch(RocketBarrelMesh, DeploymentLayout.MaxBuildings, TwoToneTowerMaterial, useCustomData: true);
    }

    internal void ShowTower(int index, ObstacleRectangle area, byte faction, float height, float ground = 0f,
        bool rocket = false, bool shield = false, float shieldRadius = 0f, bool shelter = false, BuildingVisualProvider visual = null, int antiAir = 0,
        bool mine = false, bool concealMine = false, bool objective = false)
    {
        ShowTowerModel(index, area, faction, height, ground, rocket, shield, shieldRadius, shelter, visual, antiAir, mine, concealMine);
        if (mine) return;
        strategicPoses[index] = new Transform3D(objective ? Basis.Identity.Scaled(Vector3.One * 1.65f) : Basis.Identity,
            Pivot(area, height) + Vector3.Up * ground);
        strategicColors[index] = ArmyRenderer.FactionColor(faction).Lightened(.25f);
        markerCount = Mathf.Max(markerCount, index + 1);
        if (!strategic || strategicMarkers == null) return;
        WriteStrategicMarker(index);
        strategicMarkers.VisibleInstanceCount = markerCount;
    }

    private void ShowTowerModel(int index, ObstacleRectangle area, byte faction, float height, float ground,
        bool rocket, bool shield, float shieldRadius, bool shelter, BuildingVisualProvider visual, int antiAir, bool mine, bool concealMine)
    {
        crackStages[index] = 0;
        railChargeSteps[index] = 16;
        shelterSlots[index] = shelter;
        airSlots[index] = antiAir;
        mineMarkers?.SetInstanceTransform(index, Hidden);
        if (mine)
        {
            HideTower(index);
            ShowMine(index, area, faction, ground, concealMine);
            return;
        }
        if (antiAir > 0)
        {
            HideTower(index);
            ShowAntiAir(index, area, faction, height, ground, antiAir);
            return;
        }
        HideAntiAir(index);
        if (visual != null)
        {
            HideTower(index);
            ShowRegisteredVisual(index, area, faction, height, ground, visual);
            return;
        }
        HideRegisteredVisual(index);
        if (shelter)
        {
            HideTower(index);
            ShowShelter(index, area, faction, height, ground);
            return;
        }
        HideShelter(index);
        if (shield)
        {
            HideTower(index);
            ShowShieldTower(index, area, faction, height, ground, shieldRadius);
            return;
        }
        shieldTowers?.SetInstanceTransform(index, Hidden);
        shieldDomes?.Hide(index);
        rocketSlots[index] = rocket;
        Vector2 size = area.Max - area.Min;
        Vector3 pivot = Pivot(area, height) + Vector3.Up * ground;
        Color color = ArmyRenderer.FactionColor(faction);
        var activeBase = rocket ? rocketBases : bases;
        var activeHead = rocket ? rocketHeads : heads;
        var activeBarrels = rocket ? rocketBarrels : barrels;
        var inactiveBase = rocket ? bases : rocketBases;
        var inactiveHead = rocket ? heads : rocketHeads;
        var inactiveBarrels = rocket ? barrels : rocketBarrels;
        var hidden = new Transform3D(Basis.Identity.Scaled(Vector3.Zero), Vector3.Zero);
        inactiveBase.SetInstanceTransform(index, hidden);
        inactiveHead.SetInstanceTransform(index, hidden);
        inactiveBarrels.SetInstanceTransform(index, hidden);
        if (!rocket) rightRocketBarrels.SetInstanceTransform(index, hidden);
        activeBase.SetInstanceTransform(index, new Transform3D(Basis.Identity.Scaled(new Vector3(size.X, height, size.Y)),
            new Vector3(pivot.X, ground + height * 0.5f, pivot.Z)));
        // Keep the baked material mask intact; the faction tint travels separately.
        SetArmorTint(activeBase, index, color);
        SetArmorTint(activeHead, index, color);
        SetArmorTint(activeBarrels, index, color);
        if (rocket) SetArmorTint(rightRocketBarrels, index, color);
        Aim(index, pivot, 0f);
        int count = Mathf.Max(bases.VisibleInstanceCount, index + 1);
        bases.VisibleInstanceCount = heads.VisibleInstanceCount = barrels.VisibleInstanceCount =
            rocketBases.VisibleInstanceCount = rocketHeads.VisibleInstanceCount =
                rocketBarrels.VisibleInstanceCount = rightRocketBarrels.VisibleInstanceCount = count;
    }

    // =========================================================
    // Set once on placement/reuse, not during aiming or recoil.
    private static void SetArmorTint(MultiMesh batch, int index, Color faction)
    {
        batch.SetInstanceColor(index, Colors.White);
        faction.A = 0f;
        batch.SetInstanceCustomData(index, faction);
    }

    internal void SetDamageCracks(int index, float fraction, bool shield)
    {
        int stage = fraction <= 0.25f ? 3 : fraction <= 0.50f ? 2 : fraction <= 0.75f ? 1 : 0;
        if (crackStages[index] == stage) return;
        crackStages[index] = stage;
        MultiMesh batch = airSlots[index] > 0 ? airBatches[airSlots[index] - 1] : visualSlots[index] is { } visual ? visual.Base : shelterSlots[index] ? shelterBatches[shelterVariants[index]] : shield ? shieldTowers : rocketSlots[index] ? rocketBases : bases;
        Color data = batch.GetInstanceCustomData(index);
        data.A = stage / 3f;
        batch.SetInstanceCustomData(index, data);
    }

    // =========================================================
    // The static generator reuses the same armor mask as the weapon towers.
    private void ShowShieldTower(int index, ObstacleRectangle area, byte faction, float height, float ground, float radius)
    {
        if (shieldTowers == null)
        {
            shieldTowerMesh ??= ShieldGeneratorMeshes.Create();
            shieldTowers = Batch(shieldTowerMesh, DeploymentLayout.MaxBuildings, TwoToneTowerMaterial, useCustomData: true);
            for (int i = 0; i < shieldTowers.InstanceCount; i++) shieldTowers.SetInstanceTransform(i, Hidden);
            shieldTowers.VisibleInstanceCount = 0;
        }
        Vector2 size = area.Max - area.Min;
        Vector3 pivot = Pivot(area, height);
        Vector3 center = new(pivot.X, ground, pivot.Z);
        Color color = Factions.Color(faction);
        shieldTowers.SetInstanceTransform(index, new Transform3D(
            Basis.Identity.Scaled(new Vector3(size.X, height, size.Y)), center));
        SetArmorTint(shieldTowers, index, color);
        shieldTowers.VisibleInstanceCount = Mathf.Max(shieldTowers.VisibleInstanceCount, index + 1);

        if (radius > 0f)
        {
            shieldDomes ??= new ShieldFieldDomeRenderer(this, showShieldDomes);
            shieldDomes.Show(index, center, radius, color);
        }
    }

    internal void RefreshStructureDome(int slot, StructureShieldDomes.Dome dome)
    {
        if (!dome.Active && dome.RippleTime <= 0f)
        {
            shieldDomes?.Hide(slot);
            return;
        }
        shieldDomes ??= new ShieldFieldDomeRenderer(this, showShieldDomes);
        Vector3 encoded = dome.RippleDirection * 0.5f + Vector3.One * 0.5f;
        float ripple = dome.RippleTime > 0f
            ? (int)dome.LastHit + (dome.Active ? 1f : 5f) + (1f - dome.RippleTime / 0.45f) * 0.99f : 0f;
        shieldDomes.Show(slot, dome.Center, dome.Radius, Factions.Color(dome.Owner.Faction),
            new Color(encoded.X, encoded.Y, encoded.Z, ripple));
    }

    // Benchmark's visual toggle is independent of the individual soldier shells.
    internal void SetShieldDomesVisible(bool visible)
    {
        showShieldDomes = visible;
        shieldDomes?.SetVisible(visible);
    }

    public static Vector3 Pivot(ObstacleRectangle area, float height)
    {
        Vector2 center = (area.Min + area.Max) * 0.5f;
        return new Vector3(center.X, height + 0.25f, center.Y);
    }

    private void ShowShelter(int index, ObstacleRectangle area, byte faction, float height, float ground)
    {
        int variant = PrefabShelterMeshes.Variant(area);
        shelterVariants[index] = variant;
        MultiMesh batch = shelterBatches[variant];
        if (batch == null)
        {
            ShelterMeshes[variant] ??= PrefabShelterMeshes.Create(variant);
            batch = shelterBatches[variant] = Batch(ShelterMeshes[variant], DeploymentLayout.MaxBuildings,
                TwoToneTowerMaterial, useCustomData: true);
            for (int i = 0; i < batch.InstanceCount; i++) batch.SetInstanceTransform(i, Hidden);
            batch.VisibleInstanceCount = 0;
        }
        var size = area.Max - area.Min;
        var center = (area.Min + area.Max) * 0.5f;
        batch.SetInstanceTransform(index, new Transform3D(Basis.Identity.Scaled(new Vector3(size.X, height, size.Y)),
            new Vector3(center.X, ground, center.Y)));
        SetArmorTint(batch, index, ArmyRenderer.FactionColor(faction));
        batch.VisibleInstanceCount = Mathf.Max(batch.VisibleInstanceCount, index + 1);
    }

    private void HideShelter(int index)
    {
        // Only placement/reuse/destruction paths call this, not simulation ticks.
        foreach (var batch in shelterBatches) batch?.SetInstanceTransform(index, Hidden);
    }

    // Three lazy shared batches, with both barrels baked into the pitched assembly.
    private static void ResetSparseBatch(MultiMesh batch)
    {
        if (batch == null) return;
        for (int i = 0; i < batch.VisibleInstanceCount; i++) batch.SetInstanceTransform(i, Hidden);
        batch.VisibleInstanceCount = 0;
    }

    private MultiMesh CreateSparseBatch(Mesh mesh, Material material = null)
    {
        MultiMesh batch = Batch(mesh, DeploymentLayout.MaxBuildings, material ?? TwoToneTowerMaterial, useCustomData: true);
        for (int i = 0; i < batch.InstanceCount; i++) batch.SetInstanceTransform(i, Hidden);
        batch.VisibleInstanceCount = 0;
        return batch;
    }

    internal void ShowRegisteredVisual(int index, ObstacleRectangle area, byte faction, float height, float ground,
        BuildingVisualProvider visual)
    {
        if (!visualBatches.TryGetValue(visual, out var batch))
        {
            batch = new VisualBatch(CreateSparseBatch(visual.BaseMesh),
                visual.HeadMesh is { } head ? CreateSparseBatch(head) : null,
                visual.WeaponMesh is { } weapon ? CreateSparseBatch(weapon) : null);
            visualBatches.Add(visual, batch);
        }
        if (visualSlots[index] != batch) HideRegisteredVisual(index);
        visualSlots[index] = batch;
        Vector2 size = area.Max - area.Min;
        Vector3 pivot = Pivot(area, height) + Vector3.Up * ground;
        batch.Base.SetInstanceTransform(index, new Transform3D(Basis.Identity.Scaled(new Vector3(size.X, height, size.Y)),
            new Vector3(pivot.X, ground + height * 0.5f, pivot.Z)));
        Color color = ArmyRenderer.FactionColor(faction);
        WritePart(batch.Base);
        WritePart(batch.Head);
        WritePart(batch.Weapon);
        Aim(index, pivot, 0f);

        void WritePart(MultiMesh part)
        {
            if (part == null) return;
            SetArmorTint(part, index, color);
            part.VisibleInstanceCount = Mathf.Max(part.VisibleInstanceCount, index + 1);
        }
    }

    // =========================================================
    // Static vertical-launch cells are baked into one shared model per AA type.
    private void ShowAntiAir(int index, ObstacleRectangle area, byte faction, float height, float ground, int variant)
    {
        int kind = variant - 1;
        var batch = airBatches[kind] ??= CreateSparseBatch(AirMeshes[kind] ??= AntiAirTowerMeshes.Create(variant),
            variant == 1 ? BarrageAmmoMaterial : TwoToneTowerMaterial);
        Vector2 size = area.Max - area.Min;
        Vector2 center = (area.Max + area.Min) * 0.5f;
        batch.SetInstanceTransform(index, new Transform3D(Basis.Identity.Scaled(new Vector3(size.X, height, size.Y)),
            new Vector3(center.X, ground, center.Y)));
        SetArmorTint(batch, index, ArmyRenderer.FactionColor(faction));
        batch.VisibleInstanceCount = Mathf.Max(batch.VisibleInstanceCount, index + 1);
    }

    // COLOR alpha is otherwise unused by the opaque tower shader. Pack up to
    // 12 rounds and next socket into one normalized byte; custom alpha remains cracks.
    internal void SetAirAmmo(int index, int ammo, int nextSocket)
    {
        if (airSlots[index] != 1 || airBatches[0] == null) return;
        float packed = (Mathf.Clamp(ammo, 0, 12) * 12 + nextSocket % 12) / 255f;
        airBatches[0].SetInstanceColor(index, new Color(1f, 1f, 1f, packed));
    }

    internal void SetRailCharge(int index, float charge)
    {
        int step = Mathf.RoundToInt(Mathf.Clamp(charge, 0f, 1f) * 16f);
        if (railChargeSteps[index] == step) return;
        railChargeSteps[index] = step;
        barrels.SetInstanceColor(index, new Color(1f, 1f, 1f, step / 16f));
    }

    private void HideAntiAir(int index)
    {
        foreach (var batch in airBatches) batch?.SetInstanceTransform(index, Hidden);
    }

    internal void HideRegisteredVisual(int index)
    {
        var batch = visualSlots[index];
        if (batch == null) return;
        batch.Base.SetInstanceTransform(index, Hidden);
        batch.Head?.SetInstanceTransform(index, Hidden);
        batch.Weapon?.SetInstanceTransform(index, Hidden);
        visualSlots[index] = null;
    }

    // Capture the actual rendered pieces before hiding the live tower. The wreck
    // uses the baked face shades but no faction emissives, charge or reactor FX.
    internal Node3D CaptureTowerWreck(int index, Vector3 groundCenter, float height)
    {
        float sign = (index & 1) == 0 ? 1f : -1f;
        var tilt = new Basis(Vector3.Forward, sign * .14f) * new Basis(Vector3.Right, -.09f);
        var wreck = new Node3D
        {
            Name = "DestroyedTower",
            Transform = new Transform3D(tilt * Basis.FromScale(new Vector3(1f, .90f, 1f)),
                groundCenter - Vector3.Up * (height * .16f))
        };

        if (airSlots[index] > 0) Copy(airBatches[airSlots[index] - 1]);
        else if (visualSlots[index] is { } visual) { Copy(visual.Base); Copy(visual.Head); Copy(visual.Weapon); }
        else if (shelterSlots[index]) Copy(shelterBatches[shelterVariants[index]]);
        else if (rocketSlots[index])
        {
            Copy(rocketBases); Copy(rocketHeads); Copy(rocketBarrels); Copy(rightRocketBarrels);
        }
        else
        {
            // Hidden batches have a zero basis. Only the active shield or railgun
            // parts are copied, never the shield dome or beam.
            Copy(shieldTowers); Copy(bases); Copy(heads); Copy(barrels);
        }
        return wreck;

        void Copy(MultiMesh batch)
        {
            if (batch == null || index >= batch.VisibleInstanceCount || batch.Mesh == null) return;
            var pose = batch.GetInstanceTransform(index);
            if (Mathf.Abs(pose.Basis.Determinant()) < .000001f) return;
            pose.Origin -= groundCenter;
            wreck.AddChild(new MeshInstance3D
            {
                Mesh = batch.Mesh, Transform = pose, MaterialOverride = WreckMaterials.Structure,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
        }
    }

    // =========================================================
    // Shared low-profile marker: colored in the authoring view, faint earth in play.
    private void ShowMine(int index, ObstacleRectangle area, byte faction, float ground, bool concealed)
    {
        if (mineMarkers == null)
        {
            var material = new StandardMaterial3D
            {
                AlbedoColor = Colors.White, VertexColorUseAsAlbedo = true,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                Roughness = 1f
            };
            mineMarkers = Batch(new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f,
                Height = 0.025f, RadialSegments = 12, Rings = 0 }, DeploymentLayout.MaxBuildings, material);
            for (int i = 0; i < mineMarkers.InstanceCount; i++) mineMarkers.SetInstanceTransform(i, Hidden);
            mineMarkers.VisibleInstanceCount = 0;
        }
        Vector2 center = (area.Min + area.Max) * 0.5f;
        float width = concealed ? 0.62f : 0.95f;
        mineMarkers.SetInstanceTransform(index, new Transform3D(
            Basis.Identity.Scaled(new Vector3(width, concealed ? 1f : 3f, width)),
            new Vector3(center.X, ground + 0.035f, center.Y)));
        mineMarkers.SetInstanceColor(index, concealed ? new Color(0.20f, 0.16f, 0.12f, 0.18f) : Factions.Color(faction));
        mineMarkers.VisibleInstanceCount = Mathf.Max(mineMarkers.VisibleInstanceCount, index + 1);
    }

    internal void HideTower(int index)
    {
        strategicPoses[index] = Hidden;
        if (strategic && strategicMarkers != null) WriteStrategicMarker(index);
        mineMarkers?.SetInstanceTransform(index, Hidden);
        var hidden = new Transform3D(Basis.Identity.Scaled(Vector3.Zero), Vector3.Zero);
        HideShelter(index);
        HideRegisteredVisual(index);
        HideAntiAir(index);
        bases.SetInstanceTransform(index, hidden);
        heads.SetInstanceTransform(index, hidden);
        barrels.SetInstanceTransform(index, hidden);
        rocketBases.SetInstanceTransform(index, hidden);
        rocketHeads.SetInstanceTransform(index, hidden);
        rocketBarrels.SetInstanceTransform(index, hidden);
        rightRocketBarrels.SetInstanceTransform(index, hidden);
        shieldTowers?.SetInstanceTransform(index, Hidden);
        shieldDomes?.Hide(index);
        HideBeam(index);
    }

    public void Aim(int index, Vector3 pivot, float yaw, float leftRecoil = 0f, float rightRecoil = 0f, float beamSlope = 0f)
    {
        if (airSlots[index] > 0) return;
        Basis basis = new Basis(Vector3.Up, yaw);
        if (visualSlots[index] is { } visual)
        {
            visual.Head?.SetInstanceTransform(index, new Transform3D(basis, pivot));
            visual.Weapon?.SetInstanceTransform(index, new Transform3D(BuildingVisualProvider.WeaponBasis(basis, beamSlope), pivot));
        }
        else if (rocketSlots[index])
        {
            rocketHeads.SetInstanceTransform(index, new Transform3D(basis, pivot));
            rocketBarrels.SetInstanceTransform(index, RocketBarrelTransform(pivot, basis, 0, leftRecoil));
            rightRocketBarrels.SetInstanceTransform(index, RocketBarrelTransform(pivot, basis, 1, rightRecoil));
        }
        else
        {
            heads.SetInstanceTransform(index, new Transform3D(basis, pivot));
            Basis barrelBasis = RailBarrelBasis(basis, beamSlope);
            barrels.SetInstanceTransform(index, new Transform3D(barrelBasis,
                pivot + barrelBasis * new Vector3(0, 0, leftRecoil - BarrelCenterForward)));
        }
    }

    internal void ShowBeam(int index, Vector3 from, Vector3 to, byte faction, Vector3? impact, TerrainHeightField terrain)
    {
        Vector3 direction = to - from;
        float length = direction.Length();
        if (beams == null) return;
        if (length < 0.001f) { HideBeam(index); return; }
        Vector3 up = Mathf.Abs(direction.Y) / length > 0.98f ? Vector3.Right : Vector3.Up;
        Basis basis = Basis.LookingAt(direction, up) * new Basis(new Vector3(0.92f, 0, 0), Vector3.Up, new Vector3(0, 0, length));
        int slot = beamSlots[index];
        if (slot < 0)
        {
            slot = liveBeams++;
            beamSlots[index] = slot;
            beamOwners[slot] = index;
            Color tint = Factions.Color(faction);
            beams.SetInstanceColor(slot, tint);
            beamGlows.SetInstanceColor(slot * 2, tint);
            beamGlows.SetInstanceColor(slot * 2 + 1, tint);
            beamGlows.SetInstanceCustomData(slot * 2, new Color(1f, 0f, 0f, 0f));
            beamGlows.VisibleInstanceCount = liveBeams * 2;
            beams.VisibleInstanceCount = liveBeams;
        }
        beamGround ??= new BeamGroundGlow(this, DeploymentLayout.MaxBuildings, 3.6f);
        beamGround.Write(slot, from, to, Factions.Color(faction), terrain);
        beamGround.SetVisibleCount(liveBeams);
        beams.SetInstanceTransform(slot, new Transform3D(basis, (from + to) * 0.5f));
        beamGlows.SetInstanceTransform(slot * 2, new Transform3D(Basis.Identity, from));
        beamGlows.SetInstanceCustomData(slot * 2 + 1, new Color(2f, impact.HasValue ? 1f : 0f, 0f, 0f));
        beamGlows.SetInstanceTransform(slot * 2 + 1, new Transform3D(Basis.Identity,
            (impact ?? to) - direction * (0.15f / length)));
    }

    // One shared batch for all live beam ground strips. UV.y runs from the
    // segment start to its end, so only the two ends of the full beam fade.
    internal void HideBeam(int index)
    {
        if (beams == null || beamSlots[index] < 0) return;
        int slot = beamSlots[index], last = --liveBeams;
        beamSlots[index] = -1;
        beamGround?.Remove(slot, last);
        beamGround?.SetVisibleCount(liveBeams);
        if (slot != last)
        {
            int moved = beamOwners[last];
            beamOwners[slot] = moved;
            beamSlots[moved] = slot;
            beams.SetInstanceTransform(slot, beams.GetInstanceTransform(last));
            beams.SetInstanceColor(slot, beams.GetInstanceColor(last));
            for (int i = 0; i < 2; i++)
            {
                int destination = slot * 2 + i, source = last * 2 + i;
                beamGlows.SetInstanceTransform(destination, beamGlows.GetInstanceTransform(source));
                beamGlows.SetInstanceColor(destination, beamGlows.GetInstanceColor(source));
                beamGlows.SetInstanceCustomData(destination, beamGlows.GetInstanceCustomData(source));
            }
        }
        beams.VisibleInstanceCount = liveBeams;
        beamGlows.VisibleInstanceCount = liveBeams * 2;
    }

    // =========================================================
    internal void EmitFlash(Vector3 muzzle, float yaw, float size = 1f)
    {
        if (flashes == null || liveFlashes >= FlashCapacity) return;
        int i = liveFlashes++;
        flashPose[i] = new Transform3D(new Basis(Vector3.Up, yaw).Scaled(Vector3.One * size), muzzle + Vector3.Up * 0.11f);
        flashTime[i] = FlashSeconds;
        WriteFlash(i);
        flashes.VisibleInstanceCount = liveFlashes;
    }

    // Brief broad glow at the actual firing muzzle's XZ position. Reuse the
    // projectile glow shader with an independent stronger intensity, not a light.
    internal void EmitGroundFlash(Vector3 muzzle, byte faction, TerrainHeightField terrain)
    {
        if (liveGroundFlashes >= GroundFlashCapacity) return;
        if (groundFlashes == null)
        {
            var material = new ShaderMaterial
            {
                Shader = GD.Load<Shader>("res://GAMEPLAY/PROJECTILES/Shared/ProjectileGroundGlow.gdshader")
            };
            material.SetShaderParameter("intensity", 0.72f);
            groundFlashes = Batch(new PlaneMesh { Size = new Vector2(7f, 7f) },
                GroundFlashCapacity, material);
            groundFlashes.VisibleInstanceCount = 0;
        }

        float height = terrain?.At(muzzle.X, muzzle.Z) ?? 0f;
        // Sample the local slope only at launch; the flash remains stationary.
        float dx = 0f, dz = 0f;
        if (terrain != null)
        {
            dx = (terrain.At(muzzle.X + 1f, muzzle.Z) - terrain.At(muzzle.X - 1f, muzzle.Z)) * 0.5f;
            dz = (terrain.At(muzzle.X, muzzle.Z + 1f) - terrain.At(muzzle.X, muzzle.Z - 1f)) * 0.5f;
        }
        Vector3 normal = new Vector3(-dx, 1f, -dz).Normalized();
        Basis basis = Basis.LookingAt(new Vector3(0f, -dz, -1f), normal);
        int slot = liveGroundFlashes++;
        groundFlashPose[slot] = new Transform3D(basis,
            new Vector3(muzzle.X, height + 0.09f, muzzle.Z));
        groundFlashTint[slot] = Factions.Color(faction).Lerp(Colors.White, 0.12f);
        groundFlashTime[slot] = GroundFlashSeconds;
        WriteGroundFlash(slot);
        groundFlashes.VisibleInstanceCount = liveGroundFlashes;
    }

    private void WriteGroundFlash(int slot)
    {
        float remaining = Mathf.Clamp(groundFlashTime[slot] / GroundFlashSeconds, 0f, 1f);
        float scale = 1.12f - 0.20f * remaining;
        Transform3D pose = groundFlashPose[slot];
        groundFlashes.SetInstanceTransform(slot, new Transform3D(
            pose.Basis.Scaled(Vector3.One * scale), pose.Origin));
        Color tint = groundFlashTint[slot];
        tint.A = remaining * remaining;
        groundFlashes.SetInstanceColor(slot, tint);
    }

    private void AdvanceGroundFlashes(float dt)
    {
        if (liveGroundFlashes == 0) return;
        int before = liveGroundFlashes;
        for (int i = liveGroundFlashes - 1; i >= 0; i--)
        {
            groundFlashTime[i] -= dt;
            if (groundFlashTime[i] > 0f)
            {
                WriteGroundFlash(i);
                continue;
            }
            liveGroundFlashes--;
            if (i == liveGroundFlashes) continue;
            groundFlashTime[i] = groundFlashTime[liveGroundFlashes];
            groundFlashPose[i] = groundFlashPose[liveGroundFlashes];
            groundFlashTint[i] = groundFlashTint[liveGroundFlashes];
            WriteGroundFlash(i);
        }
        if (before != liveGroundFlashes) groundFlashes.VisibleInstanceCount = liveGroundFlashes;
    }

    public void Advance(float dt)
    {
        AdvanceGroundFlashes(dt);
        int before = liveFlashes;
        for (int i = liveFlashes - 1; i >= 0; i--)
        {
            flashTime[i] -= dt;
            if (flashTime[i] > 0f)
            {
                WriteFlash(i);
                continue;
            }
            liveFlashes--;
            if (i == liveFlashes) continue;
            flashTime[i] = flashTime[liveFlashes];
            flashPose[i] = flashPose[liveFlashes];
            WriteFlash(i);
        }
        if (liveFlashes != before) flashes.VisibleInstanceCount = liveFlashes;
    }

    // Only live flashes are updated; scale and opacity fall off over FlashSeconds.
    private void WriteFlash(int i)
    {
        float remaining = Mathf.Clamp(flashTime[i] / FlashSeconds, 0f, 1f);
        float scale = 0.4f + remaining * 0.6f;
        Transform3D pose = flashPose[i];
        flashes.SetInstanceTransform(i, new Transform3D(
            pose.Basis.Scaled(new Vector3(scale, 1f, scale)), pose.Origin));
        flashes.SetInstanceColor(i, new Color(1f, 1f, 1f, remaining));
    }

}
