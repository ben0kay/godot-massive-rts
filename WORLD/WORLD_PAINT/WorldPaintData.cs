// Stores one level's painted terrain cells and their appearance.
using Godot;
using Cells = Godot.Collections.Array<Godot.Vector2I>;

namespace MassiveRts;

[Tool, GlobalClass]
public partial class WorldPaintData : Resource
{
    public enum WaterBankStyle { Industrial = 0, NaturalSandy = 1 }
    private WaterBankStyle bankStyle;
    private float naturalShoreWidth = 3f, naturalShoreBlend = .65f;
    private float rockHeight = 3f;
    private Color rockColor = new("#535861"), waterColor = new("#237d9b");

    private Color deepWaterColor = new("#104953"), shorelineColor = new("#506b63");
    private float shorelineWidth = 0.9f, bankHeight = 0.16f, rippleStrength = 0.045f, rippleSpeed = 0.45f;

    private Cells rockCells = new(), waterCells = new(), forestCells = new(), denseForestCells = new(), marshCells = new(), roadCells = new();

    [Export]
    public Cells RockCells
    {
        get => rockCells;
        set { rockCells = value ?? new Cells(); EmitChanged(); }
    }

    // Negative follows the snowy climate default for maps without an authored value.
    private float rockSnowCoverage = -1f;
    [Export(PropertyHint.Range, "-1,1,0.01")] public float RockSnowCoverage
    {
        get => rockSnowCoverage;
        set { rockSnowCoverage = value; EmitChanged(); }
    }

    private string defaultRockType = SceneryCatalog.RockOutcrop;
    [Export] public string DefaultRockType
    {
        get => defaultRockType;
        set { defaultRockType = string.IsNullOrEmpty(value) ? SceneryCatalog.RockOutcrop : value; EmitChanged(); }
    }

    private Godot.Collections.Dictionary<Vector2I, string> rockTypes = new();
    [Export] public Godot.Collections.Dictionary<Vector2I, string> RockTypes
    {
        get => rockTypes;
        set { rockTypes = value ?? new(); EmitChanged(); }
    }

    internal string RockTypeAt(Vector2I cell) => rockTypes.TryGetValue(cell, out var id) ? id : DefaultRockType;

    [Export]
    public Cells WaterCells
    {
        get => waterCells;
        set { waterCells = value ?? new Cells(); EmitChanged(); }
    }

    [Export]
    public Cells ForestCells
    {
        get => forestCells;
        set { forestCells = value ?? new Cells(); EmitChanged(); }
    }

    private string defaultForestFamily = SceneryCatalog.Pine;
    [Export] public string DefaultForestFamily
    {
        get => defaultForestFamily;
        set { defaultForestFamily = string.IsNullOrEmpty(value) ? SceneryCatalog.Pine : value; EmitChanged(); }
    }
    private Godot.Collections.Dictionary<Vector2I, string> forestFamilies = new();
    [Export] public Godot.Collections.Dictionary<Vector2I, string> ForestFamilies
    {
        get => forestFamilies;
        set { forestFamilies = value ?? new(); EmitChanged(); }
    }

    private Godot.Collections.Dictionary<Vector2I, string> generatedForestFamilies = new();
    [Export] public Godot.Collections.Dictionary<Vector2I, string> GeneratedForestFamilies
    {
        get => generatedForestFamilies;
        set { generatedForestFamilies = value ?? new(); EmitChanged(); }
    }

    // A present, empty array represents custom spacing with no trunks in this cell.
    // XY is the local XZ offset in world units; Z stores an exact 24-bit appearance seed.
    private Godot.Collections.Dictionary<Vector2I, Vector3[]> generatedForestTrees = new();
    [Export] public Godot.Collections.Dictionary<Vector2I, Vector3[]> GeneratedForestTrees
    {
        get => generatedForestTrees;
        set { generatedForestTrees = value ?? new(); EmitChanged(); }
    }

