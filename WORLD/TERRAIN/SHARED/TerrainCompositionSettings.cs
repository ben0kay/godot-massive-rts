// Persisted map-local terrain composition; all expensive masks are derived data.
using Godot;

namespace MassiveRts;

[GlobalClass]
public partial class TerrainCompositionSettings : Resource
{
    [Export] public int Seed { get; set; }
    [Export] public string Layer1Id { get; set; } = "";
    // Coverage, patch size, edge blending, opacity (all normalized 0–1).
    [Export] public Vector4 Layer1Parameters { get; set; } = new(.35f, .6f, .65f, 1f);
    [Export(PropertyHint.Range, "0,1,0.01")] public float Layer1OpacityVariation { get; set; } = .35f;
    [Export] public string Layer2Id { get; set; } = "";
    [Export] public Vector4 Layer2Parameters { get; set; } = new(.15f, .35f, .65f, 1f);
    [Export(PropertyHint.Range, "0,1,0.01")] public float Layer2OpacityVariation { get; set; } = .35f;

    internal TerrainComposition Snapshot() => new(Seed,
        TerrainLayerSettings.Create(Layer1Id, Layer1Parameters, Layer1OpacityVariation),
        TerrainLayerSettings.Create(Layer2Id, Layer2Parameters, Layer2OpacityVariation));

    internal static TerrainCompositionSettings From(TerrainComposition value) => new()
    {
        Seed = value.Seed,
        Layer1Id = value.Layer1.Id ?? "",
        Layer1Parameters = value.Layer1.Parameters,
        Layer1OpacityVariation = value.Layer1.OpacityVariation,
        Layer2Id = value.Layer2.Id ?? "",
        Layer2Parameters = value.Layer2.Parameters,
        Layer2OpacityVariation = value.Layer2.OpacityVariation
    };
}
