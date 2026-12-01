// Batches faceted platforms, enlarged rotating turret heads and sustained railgun beams without per-shot nodes.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

public partial class DefenseRenderer : Node3D
{
    private const float FlashSeconds = 0.16f;
    private const float GroundFlashSeconds = 0.32f;
    private const int GroundFlashCapacity = 64;
    private static readonly ShaderMaterial LitTowerMaterial = new()
    {
        Shader = GD.Load<Shader>("res://WORLD/BUILDINGS/RENDERING/TowerArmor.gdshader")
    };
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
    private readonly MuzzleFlashVisual[] flashStyles = new MuzzleFlashVisual[FlashCapacity];
    private readonly float[] flashTime = new float[FlashCapacity];
    private readonly Transform3D[] flashPose = new Transform3D[FlashCapacity];
    private MultiMesh groundFlashes;
    private int liveGroundFlashes;
    private readonly float[] groundFlashDuration = new float[GroundFlashCapacity];
    private readonly float[] groundFlashTime = new float[GroundFlashCapacity];
    private readonly Transform3D[] groundFlashPose = new Transform3D[GroundFlashCapacity];
    private readonly Color[] groundFlashTint = new Color[GroundFlashCapacity];
    private MultiMesh beams, beamGlows, flashes;
    private readonly int[] railChargeSteps = new int[DeploymentLayout.MaxBuildings];
    private readonly int[] crackStages = new int[DeploymentLayout.MaxBuildings];
    private readonly int[] beamSlots = new int[DeploymentLayout.MaxBuildings];
    private readonly int[] beamOwners = new int[DeploymentLayout.MaxBuildings];
    private BeamGroundGlow beamGround;
    private int liveBeams, liveFlashes;
    private sealed record VisualBatch(BuildingVisualProvider Provider, int Variant, MultiMesh Base, MultiMesh Head, MultiMesh Weapon, MultiMesh RightWeapon)
    {
        internal UnitLodTier Quality, Animation;
        internal float ReferenceSize;
        internal int LiveCount;
    }

