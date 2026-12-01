// Shows FPS and visible render primitives using viewport counters.
using Godot;

namespace MassiveRts;

internal sealed partial class ViewportTelemetry : VBoxContainer
{
    private readonly Label fpsCounter, triangleCounter;
    private readonly bool standalone;
    private double elapsed;

    public ViewportTelemetry() : this(false) { }

    internal ViewportTelemetry(bool standalone)
    {
        this.standalone = standalone;
        fpsCounter = TacticalHudStyle.Label($"{Engine.GetFramesPerSecond()} FPS", 12, TacticalHudStyle.Silver, HorizontalAlignment.Right);
        fpsCounter.CustomMinimumSize = new Vector2(58, 0);
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 0);
        AddChild(fpsCounter);
        triangleCounter = TacticalHudStyle.Label("Tris: —", 12, TacticalHudStyle.Silver, HorizontalAlignment.Right);
        triangleCounter.CustomMinimumSize = new Vector2(132, 0);
        triangleCounter.ClipText = true;
        AddChild(triangleCounter);
    }

    public override void _Ready()
    {
        VisibilityChanged += UpdateProcessing;
        UpdateProcessing();
    }

    private void UpdateProcessing() => SetProcess(standalone && IsVisibleInTree());

    public override void _Process(double delta)
    {
        elapsed += delta;
        if (elapsed < .3) return;
        elapsed = 0;
        Refresh();
    }

    internal void Refresh()
    {
        TacticalHudStyle.Set(fpsCounter, $"{Engine.GetFramesPerSecond()} FPS");
        // The visible pass reports rendered primitives, without traversing scene meshes.
        var primitives = GetViewport().GetRenderInfo(Viewport.RenderInfoType.Visible, Viewport.RenderInfo.PrimitivesInFrame);
        TacticalHudStyle.Set(triangleCounter, $"Tris: {primitives:N0}");
    }
}
