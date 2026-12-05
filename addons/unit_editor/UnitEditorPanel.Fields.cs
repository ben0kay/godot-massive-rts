// Typed editor controls for authored stats, with live validation and ability-specific availability.
#if TOOLS
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

public partial class UnitEditorPanel
{
    private readonly HashSet<string> represented = new(StringComparer.Ordinal);
    private VBoxContainer card;
    // The shockwave's existing zero cadence is its disabled state. Retain the active value in the draft UI.
    private int lastShockwaveCadence = 5;
    private bool IsMelee => Unit.Style == AttackStyle.Melee;
    private bool HasCleave => IsMelee && Unit.CleaveEnabled;
    private bool HasShockwave => IsMelee && Unit.ShockwaveEveryAttacks > 0;
    private bool HasTrample => IsMelee && Unit.TrampleEnabled;

    private void BuildForm()
    {
        rebuildingForm = true;
        try { RebuildFields(); }
        finally { rebuildingForm = false; }
    }

    private void RebuildFields()
    {
        foreach (Node child in fields.GetChildren())
        {
            fields.RemoveChild(child);
            child.QueueFree();
        }
        checks.Clear();
        refreshFields.Clear();
        represented.Clear();
        if (draft == null) return;
        if (draft.Definition is BuildingDefinition)
        {
            BuildDefenseForm();
            return;
        }
        if (draft.Definition is ProjectileDefinition)
        {
            BuildProjectileForm();
            return;
        }
        lastShockwaveCadence = Unit.ShockwaveEveryAttacks > 0 ? Unit.ShockwaveEveryAttacks : 5;

        Section("Identity");
        represented.Add(nameof(Unit.Id));
        Row("Stable ID", new LineEdit { Text = Unit.Id, Editable = false }, "Used by deployment saves.");
        TextField(nameof(Unit.DisplayName), "Display name", Unit.DisplayName, value => Unit.DisplayName = value);
        TextField(nameof(Unit.Role), "Role", Unit.Role, value => Unit.Role = value);
        EnumField(nameof(Unit.Shape), "Shape", Unit.Shape, value => Unit.Shape = value);
        Section("Battle Rating");
        var rating = Number(nameof(Unit.BattleRating), "Battle rating", () => Unit.BattleRating,
            value => Unit.BattleRating = (int)value, 0, UnitDefinition.MaxBattleRating, 1, "",
            tooltip: "Saved strength per unit. Applying a recommendation updates this draft field.");
        BattleRatingControls.Add(card, Unit, rating);
        Number(nameof(Unit.CreditPrice), "Credit price per unit", () => Unit.CreditPrice,
            value => Unit.CreditPrice = (int)value, 0, EntityCreditPricing.Maximum, 1, " CR",
            tooltip: "Zero leaves the purchase price unconfigured.");

        Section("Appearance and size");
        Number(nameof(Unit.SizeTier), "Size tier", () => Unit.SizeTier, v => Unit.SizeTier = v, 1, 5, 0.5, "",
            tooltip: "Authored physical size class. Mesh and collision scaling are controlled by Size multiplier.", unbounded: true);
        Flag(nameof(Unit.LeavesTreadMarks), "Leaves tread marks", Unit.LeavesTreadMarks,
            value => Unit.LeavesTreadMarks = value, () => true);
        Flag(nameof(Unit.UseGroundAura), "Fake ground glow", Unit.UseGroundAura,
            value => Unit.UseGroundAura = value, () => true);
        Number(nameof(Unit.GroundAuraScale), "Glow radius × footprint", () => Unit.GroundAuraScale,
            value => Unit.GroundAuraScale = value, 0.5, 3, 0.05, "×", () => Unit.UseGroundAura);
        Number(nameof(Unit.GroundAuraOpacity), "Glow intensity", () => Unit.GroundAuraOpacity,
            value => Unit.GroundAuraOpacity = value, 0, 0.5, 0.01, "", () => Unit.UseGroundAura);
        Flag(nameof(Unit.EjectShellCasings), "Eject shell casings", Unit.EjectShellCasings,
            value => Unit.EjectShellCasings = value, () => true);
        Number(nameof(Unit.ShellCasingScale), "Casing size", () => Unit.ShellCasingScale,
            value => Unit.ShellCasingScale = value, 0.1, 3, 0.05, "×", () => Unit.EjectShellCasings);
        Number(nameof(Unit.Width), "Base width", () => Unit.Width, v => Unit.Width = v, 0.001, 100, 0.001, " u", unbounded: true);
        Number(nameof(Unit.Height), "Base height", () => Unit.Height, v => Unit.Height = v, 0.001, 100, 0.001, " u", unbounded: true);
        Number(nameof(Unit.SizeMultiplier), "Size multiplier", () => Unit.SizeMultiplier, v => Unit.SizeMultiplier = v, 0.5, 3, 0.05, "×");
        Number(nameof(Unit.FootprintRadius), "Diamond length input", () => Unit.FootprintRadius, v => Unit.FootprintRadius = v,
            0.001, 100, 0.001, " u", () => Unit.Shape == UnitShape.Diamond,
            "Legacy Diamond silhouette input. The collision radius is derived from the visible outline.", true);
        Number(nameof(Unit.ArtilleryBarrelLengthMultiplier), "Artillery barrel length", () => Unit.ArtilleryBarrelLengthMultiplier,
            v => Unit.ArtilleryBarrelLengthMultiplier = v, 0.5, 4, 0.1, "×", () => Unit.Shape == UnitShape.Chevron,
            "Scales the barrel's length from the rear mount. The projectile muzzle follows the tip and full-length clearance is retained.");
        Number(nameof(Unit.ArtilleryBarrelElevationDegrees), "Artillery barrel elevation", () => Unit.ArtilleryBarrelElevationDegrees,
            v => Unit.ArtilleryBarrelElevationDegrees = v, 0, 75, 1, "°", () => Unit.Shape == UnitShape.Chevron,
            "Fixed upward angle. The mesh and launch origin share the same raised tip.");

        Section("Death & Wreckage");
        Flag(nameof(Unit.LeavesVisualWreck), "Leaves cosmetic wreck", Unit.LeavesVisualWreck,
            value => Unit.LeavesVisualWreck = value, () => !Unit.LeavesNavigationWreck || Unit.SizeTier < 3f);
        Number(nameof(Unit.WreckBurialPercent), "Cosmetic burial", () => Unit.WreckBurialPercent,
            value => Unit.WreckBurialPercent = value, 0, 95, 1, "%", () => Unit.LeavesVisualWreck);
        Number(nameof(Unit.VisualWreckLifetime), "Cosmetic lifetime", () => Unit.VisualWreckLifetime,
            value => Unit.VisualWreckLifetime = value, 1, 120, 1, " s", () => Unit.LeavesVisualWreck);
        Flag(nameof(Unit.LeavesNavigationWreck), "Leaves blocking wreck", Unit.LeavesNavigationWreck,
            value => Unit.LeavesNavigationWreck = value, () => Unit.SizeTier >= 3f);
        Flag(nameof(Unit.BurningWreckEnabled), "Burning wreck", Unit.BurningWreckEnabled,
            v => Unit.BurningWreckEnabled = v, () => Unit.SizeTier >= 3f && Unit.LeavesNavigationWreck);
        Number(nameof(Unit.WreckFireDuration), "Wreck fire duration", () => Unit.WreckFireDuration,
            v => Unit.WreckFireDuration = v, 1, 120, 0.5, " s", () => Unit.BurningWreckEnabled);
        Number(nameof(Unit.WreckFireScale), "Wreck fire size", () => Unit.WreckFireScale,
            v => Unit.WreckFireScale = v, 0.15, 4, 0.05, "×", () => Unit.BurningWreckEnabled);
        Flag(nameof(Unit.WreckFireSmokeEnabled), "Wreck smoke", Unit.WreckFireSmokeEnabled,
            v => Unit.WreckFireSmokeEnabled = v, () => Unit.BurningWreckEnabled);
        Flag(nameof(Unit.WreckFireGlowEnabled), "Wreck glow", Unit.WreckFireGlowEnabled,
            v => Unit.WreckFireGlowEnabled = v, () => Unit.BurningWreckEnabled);

        Section("Movement");
        Number(nameof(Unit.Speed), "Base speed", () => Unit.Speed, v => Unit.Speed = v, 0.001, 100, 0.001, " u/s", unbounded: true);
        Number(nameof(Unit.TerrainTiltPercent), "Terrain tilt", () => Unit.TerrainTiltPercent,
            v => Unit.TerrainTiltPercent = v, 0, 100, 1, "%", tooltip: "Percentage of normal visual terrain tilt. Zero stays upright; no change to slope traversal.");
        Number(nameof(Unit.AccelerationSecondsOverride), "Acceleration override", () => Unit.AccelerationSecondsOverride,
            v => Unit.AccelerationSecondsOverride = v, 0, 5, 0.05, " s", tooltip: "Zero uses the shared acceleration setting.");

        Number(nameof(Unit.TurnDegreesPerSecond), "Turn rate", () => Unit.TurnDegreesPerSecond,
            v => Unit.TurnDegreesPerSecond = v, 0, 720, 1, "°/s", () => Unit.Shape != UnitShape.Circle,
            "Degrees per second while moving or aiming. Zero uses 300°/s. Circles skip turning.");

        Section("Defense");
        represented.Add(nameof(Unit.ArmourClass));
        Number(nameof(Unit.Health), "Health", () => Unit.Health, v => Unit.Health = v, 0.001, 1000, 0.001, " HP", unbounded: true);
        represented.Add(nameof(Unit.Armour));
        ResistanceFields(() => Unit.DamageResistancePercent, value => Unit.DamageResistancePercent = value);
        Number(nameof(Unit.ChargeResistance), "Charge resistance", () => Unit.ChargeResistance, v => Unit.ChargeResistance = v,
            0.01, 4, 0.01, "", tooltip: "Momentum consumed when this unit is struck by a charge.");

        Section("Targeting");
        EnumField(nameof(Unit.AllowedTargets), "Allowed targets", Unit.AllowedTargets, value => Unit.AllowedTargets = value);
        EnumField(nameof(Unit.PreferredTarget), "Preferred target", Unit.PreferredTarget, value => Unit.PreferredTarget = value);
        Number(nameof(Unit.StructureDetectionRange), "Structure detection", () => Unit.StructureDetectionRange,
            v => Unit.StructureDetectionRange = v, 0, 100, 0.1, " u", () => (Unit.AllowedTargets & TargetCategory.Structures) != 0);
        Number(nameof(Unit.Reach), "Base detection range", () => Unit.Reach, v => Unit.Reach = v, 0.001, 100, 0.001, " u",
            tooltip: "Used to find nearby enemies and plan charges. Unit size and battle settings affect the final detection distance.",
            unbounded: true, visible: () => IsMelee);

        Section("Primary attack");
        DamageTypeField(nameof(Unit.DamageType), Unit.DamageType, value => Unit.DamageType = value,
            true, Unit.Style == AttackStyle.Melee ? WeaponDamageType.Melee : WeaponDamageType.Energy);
        DamageExtrasPicker(nameof(Unit.DamageExtras), Unit.DamageExtras, value => Unit.DamageExtras = value);
        if (Unit.Id == RuntimeUnitCatalog.DreadnaughtId)
            DamageExtrasPicker(nameof(Unit.TurretDamageExtras), Unit.TurretDamageExtras, value => Unit.TurretDamageExtras = value,
                "Minigun damage and effects");
        if (Unit.Id == RuntimeUnitCatalog.InterceptorId)
            DamageExtrasPicker(nameof(Unit.InterceptorDamageExtras), Unit.InterceptorDamageExtras,
                value => Unit.InterceptorDamageExtras = value, "Interceptor missile damage and effects");
        Number(nameof(Unit.UnitDamagePercent), "Damage vs units", () => Unit.UnitDamagePercent,
            v => Unit.UnitDamagePercent = v, -1, 1000, 1, "%", tooltip: "−1 uses full base damage. Otherwise this is a percentage of base damage.");
        Number(nameof(Unit.StructureDamagePercent), "Damage vs structures", () => Unit.StructureDamagePercent,
            v => Unit.StructureDamagePercent = v, -1, 1000, 1, "%", tooltip: "−1 uses full base damage. Otherwise this is a percentage of base damage.");
        Number(nameof(Unit.MeleeLungeDistance), "Melee lunge", () => Unit.MeleeLungeDistance,
            v => Unit.MeleeLungeDistance = v, 0, 1, 0.01, " u", () => IsMelee);
        Flag(nameof(Unit.PulseOnAttack), "Pulse on attack", Unit.PulseOnAttack, value => Unit.PulseOnAttack = value, () => true);
        EnumField(nameof(Unit.Style), "Attack style", Unit.Style, value => Unit.Style = value);
        Number(nameof(Unit.Damage), "Damage", () => Unit.Damage, v => Unit.Damage = v, 0, 1000, 0.001, "", unbounded: true);
        checks.Add(() => Unit.AllowedTargets == TargetCategory.None || Unit.Damage > 0f
            ? null : "Combat units require positive base damage.");
        Number(nameof(Unit.Interval), "Attack interval", () => Unit.Interval, v => Unit.Interval = v, 0.001, 10, 0.001, " s", unbounded: true);
        Number(nameof(Unit.MagazineSize), "Magazine size", () => Unit.MagazineSize, v => Unit.MagazineSize = (int)v,
            0, 255, 1, "", tooltip: "Accepted shots before reloading. Zero disables the magazine.");
        Number(nameof(Unit.MagazineReloadSeconds), "Magazine reload", () => Unit.MagazineReloadSeconds,
            v => Unit.MagazineReloadSeconds = v, 0, 30, .01, " s",
            tooltip: "Time from the final shot to the next available shot. Zero disables the magazine.", unbounded: true);
        Number(nameof(Unit.Reach), "Firing range", () => Unit.Reach, v => Unit.Reach = v, 0.001, 100, 0.001, " u",
            tooltip: "Maximum distance from which this unit can fire.", unbounded: true, visible: () => !IsMelee);
        Number(nameof(Unit.MeleeFacingAngleDegrees), "Melee facing angle", () => Unit.MeleeFacingAngleDegrees, v => Unit.MeleeFacingAngleDegrees = v,
            1, 180, 1, "°", () => IsMelee && !HasCleave && Unit.Shape != UnitShape.Circle);

        represented.Add(nameof(Unit.CleaveEnabled));
        var hitPattern = new OptionButton();
        hitPattern.AddItem("Single target");
        hitPattern.AddItem("Area (cleave)");
        hitPattern.Select(Unit.CleaveEnabled ? 1 : 0);
        hitPattern.ItemSelected += index => { Unit.CleaveEnabled = index == 1; MarkEdited(); };
        var meleePatternRow = Row("Hit pattern", hitPattern);
        refreshFields.Add(() => meleePatternRow.Visible = IsMelee);

        Number(nameof(Unit.FirstHitMultiplier), "First hit per enemy", () => Unit.FirstHitMultiplier,
            v => Unit.FirstHitMultiplier = v, 1, 10, 0.05, "×", () => IsMelee && !HasCleave,
            "Applies once per enemy for each attacker. Set to 1 to disable.");

        var rangedPattern = new Label();
        var rangedPatternRow = Row("Hit pattern", rangedPattern);
        refreshFields.Add(() =>
        {
            rangedPatternRow.Visible = !IsMelee;
            rangedPattern.Text = Unit.Projectile?.ExplodesOnImpact == true ? "Area (blast)" : "Single target";
        });

        var primaryAttack = card;
        var cleaveFields = new VBoxContainer();
        primaryAttack.AddChild(cleaveFields);
        card = cleaveFields;
        refreshFields.Add(() => cleaveFields.Visible = HasCleave);
        Number(nameof(Unit.CleaveExtraReach), "Extra cleave reach", () => Unit.CleaveExtraReach,
            v => Unit.CleaveExtraReach = v, 0, UnitDefinition.MaxCleaveExtraReach, 0.05, " u", () => HasCleave,
            "World units added beyond normal melee contact for the main target and extra cleave hits.");
        Number(nameof(Unit.CleaveAngleDegrees), "Cleave angle", () => Unit.CleaveAngleDegrees, v => Unit.CleaveAngleDegrees = v, 1, 180, 1, "°", () => HasCleave);
        Number(nameof(Unit.CleaveMaxAdditionalTargets), "Extra targets", () => Unit.CleaveMaxAdditionalTargets,
            v => Unit.CleaveMaxAdditionalTargets = (int)v, 0, UnitDefinition.MaxCleaveAdditionalTargets, 1, "", () => HasCleave);
        Number(nameof(Unit.CleaveSecondaryFraction), "Extra damage", () => Unit.CleaveSecondaryFraction * 100f,
            v => Unit.CleaveSecondaryFraction = v / 100f, 0, 100, 0.1, "%", () => HasCleave);
        card = primaryAttack;

        // Shockwave is toggled through the existing cadence: 0 means off.
        AbilitySection("Shockwave", nameof(Unit.ShockwaveEveryAttacks), HasShockwave,
            enabled => Unit.ShockwaveEveryAttacks = enabled ? lastShockwaveCadence : 0,
            () => IsMelee, () => HasShockwave);
        var cadence = Number(nameof(Unit.ShockwaveEveryAttacks), "Every N attacks", () => Unit.ShockwaveEveryAttacks,
            v => { Unit.ShockwaveEveryAttacks = (int)v; if (v > 0) lastShockwaveCadence = (int)v; },
            0, 255, 1, "", tooltip: "Use Enabled to toggle the shockwave; 0 disables it.");
        refreshFields.Add(() => cadence.SetValueNoSignal(Unit.ShockwaveEveryAttacks));
        Number(nameof(Unit.ShockwaveBaseRadius), "Base radius", () => Unit.ShockwaveBaseRadius,
            v => Unit.ShockwaveBaseRadius = v, 0.1, 64, 0.1, " u", () => HasShockwave);
        Number(nameof(Unit.ShockwaveDamage), "Centre damage", () => Unit.ShockwaveDamage,
            v => { Unit.ShockwaveDamage = v; if (Unit.ShockwaveOuterDamage > v) Unit.ShockwaveOuterDamage = v; },
            0.001, 1000, 0.001, "", () => HasShockwave, unbounded: true);
        represented.Add(nameof(Unit.ShockwaveEdgeDamageFraction));
        var outer = Number(nameof(Unit.ShockwaveOuterDamage), "Outer damage", () => Unit.EffectiveShockwaveOuterDamage(Unit.ShockwaveDamage),
            v => Unit.ShockwaveOuterDamage = v, 0, float.IsFinite(Unit.ShockwaveDamage) ? Math.Max(0, Unit.ShockwaveDamage) : 0, 0.001, "", () => HasShockwave,
            "Damage at the outer radius. Older units can inherit the value from their stored falloff fraction.");
        refreshFields.Add(() =>
        {
            outer.SetBlockSignals(true);
            float centre = float.IsFinite(Unit.ShockwaveDamage) ? Mathf.Max(0f, Unit.ShockwaveDamage) : 0f;
            outer.MaxValue = centre;
            outer.SetValueNoSignal(Unit.EffectiveShockwaveOuterDamage(centre));
            outer.SetBlockSignals(false);
        });
        Flag(nameof(Unit.ShockwaveRespectsCover), "Blocked by cover", Unit.ShockwaveRespectsCover, v => Unit.ShockwaveRespectsCover = v, () => HasShockwave);

        AbilitySection("Trample", nameof(Unit.TrampleEnabled), Unit.TrampleEnabled,
            v => Unit.TrampleEnabled = v, () => IsMelee, () => HasTrample);
        Number(nameof(Unit.TrampleRunUp), "Run-up", () => Unit.TrampleRunUp, v => Unit.TrampleRunUp = v, 0.5, 10, 0.1, " u", () => HasTrample);
        Number(nameof(Unit.TrampleDistance), "Charge distance", () => Unit.TrampleDistance, v => Unit.TrampleDistance = v, 0.5, 12, 0.1, " u", () => HasTrample);
        Number(nameof(Unit.TrampleEfficiency), "Starting momentum", () => Unit.TrampleEfficiency, v => Unit.TrampleEfficiency = v, 0.1, 4, 0.05, "", () => HasTrample);
        Number(nameof(Unit.TrampleDamageMultiplier), "Damage multiplier", () => Unit.TrampleDamageMultiplier, v => Unit.TrampleDamageMultiplier = v, 0, 4, 0.05, "×", () => HasTrample);
        Number(nameof(Unit.TrampleMaxHits), "Maximum hits", () => Unit.TrampleMaxHits, v => Unit.TrampleMaxHits = (int)v, 1, 6, 1, "", () => HasTrample);

        var rangedSection = Section("Ranged");
        refreshFields.Add(() => rangedSection.Visible = !IsMelee);
        Number(nameof(Unit.MinimumFireRange), "Minimum range", () => Unit.MinimumFireRange,
            v => Unit.MinimumFireRange = v, 0, 100, 0.1, " u", () => !IsMelee,
            "Ranged attacks cannot fire closer than this distance.", unbounded: true);
        checks.Add(() => IsMelee || Unit.MinimumFireRange <= Unit.Reach
            ? null : "Minimum range cannot exceed maximum firing range.");
        represented.Add(nameof(Unit.Projectile));
        var picker = new EditorResourcePicker { BaseType = nameof(ProjectileDefinition), EditedResource = Unit.Projectile };
        Row("Projectile", picker, "Choose a projectile resource. Clear to use the default projectile.");
        picker.ResourceChanged += value =>
        {
            if (value != null && (value is not ProjectileDefinition || string.IsNullOrEmpty(value.ResourcePath) ||
                !FileAccess.FileExists(value.ResourcePath)))
            {
                picker.EditedResource = Unit.Projectile;
                status.Text = "Pick an existing projectile resource from disk.";
                return;
            }
            if (Unit.Projectile == value) return;
            Unit.Projectile = (ProjectileDefinition)value;
            MarkEdited();
        };
        picker.ResourceSelected += (value, _) =>
        {
            if (value != null) EditorInterface.Singleton.EditResource(value);
        };
        var editProjectile = new Button { Text = "Edit projectile settings" };
        card.AddChild(editProjectile);
        editProjectile.Pressed += () =>
        {
            string path = Unit.Projectile?.ResourcePath ?? ProjectileCatalog.BasicArrowPath;
            Callable.From(() => RequestSwitch(() => LoadEntity(path))).CallDeferred();
        };
        refreshFields.Add(() =>
        {
            picker.Editable = !IsMelee && !Unit.PrismBeamEnabled && !Unit.SustainedBeamEnabled;
            editProjectile.Disabled = IsMelee || Unit.PrismBeamEnabled || Unit.SustainedBeamEnabled || Unit.Projectile is not null &&
                !Unit.Projectile.ResourcePath.EndsWith(".tres", StringComparison.OrdinalIgnoreCase);
        });

        AbilitySection("Prism Beam", nameof(Unit.PrismBeamEnabled), Unit.PrismBeamEnabled,
            value => Unit.PrismBeamEnabled = value, () => !IsMelee && !Unit.SustainedBeamEnabled, () => !IsMelee && Unit.PrismBeamEnabled);
        Number(nameof(Unit.PrismChargeSeconds), "Charge duration", () => Unit.PrismChargeSeconds,
            value => Unit.PrismChargeSeconds = value, 0.05, 20, 0.05, " s", () => Unit.PrismBeamEnabled);
        Number(nameof(Unit.PrismBeamRadius), "Beam radius", () => Unit.PrismBeamRadius,
            value => Unit.PrismBeamRadius = value, 0.01, 2, 0.01, " u", () => Unit.PrismBeamEnabled);
        Number(nameof(Unit.PrismMaxHits), "Maximum targets", () => Unit.PrismMaxHits,
            value => Unit.PrismMaxHits = (int)value, 1, 64, 1, "", () => Unit.PrismBeamEnabled);
        Number(nameof(Unit.PrismFlashSeconds), "Beam flash duration", () => Unit.PrismFlashSeconds,
            value => Unit.PrismFlashSeconds = value, 0.02, 1, 0.01, " s", () => Unit.PrismBeamEnabled);

        AbilitySection("Sustained beam (Damage = DPS; Interval = recharge)", nameof(Unit.SustainedBeamEnabled),
            Unit.SustainedBeamEnabled, v => Unit.SustainedBeamEnabled = v,
            () => !IsMelee && !Unit.PrismBeamEnabled, () => !IsMelee && Unit.SustainedBeamEnabled);
        Number(nameof(Unit.SustainedBeamDuration), "Firing duration", () => Unit.SustainedBeamDuration,
            v => Unit.SustainedBeamDuration = v, .05, 30, .05, " s", () => Unit.SustainedBeamEnabled);
        Number(nameof(Unit.SustainedBeamChargeSeconds), "Charge", () => Unit.SustainedBeamChargeSeconds,
            v => Unit.SustainedBeamChargeSeconds = v, 0, 30, .05, " s", () => Unit.SustainedBeamEnabled);
        Number(nameof(Unit.SustainedBeamDamageTick), "Damage tick", () => Unit.SustainedBeamDamageTick,
            v => Unit.SustainedBeamDamageTick = v, .05, 1, .01, " s", () => Unit.SustainedBeamEnabled);
        Number(nameof(Unit.SustainedBeamRadius), "Damage radius", () => Unit.SustainedBeamRadius,
            v => Unit.SustainedBeamRadius = v, .01, 2, .01, " u", () => Unit.SustainedBeamEnabled);
        Flag(nameof(Unit.SustainedBeamPiercing), "Piercing", Unit.SustainedBeamPiercing,
            v => Unit.SustainedBeamPiercing = v, () => Unit.SustainedBeamEnabled);
        Number(nameof(Unit.SustainedBeamMaxHits), "Maximum targets", () => Unit.SustainedBeamMaxHits,
            v => Unit.SustainedBeamMaxHits = (int)v, 1, 64, 1, "", () => Unit.SustainedBeamEnabled && Unit.SustainedBeamPiercing);
        Flag(nameof(Unit.SustainedBeamTrackTarget), "Track target", Unit.SustainedBeamTrackTarget,
            v => Unit.SustainedBeamTrackTarget = v, () => Unit.SustainedBeamEnabled);
        Flag(nameof(Unit.SustainedBeamFireWhileMoving), "Fire while moving", Unit.SustainedBeamFireWhileMoving,
            v => Unit.SustainedBeamFireWhileMoving = v, () => Unit.SustainedBeamEnabled);

        Flag(nameof(Unit.SustainedBeamSecondEmitterEnabled), "Second sustained beam emitter", Unit.SustainedBeamSecondEmitterEnabled,
            v => Unit.SustainedBeamSecondEmitterEnabled = v, () => Unit.SustainedBeamEnabled);
        Number(nameof(Unit.SustainedBeamAimSpread), "Twin-beam aim spread", () => Unit.SustainedBeamAimSpread,
            v => Unit.SustainedBeamAimSpread = v, 0, 1, .01, "",
            () => Unit.SustainedBeamEnabled && Unit.SustainedBeamSecondEmitterEnabled);

        AbilitySection("Beam impact splash", nameof(Unit.BeamImpactSplashEnabled), Unit.BeamImpactSplashEnabled,
            v => Unit.BeamImpactSplashEnabled = v, () => !IsMelee && (Unit.SustainedBeamEnabled || Unit.PrismBeamEnabled),
            () => !IsMelee && (Unit.SustainedBeamEnabled || Unit.PrismBeamEnabled) && Unit.BeamImpactSplashEnabled);
        Number(nameof(Unit.BeamImpactSplashRadius), "Impact radius", () => Unit.BeamImpactSplashRadius,
            v => Unit.BeamImpactSplashRadius = v, 0, 12, .05, " u", () => Unit.BeamImpactSplashEnabled);
        Number(nameof(Unit.BeamImpactSplashDamagePercent), "Splash damage", () => Unit.BeamImpactSplashDamagePercent,
            v => Unit.BeamImpactSplashDamagePercent = v, 0, 100, 1, "%", () => Unit.BeamImpactSplashEnabled);
        Number(nameof(Unit.BeamImpactSplashEdgePercent), "Edge damage", () => Unit.BeamImpactSplashEdgePercent,
            v => Unit.BeamImpactSplashEdgePercent = v, 0, 100, 1, "%", () => Unit.BeamImpactSplashEnabled);
        Number(nameof(Unit.BeamImpactSplashMaxTargets), "Secondary targets", () => Unit.BeamImpactSplashMaxTargets,
            v => Unit.BeamImpactSplashMaxTargets = (int)v, 0, 16, 1, "", () => Unit.BeamImpactSplashEnabled);

        var recoilSection = AbilitySection("Ranged recoil", nameof(Unit.RangedRecoilEnabled), Unit.RangedRecoilEnabled,
            v => Unit.RangedRecoilEnabled = v, () => !IsMelee, () => !IsMelee && Unit.RangedRecoilEnabled);
        refreshFields.Add(() => recoilSection.Visible = !IsMelee);
        Number(nameof(Unit.RangedRecoilDistance), "Recoil distance", () => Unit.RangedRecoilDistance,
            v => Unit.RangedRecoilDistance = v, 0, 4, 0.01, " u", () => !IsMelee && Unit.RangedRecoilEnabled,
            "Visual-only backward kick. Does not affect movement or projectile origins.");
        Number(nameof(Unit.RangedRecoilReturnSeconds), "Recovery time", () => Unit.RangedRecoilReturnSeconds,
            v => Unit.RangedRecoilReturnSeconds = v, 0.05, 2, 0.01, " s", () => !IsMelee && Unit.RangedRecoilEnabled,
            "Time for the ranged unit to settle back after firing.");

        AbilitySection("Shield emitter", nameof(Unit.ShieldEmitterEnabled), Unit.ShieldEmitterEnabled,
            value => Unit.ShieldEmitterEnabled = value, () => true, () => Unit.ShieldEmitterEnabled);
        Number(nameof(Unit.ShieldRadius), "Radius", () => Unit.ShieldRadius,
            value => Unit.ShieldRadius = value, 1, 64, 0.1, " u");
        Number(nameof(Unit.ShieldCapacity), "Capacity", () => Unit.ShieldCapacity,
            value => Unit.ShieldCapacity = value, 1, 500, 1, " HP");
        Number(nameof(Unit.ShieldRegenerationPerSecond), "Recharge", () => Unit.ShieldRegenerationPerSecond,
            value => Unit.ShieldRegenerationPerSecond = value, 0, 100, 0.1, " HP/s");
        Number(nameof(Unit.ShieldDecayPerSecond), "Decay", () => Unit.ShieldDecayPerSecond,
            value => Unit.ShieldDecayPerSecond = value, 0.1, 100, 0.1, " HP/s");

        var unsupported = typeof(UnitDefinition).GetProperties()
            .Where(p => Attribute.IsDefined(p, typeof(ExportAttribute)) && !represented.Contains(p.Name))
            .Select(p => p.Name).ToArray();
        if (unsupported.Length == 0) return;
        Section("Additional parameters");
        card.AddChild(new Label
        {
            Text = "Edit in Inspector: " + string.Join(", ", unsupported),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
    }

    // =========================================================
    // Use the same form controls and validation as the soldier editor.
    private void BuildDefenseForm()
    {
        var defense = Defense;
        Section("Identity");
        Row("Stable ID", new LineEdit { Text = defense.Id, Editable = false }, "Used by deployment saves.");
        TextField(nameof(defense.DisplayName), "Display name", defense.DisplayName, value => defense.DisplayName = value);

        Number(nameof(defense.CreditValue), "Credit valuation", () => defense.CreditValue,
            value => defense.CreditValue = (int)value, 0, EntityCreditPricing.Maximum, 1, " CR",
            tooltip: "Used by the Skirmish estimator.");
        Number(nameof(defense.Health), "Health", () => defense.Health, value => defense.Health = value,
            1, 50000, 1, " HP", unbounded: true);

        Section("Footprint");
        Number(nameof(defense.Width), "Width", () => defense.Width, value => defense.Width = (int)value, 1, 16, 1, " cells");
        Number(nameof(defense.Depth), "Depth", () => defense.Depth, value => defense.Depth = (int)value, 1, 16, 1, " cells");

        ResistanceFields(() => defense.DamageResistancePercent, value => defense.DamageResistancePercent = value);

        bool aa = defense.AirMissileMagazine > 0;
        if (aa) Section("Guided anti-air");
        else AbilitySection("Static defense", nameof(defense.AttacksSoldiers), defense.AttacksSoldiers,
            value => defense.AttacksSoldiers = value, () => true, () => defense.AttacksSoldiers);
        Number(nameof(defense.MinimumRange), "Minimum range", () => defense.MinimumRange, value => defense.MinimumRange = value, 0, 100, 0.1, " u");
        Number(nameof(defense.MaximumRange), "Maximum range", () => defense.MaximumRange, value => defense.MaximumRange = value, 0.1, 100, 0.1, " u");
        checks.Add(() => defense.MinimumRange <= defense.MaximumRange ? null : "Minimum range cannot exceed maximum range.");
        DamageTypeField(nameof(defense.DamageType), defense.DamageType, value => defense.DamageType = value,
            true, aa
                ? WeaponDamageType.Kinetic : defense.Projectile == null ? WeaponDamageType.Energy : WeaponDamageType.Kinetic);
        DamageExtrasPicker(nameof(defense.DamageExtras), defense.DamageExtras, value => defense.DamageExtras = value);
        bool beam = !aa && defense.Projectile == null;
        Number(nameof(defense.Damage), beam ? "Beam damage per second" : "Damage",
            () => defense.Damage, value => defense.Damage = value, 0, 100000, 0.1, "");
        Number(nameof(defense.ShotsPerSecond), beam ? "Recovery rate" : "Fire rate",
            () => defense.ShotsPerSecond, value => defense.ShotsPerSecond = value, 0.05, 60, 0.05,
            beam ? " cycles/s" : " shots/s");
        if (!aa) Number(nameof(defense.TurretDegreesPerSecond), "Turret turn rate", () => defense.TurretDegreesPerSecond,
            value => defense.TurretDegreesPerSecond = value, 1, 3600, 1, "°/s");
        if (beam) Number(nameof(defense.BeamSeconds), "Beam duration", () => defense.BeamSeconds, value => defense.BeamSeconds = value, 0.01, 10, 0.01, " s");
        if (beam)
        {
            AbilitySection("Thermal Burning", nameof(defense.BurningEnabled), defense.BurningEnabled,
                value => defense.BurningEnabled = value, () => defense.AttacksSoldiers, () => defense.BurningEnabled);
            Number(nameof(defense.BurnDamagePerSecond), "Burn damage", () => defense.BurnDamagePerSecond,
                value => defense.BurnDamagePerSecond = value, 0, 100000, .1, " /s", () => defense.BurningEnabled);
            Number(nameof(defense.BurnDuration), "Burn duration", () => defense.BurnDuration,
                value => defense.BurnDuration = value, .05, 60, .05, " s", () => defense.BurningEnabled);
            Number(nameof(defense.BurnTickInterval), "Burn tick interval", () => defense.BurnTickInterval,
                value => defense.BurnTickInterval = value, .05, 10, .05, " s", () => defense.BurningEnabled);
            Number(nameof(defense.BurnChance), "Burn chance per hit", () => defense.BurnChance * 100f,
                value => defense.BurnChance = value / 100f, 0, 100, 1, "%", () => defense.BurningEnabled);
        }
        if (!beam && !aa) Number(nameof(defense.ProjectileArcScale), "Projectile arc multiplier", () => defense.ProjectileArcScale,
            value => defense.ProjectileArcScale = value, 0.5, 3, 0.05, "×");
        if (aa)
        {
            Number(nameof(defense.AirMissileMagazine), "Missile magazine", () => defense.AirMissileMagazine,
                value => defense.AirMissileMagazine = (int)value, 1, 12, 1, "");
            Number(nameof(defense.AirMissileReloadSeconds), "Magazine reload", () => defense.AirMissileReloadSeconds,
                value => defense.AirMissileReloadSeconds = value, 0.1, 30, 0.1, " s");
            Number(nameof(defense.AirMissileVisualScale), "Missile size", () => defense.AirMissileVisualScale,
                value => defense.AirMissileVisualScale = value, 0.5, 3, 0.1, "×");
        }
        else Flag(nameof(defense.RequiresLineOfSight), "Requires line of sight", defense.RequiresLineOfSight,
            value => defense.RequiresLineOfSight = value, () => defense.AttacksSoldiers);

        Flag(nameof(defense.EjectShellCasings), "Eject shell casings", defense.EjectShellCasings,
            value => defense.EjectShellCasings = value, () => defense.Projectile != null && defense.AirMissileMagazine == 0);
        Number(nameof(defense.ShellCasingScale), "Casing size", () => defense.ShellCasingScale,
            value => defense.ShellCasingScale = value, 0.1, 3, 0.05, "×", () => defense.EjectShellCasings);

        AbilitySection("Shield emitter", nameof(defense.ShieldEmitterEnabled), defense.ShieldEmitterEnabled,
            value => defense.ShieldEmitterEnabled = value, () => true, () => defense.ShieldEmitterEnabled);
        Number(nameof(defense.ShieldRadius), "Radius", () => defense.ShieldRadius,
            value => defense.ShieldRadius = value, 1, 64, 0.1, " u");
        Number(nameof(defense.ShieldCapacity), "Capacity", () => defense.ShieldCapacity,
            value => defense.ShieldCapacity = value, 1, 500, 1, " HP");
        Number(nameof(defense.ShieldRegenerationPerSecond), "Recharge", () => defense.ShieldRegenerationPerSecond,
            value => defense.ShieldRegenerationPerSecond = value, 0, 100, 0.1, " HP/s");
        Number(nameof(defense.ShieldDecayPerSecond), "Decay", () => defense.ShieldDecayPerSecond,
            value => defense.ShieldDecayPerSecond = value, 0.1, 100, 0.1, " HP/s");
        Number(nameof(defense.BuildCost), "Build cost", () => defense.BuildCost,
            value => defense.BuildCost = (int)value, 0, 100000, 1, " Carbon");
    }

    private void BuildProjectileForm()
    {
        var projectile = Projectile;
        Section("Flight");
        EnumField(nameof(projectile.ObstacleFire), "Obstacle fire", projectile.ObstacleFire, v => projectile.ObstacleFire = v);
        Flag(nameof(projectile.BlocksOnObstacles), "Stops at obstacles", projectile.BlocksOnObstacles,
            v => projectile.BlocksOnObstacles = v, () => true);
        Number(nameof(projectile.Speed), "Speed", () => projectile.Speed, v => projectile.Speed = v, 1, 200, 0.1, " u/s", unbounded: true);
        Number(nameof(projectile.ArcHeight), "Maximum arc height", () => projectile.ArcHeight, v => projectile.ArcHeight = v,
            0, 80, 0.05, " u", unbounded: true);
        Number(nameof(projectile.ArcHeightPerDistance), "Arc per unit", () => projectile.ArcHeightPerDistance,
            v => projectile.ArcHeightPerDistance = v, 0, 1, 0.01, "");
        Flag(nameof(projectile.TintByFaction), "Tint by faction", projectile.TintByFaction,
            v => projectile.TintByFaction = v, () => true);

        AbilitySection("Radial delivery on impact", nameof(projectile.ExplodesOnImpact), projectile.ExplodesOnImpact,
            v => projectile.ExplodesOnImpact = v, () => true, () => projectile.ExplodesOnImpact);
        Number(nameof(projectile.ExplosionRadius), "Area effect radius", () => projectile.ExplosionRadius,
            v => projectile.ExplosionRadius = v, 0.1, 64, 0.1, " u");
        // Keep the authored fraction as-is, including values such as 31.25%.
        Number(nameof(projectile.ExplosionEdgeFraction), "Damage at edge", () => projectile.ExplosionEdgeFraction * 100f,
            v => projectile.ExplosionEdgeFraction = v / 100f, 0, 100, 0.01, "%", tooltip: "Percentage of the firing unit's center damage.");
        card.AddChild(new Label { Text = "Base damage is set on the unit." });
        Section("Impact visuals");
        Flag(nameof(projectile.ShowExplosionVisuals), "Show explosion visuals", projectile.ShowExplosionVisuals,
            v => projectile.ShowExplosionVisuals = v, () => true);
        Flag(nameof(projectile.CreatesImpactFire), "Impact fire", projectile.CreatesImpactFire,
            v => projectile.CreatesImpactFire = v, () => true);
        Number(nameof(projectile.ImpactFireDuration), "Fire duration", () => projectile.ImpactFireDuration,
            v => projectile.ImpactFireDuration = v, 0.25, 30, 0.25, " s", () => projectile.CreatesImpactFire);
        Number(nameof(projectile.ImpactFireScale), "Fire size", () => projectile.ImpactFireScale,
            v => projectile.ImpactFireScale = v, 0.15, 4, 0.05, "×", () => projectile.CreatesImpactFire);
        Flag(nameof(projectile.CreatesImpactCrater), "Cosmetic crater", projectile.CreatesImpactCrater,
            v => projectile.CreatesImpactCrater = v, () => true);
        Number(nameof(projectile.ImpactCraterRadius), "Crater radius", () => projectile.ImpactCraterRadius,
            v => projectile.ImpactCraterRadius = v, 0.25, 8, 0.05, " u", () => projectile.CreatesImpactCrater);
        Number(nameof(projectile.ImpactCraterDuration), "Crater duration", () => projectile.ImpactCraterDuration,
            v => projectile.ImpactCraterDuration = v, 1, 120, 1, " s", () => projectile.CreatesImpactCrater);
        Section("Shared resource");
        card.AddChild(new Label { Text = "Saving updates every unit using this projectile.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart });
    }

    private PanelContainer Section(string title)
    {
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(280, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        fields.AddChild(panel);
        card = new VBoxContainer();
        panel.AddChild(card);
        card.AddChild(Heading(title));
        card.AddChild(new HSeparator());
        return panel;
    }

    // Optional abilities use one consistent compact header; the detail controls exist only in this editor.
    private PanelContainer AbilitySection(string title, string key, bool initial, Action<bool> set,
        Func<bool> available, Func<bool> active)
    {
        var panel = Section(title);
        VBoxContainer section = card;
        var toggle = new CheckBox { Text = "Enabled", ButtonPressed = initial };
        section.AddChild(toggle);
        var details = new VBoxContainer();
        section.AddChild(details);
        card = details;
        represented.Add(key);
        toggle.Toggled += enabled => { set(enabled); MarkEdited(); };
        refreshFields.Add(() =>
        {
            toggle.Disabled = !available();
            toggle.SetPressedNoSignal(active());
            details.Visible = active();
        });
        return panel;
    }

    private HBoxContainer Row(string name, Control editor, string tooltip = "")
    {
        var row = new HBoxContainer();
        card.AddChild(row);
        var label = new Label { Text = name, CustomMinimumSize = new Vector2(115, 0), TooltipText = tooltip };
        row.AddChild(label);
        editor.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        editor.TooltipText = tooltip;
        row.AddChild(editor);
        return row;
    }

    private void ResistanceFields(Func<float[]> get, Action<float[]> set)
    {
        Section("Damage resistances & vulnerabilities");
        Row("Classification", new Label { Text = DamageRules.DamageClassificationEnabled ? "Enabled" : "Disabled" });
        var fields = new List<SpinBox>();
        foreach (var type in Enum.GetValues<WeaponDamageType>())
        {
            if (type == WeaponDamageType.None) continue;
            int index = (int)type - 1;
            var row = new HBoxContainer();
            var icon = DamageTypePresentation.Icon(type);
            if (icon != null) row.AddChild(new TextureRect { Texture = icon });
            var input = new SpinBox { MinValue = -100, MaxValue = 200, Step = .1, Suffix = "%" };
            input.Value = new DamageResistances(get()).Modifier((int)type);
            row.AddChild(input);
            row.AddChild(UIButtonFactory.Create("Reset", () => input.Value = 0, UIButtonStyle.Compact));
            input.ValueChanged += value =>
            {
                var authored = new float[7];
                var previous = get();
                if (previous != null) Array.Copy(previous, authored, Math.Min(previous.Length, authored.Length));
                authored[index] = (float)value;
                set(authored);
                MarkEdited();
            };
            fields.Add(input);
            Row(type.ToString(), row);
        }
        represented.Add(nameof(UnitDefinition.DamageResistancePercent));
        Row("", UIButtonFactory.Create("Reset all", () =>
        {
            foreach (var field in fields) field.Value = 0;
        }, UIButtonStyle.Compact));
    }

    private void TextField(string key, string label, string value, Action<string> set)
    {
        represented.Add(key);
        var input = new LineEdit { Text = value };
        input.TextChanged += text => { set(text); MarkEdited(); };
        Row(label, input);
    }

    private void DamageExtrasPicker(string key, WeaponDamageExtras extras, Action<WeaponDamageExtras> set, string label = "Secondary damage and effects")
    {
        represented.Add(key);
        var picker = new EditorResourcePicker { BaseType = nameof(WeaponDamageExtras), EditedResource = extras };
        Row(label, picker, "Create or select a resource, then edit its fields in Inspector.");
        picker.ResourceChanged += value => { set(value as WeaponDamageExtras); MarkEdited(); };
        picker.ResourceSelected += (value, _) =>
        {
            if (value is not WeaponDamageExtras selected) return;
            // Edit a local draft so changing an embedded resource can be saved with the entity.
            var editable = (WeaponDamageExtras)selected.Duplicate(true);
            editable.ResourcePath = "";
            set(editable);
            picker.EditedResource = editable;
            MarkEdited();
            EditorInterface.Singleton.EditResource(editable);
        };
    }

    private void DamageTypeField(string key, string value, Action<string> set, bool allowNone, WeaponDamageType fallback)
    {
        represented.Add(key);
        var input = new OptionButton();
        var current = (WeaponDamageType)new DamageRules().DamageType(value, fallback);
        if (allowNone && value == nameof(WeaponDamageType.None)) current = WeaponDamageType.None;
        foreach (var type in Enum.GetValues<WeaponDamageType>())
        {
            if (type == WeaponDamageType.None && !allowNone) continue;
            var icon = DamageTypePresentation.Icon(type);
            if (icon == null) input.AddItem(type.ToString(), (int)type);
            else input.AddIconItem(icon, type.ToString(), (int)type);
            if (type == current) input.Select(input.ItemCount - 1);
        }
        input.ItemSelected += index => { set(((WeaponDamageType)input.GetItemId((int)index)).ToString()); MarkEdited(); };
        Row("Primary damage type", input);
    }

    private void EnumField<T>(string key, string label, T value, Action<T> set) where T : struct, Enum
    {
        represented.Add(key);
        var input = new OptionButton();
        T[] values = Enum.GetValues<T>();
        foreach (T item in values) input.AddItem(item.ToString());
        input.Select(Array.IndexOf(values, value));
        input.ItemSelected += index => { set(values[(int)index]); MarkEdited(); };
        checks.Add(() => input.Selected >= 0 ? null : $"Choose a valid {label.ToLowerInvariant()}.");
        Row(label, input);
    }

    private void Flag(string key, string label, bool value, Action<bool> set, Func<bool> enabled)
    {
        represented.Add(key);
        var input = new CheckBox { ButtonPressed = value };
        input.Toggled += pressed => { set(pressed); MarkEdited(); };
        refreshFields.Add(() => input.Disabled = !enabled());
        Row(label, input);
    }

    private SpinBox Number(string key, string label, Func<float> get, Action<float> set, double min, double max,
        double step, string suffix, Func<bool> enabled = null, string tooltip = "", bool unbounded = false, Func<bool> visible = null)
    {
        represented.Add(key);
        var input = new SpinBox { MinValue = min, MaxValue = max, Step = step, Suffix = suffix, AllowGreater = unbounded };
        input.SetValueNoSignal(float.IsFinite(get()) ? get() : min);
        var row = Row(label, input, tooltip);
        if (visible != null)
            refreshFields.Add(() =>
            {
                row.Visible = visible();
                if (row.Visible && float.IsFinite(get())) input.SetValueNoSignal(get());
            });
        input.ValueChanged += value =>
        {
            if (rebuildingForm || !input.IsInsideTree() || (float)value == get()) return;
            set((float)value);
            MarkEdited();
        };
        if (enabled != null) refreshFields.Add(() => input.Editable = enabled());
        checks.Add(() =>
        {
            float value = get();
            return float.IsFinite(value) && value >= (float)min && (unbounded || value <= (float)input.MaxValue)
                ? null : $"Correct {label.ToLowerInvariant()} before saving.";
        });
        return input;
    }
}
#endif
