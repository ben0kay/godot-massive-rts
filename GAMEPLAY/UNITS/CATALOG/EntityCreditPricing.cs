// Validates authored per-entity prices and provides shared Credit quotes outside combat.
using Godot;

namespace MassiveRts;

internal static class EntityCreditPricing
{
    internal const int Maximum = 1_000_000;
    internal static bool IsConfigured(int price) => price > 0 && IsValid(price);
    internal static bool IsValid(int price) => price >= 0 && price <= Maximum;
    internal static long Cost(long quantity, int price) => checked(quantity * price);
    internal static UnitCatalog LoadUnits() => ResourceLoader.Load<UnitCatalog>(
        "res://GAMEPLAY/UNITS/CATALOG/DefaultUnitCatalog.tres", cacheMode: ResourceLoader.CacheMode.IgnoreDeep);
}
