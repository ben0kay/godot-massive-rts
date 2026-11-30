// Evaluates hit flash and grounded mesh pulses from simulation time.
using Godot;

namespace MassiveRts;

public sealed class HitFeedbackSystem
{
    private readonly float[] remaining, riseStart;
    private readonly int[] activeIds;
    private readonly bool[] meleeFlash;
    private const float AttackDuration = 0.16f;
    private const float CircleSwordDuration = 0.32f;
    private const float SquareAttackDuration = 0.40f;
    private const float HexagonAttackDuration = 0.58f;
    private const float TriangleFireDuration = 0.24f;
    private const float PentagonAttackDuration = 0.46f;
    private const float DiamondAttackDuration = 0.22f;
    private const float BreacherAttackDuration = 0.48f;
    private const float LongMarksmanFireDuration = 0.34f;
    private const float PikemanAttackDuration = 0.30f;
    private const float ObliteratorAttackDuration = 0.36f;
    private const float PrismFireDuration = 0.42f;
    internal bool ExtendObliteratorAttack { get; set; }
    internal bool ExtendPrismFire { get; set; }
    internal bool ExtendLongMarksmanFire { get; set; }
    internal bool ExtendPikemanAttack { get; set; }
    internal bool ExtendBreacherAttack { get; set; }
    internal bool ExtendDiamondAttack { get; set; }
    internal bool ExtendPentagonAttack { get; set; }
    internal bool ExtendTriangleFire { get; set; }
    private bool[] hexagonStomp;
    internal void EnableHexagonAttack(bool enabled) => hexagonStomp = enabled ? new bool[attackRemaining.Length] : null;
    internal bool IsHexagonStomp(int id) => hexagonStomp != null && attackRemaining[id] > 0f && hexagonStomp[id];
    internal bool ExtendCircleSword { get; set; }
    internal bool ExtendSquareAttack { get; set; }
    // Visual-only direction, selected once per eligible attack without consuming combat RNG.
    private bool[] reverseBodySwipe;
    private uint bodySwipeRandom = 0xA341316Cu;
    private readonly float[] attackRemaining;
    private readonly int[] attackingIds;
    private int attackingCount;
    private readonly float duration, flashDuration, pulseDuration, riseDuration, fallDuration, peakExpansion;
    private readonly float flashStrength, rangedAttackPulseMultiplier;
    private int activeCount;
    private bool hitRegistered;
    internal HeavyImpactFeedback HeavyImpact { get; }

    public HitFeedbackSystem(int capacity, HitFeedbackSettings settings)
    {
        if (settings.UseHeavyImpactReaction) HeavyImpact = new HeavyImpactFeedback(settings);
        flashDuration = Clamp(settings.WhiteFlashDuration, 0f, 2f, 0.12f);
        flashStrength = Clamp(settings.WhiteFlashStrength, 0f, 1f, 0.30f);
        rangedAttackPulseMultiplier = Clamp(settings.RangedAttackPulseMultiplier, 0f, 1f, 0.50f);
        pulseDuration = settings.PulseEnabled ? Clamp(settings.PulseDuration, 0.01f, 2f, 0.18f) : 0f;
        peakExpansion = Clamp(settings.PulseMaxScale, 1f, 1.25f, 1.03f) - 1f;
        riseDuration = pulseDuration * Clamp(settings.PulseRiseFraction, 0.01f, 0.99f, 0.20f);
        fallDuration = pulseDuration - riseDuration;
        duration = Mathf.Max(flashDuration, pulseDuration);
        remaining = new float[capacity];
        riseStart = new float[capacity];
        activeIds = new int[capacity];
        meleeFlash = new bool[capacity];
        attackRemaining = new float[capacity];
        attackingIds = new int[capacity];
    }

    public void OnHit(int id, bool melee)
    {
        if (duration <= 0f) return;
        bool active = remaining[id] > 0f;
        // Refresh from the current size, so repeated hits never dip or stack scale.
        riseStart[id] = active ? Expansion(id, duration - remaining[id]) : 0f;
        if (!active) activeIds[activeCount++] = id;
        remaining[id] = duration;
        meleeFlash[id] = melee;
        hitRegistered = true;
    }

    public bool OnAttack(UnitState units, int id, bool stomp = false)
    {
        if (attackRemaining[id] <= 0f) attackingIds[attackingCount++] = id;
        attackRemaining[id] = AttackDurationFor(units.Type[id], units.Catalog.IndependentPrimary(units.Type[id])?.RecoilSeconds ?? 0f);
        if (hexagonStomp != null && units.Type[id] == RuntimeUnitCatalog.Hexagon) hexagonStomp[id] = stomp;
        if ((ExtendCircleSword && units.Type[id] == RuntimeUnitCatalog.Circle) ||
            (ExtendSquareAttack && units.Type[id] == RuntimeUnitCatalog.Square))
        {
            reverseBodySwipe ??= new bool[attackRemaining.Length];
            // Independent xorshift stream: an approximately even choice for each actual attack.
            bodySwipeRandom ^= bodySwipeRandom << 13;
            bodySwipeRandom ^= bodySwipeRandom >> 17;
            bodySwipeRandom ^= bodySwipeRandom << 5;
            reverseBodySwipe[id] = (bodySwipeRandom & 1u) != 0u;
        }
        return units.Dirty[id] = true;
    }

