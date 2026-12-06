// Connects the opt-in robot session to Test Clash deployment and authored terrain.
using System;
using System.Linq;
using Godot;

namespace MassiveRts;

public partial class BenchmarkArena
{
    private RobotSession editorRobotDeployment;

    internal void SetDebugRobotDeployment(RobotSession source) => editorRobotDeployment = source;

    private void AddDebugRobotControls(VBoxContainer parent)
    {
        var robots = new RobotSession();
        AddChild(robots);
        robots.Install(parent, true, painter.TryGround, () => painter.Visible && !BattleLoading,
            () => (uint)panel.Seed.Value,
            () => autoBattlerCover.Concat(autoBattlerPaint?.MovementWater ?? autoBattlerWater)
                .Concat(autoBattlerTrenchBlockers)
                .Concat(autoBattlerPaint?.DenseForestBlockers ?? Array.Empty<ObstacleRectangle>()));
        robots.SetMap(autoBattlerPlaytestMap);
        robots.CopyDeployment(editorRobotDeployment);
        editorRobotDeployment = null;
        painter.DebugRobotPaint = robots.HandlePaint;
    }
}