    internal bool TryGeneratedTrees(Vector2I cell, out Vector3[] placements)
    {
        placements = null;
        return !forestFamilies.ContainsKey(cell) && generatedForestTrees.TryGetValue(cell, out placements)
            && placements != null;
    }

    internal (string Family, bool Painted) ForestFamilyAt(Vector2I cell)
    {
        if (forestFamilies.TryGetValue(cell, out string manual))
            return (manual ?? defaultForestFamily, true);
        if (generatedForestFamilies.Count != 0 && generatedForestFamilies.TryGetValue(cell, out string generated) &&
            SceneryCatalog.Variant(generated) >= 0)
            return (generated, false);
        return (defaultForestFamily, false);
    }

    // Independent visual tree stamps; never included in forest coverage.
    private Godot.Collections.Dictionary<Vector2I, string> scatteredTreeCells = new();
    [Export] public Godot.Collections.Dictionary<Vector2I, string> ScatteredTreeCells
    {
        get => scatteredTreeCells;
        set { scatteredTreeCells = value ?? new(); EmitChanged(); }
    }

    private Godot.Collections.Dictionary<Vector2I, string> groundVegetationCells = new();
    [Export] public Godot.Collections.Dictionary<Vector2I, string> GroundVegetationCells
    {
        get => groundVegetationCells;
        set { groundVegetationCells = value ?? new(); EmitChanged(); }
    }

    private Godot.Collections.Dictionary<Vector2I, string> shrubCells = new(), smallStoneCells = new();
    [Export] public Godot.Collections.Dictionary<Vector2I, string> ShrubCells
    {
        get => shrubCells;
        set { shrubCells = value ?? new(); EmitChanged(); }
    }

    [Export] public Godot.Collections.Dictionary<Vector2I, string> SmallStoneCells
    {
        get => smallStoneCells;
        set { smallStoneCells = value ?? new(); EmitChanged(); }
    }

    private Godot.Collections.Dictionary<Vector2I, string> fallenWoodCells = new();
    [Export] public Godot.Collections.Dictionary<Vector2I, string> FallenWoodCells
    {
        get => fallenWoodCells;
        set { fallenWoodCells = value ?? new(); EmitChanged(); }
    }

    // Cell and stable catalogue ID reconstruct the cluster appearance after loading.
    private Godot.Collections.Dictionary<Vector2I, string> sceneryFieldCells = new();
    [Export] public Godot.Collections.Dictionary<Vector2I, string> SceneryFieldCells
    {
        get => sceneryFieldCells;
        set { sceneryFieldCells = value ?? new(); EmitChanged(); }
    }

    // Sparse overrides store density, height, edge falloff and variation for occupied cells.
    private Godot.Collections.Dictionary<Vector2I, Vector4> sceneryFieldAppearance = new();
    [Export] public Godot.Collections.Dictionary<Vector2I, Vector4> SceneryFieldAppearance
    {
        get => sceneryFieldAppearance;
        set { sceneryFieldAppearance = value ?? new(); EmitChanged(); }
    }

    // Brush/undo swaps one visual snapshot and rebuilds plant chunks directly.
    internal void SetSceneryFields(Godot.Collections.Dictionary<Vector2I, string> cells,
        Godot.Collections.Dictionary<Vector2I, Vector4> appearance)
    {
        sceneryFieldCells = cells;
        sceneryFieldAppearance = appearance;
    }

    internal int DecorativeCount => GroundVegetationCells.Count + ShrubCells.Count + SmallStoneCells.Count + FallenWoodCells.Count;

    internal Godot.Collections.Dictionary<Vector2I, string> DecorativeCells(DecorativeLayer layer) => layer switch
    {
        DecorativeLayer.Shrubs => ShrubCells,
        DecorativeLayer.SmallStones => SmallStoneCells,
        DecorativeLayer.FallenWood => FallenWoodCells,
        _ => GroundVegetationCells
    };

