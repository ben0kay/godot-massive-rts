// Shares projected zoom scale between scenery and unit render policies.
using Godot;

namespace MassiveRts;

internal static class OrthographicScale
{
    internal static float PixelsPerUnit(Viewport viewport, Camera3D camera)
    {
        if (camera == null || camera.Projection != Camera3D.ProjectionType.Orthogonal || camera.Size <= 0f)
            return float.NaN;
        var size = viewport.GetVisibleRect().Size;
        const int KeepWidth = 0; // Camera3D KEEP_WIDTH
        return ((int)camera.KeepAspect == KeepWidth ? size.X : size.Y) / camera.Size;
    }
}
