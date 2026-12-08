// Latches the requested fixed step before a Benchmark or Test Clash battle starts.
using Godot;

namespace MassiveRts;

public partial class BenchmarkArena
{
    private float authoredTickSeconds;
    private BattleSimulationFrequency requestedFrequency;
    private bool usingSim30;
    private Label simulationFrequencyStatus;

    private bool SupportsSimulationFrequency => IsEditorClashTest ||
        (autoBattlerPlaytestMap == null && campaignRoster == null);

    private int RequestedSimulationHz => SupportsSimulationFrequency
        ? requestedFrequency == BattleSimulationFrequency.Sim30 ? 30 : 60
        : Mathf.RoundToInt(1f / authoredTickSeconds);

    private void ApplyBattleFrequency(bool preparingBattle = false)
    {
        usingSim30 = SupportsSimulationFrequency && requestedFrequency == BattleSimulationFrequency.Sim30;
        Config.TickSeconds = SupportsSimulationFrequency
            ? usingSim30 ? BenchmarkConfig.Sim30StepSeconds : BenchmarkConfig.Sim60StepSeconds
            : authoredTickSeconds;
        targetingStepSeconds = Mathf.Max(Config.TickSeconds, BenchmarkConfig.TargetingStepSeconds);
        separationPushPerStep = Config.SeparationMaxPushPerTick * (Config.TickSeconds / BenchmarkConfig.TargetingStepSeconds);
        RefreshSimulationFrequencyStatus(preparingBattle);
    }

    private void AddSimulationFrequencyControls(VBoxContainer parent)
    {
        if (!SupportsSimulationFrequency) return;
        parent.AddChild(new Label { Text = "Simulation Frequency" });
        var choice = new OptionButton { FocusMode = Control.FocusModeEnum.None };
        choice.AddItem("SIM60 — 60 Hz", (int)BattleSimulationFrequency.Sim60);
        choice.AddItem("SIM30 — 30 Hz", (int)BattleSimulationFrequency.Sim30);
        choice.Select(requestedFrequency == BattleSimulationFrequency.Sim30 ? 1 : 0);
        choice.ItemSelected += index =>
        {
            requestedFrequency = (BattleSimulationFrequency)choice.GetItemId((int)index);
            RefreshSimulationFrequencyStatus();
        };
        parent.AddChild(choice);
        simulationFrequencyStatus = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        simulationFrequencyStatus.AddThemeFontSizeOverride("font_size", 12);
        parent.AddChild(simulationFrequencyStatus);
        RefreshSimulationFrequencyStatus();
    }

    private void RefreshSimulationFrequencyStatus(bool preparingBattle = false)
    {
        if (simulationFrequencyStatus == null) return;
        int effective = Mathf.RoundToInt(1f / Config.TickSeconds);
        simulationFrequencyStatus.Text = units == null && !preparingBattle
            ? $"SIM{RequestedSimulationHz} on next battle"
            : RequestedSimulationHz == effective
                ? $"SIM{effective} active"
                : $"SIM{effective} active · SIM{RequestedSimulationHz} on restart";
    }
}