    internal void SetDecorativeCells(DecorativeLayer layer, Godot.Collections.Dictionary<Vector2I, string> cells)
    {
        switch (layer)
        {
            case DecorativeLayer.Shrubs: ShrubCells = cells; break;
            case DecorativeLayer.FallenWood: FallenWoodCells = cells; break;
            case DecorativeLayer.SmallStones: SmallStoneCells = cells; break;
            default: GroundVegetationCells = cells; break;
        }
    }

    private float oakAutumnCoverage = .5f, oakAutumnProgression = .5f, oakColourVariation = .65f;
    [Export(PropertyHint.Range, "0,1,0.01")] public float OakAutumnCoverage
    {
        get => oakAutumnCoverage;
        set { oakAutumnCoverage = value; EmitChanged(); }
    }

    [Export(PropertyHint.Range, "0,1,0.01")] public float OakAutumnProgression
    {
        get => oakAutumnProgression;
        set { oakAutumnProgression = value; EmitChanged(); }
    }

    [Export(PropertyHint.Range, "0,1,0.01")] public float OakColourVariation
    {
        get => oakColourVariation;
        set { oakColourVariation = value; EmitChanged(); }
    }

    [Export(PropertyHint.Range, "0,1,0.01")] public float DeadTreeFraction { get; set; }
    // Negative preserves climate-selected snow for existing maps.
    [Export(PropertyHint.Range, "-1,1,0.01")] public float SnowTreeFraction { get; set; } = -1f;

    [Export]
    public Cells DenseForestCells
    {
        get => denseForestCells;
        set { denseForestCells = value ?? new Cells(); EmitChanged(); }
    }

    [Export]
    public Cells MarshCells
    {
        get => marshCells;
        set { marshCells = value ?? new Cells(); EmitChanged(); }
    }

    [Export]
    public Cells RoadCells
    {
        get => roadCells;
        set { roadCells = value ?? new Cells(); EmitChanged(); }
    }

    [Export(PropertyHint.Range, "0,0.5,0.01")] public float RoadSpeedBonus { get; set; } = PaintedTerrainProfiles.DefaultRoadBonus;

    private Godot.Collections.Dictionary<Vector2I, int> undergrowthCells = new();

    [Export]
    public Godot.Collections.Dictionary<Vector2I, int> UndergrowthCells
    {
        get => undergrowthCells;
        set { undergrowthCells = value ?? new(); EmitChanged(); }
    }

    private Godot.Collections.Dictionary<Vector2I, int> rubbleCells = new();

    [Export]
    public Godot.Collections.Dictionary<Vector2I, int> RubbleCells
    {
        get => rubbleCells;
        set { rubbleCells = value ?? new(); EmitChanged(); }
    }

    [Export(PropertyHint.Range, "0.1,1,0.05")] public float HeavyRubbleSpeed { get; set; } = 0.75f;
    [Export(PropertyHint.Range, "0.35,1,0.05")] public float RuinWidthFraction { get; set; } = 0.9f;
    [Export(PropertyHint.Range, "0.5,8,0.1")] public float RuinHeight { get; set; } = 1.8f;

    [ExportGroup("Light Barricades")]
    [Export] public Cells BlueBarricadeCells { get; set; } = new();
    [Export] public Cells RedBarricadeCells { get; set; } = new();
    [Export] public float BarricadeHealth { get; set; } = 70f;
    [Export] public float BarricadeTraversalDamage { get; set; } = 7f;
    [Export] public float BarricadeLightSpeed { get; set; } = 0.25f;
    [Export] public float BarricadeCrushSpeed { get; set; } = 0.75f;
    [Export] public float BarricadeCrushTier { get; set; } = 2f;
    [Export] public float BarricadeHeight { get; set; } = 0.95f;

    [ExportGroup("Faction Walls")]
    [Export] public Cells BlueWallCells { get; set; } = new();
    [Export] public Cells RedWallCells { get; set; } = new();
    [Export(PropertyHint.Range, "0.5,80,0.5")] public float FactionWallHeight { get; set; } = 2.5f;

