// Shared health and footprint for any destructible building.
using Godot;

namespace MassiveRts;

internal class StructureHealth
{
    private readonly DamageResistances resistances;
    public readonly byte Faction;
    public readonly ObstacleRectangle Area;
    public readonly float MaxHealth;
    public float Health { get; private set; }
    internal int Kills { get; set; }
    internal SmokeVisual DamageSmoke { get; init; } = SmokeVisual.Legacy;
    internal bool IsTower { get; init; }
    public bool Destroyed => Health <= 0f;

    public StructureHealth(ObstacleRectangle area, byte faction, float health,
        DamageResistances resistances, bool inert = false)
    {
        Area = area;
        Faction = faction;
        this.resistances = resistances;
        MaxHealth = float.IsFinite(health) && health > 0f ? health : 1000f;
        // Inert slots preserve authored defense indices without exposing traps as attackable structures.
        Health = inert ? 0f : MaxHealth;
    }

    public void Damage(float amount, int damageType, float secondary = 0f, int secondaryType = 0)
    {
        if (Destroyed || !float.IsFinite(amount)) return;
        float resolved = resistances.Resolve(amount, damageType);
        if (secondary > 0f && float.IsFinite(secondary) && DamageRules.IsActive(DamageRules.Migrate(secondaryType)))
            resolved += resistances.Resolve(secondary, secondaryType);
        Health = Mathf.Max(0f, Health - resolved);
        if (Destroyed) OnDestroyed();
    }

    protected virtual void OnDestroyed() { }
}
