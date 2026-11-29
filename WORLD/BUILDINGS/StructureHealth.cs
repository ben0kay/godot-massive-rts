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
    internal bool IsTower { get; init; }
    public bool Destroyed => Health <= 0f;

    public StructureHealth(ObstacleRectangle area, byte faction, float health,
        DamageResistances resistances)
    {
        Area = area;
        Faction = faction;
        this.resistances = resistances;
        Health = MaxHealth = float.IsFinite(health) && health > 0f ? health : 1000f;
    }

    public void Damage(float amount, int damageType)
    {
        if (Destroyed || !float.IsFinite(amount) || amount <= 0f) return;
        Health = Mathf.Max(0f, Health - resistances.Resolve(amount, damageType));
        if (Destroyed) OnDestroyed();
    }

    protected virtual void OnDestroyed() { }
}
