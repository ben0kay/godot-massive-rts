// Draws a single optional diagnostic mesh for the selected robot faction.
using Godot;

namespace MassiveRts;

internal partial class RobotFlowOverlay : MeshInstance3D
{
    private readonly ImmediateMesh lines = new();
    private int lastVersion = -1, lastTeam = -1;

    internal RobotFlowOverlay()
    {
        Mesh = lines;
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        MaterialOverride = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
        };
    }

    internal void Refresh(RobotFlow flow, TerrainHeightField terrain, int team)
    {
        int version = flow.Version(team);
        if (lastTeam == team && lastVersion == version) return;
        lastTeam = team;
        lastVersion = version;
        lines.ClearSurfaces();
        lines.SurfaceBegin(Godot.Mesh.PrimitiveType.Lines);
        int stride = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(flow.CellCount / 16000f)));
        float size = flow.Pitch * .28f;
        for (int z = 0; z < flow.Height; z += stride)
        for (int x = 0; x < flow.Width; x += stride)
        {
            int cell = z * flow.Width + x;
            Vector2 center = flow.Center(cell);
            int next = flow.Next(team, cell);
            var color = !flow.IsWalkable(cell) ? new Color(1f, .42f, .15f) :
                next < 0 ? new Color(.68f, .38f, .96f) : new Color(.3f, .85f, .86f);
            Segment(center - Vector2.Right * size, center + Vector2.Right * size, color);
            Segment(center - Vector2.Down * size, center + Vector2.Down * size, color);
            if (next < 0 || next == cell) continue;
            Vector2 direction = (flow.Center(next) - center).Normalized();
            Vector2 tip = center + direction * (size * 1.55f);
            Segment(center, tip, Colors.White);
            Segment(tip, tip - direction.Rotated(.65f) * size, Colors.White);
            Segment(tip, tip - direction.Rotated(-.65f) * size, Colors.White);
        }
        lines.SurfaceEnd();

        void Segment(Vector2 a, Vector2 b, Color color)
        {
            lines.SurfaceSetColor(color);
            lines.SurfaceAddVertex(new Vector3(a.X, (terrain?.At(a.X, a.Y) ?? 0f) + .13f, a.Y));
            lines.SurfaceAddVertex(new Vector3(b.X, (terrain?.At(b.X, b.Y) ?? 0f) + .13f, b.Y));
        }
    }
}