    private Cells industrialWallCells = new();
    private float industrialWallHeight = 2f;

    [Export] public Cells IndustrialWallCells
    {
        get => industrialWallCells;
        set => industrialWallCells = value ?? new();
    }

    [Export(PropertyHint.Range, "0.5,80,0.5")] public float IndustrialWallHeight
    {
        get => industrialWallHeight;
        set => industrialWallHeight = Mathf.Clamp(value, 0.5f, 80f);
    }

    private Godot.Collections.Array<Rect2I> bridges = new();

    [Export]
    public Godot.Collections.Array<Rect2I> Bridges
    {
        get => bridges;
        set { bridges = value ?? new(); EmitChanged(); }
    }

    [Export(PropertyHint.Range, "0.5,12,0.1")]
    public float RockHeight
    {
        get => rockHeight;
        set { rockHeight = Mathf.Clamp(value, 0.5f, 12f); EmitChanged(); }
    }

    [Export]
    public Color RockColor
    {
        get => rockColor;
        set { rockColor = value; EmitChanged(); }
    }

    private bool recessedNaturalLakes;
    private float lakeBasinDepth = 1.5f;

    [ExportGroup("Natural lake basins")]
    [Export] public bool RecessedNaturalLakes
    {
        get => recessedNaturalLakes;
        set { recessedNaturalLakes = value; EmitChanged(); }
    }

    [Export(PropertyHint.Range, "0.5,4,0.1,suffix:u")] public float LakeBasinDepth
    {
        get => lakeBasinDepth;
        set { lakeBasinDepth = float.IsFinite(value) ? Mathf.Clamp(value, 0.5f, 4f) : 1.5f; EmitChanged(); }
    }

    internal bool UsesNaturalLakeBasins => RecessedNaturalLakes && BankStyle == WaterBankStyle.NaturalSandy;

    [ExportGroup("Water appearance")]
    [Export] public WaterBankStyle BankStyle
    {
        get => bankStyle;
        set { bankStyle = value; EmitChanged(); }
    }

    [Export(PropertyHint.Range, "0,6,0.25,suffix:u")]
    public float NaturalShoreWidth
    {
        get => naturalShoreWidth;
        set { naturalShoreWidth = Mathf.Clamp(value, 0f, 6f); EmitChanged(); }
    }

    [Export(PropertyHint.Range, "0,1,0.01")]
    public float NaturalShoreBlend
    {
        get => naturalShoreBlend;
        set { naturalShoreBlend = Mathf.Clamp(value, 0f, 1f); EmitChanged(); }
    }

    [Export]
    public Color WaterColor
    {
        get => waterColor;
        set { waterColor = value; EmitChanged(); }
    }

    [Export]
    public Color DeepWaterColor
    {
        get => deepWaterColor;
        set { deepWaterColor = value; EmitChanged(); }
    }

    [Export]
    public Color ShorelineColor
    {
        get => shorelineColor;
        set { shorelineColor = value; EmitChanged(); }
    }

    [Export(PropertyHint.Range, "0.25,1.5,0.05,suffix:u")]
    public float ShorelineWidth
    {
        get => shorelineWidth;
        set { shorelineWidth = Mathf.Clamp(value, 0.25f, 1.5f); EmitChanged(); }
    }

    [Export(PropertyHint.Range, "0,0.45,0.01,suffix:u")]
    public float BankHeight
    {
        get => bankHeight;
        set { bankHeight = Mathf.Clamp(value, 0f, 0.45f); EmitChanged(); }
    }

    [Export(PropertyHint.Range, "0,0.15,0.005")]
    public float RippleStrength
    {
        get => rippleStrength;
        set { rippleStrength = Mathf.Clamp(value, 0f, 0.15f); EmitChanged(); }
    }

    [Export(PropertyHint.Range, "0,2,0.05")]
    public float RippleSpeed
    {
        get => rippleSpeed;
        set { rippleSpeed = Mathf.Clamp(value, 0f, 2f); EmitChanged(); }
    }
}