    private readonly record struct DisplayPose(Vector3 Pivot, float Yaw, float Left, float Right, float Slope);
    private readonly DisplayPose[] poses = new DisplayPose[DeploymentLayout.MaxBuildings];
    private readonly bool[] dirtyPoses = new bool[DeploymentLayout.MaxBuildings];
    private readonly Dictionary<MultiMesh, MultiMeshInstance3D> meshViews = new();
    private int dirtyPoseCount;
    private double qualityClock, renderClock;
    private readonly double[] nextPoseSample = new double[3];
    private UnitLodTier? previewQuality;
    private static ShaderMaterial reducedArmor, minimalArmor, reducedRailArmor, reducedAmmoArmor;
    private readonly Dictionary<(BuildingVisualProvider Provider, int Variant), VisualBatch> visualBatches = new();
    private readonly VisualBatch[] visualSlots = new VisualBatch[DeploymentLayout.MaxBuildings];
    private ShieldFieldDomeRenderer shieldDomes;
    private bool showShieldDomes = true;
    private MultiMesh mineMarkers;
    private static readonly Transform3D Hidden = new(Basis.Identity.Scaled(Vector3.Zero), Vector3.Zero);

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
        bool leftStrategic = strategic && !next;
        UpdateStrategic(next);
        UpdateQuality(delta, leftStrategic);
        if (!strategic) FlushPoses(delta, leftStrategic);
    }

    private void UpdateStrategic(bool next)
    {
        float margin = next ? StrategicSymbols.CullMargin(GetViewport()) : 0f;
        if (strategicView != null && strategicView.ExtraCullMargin != margin)
            strategicView.ExtraCullMargin = margin;
        if (strategic == next) return;
        strategic = next;
        if (strategic && groundFlashes != null)
        {
            liveGroundFlashes = 0;
            groundFlashes.VisibleInstanceCount = 0;
        }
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

    private void UpdateQuality(double delta, bool force)
    {
        if (visualBatches.Count == 0 || strategic) return;
        qualityClock -= delta;
        if (!force && qualityClock > 0) return;
        qualityClock = StructureLodSettings.SampleSeconds;
        var settings = StructureLodSettings.Current;
        float pixelsPerUnit = UnitLodPolicy.PixelsPerUnit(GetViewport());
        var thresholds = StructureLodSettings.Thresholds(settings.BuildingPixels);
        foreach (var batch in visualBatches.Values)
        {
            if (batch.LiveCount == 0) continue;
            float pixels = pixelsPerUnit * batch.ReferenceSize;
            var quality = previewQuality ?? thresholds.Select(batch.Quality, StructureLodSettings.Buildings,
                settings.AdaptiveBuildings, pixels);
            var animation = thresholds.Select(batch.Animation, StructureLodSettings.Animation,
                settings.AdaptiveBuildings, pixels);
            if (batch.Animation != animation)
            {
                batch.Animation = animation;
                nextPoseSample[(int)animation] = renderClock;
            }
            ApplyQuality(batch, quality);
        }
    }

    private void ApplyQuality(VisualBatch batch, UnitLodTier quality)
    {
        if (batch.Quality == quality) return;
        batch.Quality = quality;
        ShaderMaterial simple = quality switch
        {
            UnitLodTier.Reduced => reducedArmor ??= SimplifiedArmor(true),
            UnitLodTier.Minimal => minimalArmor ??= SimplifiedArmor(false),
            _ => null
        };
        Swap(batch.Base, BuildingVisualPart.Base, batch.Provider.MagazineVisual ? BarrageAmmoMaterial : TwoToneTowerMaterial,
            quality == UnitLodTier.Reduced && batch.Provider.MagazineVisual
                ? reducedAmmoArmor ??= SimplifiedArmor(true, 2) : simple);
        Swap(batch.Head, BuildingVisualPart.Head, TwoToneTowerMaterial, simple);
        Swap(batch.Weapon, BuildingVisualPart.Weapon, batch.Provider.ChargeVisual ? RailChargeMaterial : TwoToneTowerMaterial,
            quality == UnitLodTier.Reduced && batch.Provider.ChargeVisual
                ? reducedRailArmor ??= SimplifiedArmor(true, 1) : simple);
        Swap(batch.RightWeapon, BuildingVisualPart.Weapon, TwoToneTowerMaterial, simple);

        void Swap(MultiMesh part, BuildingVisualPart kind, Material full, Material distant)
        {
            if (part == null) return;
            var mesh = batch.Provider.MeshFor(kind, batch.Variant, quality);
            if (part.Mesh != mesh) part.Mesh = mesh;
            meshViews[part].MaterialOverride = distant ?? full;
        }
    }

    private static ShaderMaterial SimplifiedArmor(bool reduced, int statusMode = 0)
    {
        var material = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://WORLD/BUILDINGS/RENDERING/StructureArmorLod.gdshader")
        };
        material.SetShaderParameter("reduced", reduced);
        material.SetShaderParameter("status_mode", statusMode);
        return material;
    }

    internal void SetPreviewQuality(UnitLodTier quality)
    {
        previewQuality = quality;
        foreach (var batch in visualBatches.Values)
            if (batch.LiveCount != 0) ApplyQuality(batch, quality);
    }

    internal void ShowPreviewMarker(bool show, Vector3 pivot, byte faction)
    {
        strategicPoses[0] = show ? new Transform3D(Basis.Identity, pivot) : Hidden;
        strategicColors[0] = ArmyRenderer.FactionColor(faction).Lightened(.25f);
        markerCount = show ? 1 : 0;
        UpdateStrategic(show);
        if (!show) return;
        WriteStrategicMarker(0);
        strategicMarkers.VisibleInstanceCount = 1;
    }

    internal string PreviewStats(int index)
    {
        if (strategic) return "Strategic symbol · 1 surface · 1 material";
        if (visualSlots[index] is not { } visual) return "";
        int surfaces = 0, triangles = 0;
        var materials = new HashSet<Material>();
        Add(visual.Base); Add(visual.Head); Add(visual.Weapon); Add(visual.RightWeapon);
        return $"{triangles:N0} triangles · {surfaces} surfaces · {materials.Count} materials";

        void Add(MultiMesh part)
        {
            if (part == null) return;
            surfaces += part.Mesh.GetSurfaceCount();
            triangles += MeshTriangles(part.Mesh);
            materials.Add(meshViews[part].MaterialOverride);
        }
    }

    private void FlushPoses(double delta, bool force)
    {
        renderClock += delta;
        if (dirtyPoseCount == 0) return;
        int due = 0;
        for (int i = 0; i < nextPoseSample.Length; i++)
        {
            if (!force && renderClock < nextPoseSample[i]) continue;
            double interval = 1.0 / StructureLodSettings.AnimationHz((UnitLodTier)i);
            nextPoseSample[i] = nextPoseSample[i] <= renderClock - interval
                ? renderClock + interval : nextPoseSample[i] + interval;
            due |= 1 << i;
        }
        if (due == 0) return;
        for (int index = 0; index < markerCount; index++)
        {
            if (!dirtyPoses[index] || visualSlots[index] is not { } visual || (due & (1 << (int)visual.Animation)) == 0)
                continue;
            UploadPose(index, visual);
        }
    }

    internal string LodStats
    {
        get
        {
            int batches = 0, instances = 0, triangles = 0;
            int minRate = 60, maxRate = 0;
            int tiers = 0;
            foreach (var batch in visualBatches.Values)
            {
                if (batch.LiveCount == 0) continue;
                instances += batch.LiveCount;
                if (strategic) continue;
                tiers |= 1 << (int)batch.Quality;
                int hz = StructureLodSettings.AnimationHz(batch.Animation);
                minRate = Math.Min(minRate, hz);
                maxRate = Math.Max(maxRate, hz);
                Add(batch.Base); Add(batch.Head); Add(batch.Weapon); Add(batch.RightWeapon);

                void Add(MultiMesh part)
                {
                    if (part == null) return;
                    batches++;
                    triangles += MeshTriangles(part.Mesh) * batch.LiveCount;
                }
            }
            if (instances == 0) return "";
            string tier = strategic ? "Strategic" : tiers switch { 1 => "Full", 2 => "Reduced", 4 => "Minimal", _ => "Mixed" };
            string rate = strategic ? "0" : minRate == maxRate ? $"{maxRate}" : $"{minRate}–{maxRate}";
            return $"Structure LOD · {tier} · {rate} Hz poses · {batches} model batches · {instances} buildings · ~{triangles:N0} triangles\n";
        }
    }

    internal static int MeshTriangles(Mesh mesh)
    {
        if (mesh is not ArrayMesh array) return 0;
        int triangles = 0;
        for (int i = 0; i < array.GetSurfaceCount(); i++)
        {
            int indices = array.SurfaceGetArrayIndexLen(i);
            triangles += (indices > 0 ? indices : array.SurfaceGetArrayLen(i)) / 3;
        }
        return triangles;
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
        meshViews.Add(batch, view);
        return batch;
    }

    // =========================================================
    public void Initialize(IReadOnlyList<BuildingPlacement> placements, RuntimeBuildingCatalog catalog, float height, bool battle, TerrainHeightField terrain = null)
    {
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
            batch.LiveCount = 0;
            batch.ReferenceSize = 0f;
            ResetSparseBatch(batch.Base);
            ResetSparseBatch(batch.Head);
            ResetSparseBatch(batch.Weapon);
            ResetSparseBatch(batch.RightWeapon);
        }
        Array.Clear(visualSlots, 0, visualSlots.Length);
        Array.Clear(dirtyPoses, 0, dirtyPoses.Length);
        dirtyPoseCount = 0;
        qualityClock = 0;
        Array.Fill(beamSlots, -1);
        if (beams != null) beams.VisibleInstanceCount = beamGlows.VisibleInstanceCount = flashes.VisibleInstanceCount = 0;
        liveBeams = liveFlashes = 0;
        for (int i = 0; i < placements.Count; i++)
        {
            var placement = placements[i];
            var area = placement.Footprint(catalog);
            var stats = catalog[placement.Type];
            ShowTower(i, area, placement.Faction, height, terrain?.FootprintHeight(area.Min, area.Max, out _) ?? 0f,
                stats.Model, stats.ShieldEmitter.Enabled ? stats.ShieldEmitter.Radius : 0f,
                mine: stats.ProximityMine, concealMine: battle, objective: stats.Id == "citadel");
        }
        if (battle)
        {
            beams ??= Batch(BeamMesh, DeploymentLayout.MaxBuildings, BeamMaterial, useCustomData: true);
            beamGlows ??= Batch(BeamGlowMesh, DeploymentLayout.MaxBuildings * 2, BeamMaterial, useCustomData: true);
            flashes ??= Batch(FlashMesh, FlashCapacity, FlashMaterial);
            beams.VisibleInstanceCount = beamGlows.VisibleInstanceCount = flashes.VisibleInstanceCount = 0;
        }
    }

    internal void ShowTower(int index, ObstacleRectangle area, byte faction, float height, float ground,
        BuildingVisualProvider visual, float shieldRadius = 0f, bool mine = false, bool concealMine = false, bool objective = false)
    {
        HideTower(index);
        if (mine)
        {
            ShowMine(index, area, faction, ground, concealMine);
            return;
        }
        ShowRegisteredVisual(index, area, faction, height, ground, visual);
        if (shieldRadius > 0f)
        {
            Vector2 center = (area.Min + area.Max) * .5f;
            shieldDomes ??= new ShieldFieldDomeRenderer(this, showShieldDomes);
            shieldDomes.Show(index, new Vector3(center.X, ground, center.Y), shieldRadius, Factions.Color(faction));
        }
        strategicPoses[index] = new Transform3D(objective ? Basis.Identity.Scaled(Vector3.One * 1.65f) : Basis.Identity,
            Pivot(area, height) + Vector3.Up * ground);
        strategicColors[index] = ArmyRenderer.FactionColor(faction).Lightened(.25f);
        markerCount = Mathf.Max(markerCount, index + 1);
        if (!strategic || strategicMarkers == null) return;
        WriteStrategicMarker(index);
        strategicMarkers.VisibleInstanceCount = markerCount;
    }

    // Set once on placement/reuse, not during aiming or recoil.
    private static void SetArmorTint(MultiMesh batch, int index, Color faction)
    {
        batch.SetInstanceColor(index, Colors.White);
        faction.A = 0f;
        batch.SetInstanceCustomData(index, faction);
    }

    internal void SetDamageCracks(int index, float fraction)
    {
        int stage = fraction <= 0.25f ? 3 : fraction <= 0.50f ? 2 : fraction <= 0.75f ? 1 : 0;
        if (crackStages[index] == stage || visualSlots[index] is not { } visual) return;
        crackStages[index] = stage;
        var batch = visual.Base;
        Color data = batch.GetInstanceCustomData(index);
        data.A = stage / 3f;
        batch.SetInstanceCustomData(index, data);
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
        BuildingVisualProvider visual, int? previewVariant = null)
    {
        int variant = previewVariant ?? visual.BaseVariant(area);
        var key = (visual, variant);
        if (!visualBatches.TryGetValue(key, out var batch))
        {
            Mesh weapon = visual.WeaponMesh;
            batch = new VisualBatch(visual, variant, CreateSparseBatch(visual.BaseMeshFor(variant), visual.MagazineVisual ? BarrageAmmoMaterial : null),
                visual.HeadMesh is { } head ? CreateSparseBatch(head) : null,
                weapon != null ? CreateSparseBatch(weapon, visual.ChargeVisual ? RailChargeMaterial : null) : null,
                weapon != null && visual.IndependentBarrels ? CreateSparseBatch(weapon) : null);
            visualBatches.Add(key, batch);
        }
        if (visualSlots[index] != batch)
        {
            HideRegisteredVisual(index);
            batch.LiveCount++;
        }
        visualSlots[index] = batch;
        crackStages[index] = 0;
        railChargeSteps[index] = 16;
        Vector2 size = area.Max - area.Min;
        batch.ReferenceSize = Mathf.Max(batch.ReferenceSize, Mathf.Max(size.X, size.Y));
        qualityClock = 0;
        Vector3 pivot = Pivot(area, height) + Vector3.Up * ground;
        float baseY = visual.GroundedBase ? ground : ground + height * .5f;
        batch.Base.SetInstanceTransform(index, new Transform3D(Basis.Identity.Scaled(new Vector3(size.X, height, size.Y)),
            new Vector3(pivot.X, baseY, pivot.Z)));
        Color color = visual.ShieldTint ? Factions.Color(faction) : ArmyRenderer.FactionColor(faction);
        WritePart(batch.Base);
        WritePart(batch.Head);
        WritePart(batch.Weapon);
        WritePart(batch.RightWeapon);
        poses[index] = new DisplayPose(pivot, 0f, 0f, 0f, 0f);
        if (previewQuality is { } quality) ApplyQuality(batch, quality);
        UploadPose(index, batch);

        void WritePart(MultiMesh part)
        {
            if (part == null) return;
            SetArmorTint(part, index, color);
            part.VisibleInstanceCount = Mathf.Max(part.VisibleInstanceCount, index + 1);
        }
    }

    // COLOR alpha is otherwise unused by the opaque tower shader. Pack up to
    // 12 rounds and next socket into one normalized byte; custom alpha remains cracks.
    internal void SetAirAmmo(int index, int ammo, int nextSocket)
    {
        if (visualSlots[index] is not { Provider.MagazineVisual: true } batch) return;
        float packed = (Mathf.Clamp(ammo, 0, 12) * 12 + nextSocket % 12) / 255f;
        batch.Base.SetInstanceColor(index, new Color(1f, 1f, 1f, packed));
    }

    internal void SetRailCharge(int index, float charge)
    {
        int step = Mathf.RoundToInt(Mathf.Clamp(charge, 0f, 1f) * 16f);
        if (railChargeSteps[index] == step) return;
        railChargeSteps[index] = step;
        visualSlots[index]?.Weapon?.SetInstanceColor(index, new Color(1f, 1f, 1f, step / 16f));
    }

    internal void HideRegisteredVisual(int index)
    {
        var batch = visualSlots[index];
        if (batch == null) return;
        batch.Base.SetInstanceTransform(index, Hidden);
        batch.Head?.SetInstanceTransform(index, Hidden);
        batch.Weapon?.SetInstanceTransform(index, Hidden);
        batch.RightWeapon?.SetInstanceTransform(index, Hidden);
        batch.LiveCount--;
        ClearDirtyPose(index);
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

        if (visualSlots[index] is { } visual)
        {
            var pose = poses[index];
            Basis yaw = new(Vector3.Up, pose.Yaw);
            Copy(visual.Provider.BaseMeshFor(visual.Variant), visual.Base.GetInstanceTransform(index));
            Copy(visual.Provider.HeadMesh, new Transform3D(yaw, pose.Pivot));
            if (visual.Weapon != null)
                Copy(visual.Provider.WeaponMesh, visual.Provider.WeaponPose(pose.Pivot, yaw, pose.Slope, 0, pose.Left));
            if (visual.RightWeapon != null)
                Copy(visual.Provider.WeaponMesh, visual.Provider.WeaponPose(pose.Pivot, yaw, pose.Slope, 1, pose.Right));
        }
        return wreck;

        void Copy(Mesh mesh, Transform3D pose)
        {
            if (mesh == null) return;
            pose.Origin -= groundCenter;
            wreck.AddChild(new MeshInstance3D
            {
                Mesh = mesh, Transform = pose, MaterialOverride = WreckMaterials.Structure,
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
        HideRegisteredVisual(index);
        shieldDomes?.Hide(index);
        HideBeam(index);
    }

    public void Aim(int index, Vector3 pivot, float yaw, float leftRecoil = 0f, float rightRecoil = 0f, float beamSlope = 0f)
    {
        if (visualSlots[index] is not { } visual || (visual.Head == null && visual.Weapon == null)) return;
        poses[index] = new DisplayPose(pivot, yaw, leftRecoil, rightRecoil, beamSlope);
        if (previewQuality != null)
        {
            UploadPose(index, visual);
            return;
        }
        if (dirtyPoses[index]) return;
        dirtyPoses[index] = true;
        dirtyPoseCount++;
    }

    private void UploadPose(int index, VisualBatch visual)
    {
        ClearDirtyPose(index);
        var pose = poses[index];
        Basis yaw = new(Vector3.Up, pose.Yaw);
        visual.Head?.SetInstanceTransform(index, new Transform3D(yaw, pose.Pivot));
        visual.Weapon?.SetInstanceTransform(index, visual.Provider.WeaponPose(pose.Pivot, yaw, pose.Slope, 0, pose.Left));
        visual.RightWeapon?.SetInstanceTransform(index, visual.Provider.WeaponPose(pose.Pivot, yaw, pose.Slope, 1, pose.Right));
    }

    private void ClearDirtyPose(int index)
    {
        if (!dirtyPoses[index]) return;
        dirtyPoses[index] = false;
        dirtyPoseCount--;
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
    internal void EmitFlash(Vector3 muzzle, float yaw, float size = 1f, MuzzleFlashVisual? style = null)
    {
        if (flashes == null || liveFlashes >= FlashCapacity) return;
        var visual = style ?? new MuzzleFlashVisual(1f, FlashSeconds, 1f, Colors.White);
        if (visual.Scale <= 0f || visual.Intensity <= 0f) return;
        int i = liveFlashes++;
        flashStyles[i] = visual;
        size *= visual.Scale;
        flashPose[i] = new Transform3D(new Basis(Vector3.Up, yaw).Scaled(Vector3.One * size), muzzle + Vector3.Up * 0.11f);
        flashTime[i] = visual.Duration;
        WriteFlash(i);
        flashes.VisibleInstanceCount = liveFlashes;
    }

    // Brief broad glow at the actual firing muzzle's XZ position. Reuse the
    // projectile glow shader with an independent stronger intensity, not a light.
    internal void EmitGroundFlash(Vector3 muzzle, byte faction, TerrainHeightField terrain, GroundGlowVisual style)
    {
        if (strategic || liveGroundFlashes >= GroundFlashCapacity || !style.Visible) return;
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
        groundFlashPose[slot] = new Transform3D(basis.Scaled(Vector3.One * style.Scale),
            new Vector3(muzzle.X, height + 0.09f, muzzle.Z));
        groundFlashTint[slot] = style.Colour(Factions.Color(faction).Lerp(Colors.White, 0.12f));
        groundFlashTime[slot] = groundFlashDuration[slot] = GroundFlashSeconds * style.DurationScale;
        WriteGroundFlash(slot);
        groundFlashes.VisibleInstanceCount = liveGroundFlashes;
    }

    private void WriteGroundFlash(int slot)
    {
        float remaining = Mathf.Clamp(groundFlashTime[slot] / groundFlashDuration[slot], 0f, 1f);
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
            groundFlashDuration[i] = groundFlashDuration[liveGroundFlashes];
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
            flashStyles[i] = flashStyles[liveFlashes];
            flashPose[i] = flashPose[liveFlashes];
            WriteFlash(i);
        }
        if (liveFlashes != before) flashes.VisibleInstanceCount = liveFlashes;
    }

    // Only live flashes are updated; scale and opacity fall off over FlashSeconds.
    private void WriteFlash(int i)
    {
        var visual = flashStyles[i];
        float remaining = Mathf.Clamp(flashTime[i] / visual.Duration, 0f, 1f);
        float scale = 0.4f + remaining * 0.6f;
        Transform3D pose = flashPose[i];
        flashes.SetInstanceTransform(i, new Transform3D(
            pose.Basis.Scaled(new Vector3(scale, 1f, scale)), pose.Origin));
        flashes.SetInstanceColor(i, new Color(visual.Tint.R * visual.Intensity,
            visual.Tint.G * visual.Intensity, visual.Tint.B * visual.Intensity, remaining));
    }

}
