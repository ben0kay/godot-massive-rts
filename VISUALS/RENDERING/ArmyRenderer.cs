// Packed MultiMesh batches with dirty-instance updates and constant-time death removal.
using System.Diagnostics;
using Godot;
namespace MassiveRts;

public partial class ArmyRenderer : Node3D
{
    private const int InstanceStride = 16; // Three affine rows, then RGBA.
    private const int InfantryWalkStride = InstanceStride + 4; // Custom phase/weight only for opted-in infantry batches.
    private const int SparseUpdateLimit = 64;
    private float[][] buffers;
    private int[][] changedSlots;
    private int[] changeCounts;
    private MultiMesh[] batches;
    private MultiMeshInstance3D[] shadowBatches;
    private float[][] shadowBuffers;
    private Mesh shadowMesh;
    private Mesh[] batchShapes;
    private Mesh[] activeBatchShapes;
    private bool strategic;
    private ulong nextIconSyncMs;
    private float iconCullMargin;
    internal float StrategicDensityScale { get; private set; } = 1f;
    internal int StrategicIconCount => strategic ? InstanceCount : 0;

    private Mesh DisplayMesh(int type) => strategic
        ? StrategicSymbols.GroundMesh(units.Catalog[type]) : activeBatchShapes[type];

    // Swap only the mesh and material on the existing packed batches.
    private void UpdateStrategicView()
    {
        if (batches == null) return;
        // Reserve-entry batches keep their authored clipping material until entry completes.
        bool next = batchMaterialOverride == null && StrategicSymbols.Active(GetViewport());
        float margin = next ? StrategicSymbols.CullMargin(GetViewport()) : 0f;
        float density = next ? StrategicViewSettings.Current.DensityScale(InstanceCount) : 1f;
        if (strategic == next)
        {
            if (next && (iconCullMargin != margin || StrategicDensityScale != density))
            {
                iconCullMargin = margin;
                StrategicDensityScale = density;
                foreach (var view in unitViews)
                    if (view != null) ApplyIconSizing(view);
            }
            return;
        }
        iconCullMargin = margin;
        StrategicDensityScale = density;
        strategic = next;
        nextIconSyncMs = 0;
        if (strategic && hexagonHeadlights != null) hexagonHeadlights.VisibleInstanceCount = 0;
        for (int batch = 0; batch < batches.Length; batch++)
        {
            if (batches[batch] == null) continue;
            batches[batch].Mesh = DisplayMesh(batch % typeCount);
            ApplyBatchLighting(batch);
            if (shadowBatches?[batch] is not { } shadow) continue;
            shadow.Visible = shadowsEnabled && !strategic;
            if (!shadow.Visible) continue;
            for (int slot = 0; slot < counts[batch]; slot++)
            {
                Vector3 position = GroundPose(members[batch][slot]);
                WriteShadow(batch, slot, position, units.InDenseForest(position));
            }
            UploadShadows(batch);
        }
    }
    private readonly System.Collections.Generic.List<MeshLod> meshLods = new();
    private UnitVisualConfig lodConfig;
    private UnitEffectLod effectLod;
    internal string EffectLodStats => effectLod?.Stats() ?? "";
    private UnitLodThresholds meshThresholds;
    private float lodPixelsPerUnit = float.NaN;
    private int offscreenLodBatches;

    private sealed class MeshLod
    {
        internal int Type;
        internal UnitLodMeshes.Assets Assets;
        internal UnitLodTier Requested, Effective;
    }

    internal string MeshLodStats
    {
        get
        {
            var stats = new System.Text.StringBuilder();
            stats.Append($"Unit mesh LOD · {UnitLodPolicy.MeshOverride} · {lodPixelsPerUnit:F2} px/unit · {meshLods.Count} opted-in types\n");
            stats.Append($"Thresholds · full {meshThresholds.FullExit:F0}/{meshThresholds.FullEnter:F0} px · minimal {meshThresholds.MinimalEnter:F0}/{meshThresholds.MinimalExit:F0} px\n");
            stats.Append($"Off-screen mesh downgrade · {offscreenLodBatches:N0} batches\n");
            int full = InstanceCount, reduced = 0, minimal = 0;
            foreach (var entry in meshLods)
            {
                int live = 0;
                for (int batch = entry.Type; batch < counts.Length; batch += typeCount)
                {
                    live += counts[batch];
                    var tier = strategic || batches[batch] == null ? entry.Effective :
                        batches[batch].Mesh == entry.Assets.Minimal ? UnitLodTier.Minimal :
                        batches[batch].Mesh == entry.Assets.Reduced ? UnitLodTier.Reduced : UnitLodTier.Full;
                    if (tier != UnitLodTier.Full) full -= counts[batch];
                    if (tier == UnitLodTier.Reduced) reduced += counts[batch];
                    if (tier == UnitLodTier.Minimal) minimal += counts[batch];
                }
                stats.Append($"Triangles / mesh · LOD0 {TriangleCount(batchShapes[entry.Type]):N0} · LOD1 {TriangleCount(entry.Assets.Reduced):N0} · LOD2 {TriangleCount(entry.Assets.Minimal):N0}\n");
                stats.Append($"{units.Catalog[entry.Type].Id} · {lodPixelsPerUnit * entry.Assets.ReferenceSize:F1} px · requested {entry.Requested} · zoom tier {entry.Effective} · {live:N0} instances\n");
            }
            stats.Append($"Live instances · LOD0 {full:N0} · LOD1 {reduced:N0} · LOD2 {minimal:N0}\n");
            return stats.ToString();
        }
    }

    // =========================================================
    private static int TriangleCount(Mesh mesh)
    {
        if (mesh is not ArrayMesh array || array.GetSurfaceCount() != 1) return 0;
        int indices = array.SurfaceGetArrayIndexLen(0);
        return (indices > 0 ? indices : array.SurfaceGetArrayLen(0)) / 3;
    }

    // Changing a MultiMesh's mesh preserves its allocated instance data and format.
    public override void _Process(double delta)
    {
        UpdateStrategicView();
        UpdateVisualLod();
    }

