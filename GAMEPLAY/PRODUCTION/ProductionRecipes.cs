// Authored batch sizes, Carbon costs and production times keyed by stable soldier ID.
using Godot;

namespace MassiveRts;

public partial class ProductionRecipes : Resource
{
    [Export] public Godot.Collections.Dictionary<string, Vector3I> Batches { get; set; } = new();

    internal static ProductionRecipes LoadDefault() =>
        GD.Load<ProductionRecipes>("res://GAMEPLAY/PRODUCTION/FabricatorRecipes.tres");

    internal bool TryGetBatch(string unitId, out Vector3I value)
    {
        if (!Batches.TryGetValue(unitId, out value)) return false;
        if (value.X <= 0 || value.X > 256 || value.Y < 0 || value.Z <= 0)
            throw new System.InvalidOperationException($"Invalid production recipe for {unitId}.");
        return true;
    }

    internal BatchRecipe[] Compile(RuntimeUnitCatalog catalog)
    {
        var recipes = new BatchRecipe[catalog.Count];
        for (byte type = 0; type < recipes.Length; type++)
        {
            if (!TryGetBatch(catalog[type].Id, out Vector3I value)) continue;
            recipes[type] = new BatchRecipe(type, value.X, value.Y, value.Z);
        }
        return recipes;
    }
}

internal readonly record struct BatchRecipe(byte Type, int Size, int Cost, float Seconds);