    public bool Advance(UnitState units, float dt)
    {
        bool changed = hitRegistered;
        hitRegistered = false;
        for (int slot = activeCount - 1; slot >= 0; slot--)
        {
            int id = activeIds[slot];
            bool alive = units.Health[id] > 0f;
            float before = remaining[id];
            float after = alive ? Mathf.Max(0f, before - dt) : 0f;
            remaining[id] = after;
            if (after == 0f) activeIds[slot] = activeIds[--activeCount];
            if (!alive) continue;

            float previousAge = duration - before;
            if (after == 0f || (peakExpansion > 0f && previousAge < pulseDuration) ||
                (previousAge < flashDuration && duration - after >= flashDuration))
            {
                units.Dirty[id] = true;
                changed = true;
            }
        }
        for (int slot = attackingCount - 1; slot >= 0; slot--)
        {
            int id = attackingIds[slot];
            bool alive = units.Health[id] > 0f;
            attackRemaining[id] = alive ? Mathf.Max(0f, attackRemaining[id] - dt) : 0f;
            if (attackRemaining[id] == 0f) attackingIds[slot] = attackingIds[--attackingCount];
            if (alive) changed = units.Dirty[id] = true;
        }
        return (HeavyImpact?.Advance(units, dt) == true) || changed;
    }

    // Longer weapon motion is purely visual; the original attack pulse stays 0.16s.
    private float AttackDurationFor(byte type, float recoilSeconds = 0f) =>
        recoilSeconds > 0f ? Mathf.Max(.16f, recoilSeconds) :
        type == RuntimeUnitCatalog.SiegeRam ? 0.8f :
        type == RuntimeUnitCatalog.Tank ? 0.32f :
        ExtendCircleSword && type == RuntimeUnitCatalog.Circle ? CircleSwordDuration :
        ExtendSquareAttack && type == RuntimeUnitCatalog.Square ? SquareAttackDuration :
        ExtendTriangleFire && type == RuntimeUnitCatalog.Triangle ? TriangleFireDuration :
        ExtendPentagonAttack && type == RuntimeUnitCatalog.Pentagon ? PentagonAttackDuration :
        ExtendDiamondAttack && type == RuntimeUnitCatalog.Diamond ? DiamondAttackDuration :
        ExtendBreacherAttack && type == RuntimeUnitCatalog.Breacher ? BreacherAttackDuration :
        ExtendLongMarksmanFire && type == RuntimeUnitCatalog.LongTriangle ? LongMarksmanFireDuration :
        ExtendPikemanAttack && type == RuntimeUnitCatalog.Pikeman ? PikemanAttackDuration :
        ExtendObliteratorAttack && type == RuntimeUnitCatalog.Obliterator ? ObliteratorAttackDuration :
        ExtendPrismFire && type == RuntimeUnitCatalog.PrismLance ? PrismFireDuration :
        hexagonStomp != null && type == RuntimeUnitCatalog.Hexagon ? HexagonAttackDuration : AttackDuration;

    internal float AttackPhase(int id, byte type, float recoilSeconds = 0f) => attackRemaining[id] > 0f
        ? Mathf.Clamp(1f - attackRemaining[id] / AttackDurationFor(type, recoilSeconds), 0f, 1f) : -1f;

    // =========================================================
    // Wind up from rest, sweep 45 degrees across the target, then recover to the true facing.
    internal float BodySwipeYaw(int id, byte type)
    {
        float phase = AttackPhase(id, type);
        if (phase < 0f) return 0f;
        const float halfArc = 0.39269908f; // 22.5 degrees, 45-degree total sweep.
        const float windup = .18f, contact = .50f;
        float angle = phase < windup ? -halfArc * Smooth(phase / windup)
            : phase < contact ? Mathf.Lerp(-halfArc, halfArc, Smooth((phase - windup) / (contact - windup)))
            : halfArc * (1f - Smooth((phase - contact) / (1f - contact)));
        return reverseBodySwipe != null && reverseBodySwipe[id] ? -angle : angle;
    }

    public (float Flash, float Scale) Evaluate(int id, byte type = byte.MaxValue, bool pulseOnAttack = true, float recoilSeconds = 0f, float sizeTier = 1f,
        bool ranged = false)
    {
        float attackAge = (AttackDurationFor(type, recoilSeconds) - attackRemaining[id]) / AttackDuration;
        float attackPeak = 0.15f * (ranged ? rangedAttackPulseMultiplier : 1f);
        float attackScale = pulseOnAttack && attackRemaining[id] > 0f && attackAge >= 0f && attackAge < 1f ? attackPeak * (attackAge < 0.28f
            ? Smooth(attackAge / 0.28f) : Smooth((1f - attackAge) / 0.72f)) : 0f;
        if (remaining[id] <= 0f) return (0f, 1f + attackScale);
        float age = duration - remaining[id];
        float flash = age < flashDuration ? Mathf.Min(flashStrength, meleeFlash[id] ? 0.35f : 1f) : 0f;
        float tierWeight = Mathf.Clamp((4f - sizeTier) / 3f, 0f, 1f);
        return (flash, 1f + Mathf.Max(attackScale, Expansion(id, age) * tierWeight));
    }

    private float Expansion(int id, float age)
    {
        if (age >= pulseDuration || peakExpansion <= 0f) return 0f;
        if (age < riseDuration)
            return Mathf.Lerp(riseStart[id], peakExpansion, Smooth(age / riseDuration));
        return peakExpansion * Smooth((pulseDuration - age) / fallDuration);
    }

    private static float Smooth(float t) => t * t * (3f - 2f * t);

    private static float Clamp(float value, float min, float max, float fallback) =>
        float.IsFinite(value) ? Mathf.Clamp(value, min, max) : fallback;
}
