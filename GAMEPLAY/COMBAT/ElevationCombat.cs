// Shared outgoing damage adjustment for eligible ground attacks.
using Godot;

namespace MassiveRts;

internal readonly struct ElevationCombat
{
    internal const float UphillPenalty = 0.10f;
    internal const float DownhillBonus = 0.05f;
    internal const float DeadZone = 0.5f;
    internal const float FullHeight = 6f;
    internal static readonly ElevationCombat Default = new(UphillPenalty, DownhillBonus, DeadZone, FullHeight);

    private readonly float uphillPenalty, downhillBonus, deadZone, heightSpan;

    internal ElevationCombat(float uphill, float downhill, float minimum, float full)
    {
        uphillPenalty = float.IsFinite(uphill) ? Mathf.Clamp(uphill, 0f, 1f) : UphillPenalty;
        downhillBonus = float.IsFinite(downhill) ? Mathf.Clamp(downhill, 0f, 1f) : DownhillBonus;
        deadZone = float.IsFinite(minimum) ? Mathf.Max(0f, minimum) : DeadZone;
        heightSpan = Mathf.Max(0.001f, (float.IsFinite(full) ? full : FullHeight) - deadZone);
    }

    internal static float AgainstUnit(UnitState units, int attacker, int target)
    {
        var ground = units.Grounding;
        if (!units.ElevationDamageEnabled || ground?.Field.HasElevation != true) return 1f;
        return units.ElevationDamage.Multiplier(ground.HeightAt(units, target) - ground.HeightAt(units, attacker));
    }

    // The charge sweep has not yet committed the attacker's position.
    internal static float AtTrampleContact(UnitState units, Vector2 contact, int target)
    {
        var ground = units.Grounding;
        if (!units.ElevationDamageEnabled || ground?.Field.HasElevation != true) return 1f;
        return units.ElevationDamage.Multiplier(ground.HeightAt(units, target) - ground.Field.At(contact.X, contact.Y));
    }

    internal static float AgainstStructure(UnitState units, int attacker, StructureHealth target)
    {
        var ground = units.Grounding;
        if (!units.ElevationDamageEnabled || ground?.Field.HasElevation != true) return 1f;
        Vector2 center = (target.Area.Min + target.Area.Max) * 0.5f;
        return units.ElevationDamage.Multiplier(ground.Field.At(center.X, center.Y) - ground.HeightAt(units, attacker));
    }

    private float Multiplier(float difference)
    {
        float distance = Mathf.Abs(difference);
        if (distance <= deadZone) return 1f;
        float amount = Mathf.Min(1f, (distance - deadZone) / heightSpan);
        return difference > 0f ? 1f - amount * uphillPenalty : 1f + amount * downhillBonus;
    }
}