    private void UpdateVisualLod()
    {
        if (lodConfig == null || (meshLods.Count == 0 && effectLod?.HasRules != true)) return;
        lodPixelsPerUnit = UnitLodPolicy.PixelsPerUnit(GetViewport());
        effectLod?.Update(lodPixelsPerUnit);
        units.Wrecks?.UpdateMeshLod(meshThresholds, lodConfig.EnableAdaptiveUnitMeshLOD, lodPixelsPerUnit);
        bool restoreOffscreen = offscreenLodBatches > 0;
        offscreenLodBatches = 0;
        var camera = GetViewport().GetCamera3D();
        bool useOffscreen = UnitLodPolicy.ReduceOffscreenBatches && lodConfig.EnableAdaptiveUnitMeshLOD &&
            UnitLodPolicy.MeshOverride == UnitLodOverride.Automatic && !strategic &&
            camera?.Projection == Camera3D.ProjectionType.Orthogonal;
        var planes = useOffscreen ? camera.GetFrustum() : null;
        Vector3 inside = useOffscreen
            ? camera.ProjectPosition(GetViewport().GetVisibleRect().Size * .5f, (camera.Near + camera.Far) * .5f)
            : default;
        float padding = useOffscreen ? Mathf.Max(4f, camera.Size * .12f) : 0f;
        foreach (var entry in meshLods)
        {
            entry.Requested = meshThresholds.Select(entry.Requested, UnitLodPolicy.MeshOverride,
                lodConfig.EnableAdaptiveUnitMeshLOD, lodPixelsPerUnit * entry.Assets.ReferenceSize);
            var effective = entry.Assets.Effective(entry.Requested);
            if (!useOffscreen && !restoreOffscreen && entry.Effective == effective) continue;
            entry.Effective = effective;
            Mesh full = batchShapes[entry.Type];
            Mesh normal = entry.Assets.Resolve(entry.Effective, full);
            activeBatchShapes[entry.Type] = normal;
            if (strategic) continue;
            Mesh lowest = useOffscreen ? entry.Assets.Resolve(entry.Assets.Effective(UnitLodTier.Minimal), full) : normal;
            for (int batch = entry.Type; batch < batches.Length; batch += typeCount)
            {
                var multimesh = batches[batch];
                if (multimesh == null) continue;
                Mesh wanted = normal;
                if (lowest != normal && counts[batch] > 0)
                {
                    var bounds = unitViews[batch].GlobalTransform * multimesh.GetAabb();
                    // Allow for the difference between the current mesh and the full model.
                    float margin = padding + full.GetAabb().Size.Length();
                    if (multimesh.Mesh != lowest) margin += padding * .5f;
                    if (bounds.Size.LengthSquared() > 0f && OutsidePaddedView(bounds.Grow(margin), planes, inside))
                    {
                        wanted = lowest;
                        offscreenLodBatches++;
                    }
                }
                if (multimesh.Mesh != wanted) multimesh.Mesh = wanted;
            }
        }
    }

    // =========================================================
    private static bool OutsidePaddedView(Aabb bounds, Godot.Collections.Array<Plane> planes, Vector3 inside)
    {
        Vector3 center = bounds.GetCenter(), half = bounds.Size * .5f;
        foreach (var plane in planes)
        {
            float distance = plane.DistanceTo(center);
            if (plane.DistanceTo(inside) > 0f) distance = -distance;
            if (distance > plane.Normal.Abs().Dot(half)) return true;
        }
        return false;
    }

    private Material batchMaterialOverride;
    private Material[] lightingMaterials;
    private MultiMeshInstance3D[] unitViews;
    private bool castUnitShadows;
    private bool shadowsEnabled;
    private const int ShadowStride = 12;
    // Relative to the previous oval footprint; large elites get extra reduction.
    private const float SoldierShadowScale = 0.80f;
    private const float PentagonShadowScale = 0.70f;
    private const float HexagonShadowScale = 0.58f;
    private int[][] members;
    private int[] slots;
    private int[] counts;
    private int typeCount;
    private float[] halfHeights;
    private bool[] facesPositiveX;
    private bool useCircleRobotHeading;
    private bool animateCircleSword;
    private bool animateCircleWalk;
    private bool animateSquareAttack;
    private bool animateSquareWalk;
    private bool animateAntiTankWalk;
    private bool animateTriangleFire;
    private bool animateTriangleWalk;
    private bool animatePentagonAttack;
    private bool animatePentagonWalk;
    private bool animateDiamondAttack;
    private bool animateDiamondGallop;
    private bool animateBreacherAttack;
    private bool animateBreacherWalk;
    private bool animateLongMarksmanFire;
    private bool animateLongMarksmanWalk;
    private bool animatePikemanAttack;
    private bool animatePikemanWalk;
    private bool animateObliteratorAttack;
    private bool animateObliteratorWalk;
    private bool animatePrismWeapon;
    private bool animatePrismWalk;
    private bool animateHexagonAttack;
    private bool animateHexagonWalk;
    private bool animateStriderWalk;
    private int[] batchStrides;
    private Vector2[] infantryWalkPosition, infantryWalkPose;
    internal bool HasInfantryWalkMotion { get; private set; }
    private UnitState units;
    private bool cracksEnabled;
    private int maxShieldShells;
    private bool showShieldShells = true;
    internal double ShieldVisualMilliseconds { get; private set; }
    internal int ShieldVisualCount => shieldShells?.VisibleCount ?? 0;

