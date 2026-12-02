// Draws sampled ground clearance for the selected unit without running route searches.
using Godot;

namespace MassiveRts;

public partial class BenchmarkArena
{
    private const int ClearanceCellsPerFrame = 4096;
    private const float ClearanceOverlayLift = .12f;
    private MeshInstance3D unitClearanceView;
    private ObstacleField unitClearanceSource, unitClearanceProfile;
    private TerrainHeightField unitClearanceTerrain;
    private System.Collections.Generic.IReadOnlyDictionary<Vector2I, float> clearanceLakeLevels;
    private SurfaceTool unitClearanceSurface;
    private int unitClearanceType = -1;
    private int clearanceCell, clearanceSide, clearanceOrigin, clearanceVertices;
    private float clearanceStep, clearanceRadius;

    private void UpdateUnitClearance(int id)
    {
        if (id < 0 || units.IsAirborne(id) || obstacles == null)
        {
            ClearUnitClearance();
            return;
        }

        byte type = units.Type[id];
        var heightField = units.Grounding?.Field;
        if (unitClearanceType != type || !ReferenceEquals(unitClearanceTerrain, heightField))
            ClearUnitClearance();

        // Finish the current snapshot before sampling another field revision.
        // Frequent wreck refreshes would otherwise restart every partial scan.
        if (unitClearanceSurface == null && !ReferenceEquals(unitClearanceSource, obstacles))
        {
            unitClearanceSource = obstacles;
            unitClearanceType = type;
            unitClearanceTerrain = heightField;
            clearanceLakeLevels = autoBattlerPlaytestMap?.GetNodeOrNull<CommandTerrain>("Terrain")?.LakeBasins?.Levels;
            ref readonly var stats = ref catalog[type];
            unitClearanceProfile = obstacles.ForUnit(stats);
            clearanceRadius = stats.Footprint;
            clearanceStep = BattleBoundary <= 128f ? TerrainHeightField.Spacing * .5f : TerrainHeightField.Spacing;
            clearanceOrigin = -Mathf.CeilToInt(BattleBoundary / clearanceStep);
            clearanceSide = -2 * clearanceOrigin;
            clearanceCell = clearanceVertices = 0;
            unitClearanceSurface = new SurfaceTool();
            unitClearanceSurface.Begin(Mesh.PrimitiveType.Triangles);
        }

        if (unitClearanceSurface == null) return;
        int total = clearanceSide * clearanceSide;
        int end = System.Math.Min(total, clearanceCell + ClearanceCellsPerFrame);
        float edge = BattleBoundary - clearanceRadius;
        for (; clearanceCell < end; clearanceCell++)
        {
            int x = clearanceOrigin + clearanceCell % clearanceSide;
            int z = clearanceOrigin + clearanceCell / clearanceSide;
            float x0 = Mathf.Max(-BattleBoundary, x * clearanceStep);
            float z0 = Mathf.Max(-BattleBoundary, z * clearanceStep);
            float x1 = Mathf.Min(BattleBoundary, (x + 1) * clearanceStep);
            float z1 = Mathf.Min(BattleBoundary, (z + 1) * clearanceStep);
            var center = new Vector2((x0 + x1) * .5f, (z0 + z1) * .5f);
            if (Mathf.Abs(center.X) <= edge && Mathf.Abs(center.Y) <= edge &&
                !unitClearanceProfile.IntersectsCircleUnprofiled(center, clearanceRadius)) continue;

            float? lakeLevel = null;
            if (clearanceLakeLevels?.TryGetValue((Vector2I)(center / WorldPaint.CellSize).Floor(), out float level) == true)
                lakeLevel = level;
            unitClearanceSurface.AddVertex(ClearanceVertex(x0, z0, lakeLevel));
            unitClearanceSurface.AddVertex(ClearanceVertex(x1, z0, lakeLevel));
            unitClearanceSurface.AddVertex(ClearanceVertex(x0, z1, lakeLevel));
            unitClearanceSurface.AddVertex(ClearanceVertex(x1, z1, lakeLevel));
            unitClearanceSurface.AddIndex(clearanceVertices);
            unitClearanceSurface.AddIndex(clearanceVertices + 1);
            unitClearanceSurface.AddIndex(clearanceVertices + 2);
            unitClearanceSurface.AddIndex(clearanceVertices + 1);
            unitClearanceSurface.AddIndex(clearanceVertices + 3);
            unitClearanceSurface.AddIndex(clearanceVertices + 2);
            clearanceVertices += 4;
        }

        if (clearanceCell < total) return;
        if (clearanceVertices > 0)
        {
            if (unitClearanceView == null)
            {
                unitClearanceView = new MeshInstance3D
                {
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    MaterialOverride = new StandardMaterial3D
                    {
                        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                        AlbedoColor = new Color(.85f, .06f, .08f, .23f)
                    }
                };
                AddChild(unitClearanceView);
            }
            unitClearanceView.Mesh = unitClearanceSurface.Commit();
        }
        else if (unitClearanceView != null) unitClearanceView.Mesh = null;
        unitClearanceSurface.Dispose();
        unitClearanceSurface = null;
    }

    private Vector3 ClearanceVertex(float x, float z, float? lakeLevel) =>
        new(x, (lakeLevel ?? unitClearanceTerrain?.At(x, z) ?? 0f) + ClearanceOverlayLift, z);

    private void ClearUnitClearance()
    {
        if (unitClearanceSource == null) return;
        if (unitClearanceView != null) unitClearanceView.Mesh = null;
        unitClearanceSurface?.Dispose();
        unitClearanceSurface = null;
        unitClearanceSource = unitClearanceProfile = null;
        unitClearanceTerrain = null;
        clearanceLakeLevels = null;
        unitClearanceType = -1;
    }
}
