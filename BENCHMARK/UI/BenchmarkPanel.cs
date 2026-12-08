// Benchmark-only controls and throttled, permanent performance readout.
using System;
using Godot;
namespace MassiveRts;

public partial class BenchmarkPanel : CanvasLayer
{
	public event Action SpawnRequested, ClearRequested, PauseRequested;
	public event Action SavePresetRequested;
	internal Action<VBoxContainer> BuildSimulationFrequencyControls { get; init; }
	public readonly OptionButton SavedBattleChoice = new();
	public readonly LineEdit PresetName = new() { PlaceholderText = "Name this battle", MaxLength = 48 };
	public event Action PaintRequested, BattleRequested, SaveRequested, LoadRequested;
	public event Action<float> CameraRotationChanged;
	public event Action<float> CameraTiltChanged;
	public event Action<bool> CameraFreeRoamChanged;
	internal event Action<BenchmarkLighting> LightingChanged;
	internal event Action<float, float, float> PlaytestLightingChanged;
	internal event Action<float> DarknessChanged;
	internal event Action<bool> DarknessDetectionChanged;
	internal int InitialDarkness { get; init; }
	internal bool InitialDarknessDetection { get; init; }
	private HSlider darknessSlider;

	internal void SetDarkness(float percent) => darknessSlider.Value = percent;
	internal event Action<float> ShadowDistanceChanged;
	private readonly SpinBox shadowDistance = new() { MinValue = 100, MaxValue = 6000, Step = 50, Value = 1800 };
	internal float ShadowDistance => (float)shadowDistance.Value;
	public event Action<bool> GroundShadowsChanged;
	public event Action<bool> PlacementGridChanged;
	public event Action<long> PaintToolSelected;
	internal event Action<AuthoredUnit> BrushSelected;
	internal bool IncludeDeploymentAircraft { get; set; }
	private readonly CheckButton placementGridToggle = new()
	{
		Text = "Show placement grid", ButtonPressed = true
	};
	public bool ShowPlacementGrid => placementGridToggle.ButtonPressed;
	private readonly CheckButton groundShadows = new() { Text = "Ground shadows", ButtonPressed = true };
	public bool GroundShadows => groundShadows.ButtonPressed;
	public RuntimeUnitCatalog Catalog { private get; set; }
	internal float InitialSplatLifetime { get; init; } = 10f;
	internal float InitialSplatFade { get; init; } = 2f;
	internal event Action<float, float> SplatTimingChanged;
	public readonly CheckButton DeathEffects = new() { Text = "Death effects", ButtonPressed = true };
	internal readonly CheckButton ProjectileDamageNumbers = new()
	{
		Text = "Projectile Damage Numbers", ButtonPressed = true,
		TooltipText = "Show actual projectile health damage only at maximum orthographic zoom-in.",
		FocusMode = Control.FocusModeEnum.None
	};
	public readonly HSlider PaintSpread = new() { MinValue = 0, MaxValue = 3, Step = 0.1, Value = 1, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
	private readonly CheckButton smoothMotion = new() { Text = "Smooth soldier motion", ButtonPressed = true };
	private readonly HSlider cameraRotation = new() { MinValue = 0, MaxValue = 360, Step = 1, Value = 45,
		SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
	private readonly Label cameraRotationValue = new() { Text = "45° (original diagonal)" };
	public bool SmoothMotion { get => smoothMotion.ButtonPressed; internal set => smoothMotion.ButtonPressed = value; }
	internal BattlefieldWeather Weather { get; init; }
	internal System.Func<WorldPaint> GetPaint { get; init; }

	private readonly OptionButton separationChoice = new();
	private readonly OptionButton separationBackend = new();
	private readonly OptionButton separationWorkers = new();
	private readonly Label separationBackendStatus = new() { Text = "Applies on the next eligible simulation tick.", AutowrapMode = TextServer.AutowrapMode.WordSmart };
	private OptionButton clashSeparationBackend, clashSeparationWorkers;
	private Label clashSeparationStatus;
	private CheckButton clashWalkerPassOver;
	internal bool InitialWalkerPassOver { get; init; }
	internal bool RequestedWalkerPassOver => clashWalkerPassOver?.ButtonPressed == true;
	internal SeparationBackend InitialSeparationBackend { get; init; }
	internal int InitialSeparationWorkers { get; init; }
	internal SeparationBackend RequestedSeparationBackend { get; private set; }
	internal int RequestedSeparationWorkers { get; private set; }
	internal bool UsesNormalPairs => Separation == SeparationMode.Normal || StrongEnemySeparation;
	internal static string BackendName(SeparationBackend backend) =>
		backend == SeparationBackend.ParallelA3 ? "SEP-A.3 — Multithreaded" : "Original — Single-threaded";
	internal static string WorkerName(int count) => count == 0 ? "Automatic" : count.ToString();

	internal void SetSeparationBackendStatus(string text)
	{
		if (separationBackendStatus.Text != text) separationBackendStatus.Text = text;
		if (clashSeparationStatus != null && clashSeparationStatus.Text != text) clashSeparationStatus.Text = text;
	}

	// Both debug surfaces edit the same requested settings; Select does not emit ItemSelected.
	private void UpdateSeparationWorkerControl()
	{
		bool disabled = !UsesNormalPairs || RequestedSeparationBackend != SeparationBackend.ParallelA3;
		separationWorkers.Disabled = disabled;
		if (clashSeparationBackend == null) return;
		clashSeparationBackend.Select(clashSeparationBackend.GetItemIndex((int)RequestedSeparationBackend));
		clashSeparationWorkers.Select(clashSeparationWorkers.GetItemIndex(RequestedSeparationWorkers));
		clashSeparationWorkers.Disabled = disabled;
	}

	// =========================================================
	internal void AddClashSeparationControls(VBoxContainer parent)
	{
		if (clashSeparationBackend != null) return;
		var section = Section(parent, "Physical Separation", false, out _);
		clashSeparationBackend = CopyChoice(separationBackend, "Separation backend");
		clashSeparationWorkers = CopyChoice(separationWorkers, "Workers");
		clashSeparationStatus = new Label
		{
			Text = separationBackendStatus.Text,
			AutowrapMode = TextServer.AutowrapMode.WordSmart
		};
		clashSeparationStatus.AddThemeFontSizeOverride("font_size", 12);
		section.AddChild(clashSeparationStatus);
		clashWalkerPassOver = new CheckButton
		{
			Text = "Walker pass-over",
			ButtonPressed = InitialWalkerPassOver,
			TooltipText = "Applies when the next battle starts. Requires Normal separation and an authored pass-over tier cap."
		};
		section.AddChild(clashWalkerPassOver);
		clashSeparationBackend.ItemSelected += index =>
		{
			RequestedSeparationBackend = (SeparationBackend)clashSeparationBackend.GetItemId((int)index);
			separationBackend.Select(separationBackend.GetItemIndex((int)RequestedSeparationBackend));
			UpdateSeparationWorkerControl();
		};
		clashSeparationWorkers.ItemSelected += index =>
		{
			RequestedSeparationWorkers = clashSeparationWorkers.GetItemId((int)index);
			separationWorkers.Select(separationWorkers.GetItemIndex(RequestedSeparationWorkers));
			UpdateSeparationWorkerControl();
		};
		UpdateSeparationWorkerControl();

		OptionButton CopyChoice(OptionButton source, string title)
		{
			var label = new Label { Text = title };
			label.AddThemeFontSizeOverride("font_size", 13);
			section.AddChild(label);
			var choice = new OptionButton
			{
				FocusMode = Control.FocusModeEnum.None, FitToLongestItem = false, ClipText = true,
				SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
			};
			for (int i = 0; i < source.ItemCount; i++)
				choice.AddItem(source.GetItemText(i), source.GetItemId(i));
			section.AddChild(choice);
			return choice;
		}
	}
	private readonly HSlider hardOverlap = new()
	{
		MaxValue = HardSeparation.MaxOverlapPercent, Step = 1, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
		TooltipText = "Overlap allowance for Hard separation, relative to the combined footprint radii."
	};
	internal float HardOverlap => (float)hardOverlap.Value * 0.01f;
	private readonly CheckButton alliedYield = new() { Text = "Allied archer yielding", ButtonPressed = true };
	private readonly CheckButton meleeSidestep = new() { Text = "Melee sidestep", ButtonPressed = true };
	private readonly CheckButton meleeHold = new() { Text = "Hold melee contact", ButtonPressed = true };
	private readonly CheckButton weightedSeparation = new() { Text = "Footprint-weighted separation", ButtonPressed = true };
	private readonly CheckButton rangedTargetVariety = new() { Text = "Ranged target variety", ButtonPressed = true };
	private readonly CheckButton slowPursuitRefresh = new() { Text = "Slower long-range retargeting", ButtonPressed = true };
	public bool SlowPursuitRefresh => slowPursuitRefresh.ButtonPressed;
	private readonly CheckButton delayFarMeleeRetarget = new() { Text = "Delay distant melee retargeting", ButtonPressed = true };
	private readonly CheckButton limitPursuitQueries = new() { Text = "Cap long-range searches (512/step)", ButtonPressed = true };
	public bool DelayFarMeleeRetarget => delayFarMeleeRetarget.ButtonPressed;
	public bool LimitPursuitQueries => limitPursuitQueries.ButtonPressed;
	private readonly CheckButton prunePursuitCells = new() { Text = "Prune pursuit cells", ButtonPressed = true };
	public bool PrunePursuitCells => prunePursuitCells.ButtonPressed;
	public bool RangedTargetVariety => rangedTargetVariety.ButtonPressed;
	public bool MeleeSidestep => meleeSidestep.ButtonPressed;
	public bool MeleeHold => meleeHold.ButtonPressed;
	public bool WeightedSeparation => weightedSeparation.ButtonPressed;
	public bool AlliedYield => alliedYield.ButtonPressed;
	public SeparationMode Separation { get; private set; } = SeparationMode.Normal;
	private readonly CheckButton enemySeparation = new() { Text = "Strong enemy separation" };
	internal bool StrongEnemySeparation => Separation != SeparationMode.Hard && enemySeparation.ButtonPressed;
	public RuntimeBuildingCatalog Buildings { get; set; }
	internal bool AutoBattlerPlaytest { get; set; }
	public event Action<int> DefenseSelected;
	private readonly OptionButton[] teamOrders = new OptionButton[Factions.Count];
	public GuardOrder OrderFor(int faction) => (GuardOrder)teamOrders[faction].GetSelectedId();

	internal void RestoreBattleSettings(DeploymentPainter.BattleSettings settings)
	{
		Seed.Value = settings.Seed;
		GuardRadius.Value = settings.GuardRadius;
		foreach (byte faction in Factions.DisplayOrder)
			teamOrders[faction].Select(teamOrders[faction].GetItemIndex((int)settings.Orders[faction]));
	}

	public readonly SpinBox GuardRadius = new() { MinValue = 1, MaxValue = 100, Step = 1, Value = 12 };
	public readonly OptionButton TerrainChoice = new();
	public readonly CheckButton TestWall = new() { Text = "Test wall in preset" };
	private UnitPlacementBar unitBar;
	private bool editingDeployment;
	private int paintTool;
	public readonly OptionButton SoldierPaintType = new();
	public readonly OptionButton SoldierBrushSizeChoice = new();
	public event Action<byte> FactionSelected;
	private VBoxContainer paintControls, paintSection;
	internal VBoxContainer DeploymentOrderControls { get; private set; }
	private Button paintHeader;
	public bool EditingDeployment
	{
		set
		{
			editingDeployment = value;
			paintSection.Visible = value;
			if (value) paintHeader.ButtonPressed = true;
			UpdatePlacementBar();
		}
	}
	public readonly OptionButton CountChoice = new(), ModeChoice = new(), LayoutChoice = new();
	public readonly SpinBox Seed = new() { MinValue = 0, MaxValue = 2147483647, Value = 12345, Step = 1 };
	public readonly SpinBox FireRate = new() { MinValue = 0.2, MaxValue = 20, Step = 0.2, Value = 1 };
	public readonly SpinBox RangedPercent = new() { MinValue = 0, MaxValue = 100, Step = 5, Value = 40 };
	public readonly Label Status = new();
	public readonly BenchmarkSummary Summary = new();
	public readonly Label CpuMetrics = DebugLabel(), ObstacleMetrics = DebugLabel(), EngineMetrics = DebugLabel();
	private readonly CheckButton profileMovement = new() { Text = "Profile movement" };
	public bool ProfileMovement => profileMovement.ButtonPressed;
	private readonly CheckButton profileObstacles = new() { Text = "Sample obstacle queries" };
	private readonly CheckButton reuseCorridors = new() { Text = "Reuse corridor checks", ButtonPressed = true };
	private readonly CheckButton reuseWaypoints = new() { Text = "Reuse route waypoints", ButtonPressed = true };
	public bool ReuseWaypoints => reuseWaypoints.ButtonPressed;
	public bool ReuseCorridors => reuseCorridors.ButtonPressed;
	public bool ProfileObstacles => profileObstacles.ButtonPressed;
	public readonly Button PauseButton = new() { Text = "Pause" };
	private PanelContainer left, overlay;
	private VBoxContainer right;
	private CheckButton performanceToggle;
	private readonly CheckButton shieldsEnabled = new() { Text = "Enable shields", ButtonPressed = true };
	internal event Action<bool> ShieldShellsChanged;
	internal CheckButton CircleMeshToggle { get; init; }
	internal event Action<bool> ShieldDomesChanged;
	private readonly CheckButton shieldDomes = new() { Text = "Show generator domes", ButtonPressed = true };
	internal bool ShowShieldDomes => shieldDomes.ButtonPressed;
	private readonly CheckButton shieldShells = new() { Text = "Show shield shells", ButtonPressed = true };
	internal bool ShowShieldShells => shieldShells.ButtonPressed;
	private readonly CheckButton shieldRadii = new() { Text = "Show generator radii" };
	internal bool ShowShieldRadii => shieldRadii.ButtonPressed;
	private readonly CheckBox elevationCombat = new() { Text = "Elevation combat modifiers", ButtonPressed = true };
	internal bool ElevationDamageEnabled { get => elevationCombat.ButtonPressed; set => elevationCombat.ButtonPressed = value; }
	internal event System.Action<bool> ElevationDamageChanged;
	internal bool ShieldsEnabled => shieldsEnabled.ButtonPressed;
	private readonly SpinBox shieldInterval = new() { MinValue = 0.1, MaxValue = 1, Step = 0.05, Value = ShieldSystem.DefaultInterval };
	internal float ShieldInterval => (float)shieldInterval.Value;
	private readonly CheckButton attackRangesToggle = new() { Text = "Attack ranges on hover" };
	public bool ShowAttackRanges => attackRangesToggle.ButtonPressed;
	private HSlider noTargetSearch, liveTargetSearch, blockedSight;
	internal float NoTargetSearchSeconds => (float)noTargetSearch.Value;
	internal float LiveTargetSearchSeconds => (float)liveTargetSearch.Value;
	internal float BlockedSightSeconds => (float)blockedSight.Value;
	private bool leftPanelVisible = true, rightPanelVisible = true;

	// =========================================================
	// F1 controls both sides; F2 affects the left side without touching the right HUD.
	private void UpdatePanelVisibility()
	{
		left.Visible = leftPanelVisible;
		UpdatePlacementBar();
		right.Visible = rightPanelVisible;
		overlay.Visible = rightPanelVisible && performanceToggle.ButtonPressed;
	}
	public static readonly int[] Counts = { 1000, 2000, 5000, 10000, 20000, 25000, 50000, 100000 };
	public int RequestedCount => Counts[CountChoice.Selected];
	// =========================================================
	public override void _Ready()
	{
		left = new PanelContainer
		{
			AnchorBottom = 1, OffsetLeft = 12, OffsetRight = 452, OffsetTop = 12, OffsetBottom = -12
		};
		AddChild(left);
		var shell = new VBoxContainer();
		left.AddChild(shell);
		var heading = new Label { Text = AutoBattlerPlaytest ? "AUTOBATTLER PLAYTEST" : "AUTO-BATTLE BENCHMARK" };
		heading.AddThemeFontSizeOverride("font_size", 17);
		heading.AddThemeColorOverride("font_color", new Color("#CCE8F6"));
		var titleRow = new HBoxContainer();
		heading.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		titleRow.AddChild(heading);
		if (!AutoBattlerPlaytest)
			titleRow.AddChild(UIButtonFactory.Create("Game Editor", () => MenuNavigation.Open(this, GameEditor.ScenePath)));
		shell.AddChild(titleRow);
		var scroll = new ScrollContainer
		{
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
			FollowFocus = true
		};
		shell.AddChild(scroll);
		var column = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		column.AddThemeConstantOverride("separation", 8);
		scroll.AddChild(column);

		var preset = Section(column, "Scenario preset", true, out var presetHeader);
		foreach (int count in Counts) CountChoice.AddItem(count.ToString("N0"));
		foreach (string mode in new[] { "A — Rendering only", "B — Movement", "C — Melee", "D — Ranged" }) ModeChoice.AddItem(mode);
		foreach (string layout in new[]
		{
			"Opposing lines", "Dense clusters", "Distributed battlefield",
			"Layered ranks — full roster", "Cavalry pincer — flanking wings",
			"Wedge assault vs shield wall", "Encirclement — defenders vs ring",
			"Three-way clash — Blue / Red / Green", "Mixed roster — all units"
		}) LayoutChoice.AddItem(layout);
		if (!AutoBattlerPlaytest)
		{
			CountChoice.Select(Array.IndexOf(Counts, 2000));
			LayoutChoice.Select((int)Deployment.MixedRoster);
			ModeChoice.Select((int)BenchmarkMode.Ranged);
		}
		Field(preset, "Total soldiers", CountChoice); Field(preset, "Mode", ModeChoice);
		Field(preset, "Layout", LayoutChoice); Field(preset, "Seed", Seed);
		preset.AddChild(Hint("Mixed roster favors lower tiers. Older layouts use the ranged percentage."));
		Field(preset, "Ranged %", RangedPercent);
		TerrainChoice.AddItem("Flat ground");
		TerrainChoice.AddItem("Test plateau");
		Field(preset, "Preset terrain", TerrainChoice);
		preset.AddChild(TestWall);
		SavedBattleChoice.AddItem("Generated battle");
		Field(preset, "Saved battle", SavedBattleChoice);
		AddButton(preset, "Spawn / Reset selected", () => SpawnRequested?.Invoke());
		if (AutoBattlerPlaytest)
		{
			presetHeader.Hide();
			((Control)preset.GetParent().GetParent()).Hide();
		}

		var cameraControls = Section(column, "Camera", true, out _);
		var freeRoam = new CheckButton { Text = "Perspective free roam" };
		cameraControls.AddChild(freeRoam);
		var orbitControls = new VBoxContainer();
		cameraControls.AddChild(orbitControls);
		cameraRotation.TooltipText = "0° = straight, 45° = original diagonal view";
		cameraRotationValue.Text = "45°";
		cameraRotationValue.CustomMinimumSize = new Vector2(46f, 0f);
		cameraRotationValue.HorizontalAlignment = HorizontalAlignment.Right;
		var rotationRow = Field(orbitControls, "Camera yaw", cameraRotation);
		rotationRow.AddChild(cameraRotationValue);
		cameraRotation.ValueChanged += degrees =>
		{
			cameraRotationValue.Text = $"{degrees:0}°";
			CameraRotationChanged?.Invoke((float)degrees);
		};
		var tilt = new HSlider { MinValue = 15, MaxValue = 85, Step = 0.1, Value = IsometricCamera.DefaultTilt,
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		var tiltValue = new Label { Text = $"{tilt.Value:0.#}°", CustomMinimumSize = new Vector2(46f, 0f),
			HorizontalAlignment = HorizontalAlignment.Right };
		Field(orbitControls, "Camera tilt", tilt).AddChild(tiltValue);
		tilt.ValueChanged += degrees =>
		{
			tiltValue.Text = $"{degrees:0.#}°";
			CameraTiltChanged?.Invoke((float)degrees);
		};
		AddButton(orbitControls, "Reset yaw and tilt", () =>
		{
			cameraRotation.Value = 45;
			tilt.Value = IsometricCamera.DefaultTilt;
		});
		var flyHelp = new Label { Text = "Arrows / WASD to fly · Hold right-click to look\nE / Q to rise or descend · Shift to speed up",
			AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
		cameraControls.AddChild(flyHelp);
		freeRoam.Toggled += enabled =>
		{
			orbitControls.Visible = !enabled;
			flyHelp.Visible = enabled;
			CameraFreeRoamChanged?.Invoke(enabled);
		};

		var combat = Section(column, "Live combat", false, out _);
		FireRate.TooltipText = "Live multiplier applied to ranged attacks";
		Field(combat, "Fire-rate ×", FireRate);
		combat.AddChild(elevationCombat);
		elevationCombat.Toggled += enabled => ElevationDamageChanged?.Invoke(enabled);
		combat.AddChild(rangedTargetVariety);
		combat.AddChild(slowPursuitRefresh);
		combat.AddChild(prunePursuitCells);
		combat.AddChild(delayFarMeleeRetarget);
		combat.AddChild(limitPursuitQueries);
		var search = Section(combat, "Target search and cover", false, out _);
		noTargetSearch = LabeledSlider(search, "Search without target", .6, .3, .1, " s", min: .1);
		liveTargetSearch = LabeledSlider(search, "Search with target", .6, .5, .1, " s", min: .1);
		blockedSight = LabeledSlider(search, "Blocked sight (0 = Off)", .3, .2, .1, " s");
		AddButton(search, "Use baseline", () =>
		{
			noTargetSearch.Value = liveTargetSearch.Value = .2;
			blockedSight.Value = 0;
		});
		var shields = Section(column, "Shields", false, out _);
		shields.AddChild(shieldsEnabled);
		shields.AddChild(shieldRadii);
		shields.AddChild(shieldDomes);
		shields.AddChild(shieldShells);
		shieldDomes.Toggled += _ => ShieldDomesChanged?.Invoke(ShowShieldDomes && ShieldsEnabled);
		shieldsEnabled.Toggled += _ => ShieldDomesChanged?.Invoke(ShowShieldDomes && ShieldsEnabled);
		shieldShells.Toggled += enabled => ShieldShellsChanged?.Invoke(enabled);
		Field(shields, "Coverage refresh (s)", shieldInterval);

		AddButton(column, AutoBattlerPlaytest ? "Edit Blue deployment" : "Edit painted deployment", () => PaintRequested?.Invoke());
		paintSection = new VBoxContainer { Visible = false };
		column.AddChild(paintSection);
		paintControls = Section(paintSection, "Paint tools", true, out paintHeader);
		// Single-click radio selection keeps all three tools visible without opening a dropdown.
		var toolRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		toolRow.AddThemeConstantOverride("separation", 8);
		toolRow.AddChild(new Label
		{
			Text = "Paint tool", VerticalAlignment = VerticalAlignment.Center,
			CustomMinimumSize = new Vector2(86f, 0f)
		});
		var toolOptions = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		toolOptions.AddThemeConstantOverride("separation", 8);
		toolRow.AddChild(toolOptions);
		paintControls.AddChild(toolRow);
		var toolGroup = new ButtonGroup();
		var toolButtons = new CheckBox[3];
		string[] toolNames = { "Soldiers", "Obstacles", "Defenses" };
		for (int i = 0; i < toolButtons.Length; i++)
		{
			var button = new CheckBox
			{
				Text = toolNames[i], ButtonGroup = toolGroup, ButtonPressed = i == 0
			};
			toolOptions.AddChild(button);
			toolButtons[i] = button;
		}
		placementGridToggle.Toggled += enabled => PlacementGridChanged?.Invoke(enabled);
		paintControls.AddChild(placementGridToggle);
		var soldierControls = new VBoxContainer { CustomMinimumSize = new Vector2(244, 0) };
		SoldierPaintType.AddItem("Brush");
		SoldierPaintType.AddItem("Filled rectangle");
		SoldierPaintType.Select(0);
		if (AutoBattlerPlaytest) DeploymentOrderControls = soldierControls;
		else Field(soldierControls, "Brush type", SoldierPaintType);
		foreach (int size in new[] { 1, 3, 5, 10 })
			SoldierBrushSizeChoice.AddItem($"{size}×{size}", size);
		SoldierBrushSizeChoice.Select(1); // Preserve the current 3×3 default.
		var brushSizeRow = Field(soldierControls, "Brush size", SoldierBrushSizeChoice);
		SoldierPaintType.ItemSelected += index => brushSizeRow.Visible = index == 0;
		var density = new HBoxContainer();
		var spreadLabel = new Label { Text = "1.0×" };
		density.AddChild(PaintSpread);
		density.AddChild(spreadLabel);
		PaintSpread.ValueChanged += value => spreadLabel.Text = value == 0 ? "Touching" : $"{value:F1}×";
		PaintSpread.TooltipText = "Spacing relative to the default. The unit footprint sets the minimum.";
		Field(soldierControls, "Density", density);
		var wallHelp = new Label { Text = "Drag left to draw rectangle\nDrag right to erase area", Visible = false };
		paintControls.AddChild(wallHelp);
		var defenseControls = new VBoxContainer { Visible = false };
		paintControls.AddChild(defenseControls);
		defenseControls.AddChild(new Label { Text = "Left click to place • right click to remove" });
		for (int i = 0; i < toolButtons.Length; i++)
		{
			int tool = i;
			toolButtons[i].Toggled += selected =>
			{
				if (!selected) return;
				paintTool = tool;
				soldierControls.Visible = tool == 0;
				UpdatePlacementBar();
				wallHelp.Visible = tool == 1;
				defenseControls.Visible = tool == 2;
				PaintToolSelected?.Invoke(tool);
			};
		}
		var orders = Section(paintControls, "Battle orders", true, out var orderHeader);
		foreach (byte faction in Factions.DisplayOrder)
		{
			var choice = new OptionButton();
			choice.AddItem("Auto Attack", (int)GuardOrder.AutoAttack);
			choice.AddItem("Hold Ground", (int)GuardOrder.Hold);
			choice.AddItem("Hold Ground – Return to Position", (int)GuardOrder.Return);
			choice.AddItem("Hold Ground – Auto Attack", (int)GuardOrder.Counterattack);
			choice.Select(0);
			teamOrders[faction] = choice;
			Field(orders, Factions.Name(faction), choice);
		}
		Field(orders, "Melee guard radius", GuardRadius);
		AddButton(paintControls, "Start painted battle", () => BattleRequested?.Invoke());
		if (AutoBattlerPlaytest)
		{
			toolRow.Hide();
			orderHeader.Hide();
			((Control)orders.GetParent().GetParent()).Hide();
		}
		else
		{
			Field(paintControls, "Preset name", PresetName);
			AddButton(paintControls, "Save as preset", () => SavePresetRequested?.Invoke());
			AddButton(paintControls, "Save deployment", () => SaveRequested?.Invoke());
			AddButton(paintControls, "Load deployment", () => LoadRequested?.Invoke());
		}
		var renderingControls = Section(column, "Rendering", false, out _);
		AddForestRenderingControls(renderingControls, () => GetPaint?.Invoke()?.Forest);
		AddSceneryRenderingControls(renderingControls, GetPaint);
		AddUnitLodControls(renderingControls);
		AddStructureLodControls(renderingControls);
		AddStrategicViewControls(renderingControls);
		if (CircleMeshToggle != null) renderingControls.AddChild(CircleMeshToggle);
		if (Weather != null) BattlefieldWeatherControls.AddPresets(renderingControls, Weather);
		var lightingControls = Section(renderingControls, "Lighting", true, out _);
		darknessSlider = LabeledSlider(lightingControls, "Darkness", 100, InitialDarkness, 1, "%");
		darknessSlider.FocusMode = Control.FocusModeEnum.None;
		darknessSlider.Scrollable = false;
		darknessSlider.ValueChanged += value => DarknessChanged?.Invoke((float)value);
		var nightDetection = new CheckButton { Text = "Darkness Affects Detection", ButtonPressed = InitialDarknessDetection };
		lightingControls.AddChild(nightDetection);
		nightDetection.Toggled += enabled => DarknessDetectionChanged?.Invoke(enabled);
		if (AutoBattlerPlaytest)
		{
			var lighting = lightingControls;
			var sun = LabeledSlider(lighting, "Sun strength", 400, BattlefieldLighting.DefaultSunPercent, 1, "%");
			var fill = LabeledSlider(lighting, "Ambient fill", 200, BattlefieldLighting.DefaultFillPercent, 1, "%");
			var direction = LabeledSlider(lighting, "Sun direction", 360, 0, 1, "°");
			void ApplyLighting(double _) => PlaytestLightingChanged?.Invoke(
				(float)sun.Value / 100f, (float)fill.Value / 100f, (float)direction.Value);
			sun.ValueChanged += ApplyLighting;
			fill.ValueChanged += ApplyLighting;
			direction.ValueChanged += ApplyLighting;
			AddButton(lighting, "Reset lighting", () =>
			{
				sun.Value = BattlefieldLighting.DefaultSunPercent;
				fill.Value = BattlefieldLighting.DefaultFillPercent;
				direction.Value = 0;
				darknessSlider.Value = InitialDarkness;
			});
		}
		if (!AutoBattlerPlaytest)
		{
			var lighting = new OptionButton();
			lighting.AddItem("Current");
			lighting.AddItem("Lit");
			lighting.AddItem("Lit + real shadows");
			lighting.Select(0);
			Field(lightingControls, "Battlefield lighting", lighting);
			var distanceRow = Field(lightingControls, "Shadow distance", shadowDistance);
			distanceRow.Visible = false;
			lighting.ItemSelected += index =>
			{
				bool real = index == (long)BenchmarkLighting.RealShadows;
				groundShadows.Disabled = real;
				distanceRow.Visible = real;
				LightingChanged?.Invoke((BenchmarkLighting)index);
			};
			shadowDistance.ValueChanged += value => ShadowDistanceChanged?.Invoke((float)value);
		}
		if (Weather != null)
		{
			BattlefieldWeatherControls.AddFog(Section(renderingControls, "Fog and haze", false, out _), Weather);
			BattlefieldWeatherControls.AddClouds(Section(renderingControls, "Clouds", false, out _), Weather);
			BattlefieldWeatherControls.AddRain(Section(renderingControls, "Rain & Weather", false, out _), Weather);
			BattlefieldWeatherControls.AddLightning(Section(renderingControls, "Lightning & Storms", false, out _), Weather);
		}

		var display = Section(column, "Display and controls", false, out _);
		display.AddChild(smoothMotion);
		var classification = new CheckButton { Text = "Damage classification system",
			ButtonPressed = DamageRules.DamageClassificationEnabled };
		display.AddChild(classification);
		classification.Toggled += enabled => DamageRules.DamageClassificationEnabled = enabled;
		display.AddChild(DeathEffects);
		var splatLifetime = LabeledSlider(display, "Splat lifetime", 60, InitialSplatLifetime, 0.1, " s", min: 1);
		var splatFade = LabeledSlider(display, "Splat fade duration", Math.Min(10, splatLifetime.Value),
			Math.Min(InitialSplatFade, splatLifetime.Value), 0.1, " s", min: 0.1);
		void UpdateSplatTiming() => SplatTimingChanged?.Invoke((float)splatLifetime.Value, (float)splatFade.Value);
		splatLifetime.ValueChanged += lifetime =>
		{
			splatFade.MaxValue = Math.Min(10, lifetime);
			UpdateSplatTiming();
		};
		splatFade.ValueChanged += _ => UpdateSplatTiming();
		groundShadows.Toggled += enabled => GroundShadowsChanged?.Invoke(enabled);
		display.AddChild(groundShadows);
		display.AddChild(attackRangesToggle);
		display.AddChild(Hint("Gold: attack arc at target size (Circle if none)\nGreen/red: in/out of melee geometry\nBlue: shockwave radius"));
		performanceToggle = new CheckButton { Text = "Performance details (F4)", ButtonPressed = true };
		performanceToggle.Toggled += _ => UpdatePanelVisibility();
		display.AddChild(performanceToggle);
		display.AddChild(Hint("WASD / arrows: pan  •  Wheel: zoom\nSpace: pause  •  F1: both panels  •  F2: left only\nF4: performance details  •  Shift+F4: copy performance details"));

		var actions = new HBoxContainer();
		shell.AddChild(actions);
		var clear = new Button { Text = AutoBattlerPlaytest ? "Clear test" : "Clear all", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		clear.Pressed += () => ClearRequested?.Invoke();
		actions.AddChild(clear);
		PauseButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		PauseButton.Pressed += () => PauseRequested?.Invoke();
		actions.AddChild(PauseButton);
		Status.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		shell.AddChild(Status);
		right = new VBoxContainer
		{
			AnchorLeft = 1, AnchorRight = 1, AnchorBottom = 1,
			OffsetLeft = -296, OffsetRight = -12, OffsetTop = 12, OffsetBottom = -12,
			MouseFilter = Control.MouseFilterEnum.Ignore
		};
		AddChild(right);
		right.AddChild(Summary);
		overlay = new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
		right.AddChild(overlay);
		var debugScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
		overlay.AddChild(debugScroll);
		var debug = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		debugScroll.AddChild(debug);
		if (BuildSimulationFrequencyControls != null)
			BuildSimulationFrequencyControls(Section(debug, "Simulation & Combat", true, out _, alignRight: true));
		var separation = Section(debug, "Live separation", false, out _, true);
		separationChoice.AddItem("Off", (int)SeparationMode.Off);
		separationChoice.AddItem("Normal", (int)SeparationMode.Normal);
		separationChoice.AddItem("Hard", (int)SeparationMode.Hard);
		separationChoice.Select(1);
		Field(separation, "Separation mode", separationChoice);
		separationBackend.AddItem(BackendName(SeparationBackend.Original), (int)SeparationBackend.Original);
		separationBackend.AddItem(BackendName(SeparationBackend.ParallelA3), (int)SeparationBackend.ParallelA3);
		RequestedSeparationBackend = InitialSeparationBackend == SeparationBackend.ParallelA3
			? SeparationBackend.ParallelA3 : SeparationBackend.Original;
		separationBackend.Select((int)RequestedSeparationBackend);
		separationBackend.ItemSelected += index =>
		{
			RequestedSeparationBackend = (SeparationBackend)separationBackend.GetItemId((int)index);
			UpdateSeparationWorkerControl();
		};
		Field(separation, "Separation backend", separationBackend);
		foreach (int count in new[] { 0, 1, 2, 4, 8 })
		{
			if (count == 8 && System.Environment.ProcessorCount < 8) continue;
			separationWorkers.AddItem(WorkerName(count), count);
		}
		int workerIndex = separationWorkers.GetItemIndex(SeparationSystem.NormalizeWorkers(InitialSeparationWorkers));
		separationWorkers.Select(workerIndex >= 0 ? workerIndex : 0);
		RequestedSeparationWorkers = separationWorkers.GetSelectedId();
		separationWorkers.ItemSelected += index =>
		{
			RequestedSeparationWorkers = separationWorkers.GetItemId((int)index);
			UpdateSeparationWorkerControl();
		};
		Field(separation, "Separation workers", separationWorkers);
		separation.AddChild(separationBackendStatus);
		enemySeparation.Toggled += _ => UpdateSeparationWorkerControl();
		UpdateSeparationWorkerControl();
		var overlapControls = new HBoxContainer();
		var overlapValue = new Label { Text = "0%", CustomMinimumSize = new Vector2(32f, 0f) };
		overlapControls.AddChild(hardOverlap);
		overlapControls.AddChild(overlapValue);
		var overlapRow = Field(separation, "Hard overlap", overlapControls);
		overlapRow.Hide();
		hardOverlap.ValueChanged += value => overlapValue.Text = $"{value:0}%";
		separationChoice.ItemSelected += index =>
		{
			Separation = (SeparationMode)separationChoice.GetItemId((int)index);
			overlapRow.Visible = Separation == SeparationMode.Hard;
			enemySeparation.Disabled = Separation == SeparationMode.Hard;
			UpdateSeparationWorkerControl();
		};
		separation.AddChild(enemySeparation);
		separation.AddChild(alliedYield);
		separation.AddChild(meleeSidestep);
		separation.AddChild(meleeHold);
		separation.AddChild(weightedSeparation);

		var cpuDebug = Section(debug, "CPU and separation", false, out _, true);
		cpuDebug.AddChild(profileMovement);
		cpuDebug.AddChild(CpuMetrics);
		var obstacleDebug = Section(debug, "Obstacles and terrain", false, out _, true);
		obstacleDebug.AddChild(profileObstacles);
		obstacleDebug.AddChild(reuseCorridors);
		obstacleDebug.AddChild(reuseWaypoints);
		obstacleDebug.AddChild(ObstacleMetrics);
		var rendering = Section(debug, "Rendering and memory", false, out _, true);
		rendering.AddChild(ProjectileDamageNumbers);
		rendering.AddChild(EngineMetrics);
		unitBar = new UnitPlacementBar { Visible = false };
		AddChild(unitBar);
		unitBar.Build(Catalog, Buildings, compact: AutoBattlerPlaytest, brushControls: soldierControls, includeAircraft: IncludeDeploymentAircraft);
		unitBar.UnitSelected += unit => BrushSelected?.Invoke(unit);
		unitBar.FactionSelected += faction => FactionSelected?.Invoke(faction);
		unitBar.DefenseSelected += type => DefenseSelected?.Invoke(type);

	}
	internal void MakeRoomForBattleClock(bool visible) => right.OffsetTop = visible ? 46 : 12;

	private void UpdatePlacementBar()
	{
		if (unitBar == null) return;
		unitBar.ShowDefenses(paintTool == 2);
		unitBar.Visible = leftPanelVisible && editingDeployment && paintTool != 1;
		left.OffsetBottom = right.OffsetBottom = unitBar.Visible ? -unitBar.BarHeight - 24 : -12;
	}

	private static HSlider LabeledSlider(VBoxContainer column, string title, double max, double initial, double step, string suffix, double min = 0)
	{
		var slider = new HSlider { MinValue = min, MaxValue = max, Step = step, Value = initial, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		var controls = new HBoxContainer();
		var value = new Label { Text = $"{initial:0.#}{suffix}", CustomMinimumSize = new Vector2(52f, 0f) };
		controls.AddChild(slider);
		controls.AddChild(value);
		slider.ValueChanged += amount => value.Text = $"{amount:0.#}{suffix}";
		Field(column, title, controls);
		return slider;
	}

	private static Label DebugLabel()
	{
		var label = new Label { HorizontalAlignment = HorizontalAlignment.Right,
			AutowrapMode = TextServer.AutowrapMode.WordSmart };
		label.AddThemeFontSizeOverride("font_size", 14);
		return label;
	}

	// =========================================================
	// Shared horizontal label/value row: one line instead of two for every tweakable field.
	private static HBoxContainer Field(VBoxContainer column, string title, Control input)
	{
		var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		row.AddThemeConstantOverride("separation", 8);
		var label = new Label
		{
			Text = title,
			VerticalAlignment = VerticalAlignment.Center,
			ClipText = true,
			TooltipText = title,
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
			SizeFlagsStretchRatio = 1f
		};
		label.AddThemeFontSizeOverride("font_size", 13);
		label.AddThemeColorOverride("font_color", new Color("#C7D2E0"));
		row.AddChild(label);
		input.CustomMinimumSize = new Vector2(Mathf.Max(input.CustomMinimumSize.X, 166f), input.CustomMinimumSize.Y);
		input.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		input.SizeFlagsStretchRatio = 1.2f;
		if (input is OptionButton choice)
		{
			// Long layout/order names should not force the complete panel to grow.
			choice.FitToLongestItem = false;
			choice.ClipText = true;
		}
		row.AddChild(input);
		column.AddChild(row);
		return row;
	}

	// =========================================================
	private static Label Hint(string text)
	{
		var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
		label.AddThemeColorOverride("font_color", new Color("#91A5B8"));
		label.AddThemeFontSizeOverride("font_size", 12);
		return label;
	}

	// =========================================================
	// Left sections have colored headers and an inset body; right diagnostics stay unchanged.
	// =========================================================
	internal static void AddStrategicViewControls(VBoxContainer parent)
	{
		var section = Section(parent, "Strategic View", false, out _);
		var camera = new OptionButton { FocusMode = Control.FocusModeEnum.None };
		foreach (var name in new[] { "Automatic", "Force Angled", "Force Overhead" }) camera.AddItem(name);
		Field(section, "Camera", camera);
		camera.ItemSelected += index => StrategicViewSettings.Camera = (StrategicCameraMode)index;
		var representation = new OptionButton { FocusMode = Control.FocusModeEnum.None };
		foreach (var name in new[] { "Automatic", "Force 3D", "Force Strategic Icons" }) representation.AddItem(name);
		Field(section, "Representation", representation);
		representation.ItemSelected += index => StrategicViewSettings.Representation = (StrategicRepresentation)index;
		var start = LabeledSlider(section, "Tilt starts (% of map)", 200, StrategicViewSettings.Current.StartMapScale * 100f, 1, "%");
		var end = LabeledSlider(section, "Overhead (% of map)", 200, StrategicViewSettings.Current.EndMapScale * 100f, 1, "%");
		start.MinValue = end.MinValue = 10;
		start.ValueChanged += value => StrategicViewSettings.Current.StartMapScale = (float)value / 100f;
		end.ValueChanged += value => StrategicViewSettings.Current.EndMapScale = (float)value / 100f;
		var settings = StrategicViewSettings.Current;
		var enabled = new CheckButton { Text = "Enable strategic icons" };
		var adaptive = new CheckButton { Text = "Reduce icon size for dense armies" };
		section.AddChild(enabled);
		enabled.Toggled += value => settings.EnableStrategicIcons = value;
		section.AddChild(adaptive);
		adaptive.Toggled += value => settings.AdaptiveIconDensity = value;
		var scale = LabeledSlider(section, "Icon scale", 300, settings.GlobalScale * 100f, 5, "%", 25);
		var outline = LabeledSlider(section, "Icon outline", 4, settings.OutlinePixels, .1, " px");
		var minimum = LabeledSlider(section, "Minimum icon size", 64, settings.IconMinimum, 1, " px", 3);
		var maximum = LabeledSlider(section, "Maximum icon size", 64, settings.IconMaximum, 1, " px", 3);
		scale.ValueChanged += value => { settings.IconScale = (float)value / 100f; StrategicSymbols.RefreshStyle(); };
		outline.ValueChanged += value => { settings.IconOutlinePixels = (float)value; StrategicSymbols.RefreshStyle(); };
		minimum.ValueChanged += value =>
		{
			settings.MinimumIconPixels = (float)value;
			if (maximum.Value < value) maximum.Value = value;
			StrategicSymbols.RefreshStyle();
		};
		maximum.ValueChanged += value =>
		{
			settings.MaximumIconPixels = (float)value;
			if (minimum.Value > value) minimum.Value = value;
			StrategicSymbols.RefreshStyle();
		};
		void Refresh()
		{
			enabled.SetPressedNoSignal(settings.EnableStrategicIcons);
			adaptive.SetPressedNoSignal(settings.AdaptiveIconDensity);
			scale.SetValueNoSignal(settings.GlobalScale * 100f);
			outline.SetValueNoSignal(settings.OutlinePixels);
			minimum.SetValueNoSignal(settings.IconMinimum);
			maximum.SetValueNoSignal(settings.IconMaximum);
			camera.Select((int)StrategicViewSettings.Camera);
			representation.Select((int)StrategicViewSettings.Representation);
			start.SetValueNoSignal(StrategicViewSettings.Current.StartMapScale * 100f);
			end.SetValueNoSignal(StrategicViewSettings.Current.EndMapScale * 100f);
		}
		section.VisibilityChanged += () => { if (section.IsVisibleInTree()) Refresh(); };
		Refresh();
	}

	internal static void AddUnitLodControls(VBoxContainer parent)
	{
		var section = Section(parent, "Unit Mesh LOD", false, out _);
		AddUnitLodChoice(section, "Mesh tier", new[] { "Automatic", "Force LOD0", "Force LOD1", "Force LOD2" },
			() => UnitLodPolicy.MeshOverride, mode => UnitLodPolicy.MeshOverride = mode);
		var offscreen = new CheckButton
		{
			Text = "Reduce fully off-screen batches",
			TooltipText = "Automatic ground mesh LOD only. Batches outside the padded camera view use their lowest available mesh."
		};
		offscreen.SetPressedNoSignal(UnitLodPolicy.ReduceOffscreenBatches);
		offscreen.Toggled += enabled => UnitLodPolicy.ReduceOffscreenBatches = enabled;
		section.VisibilityChanged += () => offscreen.SetPressedNoSignal(UnitLodPolicy.ReduceOffscreenBatches);
		section.AddChild(offscreen);
		var effects = Section(parent, "Unit Effect LOD", false, out _);
		AddUnitLodChoice(effects, "Effect quality", new[] { "Automatic", "Force Full", "Force Reduced", "Force Minimal" },
			() => UnitEffectLod.Override, mode => UnitEffectLod.Override = mode);
	}

	internal static void AddStructureLodControls(VBoxContainer parent)
	{
		var section = Section(parent, "Structure LOD", false, out _);
		var settings = StructureLodSettings.Current;
		var buildings = Toggle("Adaptive building quality", settings.AdaptiveBuildings,
			enabled => settings.AdaptiveBuildings = enabled);
		var walls = Toggle("Adaptive wall quality", settings.AdaptiveWalls,
			enabled => settings.AdaptiveWalls = enabled);
		var names = new[] { "Automatic", "Force Full", "Force Reduced", "Force Minimal" };
		AddUnitLodChoice(section, "Building Mesh LOD", names, () => StructureLodSettings.Buildings,
			mode => StructureLodSettings.Buildings = mode, sciFi: true);
		AddUnitLodChoice(section, "Wall Visual LOD", names, () => StructureLodSettings.Walls,
			mode => StructureLodSettings.Walls = mode, sciFi: true);
		AddUnitLodChoice(section, "Structure Animation LOD", names, () => StructureLodSettings.Animation,
			mode => StructureLodSettings.Animation = mode, sciFi: true);
		section.VisibilityChanged += () =>
		{
			if (!section.IsVisibleInTree()) return;
			buildings.SetPressedNoSignal(settings.AdaptiveBuildings);
			walls.SetPressedNoSignal(settings.AdaptiveWalls);
		};

		CheckButton Toggle(string label, bool pressed, System.Action<bool> apply)
		{
			var toggle = new CheckButton { Text = label, ButtonPressed = pressed, FocusMode = Control.FocusModeEnum.None };
			SciFiUI.StyleButton(toggle, SciFiButtonStyle.Compact);
			section.AddChild(toggle);
			toggle.Toggled += enabled => apply(enabled);
			return toggle;
		}
	}

	private static void AddUnitLodChoice(VBoxContainer section, string label, string[] names,
		System.Func<UnitLodOverride> current, System.Action<UnitLodOverride> change, bool sciFi = false)
	{
		var choice = new OptionButton { FocusMode = Control.FocusModeEnum.None };
		foreach (var name in names) choice.AddItem(name);
		if (sciFi) SciFiUI.StyleButton(choice, SciFiButtonStyle.Compact);
		choice.Select((int)current());
		Field(section, label, choice);
		choice.ItemSelected += value => change((UnitLodOverride)value);
		section.VisibilityChanged += () =>
		{
			if (section.IsVisibleInTree()) choice.Select((int)current());
		};
	}

	internal static void AddSceneryRenderingControls(VBoxContainer parent, System.Func<WorldPaint> getPaint)
	{
		var rocks = Section(parent, "Rock Rendering", false, out _);
		var batching = new OptionButton { FocusMode = Control.FocusModeEnum.None };
		foreach (var mode in System.Enum.GetValues<ForestBatchStrategy>())
			batching.AddItem(ForestBatchSettings.Label(mode), (int)mode);
		batching.Select((int)RockBatchSettings.Strategy);
		batching.ItemSelected += index =>
		{
			RockBatchSettings.Strategy = (ForestBatchStrategy)batching.GetItemId((int)index);
			getPaint?.Invoke()?.SetRockBatchStrategy();
		};
		rocks.AddChild(batching);
		rocks.VisibilityChanged += () =>
		{
			if (rocks.IsVisibleInTree()) batching.Select((int)RockBatchSettings.Strategy);
		};

		var lod = Section(parent, "Scenery LOD", false, out _);
		var enabled = new CheckButton { Text = "Enable Adaptive Scenery LOD",
			ButtonPressed = SceneryLodSettings.Current.EnableAdaptiveSceneryLod };
		lod.AddChild(enabled);
		enabled.Toggled += value => SceneryLodSettings.Current.EnableAdaptiveSceneryLod = value;
		AddLodChoice("Tree LOD", () => SceneryLodSettings.Trees, mode => SceneryLodSettings.Trees = mode);
		AddLodChoice("Rock LOD", () => SceneryLodSettings.Rocks, mode => SceneryLodSettings.Rocks = mode);
		lod.VisibilityChanged += () =>
		{
			if (lod.IsVisibleInTree()) enabled.SetPressedNoSignal(SceneryLodSettings.Current.EnableAdaptiveSceneryLod);
		};

		void AddLodChoice(string label, System.Func<SceneryLodOverride> current, System.Action<SceneryLodOverride> change)
		{
			var choice = new OptionButton { FocusMode = Control.FocusModeEnum.None };
			foreach (string name in new[] { "Automatic", "Force Full 3D", "Force Simplified 3D", "Force Flat" })
				choice.AddItem(name);
			choice.Select((int)current());
			Field(lod, label, choice);
			choice.ItemSelected += index => change((SceneryLodOverride)index);
			lod.VisibilityChanged += () =>
			{
				if (lod.IsVisibleInTree()) choice.Select((int)current());
			};
		}
	}

	internal static void AddForestRenderingControls(VBoxContainer parent, System.Func<ForestCover> getForest)
	{
		var section = Section(parent, "Forest Rendering", false, out _);
		var strategy = new OptionButton { FocusMode = Control.FocusModeEnum.None };
		foreach (var mode in System.Enum.GetValues<ForestBatchStrategy>())
			strategy.AddItem(ForestBatchSettings.Label(mode), (int)mode);
		strategy.Select((int)ForestBatchSettings.Current);
		section.AddChild(strategy);
		var status = Hint("");
		section.AddChild(status);
		void Refresh()
		{
			strategy.Select((int)ForestBatchSettings.Current);
			status.Text = getForest?.Invoke()?.RenderStats.TrimEnd() ?? "No forest on this battlefield.";
		}
		section.VisibilityChanged += () =>
		{
			if (section.IsVisibleInTree()) Refresh();
		};
		strategy.ItemSelected += index =>
		{
			var mode = (ForestBatchStrategy)strategy.GetItemId((int)index);
			ForestBatchSettings.Current = mode;
			getForest?.Invoke()?.SetBatchStrategy(mode);
			Refresh();
		};
		Refresh();
	}

	internal static VBoxContainer Section(VBoxContainer parent, string title, bool open, out Button header, bool alignRight = false, bool compact = false)
	{
		var button = new Button
		{
			ToggleMode = true, ButtonPressed = open,
			Alignment = alignRight ? HorizontalAlignment.Right : HorizontalAlignment.Left
		};
		button.Text = (open ? "▾ " : "▸ ") + title;
		if (!alignRight)
		{
			button.AddThemeFontSizeOverride("font_size", compact ? 13 : 15);
			button.AddThemeColorOverride("font_color", new Color("#D5EDFC"));
			button.AddThemeStyleboxOverride("normal", SectionStyle(new Color("#24374B")));
			button.AddThemeStyleboxOverride("hover", SectionStyle(new Color("#304B62")));
			button.AddThemeStyleboxOverride("pressed", SectionStyle(new Color("#304B62")));
		}
		parent.AddChild(button);

		var body = new VBoxContainer();
		if (!alignRight)
		{
			var background = new PanelContainer { Visible = open };
			background.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color("#1C2735") });
			parent.AddChild(background);
			var inset = new MarginContainer();
			inset.AddThemeConstantOverride("margin_left", compact ? 4 : 10);
			inset.AddThemeConstantOverride("margin_right", compact ? 4 : 10);
			inset.AddThemeConstantOverride("margin_top", compact ? 4 : 8);
			inset.AddThemeConstantOverride("margin_bottom", compact ? 4 : 10);
			background.AddChild(inset);
			inset.AddChild(body);
			body.AddThemeConstantOverride("separation", compact ? 3 : 7);
			button.Toggled += expanded =>
			{
				background.Visible = expanded;
				button.Text = (expanded ? "▾ " : "▸ ") + title;
			};
		}
		else
		{
			body.Visible = open;
			parent.AddChild(body);
			button.Toggled += expanded =>
			{
				body.Visible = expanded;
				button.Text = (expanded ? "▾ " : "▸ ") + title;
			};
		}
		header = button;
		return body;
	}

	private static StyleBoxFlat SectionStyle(Color background) => new()
	{
		BgColor = background,
		BorderColor = new Color("#64A9CA"),
		BorderWidthLeft = 3,
		ContentMarginLeft = 10,
		ContentMarginRight = 8,
		ContentMarginTop = 6,
		ContentMarginBottom = 6
	};

	private static void AddButton(VBoxContainer column, string title, Action action)
	{
		var button = new Button { Text = title, CustomMinimumSize = new Vector2(0f, 30f) };
		button.AddThemeStyleboxOverride("normal", new StyleBoxFlat { BgColor = new Color("#29425A") });
		button.AddThemeStyleboxOverride("hover", new StyleBoxFlat { BgColor = new Color("#355873") });
		button.Pressed += action;
		column.AddChild(button);
	}
	// =========================================================
	public override void _UnhandledKeyInput(InputEvent input)
	{
		if (input is not InputEventKey key || !key.Pressed || key.Echo) return;
		if (key.PhysicalKeycode == Controls.ToggleSidePanels)
		{
			// F1 always hides both if either is visible; press again to show both.
			bool showBoth = !leftPanelVisible && !rightPanelVisible;
			leftPanelVisible = rightPanelVisible = showBoth;
			UpdatePanelVisibility();
			GetViewport().SetInputAsHandled();
		}
		else if (key.PhysicalKeycode == Controls.ToggleLeftPanel)
		{
			leftPanelVisible = !leftPanelVisible;
			UpdatePanelVisibility();
			GetViewport().SetInputAsHandled();
		}
		else if (key.PhysicalKeycode == Key.F4)
		{
			if (key.ShiftPressed) return; // The arena can copy reports even when this panel is disabled.
			performanceToggle.ButtonPressed = !performanceToggle.ButtonPressed;
			GetViewport().SetInputAsHandled();
		}
		if (key.PhysicalKeycode == Key.Space) PauseRequested?.Invoke();
	}
}