    internal void SetShieldShellsVisible(bool visible)
    {
        showShieldShells = visible;
        SyncShieldShells();
    }
    private ShieldShellRenderer shieldShells;
    private float firstCrackHealth, middleCrackHealth, heavyCrackHealth;
    private Vector3[] previousPositions;
    private Vector2[] previousFacing;
    private bool[] unsettled;
    private bool hasPreviousPose;
    private float poseBlend = 1f;
    public bool HasInterpolatedMotion { get; private set; }
    public int DenseUploads { get; private set; }
    public int SparseUploads { get; private set; }
    public int ChangedWrites { get; private set; }
    public double UploadMilliseconds { get; private set; }
    public int InstanceCount { get; private set; }
    // =========================================================
    public void Initialize(UnitState state, Mesh[] shapes, Mesh sharedShadow, bool showShadows, UnitVisualConfig visuals, Material materialOverride = null)
    {
        maxShieldShells = Mathf.Clamp(visuals.MaxShieldShells, 0, 2048);
        if (!visuals.ShowShieldShells) maxShieldShells = 0;
        cracksEnabled = visuals.UseUnitFracture;
        useCircleRobotHeading = visuals.UseCircleRobotMesh;
        animateCircleSword = visuals.UseCircleRobotMesh && visuals.AnimateCircleSword;
        animateCircleWalk = visuals.UseCircleRobotMesh && visuals.AnimateCircleWalk;
        animateSquareAttack = visuals.UseSquareHeavyMesh && visuals.AnimateSquareAttack;
        animateSquareWalk = visuals.UseSquareHeavyMesh && visuals.AnimateSquareWalk;
        animateAntiTankWalk = visuals.AnimateSquareWalk;
        animateHexagonAttack = visuals.UseHexagonSiegeRobotMesh && visuals.AnimateHexagonAttack;
        animateHexagonWalk = visuals.UseHexagonSiegeRobotMesh && visuals.AnimateHexagonWalk;
        animateTriangleFire = visuals.UseTriangleArcherMesh && visuals.AnimateTriangleFire;
        animateTriangleWalk = visuals.UseTriangleArcherMesh && visuals.AnimateTriangleWalk;
        animatePentagonAttack = visuals.UsePentagonEliteMesh && visuals.AnimatePentagonAttack;
        animatePentagonWalk = visuals.UsePentagonEliteMesh && visuals.AnimatePentagonWalk;
        animateDiamondAttack = visuals.UseDiamondCavalryMesh && visuals.AnimateDiamondAttack;
        animateDiamondGallop = visuals.UseDiamondCavalryMesh && visuals.AnimateDiamondGallop;
        animateBreacherAttack = visuals.UseHBreacherMesh && visuals.AnimateHBreacherAttack;
        animateBreacherWalk = visuals.UseHBreacherMesh && visuals.AnimateHBreacherWalk;
        animateLongMarksmanFire = visuals.UseLongMarksmanMesh && visuals.AnimateLongMarksmanFire;
        animateLongMarksmanWalk = visuals.UseLongMarksmanMesh && visuals.AnimateLongMarksmanWalk;
        animatePikemanAttack = visuals.UsePikemanMesh && visuals.AnimatePikemanAttack;
        animatePikemanWalk = visuals.UsePikemanMesh && visuals.AnimatePikemanWalk;
        animateObliteratorAttack = visuals.UseObliteratorAssaultMesh && visuals.AnimateObliteratorAttack;
        animateObliteratorWalk = visuals.UseObliteratorAssaultMesh && visuals.AnimateObliteratorWalk;
        animatePrismWeapon = visuals.UsePrismLanceMesh && visuals.AnimatePrismWeapon;
        animatePrismWalk = visuals.UsePrismLanceMesh && visuals.AnimatePrismWalk;
        animateStriderWalk = visuals.AnimateStriderWalk && state.Catalog.Count > RuntimeUnitCatalog.Strider;
        bool anyWalk = animateAntiTankWalk || animateStriderWalk || animateCircleWalk || animateSquareWalk || animateHexagonWalk || animateTriangleWalk ||
            animatePentagonWalk || animateDiamondGallop || animateBreacherWalk || animateLongMarksmanWalk || animatePikemanWalk ||
            animateObliteratorWalk || animatePrismWalk;
        infantryWalkPosition = anyWalk ? new Vector2[state.Position.Length] : null;
        infantryWalkPose = anyWalk ? new Vector2[state.Position.Length] : null;
        if (state.HitFeedback != null)
        {
            state.HitFeedback.ExtendCircleSword = animateCircleSword;
            state.HitFeedback.ExtendSquareAttack = animateSquareAttack;
            state.HitFeedback.ExtendTriangleFire = animateTriangleFire;
            state.HitFeedback.ExtendPentagonAttack = animatePentagonAttack;
            state.HitFeedback.ExtendDiamondAttack = animateDiamondAttack;
            state.HitFeedback.ExtendBreacherAttack = animateBreacherAttack;
            state.HitFeedback.ExtendLongMarksmanFire = animateLongMarksmanFire;
            state.HitFeedback.ExtendPikemanAttack = animatePikemanAttack;
            state.HitFeedback.ExtendObliteratorAttack = animateObliteratorAttack;
            state.HitFeedback.ExtendPrismFire = animatePrismWeapon;
            state.HitFeedback.EnableHexagonAttack(animateHexagonAttack);
        }
        firstCrackHealth = Mathf.Clamp(visuals.FirstCrackHealth, 0f, 1f);
        heavyCrackHealth = Mathf.Clamp(visuals.HeavyCrackHealth, 0f, firstCrackHealth);
        middleCrackHealth = (firstCrackHealth + heavyCrackHealth) * 0.5f;
        units = state; slots = new int[state.Position.Length]; System.Array.Fill(slots, -1);
        typeCount = state.Catalog.Count;
        int batchCount = typeCount * Factions.Count;
        batchStrides = new int[batchCount];
        for (int b = 0; b < batchCount; b++)
            batchStrides[b] = units.Forest?.HasDense == true || units.Catalog.IndependentPrimary(b % typeCount).HasValue || WalkEnabled(b % typeCount) || (animateHexagonAttack && b % typeCount == RuntimeUnitCatalog.Hexagon) ||
                (animatePrismWeapon && b % typeCount == RuntimeUnitCatalog.PrismLance)
                ? InfantryWalkStride : InstanceStride;
        members = new int[batchCount][];
        buffers = new float[batchCount][];
        changedSlots = new int[batchCount][];
        changeCounts = new int[batchCount];
        batches = new MultiMesh[batchCount];
        counts = new int[batchCount];
        unitViews = new MultiMeshInstance3D[batchCount];
        halfHeights = new float[typeCount];
        facesPositiveX = new bool[typeCount];
        for (int i = 0; i < typeCount; i++)
        {
            halfHeights[i] = state.Catalog[i].Height * 0.5f;
            facesPositiveX[i] = state.Catalog[i].Shape == UnitShape.Diamond;
        }
        var capacities = new int[batchCount];
        for (int i = 0; i < state.Count; i++) capacities[Batch(i)]++;
        batchShapes = shapes;
        activeBatchShapes = (Mesh[])shapes.Clone();
        lodConfig = visuals;
        meshThresholds = UnitLodThresholds.Ordered(visuals.MeshFullExitPixels, visuals.MeshFullEnterPixels,
            visuals.MeshMinimalEnterPixels, visuals.MeshMinimalExitPixels);
        meshLods.Clear();
        for (int type = 0; type < typeCount; type++)
            if (UnitLodMeshes.For(state.Catalog[type], state.Catalog.Definition(type), shapes[type]) is { } assets)
                meshLods.Add(new MeshLod { Type = type, Assets = assets });
        effectLod = units.EffectLod ??= new UnitEffectLod(state.Catalog, visuals);
        batchMaterialOverride = materialOverride;
        SetProcess(true);
        UpdateStrategicView();
        UpdateVisualLod();
        ConfigureGroundAuras();
        for (int b = 0; b < batchCount; b++)
            if (capacities[b] > 0) AllocateBatch(b, capacities[b]);
        shadowMesh = sharedShadow;
        SetShadowsVisible(showShadows);
        Sync();
    }
    // =========================================================
    private void AllocateBatch(int batch, int capacity)
    {
        var mesh = batches[batch];
        if (mesh == null)
        {
            mesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true, UseCustomData = batchStrides[batch] == InfantryWalkStride,
                Mesh = DisplayMesh(batch % typeCount)
            };
            batches[batch] = mesh;
            changedSlots[batch] = new int[SparseUpdateLimit];
            unitViews[batch] = new MultiMeshInstance3D { Multimesh = mesh };
            ApplyBatchLighting(batch);
            AddChild(unitViews[batch]);
        }
        int previousCapacity = members[batch]?.Length ?? 0;
        System.Array.Resize(ref members[batch], capacity);
        int stride = batchStrides[batch];
        System.Array.Resize(ref buffers[batch], capacity * stride);
        Color faction = FactionColor(batch / typeCount);
        for (int offset = previousCapacity * stride; offset < buffers[batch].Length; offset += stride)
        {
            buffers[batch][offset] = buffers[batch][offset + 5] = buffers[batch][offset + 10] = 1f;
            StoreColor(buffers[batch], offset, faction);
        }
        mesh.InstanceCount = capacity;
        mesh.VisibleInstanceCount = counts[batch];
        if (counts[batch] > 0) mesh.Buffer = buffers[batch];
        if (shadowsEnabled || shadowBatches?[batch] != null)
        {
            EnsureShadowBatch(batch);
            var shadow = shadowBatches[batch].Multimesh;
            System.Array.Resize(ref shadowBuffers[batch], capacity * ShadowStride);
            shadow.InstanceCount = capacity;
            shadow.VisibleInstanceCount = counts[batch];
            if (counts[batch] > 0) shadow.Buffer = shadowBuffers[batch];
        }
    }

    internal void SetBattlefieldLighting(Material[] materials, bool castShadows)
    {
        lightingMaterials = materials;
        castUnitShadows = castShadows;
        for (int batch = 0; batch < unitViews.Length; batch++)
            if (unitViews[batch] != null) ApplyBatchLighting(batch);
    }

    private void ApplyBatchLighting(int batch)
    {
        var view = unitViews[batch];
        view.MaterialOverride = strategic ? StrategicSymbols.GroundMaterial(batchStrides[batch] == InfantryWalkStride)
            : lightingMaterials?[batch % typeCount] ?? batchMaterialOverride;
        ApplyIconSizing(view);
        view.CastShadow = castUnitShadows && !strategic ? GeometryInstance3D.ShadowCastingSetting.On :
            GeometryInstance3D.ShadowCastingSetting.Off;
    }

    private void ApplyIconSizing(MultiMeshInstance3D view)
    {
        view.ExtraCullMargin = iconCullMargin;
        if (strategic) view.SetInstanceShaderParameter("density_scale", StrategicDensityScale);
    }

    private void EnsureShadowBatch(int batch)
    {
        if (shadowBatches[batch] != null) return;
        var mesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = shadowMesh };
        shadowBatches[batch] = new MultiMeshInstance3D
        {
            Multimesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = !strategic
        };
        AddChild(shadowBatches[batch]);
    }

    public void SetShadowsVisible(bool visible)
    {
        if (shadowsEnabled == visible) return;
        shadowsEnabled = visible;
        shadowBatches ??= new MultiMeshInstance3D[batches.Length];
        shadowBuffers ??= new float[batches.Length][];
        for (int b = 0; b < batches.Length; b++)
        {
            if (batches[b] == null) continue;
            if (visible)
            {
                if (shadowBatches[b] == null)
                {
                    EnsureShadowBatch(b);
                    int capacity = batches[b].InstanceCount;
                    shadowBuffers[b] = new float[capacity * ShadowStride];
                    var mesh = shadowBatches[b].Multimesh;
                    mesh.InstanceCount = capacity;
                    mesh.VisibleInstanceCount = 0;
                }
                for (int slot = 0; slot < counts[b]; slot++)
                {
                    Vector3 position = GroundPose(members[b][slot]);
                    WriteShadow(b, slot, position, units.InDenseForest(position));
                }
                UploadShadows(b);
            }
            if (shadowBatches[b] != null) shadowBatches[b].Visible = visible;
        }
    }

    private Vector3 GroundPose(int id) => hasPreviousPose && poseBlend < 1f
        ? previousPositions[id].Lerp(units.Position[id], poseBlend) : units.Position[id];

    private Vector2 DrawFacing(int id, int type)
    {
        Vector2 facing = units.Facing[id];
        if (!hasPreviousPose || poseBlend >= 1f || previousFacing[id] == facing) return facing;
        Vector2 before = previousFacing[id];
        if (before == Vector2.Zero) before = facesPositiveX[type] ? Vector2.Right : Vector2.Up;
        return before.Lerp(facing, poseBlend).Normalized();
    }

    private void WriteShadow(int batch, int slot, Vector3 position, bool concealed)
    {
        float[] buffer = shadowBuffers[batch];
        int offset = slot * ShadowStride;
        int type = batch % typeCount;
        UnitOutline outline = units.Catalog[type].Outline;
        float size = type == RuntimeUnitCatalog.Hexagon ? HexagonShadowScale
            : type == RuntimeUnitCatalog.Pentagon ? PentagonShadowScale : SoldierShadowScale;
        if (concealed) size = 0f;
        buffer[offset] = outline.RadiusX * 1.45f * size;
        buffer[offset + 5] = 1f;
        buffer[offset + 10] = outline.RadiusZ * 1.15f * size;
        // World-space sun direction: down-right on the default 45-degree camera.
        buffer[offset + 3] = position.X + outline.Footprint * 0.40f;
        buffer[offset + 7] = position.Y + 0.02f;
        buffer[offset + 11] = position.Z - outline.Footprint * 0.16f;
    }

    private void UploadShadows(int batch, int changed = SparseUpdateLimit + 1)
    {
        MultiMesh mesh = shadowBatches[batch].Multimesh;
        int visible = counts[batch];
        float[] buffer = shadowBuffers[batch];
        if (changed > SparseUpdateLimit)
        {
            if (visible > 0) mesh.Buffer = buffer;
        }
        else
        {
            for (int i = 0; i < changed; i++)
            {
                int slot = changedSlots[batch][i];
                if (slot >= visible) continue;
                int offset = slot * ShadowStride;
                Basis basis = Basis.Identity.Scaled(new Vector3(buffer[offset], 1f, buffer[offset + 10]));
                Vector3 position = new(buffer[offset + 3], buffer[offset + 7], buffer[offset + 11]);
                mesh.SetInstanceTransform(slot, new Transform3D(basis, position));
            }
        }
        if (mesh.VisibleInstanceCount != visible) mesh.VisibleInstanceCount = visible;
    }

    public void CapturePose()
    {
        previousPositions ??= new Vector3[units.Position.Length];
        previousFacing ??= new Vector2[units.Position.Length];
        unsettled ??= new bool[units.Position.Length];
        System.Array.Copy(units.Position, previousPositions, units.Count);
        System.Array.Copy(units.Facing, previousFacing, units.Count);
        hasPreviousPose = true;
    }

    public void ClearPoseHistory() => hasPreviousPose = false;

    private int Batch(int id) => units.Faction[id] * typeCount + units.Type[id];
    internal static Color FactionColor(int faction) => Factions.Color(faction);

    private bool WalkEnabled(int type) => (animateCircleWalk && type == RuntimeUnitCatalog.Circle) ||
        (animateSquareWalk && type == RuntimeUnitCatalog.Square) ||
        (animateAntiTankWalk && type == RuntimeUnitCatalog.AntiTankInfantry) ||
        (animateTriangleWalk && type == RuntimeUnitCatalog.Triangle) ||
        (animatePentagonWalk && type == RuntimeUnitCatalog.Pentagon) ||
        (animateDiamondGallop && type == RuntimeUnitCatalog.Diamond) ||
        (animateBreacherWalk && type == RuntimeUnitCatalog.Breacher) ||
        (animateLongMarksmanWalk && type == RuntimeUnitCatalog.LongTriangle) ||
        (animatePikemanWalk && type == RuntimeUnitCatalog.Pikeman) ||
        (animateObliteratorWalk && type == RuntimeUnitCatalog.Obliterator) ||
        (animatePrismWalk && type == RuntimeUnitCatalog.PrismLance) ||
        (animateHexagonWalk && type == RuntimeUnitCatalog.Hexagon) ||
        (animateStriderWalk && (type == RuntimeUnitCatalog.Strider || type == RuntimeUnitCatalog.Monolith));

    private bool AttackEnabled(int type) => (animateCircleSword && type == RuntimeUnitCatalog.Circle) ||
        (animateSquareAttack && type == RuntimeUnitCatalog.Square) ||
        (animateTriangleFire && type == RuntimeUnitCatalog.Triangle) ||
        (animatePentagonAttack && type == RuntimeUnitCatalog.Pentagon) ||
        (animateDiamondAttack && type == RuntimeUnitCatalog.Diamond) ||
        type == RuntimeUnitCatalog.SiegeRam || type == RuntimeUnitCatalog.Tank || type == RuntimeUnitCatalog.LightTank || type == RuntimeUnitCatalog.TankDestroyer ||
        (animateBreacherAttack && type == RuntimeUnitCatalog.Breacher) ||
        (animateLongMarksmanFire && type == RuntimeUnitCatalog.LongTriangle) ||
        (animatePikemanAttack && type == RuntimeUnitCatalog.Pikeman) ||
        (animateObliteratorAttack && type == RuntimeUnitCatalog.Obliterator) ||
        (animatePrismWeapon && type == RuntimeUnitCatalog.PrismLance) ||
        (animateHexagonAttack && type == RuntimeUnitCatalog.Hexagon);

    private bool UpdateInfantryWalk(int id)
    {
        Vector3 ground = GroundPose(id);
        Vector2 point = new(ground.X, ground.Z);
        if (slots[id] < 0)
        {
            infantryWalkPosition[id] = point;
            uint seed = unchecked((uint)id * 2654435761u);
            infantryWalkPose[id] = new Vector2((seed >> 16) / 65536f, 0f);
            return false;
        }
        Vector2 pose = infantryWalkPose[id];
        ref readonly var stats = ref units.Catalog[units.Type[id]];
        float radius = Mathf.Max(0.01f, stats.Footprint);
        bool strider = units.Type[id] == RuntimeUnitCatalog.Strider || units.Type[id] == RuntimeUnitCatalog.Monolith;
        float distanceSquared = point.DistanceSquaredTo(infantryWalkPosition[id]);
        infantryWalkPosition[id] = point;
        float targetWeight = 0f;
        float phase = pose.X;
        // Ignore tiny separation jitter and large teleports rather than stepping in place.
        // The large walker has a longer physical stride, but its small per-frame
        // travel must still advance the gait. Airborne walkers settle to rest.
        float jitter = strider ? 0.000009f : 0.0004f;
        if (distanceSquared > radius * radius * jitter && distanceSquared < radius * radius * 16f &&
            (!strider || !units.IsAirborne(id)))
        {
            float distance = Mathf.Sqrt(distanceSquared);
            float strideLength = units.Type[id] == RuntimeUnitCatalog.Hexagon ? 3.0f :
                units.Type[id] == RuntimeUnitCatalog.Square ? 4.4f :
                units.Type[id] == RuntimeUnitCatalog.Triangle ? 3.4f :
                units.Type[id] == RuntimeUnitCatalog.Pentagon ? 4.0f :
                units.Type[id] == RuntimeUnitCatalog.Diamond ? 4.8f :
                units.Type[id] == RuntimeUnitCatalog.Breacher ? 3.2f :
                units.Type[id] == RuntimeUnitCatalog.LongTriangle ? 2.6f :
                units.Type[id] == RuntimeUnitCatalog.Pikeman ? 3.5f :
                units.Type[id] == RuntimeUnitCatalog.Obliterator ? 3.2f :
                units.Type[id] == RuntimeUnitCatalog.PrismLance ? 2.6f : 3.8f;
            // A full diagonal gait cycle travels four times the 0.30-radius-Z foot amplitude.
            float cycleDistance = strider ? Mathf.Max(0.01f, stats.Outline.RadiusZ * 1.20f) : radius * strideLength;
            phase += distance / cycleDistance;
            phase -= Mathf.Floor(phase);
            targetWeight = Mathf.Clamp(distance / (radius * (strider ? 0.018f : 0.10f)), 0f, 1f);
        }
        float weight = Mathf.MoveToward(pose.Y, targetWeight, 0.25f);
        var next = new Vector2(phase, weight);
        infantryWalkPose[id] = next;
        HasInfantryWalkMotion |= weight > 0f;
        return pose != next;
    }

    private static void StoreColor(float[] buffer, int offset, Color color)
    {
        buffer[offset + 12] = color.R;
        buffer[offset + 13] = color.G;
        buffer[offset + 14] = color.B;
        buffer[offset + 15] = color.A;
    }

    // Align the visual up axis with the terrain, with a gentler response for infantry.
    internal static bool TryTerrainTilt(UnitState units, int id, in UnitStats stats, Vector3 ground, out Basis tilt)
    {
        tilt = Basis.Identity;
        float multiplier = stats.TerrainTiltMultiplier;
        if (multiplier <= 0f || stats.SizeTier <= 1f || units.Grounding?.Field is not { HasElevation: true } field || units.IsAirborne(id))
            return false;
        Vector2 gradient = field.HeightGradient(ground);
        if (gradient == Vector2.Zero) return false;
        bool vehicle = units.Catalog.HasAnyTags(units.Type[id], UnitTags.Vehicle);
        if (!vehicle) gradient *= 0.45f;
        // Tangents of the visual caps (35 degrees for vehicles, 15 for other units).
        gradient = gradient.LimitLength(TerrainHeightField.Spacing * (vehicle ? 0.7002075f : 0.2679492f));
        Vector3 normal = new Vector3(-gradient.X, TerrainHeightField.Spacing, -gradient.Y).Normalized();
        var rotation = new Quaternion(Vector3.Up, normal);
        // Scale the actual capped angle, not the gradient. Legacy units take
        // the original rotation directly; only opted-in units interpolate.
        if (multiplier < 1f) rotation = Quaternion.Identity.Slerp(rotation, multiplier);
        tilt = new Basis(rotation);
        return true;
    }

    // Stage instance changes in reusable arrays. Only sparse batches need a slot list.
    private void Write(int id, int batch, int slot)
    {
        Vector3 position = GroundPose(id);
        Vector3 ground = position;
        bool concealed = units.InDenseForest(position);
        if (shadowsEnabled && !strategic) WriteShadow(batch, slot, position, concealed);
        int stride = batchStrides[batch];
        int offset = slot * stride;
        float[] buffer = buffers[batch];
        byte type = units.Type[id];
        var primary = units.HasIndependentPrimary ? units.Catalog.IndependentPrimary(type) : null;
        float recoilSeconds = primary?.RecoilSeconds ?? 0f;
        ref readonly var stats = ref units.Catalog[type];
        var (flash, scale) = units.HitFeedback?.Evaluate(id, type, units.Catalog.Definition(type).PulseOnAttack,
            recoilSeconds, stats.SizeTier, stats.Ranged) ?? (0f, 1f);
        bool white = flash > 0f;
        if (stride == InfantryWalkStride)
        {
            Vector2 walk = WalkEnabled(type) ? infantryWalkPose[id] : Vector2.Zero;
            // W is independent of the walk, turret, and fracture channels.
            buffer[offset + 19] = concealed ? (units.Faction[id] == Factions.Blue ? .30f : .80f) : 0f;
            buffer[offset + 16] = walk.X;
            buffer[offset + 17] = walk.Y;
            // Custom Z is type-local: Hexagon stomp or Prism's real charge fraction.
            buffer[offset + 18] = animatePrismWeapon && type == RuntimeUnitCatalog.PrismLance
                ? Mathf.Clamp(units.PrismCharge(id) / Mathf.Max(0.001f, units.Catalog[type].PrismBeam.ChargeSeconds), 0f, 1f)
                : animateHexagonAttack && type == RuntimeUnitCatalog.Hexagon &&
                    units.HitFeedback?.IsHexagonStomp(id) == true ? 1f : 0f;
        }
        // Visual mesh only; the authoritative position and projectile spawn stay unchanged.
        if (units.RangedRecoil != null && units.Catalog[type].RangedRecoil.Distance > 0f)
        {
            Vector2 kick = units.RangedRecoil.VisualOffset(id, units.Catalog[type].RangedRecoil);
            position.X += kick.X;
            position.Z += kick.Y;
        }
        float cooldown = units.Cooldown[id];
        if (stats.MeleeLungeDistance > 0f && cooldown > 0f)
        {
            float progress = (stats.Interval - cooldown) / CombatSystem.MeleeLungeSeconds;
            if (progress < 1f)
            {
                Vector2 stroke = units.Facing[id] * (stats.MeleeLungeDistance * (1f - Mathf.Max(0f, progress)));
                position.X += stroke.X;
                position.Z += stroke.Y;
            }
        }
        // The optional robot uses the same turn-limited facing as other directional meshes.
        float cosine = 1f, sine = 0f;
        if (type != RuntimeUnitCatalog.Circle || useCircleRobotHeading)
        {
            Vector2 facing = DrawFacing(id, type);
            if (facing != Vector2.Zero)
            {
                bool positiveX = facesPositiveX[type];
                cosine = positiveX ? facing.X : -facing.Y;
                sine = positiveX ? -facing.Y : -facing.X;
            }
        }
        if (primary is PrimaryTurret turret)
        {
            float hullYaw = Mathf.Atan2(sine, cosine);
            float yaw = units.PrimaryTurrets?.WorldYaw(units, id, turret, hasPreviousPose ? poseBlend : 1f)
                ?? hullYaw + turret.RestYaw;
            buffer[offset + 16] = turret.HalfArc < Mathf.Pi
                ? (units.PrimaryTurrets?.LocalYaw(id, turret, hasPreviousPose ? poseBlend : 1f) ?? turret.RestYaw)
                : TurretAiming.Wrap(yaw - hullYaw);
            if (units.Catalog.RoofWeaponFor(type).HasValue)
            {
                float roofYaw = units.RoofWeapons?.WorldYaw(id, yaw, hasPreviousPose ? poseBlend : 1f) ?? yaw;
                buffer[offset + 18] = TurretAiming.Wrap(roofYaw - yaw);
            }
            float phase = units.HitFeedback?.AttackPhase(id, type, recoilSeconds) ?? -1f;
            float recovery = phase < 0f ? 1f : Mathf.Clamp(phase * Mathf.Max(.16f, recoilSeconds) / recoilSeconds, 0f, 1f);
            buffer[offset + 17] = turret.RecoilDistance * (1f - Mathf.SmoothStep(0f, 1f, recovery));
        }
        // Circle/Square swing the whole rendered body; never write the offset into unit facing.
        // Existing weapon motion, gait, lunge and hit feedback remain independent.
        if ((animateCircleSword && type == RuntimeUnitCatalog.Circle) ||
            (animateSquareAttack && type == RuntimeUnitCatalog.Square))
        {
            float swipe = units.HitFeedback?.BodySwipeYaw(id, type) ?? 0f;
            if (swipe != 0f)
            {
                float c = Mathf.Cos(swipe), s = Mathf.Sin(swipe);
                (cosine, sine) = (cosine * c - sine * s, sine * c + cosine * s);
            }
        }
        var x = new Vector3(cosine, 0f, -sine) * scale;
        var y = Vector3.Up * scale;
        var z = new Vector3(sine, 0f, cosine) * scale;
        if (!strategic && TryTerrainTilt(units, id, stats, ground, out var slope))
        {
            x = slope * x;
            y = slope * y;
            z = slope * z;
        }
        float halfHeight = halfHeights[type];
        if (units.HitFeedback?.HeavyImpact?.TryTransform(id,
            Mathf.Max(stats.Outline.RadiusX, stats.Outline.RadiusZ) * scale, out var tilt, out float lift) == true)
        {
            x = tilt * x;
            y = tilt * y;
            z = tilt * z;
            position.Y += lift;
        }
        position += y * halfHeight;
        buffer[offset] = x.X;
        buffer[offset + 1] = y.X;
        buffer[offset + 2] = z.X;
        buffer[offset + 3] = position.X;
        buffer[offset + 4] = x.Y;
        buffer[offset + 5] = y.Y;
        buffer[offset + 6] = z.Y;
        buffer[offset + 7] = position.Y;
        buffer[offset + 8] = x.Z;
        buffer[offset + 9] = y.Z;
        buffer[offset + 10] = z.Z;
        buffer[offset + 11] = position.Z;
        Color color = FactionColor(units.Faction[id]);
        if (white) color = color.Lerp(Colors.White, flash);
        if (!white && stats.PrismBeam.Enabled)
            color = color.Lerp(new Color(0.70f, 0.94f, 1f), units.PrismCharge(id) / stats.PrismBeam.ChargeSeconds * 0.25f);
        // Fracture alpha is independent of the RGB hit tint, even during a flash.
        if (cracksEnabled)
        {
            float health = units.Health[id] / units.AttackMultiplier(id);
            int stage = health >= stats.Health * firstCrackHealth ? 0
                : health >= stats.Health * middleCrackHealth ? 1
                : health >= stats.Health * heavyCrackHealth ? 2 : 3;
            // Opaque unit shader reads the existing alpha byte as stage and stable orientation.
            uint variant = unchecked((uint)id * 2654435761u) >> 30;
            color.A = stage == 0 ? 1f : (stage * 4 + variant) / 255f;
        }
        if (primary.HasValue || AttackEnabled(type))
        {
            // Keep the existing RGBA instance stride: low nibble is fracture,
            // high nibble is attack phase (0 idle, 1..15 animated).
            int fractureCode = color.A == 1f ? 0 : Mathf.RoundToInt(color.A * 255f);
            float phase = units.HitFeedback?.AttackPhase(id, type, recoilSeconds) ?? -1f;
            int swingCode = phase < 0f ? 0 : 1 + Mathf.RoundToInt(phase * 14f);
            color.A = (fractureCode + swingCode * 16) / 255f;
        }
        if (buffer[offset + 12] != color.R || buffer[offset + 13] != color.G ||
            buffer[offset + 14] != color.B || buffer[offset + 15] != color.A)
            StoreColor(buffer, offset, color);

        int changeCount = changeCounts[batch]++;
        if (changeCount < SparseUpdateLimit) changedSlots[batch][changeCount] = slot;
    }

    private void Upload(int batch)
    {
        MultiMesh mesh = batches[batch];
        if (mesh == null) return;
        int changed = changeCounts[batch];
        int visible = counts[batch];
        ChangedWrites += changed;
        if (changed > SparseUpdateLimit && visible > 0)
        {
            DenseUploads++;
            mesh.Buffer = buffers[batch];
        }
        else if (changed > 0 && visible > 0)
        {
            SparseUploads++;
            float[] buffer = buffers[batch];
            int stride = batchStrides[batch];
            for (int i = 0; i < changed; i++)
            {
                int slot = changedSlots[batch][i];
                if (slot >= visible) continue;
                int offset = slot * stride;
                var position = new Vector3(buffer[offset + 3], buffer[offset + 7], buffer[offset + 11]);
                // Packed transforms are affine rows, while Basis takes columns.
                Basis basis = new(
                    new Vector3(buffer[offset], buffer[offset + 4], buffer[offset + 8]),
                    new Vector3(buffer[offset + 1], buffer[offset + 5], buffer[offset + 9]),
                    new Vector3(buffer[offset + 2], buffer[offset + 6], buffer[offset + 10]));
                mesh.SetInstanceTransform(slot, new Transform3D(basis, position));
                mesh.SetInstanceColor(slot, new Color(buffer[offset + 12], buffer[offset + 13], buffer[offset + 14], buffer[offset + 15]));
                if (stride == InfantryWalkStride)
                    mesh.SetInstanceCustomData(slot, new Color(buffer[offset + 16], buffer[offset + 17], buffer[offset + 18], buffer[offset + 19]));
            }
        }
        if (mesh.VisibleInstanceCount != visible) mesh.VisibleInstanceCount = visible;
        if (shadowsEnabled && !strategic && (changed > 0 || shadowBatches[batch].Multimesh.VisibleInstanceCount != visible))
            UploadShadows(batch, changed);
        changeCounts[batch] = 0;
    }

    // =========================================================
    private MultiMesh prismChargeLights;
    private GroundAura[] groundAuraTypes;
    private MultiMesh groundAuras;
    private const int GroundAuraCapacity = 256;
    private readonly record struct GroundAura(int Type, float Radius, float Opacity);

    // =========================================================
    // Cache opt-in settings once. Reserve-entry renderers use a special clipping
    // material; omit the ground effect there until the units join the main army.
    private void ConfigureGroundAuras()
    {
        if (batchMaterialOverride != null) return;
        var enabled = new System.Collections.Generic.List<GroundAura>();
        for (int type = 0; type < typeCount; type++)
        {
            var definition = units.Catalog.Definition(type);
            if (!definition.UseGroundAura) continue;
            float scale = float.IsFinite(definition.GroundAuraScale)
                ? Mathf.Clamp(definition.GroundAuraScale, 0.5f, 3f) : 1.4f;
            float opacity = float.IsFinite(definition.GroundAuraOpacity)
                ? Mathf.Clamp(definition.GroundAuraOpacity, 0f, 0.5f) : 0.16f;
            if (opacity > 0f)
                enabled.Add(new GroundAura(type, units.Catalog[type].Footprint * scale, opacity));
        }
        if (enabled.Count > 0) groundAuraTypes = enabled.ToArray();
    }

    // Walk only packed live slots of opted-in types, never the whole roster again.
    // Use the same interpolated ground pose as the blob shadow; death, spawning
    // and reinforcement arrival are handled by the existing member lifecycle.
    private void SyncGroundAuras()
    {
        if (groundAuraTypes == null) return;
        int count = 0;
        foreach (var aura in groundAuraTypes)
        {
            if (count >= GroundAuraCapacity) break;
            Basis basis = Basis.FromScale(new Vector3(aura.Radius, 1f, aura.Radius));
            for (int faction = 0; faction < Factions.Count && count < GroundAuraCapacity; faction++)
            {
                int batch = faction * typeCount + aura.Type;
                int visible = Mathf.Min(counts[batch], GroundAuraCapacity - count);
                if (visible == 0) continue;
                if (groundAuras == null)
                {
                    groundAuras = new MultiMesh
                    {
                        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                        UseColors = true, Mesh = new PlaneMesh { Size = new Vector2(2f, 2f) },
                        InstanceCount = GroundAuraCapacity, VisibleInstanceCount = 0
                    };
                    AddChild(new MultiMeshInstance3D
                    {
                        Name = "GroundAuras", Multimesh = groundAuras,
                        MaterialOverride = new ShaderMaterial
                        {
                            Shader = GD.Load<Shader>("res://VISUALS/RENDERING/UnitGroundAura.gdshader")
                        },
                        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                    });
                }
                Color tint = FactionColor(faction);
                tint.A = aura.Opacity;
                for (int slot = 0; slot < visible; slot++)
                {
                    Vector3 ground = GroundPose(members[batch][slot]);
                    ground.Y += 0.055f;
                    groundAuras.SetInstanceTransform(count, new Transform3D(basis, ground));
                    groundAuras.SetInstanceColor(count++, tint);
                }
            }
        }
        if (groundAuras != null) groundAuras.VisibleInstanceCount = count;
    }

    // Uses the packed charging list, so settled and non-Prism soldiers add no work.
    private MultiMesh hexagonHeadlights;
    private const int HexagonHeadlightCapacity = 256;

    // Read the same packed live slots and interpolated heading as the Hexagon hull.
    private void SyncHexagonHeadlights()
    {
        int count = 0;
        int type = RuntimeUnitCatalog.Hexagon;
        if (BattlefieldLighting.Darkness > 0.01f && batchMaterialOverride == null && type < typeCount)
        {
            float radius = units.Catalog[type].Outline.RadiusZ;
            for (int faction = 0; faction < Factions.Count && count < HexagonHeadlightCapacity; faction++)
            {
                int batch = faction * typeCount + type;
                int visible = Mathf.Min(counts[batch], HexagonHeadlightCapacity - count);
                for (int slot = 0; slot < visible; slot++)
                {
                    int id = members[batch][slot];
                    Vector3 ground = GroundPose(id);
                    if (units.InDenseForest(ground)) continue;
                    Vector2 facing = DrawFacing(id, type);
                    if (facing == Vector2.Zero) facing = Vector2.Up;
                    var forward = new Vector3(facing.X, 0f, facing.Y);
                    const float length = 4.2f;
                    Vector3 start = ground + forward * radius * 0.82f;
                    Vector3 center = start + forward * (length * 0.5f);
                    var terrain = units.Grounding?.Field;
                    if (terrain != null)
                    {
                        float startY = terrain.At(start.X, start.Z);
                        Vector3 end = start + forward * length;
                        float endY = terrain.At(end.X, end.Z);
                        if (Mathf.Abs(endY - startY) > 0.9f) continue;
                        forward.Y = (endY - startY) / length;
                        center.Y += (startY + endY) * 0.5f - terrain.At(ground.X, ground.Z);
                    }
                    center.Y += 0.12f;
                    hexagonHeadlights ??= CreateHexagonHeadlights(length);
                    hexagonHeadlights.SetInstanceTransform(count, new Transform3D(Basis.LookingAt(forward, Vector3.Up), center));
                    hexagonHeadlights.SetInstanceColor(count++, FactionColor(faction));
                }
            }
        }
        if (hexagonHeadlights != null) hexagonHeadlights.VisibleInstanceCount = count;
    }

    private MultiMesh CreateHexagonHeadlights(float length)
    {
        var material = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://VISUALS/RENDERING/HexagonHeadlight.gdshader")
        };
        var lights = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = new PlaneMesh { Size = new Vector2(2.6f, length), Material = material },
            InstanceCount = HexagonHeadlightCapacity,
            VisibleInstanceCount = 0
        };
        AddChild(new MultiMeshInstance3D
        {
            Name = "HexagonHeadlights", Multimesh = lights, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
        return lights;
    }

    private void SyncPrismCharge()
    {
        const int capacity = 256;
        int count = Mathf.Min(units.ChargingCount, capacity);
        if (prismChargeLights == null)
        {
            if (count == 0) return;
            var material = new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
            };
            prismChargeLights = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true,
                Mesh = new SphereMesh { RadialSegments = 8, Rings = 4, Material = material },
                InstanceCount = capacity
            };
            AddChild(new MultiMeshInstance3D
            {
                Multimesh = prismChargeLights, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
        }
        if (count == 0 && prismChargeLights.VisibleInstanceCount == 0) return;
        for (int i = 0; i < count; i++)
        {
            int id = units.ChargingId(i);
            ref readonly var type = ref units.Catalog[units.Type[id]];
            float charge = units.PrismCharge(id) / type.PrismBeam.ChargeSeconds;
            Vector2 facing = units.Facing[id];
            if (type.Shape == UnitShape.Circle || facing == Vector2.Zero) facing = Vector2.Up;
            float scale = Mathf.Lerp(0.12f, 0.65f, charge);
            float forward = type.Outline.RadiusZ * 0.86f;
            Vector3 point = GroundPose(id) + new Vector3(facing.X * forward, type.Height * 0.90f, facing.Y * forward);
            prismChargeLights.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(Vector3.One * scale), point));
            prismChargeLights.SetInstanceColor(i, new Color(0.68f, 0.94f, 1f, 0.30f + 0.70f * charge));
        }
        prismChargeLights.VisibleInstanceCount = count;
    }

    private void SyncShieldShells()
    {
        ShieldVisualMilliseconds = 0;
        if (maxShieldShells == 0 || units.Shields is not { } shields) return;
        if (!showShieldShells)
        {
            shieldShells?.Hide();
            return;
        }
        if (shieldShells == null && (shields.ShieldedCount > 0 || shields.HasFlashes))
            shieldShells = new ShieldShellRenderer(this, units, batchShapes, maxShieldShells);
        if (shieldShells == null) return;
        long start = Stopwatch.GetTimestamp();
        shieldShells.Sync(shields, slots, buffers, batchStrides);
        ShieldVisualMilliseconds = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    public void Sync(float blend = 1f)
    {
        DenseUploads = SparseUploads = ChangedWrites = 0;
        UploadMilliseconds = 0;
        // Keep Dirty entries pending until the next icon sample, including spawns and deaths.
        if (strategic && !StrategicViewSettings.Current.TrySampleIcons(ref nextIconSyncMs)) return;
        poseBlend = blend;
        HasInterpolatedMotion = false;
        HasInfantryWalkMotion = false;
        for (int id = 0; id < units.Count; id++)
        {
            bool moving = hasPreviousPose && units.Health[id] > 0f &&
                (previousPositions[id] != units.Position[id] || units.PrimaryTurrets?.IsTurning(id) == true || units.RoofWeapons?.IsTurning(id) == true ||
                 ((units.Type[id] != RuntimeUnitCatalog.Circle || useCircleRobotHeading) && previousFacing[id] != units.Facing[id]));
            bool wasUnsettled = unsettled != null && unsettled[id];
            if (unsettled != null) unsettled[id] = moving && blend < 1f;
            HasInterpolatedMotion |= moving && blend < 1f;
            bool gaitChanged = WalkEnabled(units.Type[id]) &&
                units.Health[id] > 0f && UpdateInfantryWalk(id);
            if (!units.Dirty[id] && !moving && !wasUnsettled && !gaitChanged) continue;
            units.Dirty[id] = false;
            int batch = Batch(id), slot = slots[id];
            if (units.Health[id] <= 0)
            {
                if (slot < 0) continue;
                int last = --counts[batch], moved = members[batch][last];
                if (slot != last) { members[batch][slot] = moved; slots[moved] = slot; Write(moved, batch, slot); }
                slots[id] = -1; InstanceCount--;
            }
            else
            {
                if (slot < 0)
                {
                    int capacity = members[batch]?.Length ?? 0;
                    if (counts[batch] == capacity)
                        AllocateBatch(batch, System.Math.Min(slots.Length, System.Math.Max(32, capacity * 2)));
                    slot = counts[batch]++;
                    members[batch][slot] = id;
                    slots[id] = slot;
                    InstanceCount++;
                }
                Write(id, batch, slot);
            }
        }
        SyncPrismCharge();
        SyncGroundAuras();
        if (!strategic) SyncHexagonHeadlights();
        SyncShieldShells();
        long uploadStart = Stopwatch.GetTimestamp();
        for (int b = 0; b < batches.Length; b++) Upload(b);
        UploadMilliseconds = Stopwatch.GetElapsedTime(uploadStart).TotalMilliseconds;
    }
}
