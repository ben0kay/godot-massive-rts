// Creates shared beveled low-poly soldier meshes with baked top, chamfer and side tones.
// Shapes remain compatible with the shared MultiMesh color and fracture data.
using System;
using Godot;
namespace MassiveRts;

public static class FacetedSoldierMeshes
{
    private const float TopInsetFraction = 0.11f;
    // Extra contrast only for soldier mesh creation; shared building bevels stay unchanged.
    private const float SoldierSideShade = 0.75f;
    private static readonly Color TopTint = Colors.White;
    private static readonly Color BottomTint = new(0.48f, 0.48f, 0.48f);

    // =========================================================
    // Construct one reusable mesh per unit type. No per-soldier geometry or lighting work.
    public static Mesh[] Create(RuntimeUnitCatalog catalog, UnitVisualConfig visuals)
    {
        var material = new StandardMaterial3D
        {
            AlbedoColor = Colors.White,
            VertexColorUseAsAlbedo = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
        };
        bool enhanced = visuals.UseEnhancedMeshes;
        var crackShader = visuals.UseUnitFracture || enhanced || visuals.UseCircleRobotMesh || visuals.UseSquareHeavyMesh || visuals.UseHexagonSiegeRobotMesh || visuals.UseTriangleArcherMesh || visuals.UsePentagonEliteMesh || visuals.UseDiamondCavalryMesh || visuals.UseHBreacherMesh || visuals.UseLongMarksmanMesh || visuals.UsePikemanMesh || visuals.UseObliteratorAssaultMesh || visuals.UsePrismLanceMesh || catalog.Count > RuntimeUnitCatalog.SiegeRam
            ? GD.Load<Shader>("res://VISUALS/FEEDBACK/UNIT_HITS/UnitCracks.gdshader") : null;
        var crackMask = visuals.UseUnitFracture
            ? GD.Load<Texture2D>("res://VISUALS/FEEDBACK/UNIT_HITS/UnitCrackMask.svg") : null;
        var meshes = new Mesh[catalog.Count];
        for (int i = 0; i < meshes.Length; i++)
        {
            ref readonly UnitStats type = ref catalog[i];
            UnitOutline outline = type.Outline;
            Material unitMaterial = material;
            bool twoToneArmor = UsesTwoToneArmor(type.Id, outline, visuals);
            var primary = catalog.IndependentPrimary(i);
            if (crackShader != null && (crackMask != null || twoToneArmor || primary.HasValue))
            {
                var cracked = new ShaderMaterial { Shader = crackShader };
                cracked.SetShaderParameter("show_fracture", crackMask != null);
                cracked.SetShaderParameter("use_two_tone_armor", twoToneArmor);
                ConfigureInfantryAnimation(cracked, visuals, type.Id, type.Height);
                if (primary is PrimaryTurret turret)
                    ConfigureTurret(cracked, turret.Weapon.Pose.Origin, catalog.RoofWeaponFor(i)?.Weapon.Pose.Origin);
                if (crackMask != null) cracked.SetShaderParameter("crack_mask", crackMask);
                cracked.SetShaderParameter("half_extent", new Vector2(outline.RadiusX, outline.RadiusZ));
                cracked.SetShaderParameter("darkness", Mathf.Clamp(visuals.CrackDarkness, 0f, 1f));
                unitMaterial = cracked;
            }
            meshes[i] = CreateUnitMesh(outline, type.Height, unitMaterial,
                enhanced && type.Id == RuntimeUnitCatalog.CircleId,
                visuals.UseEnhancedHexagonMesh && type.Id == RuntimeUnitCatalog.HexagonId,
                catalog.Definition(i), includeIndependent: false, twoToneArmor: twoToneArmor, enhancedTank: visuals.UseEnhancedTankMesh);
        }
        return meshes;
    }

    // =========================================================
    internal static Mesh CreatePlacementPreview(UnitDefinition unit, Color tint) =>
        CreateStaticUnitMesh(unit, tint, wreck: false);

    internal static readonly Color WreckTint = new("#343940");
    private static ShaderMaterial maskedWreckArmor;
    private static StandardMaterial3D legacyWreckArmor;

    internal static Mesh CreateUnitWreck(UnitDefinition unit) =>
        CreateStaticUnitMesh(unit, WreckTint, wreck: true);

    private static Mesh CreateStaticUnitMesh(UnitDefinition unit, Color tint, bool wreck)
    {
        float size = UnitOutline.EffectiveSize(unit);
        UnitVisualConfig visuals = UnitVisualConfig.Load();
        UnitOutline outline = UnitOutline.FromDefinition(unit, size);
        bool twoToneArmor = UsesTwoToneArmor(unit.Id, outline, visuals);
        Material material;
        var mount = PrimaryMount(unit);
        if (wreck && mount == null)
        {
            material = twoToneArmor
                ? (Material)(maskedWreckArmor ??= CreatePreviewArmor(WreckTint, true, wreck: true))
                : (legacyWreckArmor ??= new StandardMaterial3D { AlbedoColor = WreckTint, VertexColorUseAsAlbedo = true,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded });
        }
        else if (twoToneArmor || mount != null)
        {
            var armor = CreatePreviewArmor(tint, twoToneArmor, wreck);
            if (mount != null)
            {
                ConfigureTurret(armor, mount.Position * size, RoofMount(unit)?.Position * size);
                armor.SetShaderParameter("turret_preview", true);
                armor.SetShaderParameter("preview_turret_yaw", Mathf.DegToRad(mount.YawDegrees));
            }
            material = armor;
        }
        else
        {
            material = new StandardMaterial3D { AlbedoColor = tint, VertexColorUseAsAlbedo = true,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        }
        return CreateUnitMesh(outline, Mathf.Max(0.01f, unit.Height) * size, material,
            visuals.UseEnhancedMeshes && unit.Id == RuntimeUnitCatalog.CircleId,
            visuals.UseEnhancedHexagonMesh && unit.Id == RuntimeUnitCatalog.HexagonId,
            unit, includeIndependent: true, twoToneArmor: twoToneArmor, enhancedTank: visuals.UseEnhancedTankMesh);
    }

    internal static ShaderMaterial CreatePreviewArmor(Color tint, bool twoToneArmor, bool wreck)
    {
        var armor = new ShaderMaterial { Shader = GD.Load<Shader>("res://VISUALS/FEEDBACK/UNIT_HITS/UnitCracks.gdshader") };
        armor.SetShaderParameter("show_fracture", false);
        armor.SetShaderParameter("use_two_tone_armor", twoToneArmor);
        armor.SetShaderParameter("armor_tint", tint);
        armor.SetShaderParameter("wreck_finish", wreck);
        return armor;
    }

    private static RocketMount PrimaryMount(UnitDefinition unit)
    {
        if (unit.Style != AttackStyle.Ranged || unit.PrismBeamEnabled || unit.RocketMounts == null) return null;
        foreach (var mount in unit.RocketMounts)
            if (mount is { IndependentAim: true, ReplacePrimaryWeapon: true }) return mount;
        return null;
    }

    private static RocketMount RoofMount(UnitDefinition unit)
    {
        foreach (var mount in unit.RocketMounts ?? new())
            if (mount is { IndependentAim: true, AttachToPrimaryTurret: true, Projectile: not null }) return mount;
        return null;
    }

    internal static void ConfigureTurret(ShaderMaterial material, Vector3 pivot, Vector3? roofOffset = null)
    {
        material.SetShaderParameter("independent_turret", true);
        material.SetShaderParameter("turret_pivot", pivot);
        if (roofOffset.HasValue) material.SetShaderParameter("roof_pivot", pivot + roofOffset.Value);
        material.SetShaderParameter("infantry_attack", true);
        material.SetShaderParameter("infantry_walk", false);
    }

    // Shared by the lit and unlit battle materials. Placement previews remain at rest.
    internal static void ConfigureInfantryAnimation(ShaderMaterial material, UnitVisualConfig visuals, string id, float height)
    {
        bool circle = visuals.UseCircleRobotMesh && id == RuntimeUnitCatalog.CircleId;
        bool square = visuals.UseSquareHeavyMesh && id == RuntimeUnitCatalog.SquareId;
        bool siege = visuals.UseHexagonSiegeRobotMesh && id == RuntimeUnitCatalog.HexagonId;
        bool archer = visuals.UseTriangleArcherMesh && id == RuntimeUnitCatalog.TriangleId;
        bool elite = visuals.UsePentagonEliteMesh && id == RuntimeUnitCatalog.PentagonId;
        bool cavalry = visuals.UseDiamondCavalryMesh && id == RuntimeUnitCatalog.DiamondId;
        bool breacher = visuals.UseHBreacherMesh && id == RuntimeUnitCatalog.BreacherId;
        bool marksman = visuals.UseLongMarksmanMesh && id == RuntimeUnitCatalog.LongTriangleId;
        bool pikeman = visuals.UsePikemanMesh && id == RuntimeUnitCatalog.PikemanId;
        bool assault = visuals.UseObliteratorAssaultMesh && id == RuntimeUnitCatalog.ObliteratorId;
        bool prism = visuals.UsePrismLanceMesh && id == RuntimeUnitCatalog.PrismLanceId;
        bool ram = id == RuntimeUnitCatalog.SiegeRamId;
        bool strider = id == RuntimeUnitCatalog.StriderId || id == RuntimeUnitCatalog.MonolithId;
        bool antiTank = id == RuntimeUnitCatalog.AntiTankInfantryId;
        material.SetShaderParameter("strider_walk", strider && visuals.AnimateStriderWalk);
        material.SetShaderParameter("obliterator_assault", assault);
        material.SetShaderParameter("prism_lance", prism);
        material.SetShaderParameter("siege_ram", ram);
        bool tank = id == RuntimeUnitCatalog.TankId || id == RuntimeUnitCatalog.LightTankId || id == RuntimeUnitCatalog.TankDestroyerId;
        material.SetShaderParameter("tank", tank);
        // The light autocannon retains barrel recoil without the heavy cannon body kick.
        if (tank) material.SetShaderParameter("tank_fire_pitch_multiplier", id == RuntimeUnitCatalog.LightTankId ? 0.20f : id == RuntimeUnitCatalog.TankDestroyerId ? 0.60f : 1f);
        material.SetShaderParameter("infantry_attack", tank || ram || (circle && visuals.AnimateCircleSword) ||
            (square && visuals.AnimateSquareAttack) || (siege && visuals.AnimateHexagonAttack) ||
            (archer && visuals.AnimateTriangleFire) || (elite && visuals.AnimatePentagonAttack) ||
            (cavalry && visuals.AnimateDiamondAttack) || (breacher && visuals.AnimateHBreacherAttack) ||
            (marksman && visuals.AnimateLongMarksmanFire) || (pikeman && visuals.AnimatePikemanAttack) ||
            (assault && visuals.AnimateObliteratorAttack) || (prism && visuals.AnimatePrismWeapon));
        material.SetShaderParameter("infantry_walk", (circle && visuals.AnimateCircleWalk) ||
            (square && visuals.AnimateSquareWalk) || (siege && visuals.AnimateHexagonWalk) ||
            (archer && visuals.AnimateTriangleWalk) || (elite && visuals.AnimatePentagonWalk) ||
            (cavalry && visuals.AnimateDiamondGallop) || (breacher && visuals.AnimateHBreacherWalk) ||
            (marksman && visuals.AnimateLongMarksmanWalk) || (pikeman && visuals.AnimatePikemanWalk) ||
            (assault && visuals.AnimateObliteratorWalk) || (prism && visuals.AnimatePrismWalk) ||
            (strider && visuals.AnimateStriderWalk) || (antiTank && visuals.AnimateSquareWalk));
        material.SetShaderParameter("long_marksman", marksman);
        material.SetShaderParameter("pikeman", pikeman);
        material.SetShaderParameter("h_breacher", breacher);
        material.SetShaderParameter("diamond_cavalry", cavalry);
        material.SetShaderParameter("pentagon_elite", elite);
        material.SetShaderParameter("triangle_archer", archer);
        material.SetShaderParameter("square_heavy", square || antiTank);
        material.SetShaderParameter("hexagon_siege", siege);
        material.SetShaderParameter("infantry_height", height);
    }

    internal static bool UsesTwoToneArmor(string id, UnitOutline outline, UnitVisualConfig visuals) =>
        id == RuntimeUnitCatalog.SiegeRamId || id == RuntimeUnitCatalog.TankId || id == RuntimeUnitCatalog.LightTankId || id == RuntimeUnitCatalog.TankDestroyerId || id == RuntimeUnitCatalog.JackalId || id == RuntimeUnitCatalog.StriderId || id == RuntimeUnitCatalog.MonolithId || id == RuntimeUnitCatalog.RallyCommanderId ||
        id == RuntimeUnitCatalog.MobileGeneratorId || id == RuntimeUnitCatalog.AntiTankInfantryId ||
        (visuals.UseEnhancedDreadnaughtMesh && id == RuntimeUnitCatalog.DreadnaughtId) ||
        (visuals.UseObliteratorAssaultMesh && id == RuntimeUnitCatalog.ObliteratorId) ||
        (visuals.UsePrismLanceMesh && id == RuntimeUnitCatalog.PrismLanceId) ||
        (visuals.UseLongMarksmanMesh && id == RuntimeUnitCatalog.LongTriangleId) ||
        (visuals.UsePikemanMesh && id == RuntimeUnitCatalog.PikemanId) ||
        (visuals.UseHBreacherMesh && id == RuntimeUnitCatalog.BreacherId) ||
        (visuals.UseDiamondCavalryMesh && id == RuntimeUnitCatalog.DiamondId) ||
        (visuals.UsePentagonEliteMesh && id == RuntimeUnitCatalog.PentagonId) ||
        (visuals.UseTriangleArcherMesh && id == RuntimeUnitCatalog.TriangleId) ||
        (visuals.UseHexagonSiegeRobotMesh && id == RuntimeUnitCatalog.HexagonId) ||
        id == RuntimeUnitCatalog.InterceptorId ||
        (visuals.UseSquareHeavyMesh && id == RuntimeUnitCatalog.SquareId) ||
        (visuals.UseCircleRobotMesh && id == RuntimeUnitCatalog.CircleId) ||
        (visuals.UseEnhancedMeshes && ((id == RuntimeUnitCatalog.ChevronId && outline.IsChevron) ||
            (id == RuntimeUnitCatalog.TwinRocketLauncherId && outline.IsDeepFork)));

    private static ArrayMesh CreateUnitMesh(UnitOutline outline, float height, Material material,
        bool enhancedCircle, bool enhancedHexagon, UnitDefinition unit, bool includeIndependent, bool twoToneArmor, bool enhancedTank)
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetMaterial(material);

        if (unit.Id == RuntimeUnitCatalog.AntiTankInfantryId)
        {
            AppendAntiTankInfantry(surface, outline, height, unit, 0);
            return surface.Commit();
        }

        bool enhancedRocket = twoToneArmor && unit.Id == RuntimeUnitCatalog.TwinRocketLauncherId;
        bool fortress = twoToneArmor && unit.Id == RuntimeUnitCatalog.DreadnaughtId;
        // Masked surfaces use UVs for material kind/brightness. Optional legacy mounts
        // are emitted first so their zero UV remains intact on a mixed surface.
        if (twoToneArmor) surface.SetUV(Vector2.Zero);
        if (unit.Id == RuntimeUnitCatalog.StriderId || unit.Id == RuntimeUnitCatalog.MonolithId) surface.SetUV2(Vector2.Zero);
        foreach (var mount in unit.RocketMounts ?? new())
        {
            if (mount == null || (mount.IndependentAim && (mount.ReplacePrimaryWeapon || mount.AttachToPrimaryTurret)) ||
                (mount.IndependentAim && (!includeIndependent || (mount.Projectile == null && !(fortress && mount.TwinMinigunModel))))) continue;
            float size = UnitOutline.EffectiveSize(unit);
            Transform3D pose = MountedRocket.LocalPose(mount, size);
            if (fortress && mount.IndependentAim)
                AppendDreadnaughtWeapon(surface, pose, mount.TwinMinigunModel, size);
            else if (enhancedRocket && !mount.IndependentAim && !mount.TwinMinigunModel)
                AppendEnhancedRocketBarrel(surface, pose);
            else
            {
                if (twoToneArmor) surface.SetUV(Vector2.Zero);
                AppendRocketBarrel(surface, pose);
            }
        }

        var turretMount = PrimaryMount(unit);
        bool compactTurret = turretMount != null &&
            (turretMount.Model == TurretModel.CompactCannon ||
                (unit.Id != RuntimeUnitCatalog.TankId && unit.Id != RuntimeUnitCatalog.LightTankId && unit.Id != RuntimeUnitCatalog.TankDestroyerId));
        if (compactTurret) AppendCompactTurret(surface, turretMount, UnitOutline.EffectiveSize(unit));
        if (turretMount != null && RoofMount(unit) is RocketMount roof)
            AppendRoofMinigun(surface, roof, turretMount, UnitOutline.EffectiveSize(unit));
        surface.SetUV(Vector2.Zero);

        if (unit.Id == RuntimeUnitCatalog.MonolithId)
        {
            AppendMonolith(surface, outline, height, unit, 0, twoToneArmor);
            return surface.Commit();
        }

        if (unit.Id == RuntimeUnitCatalog.StriderId)
        {
            AppendStrider(surface, outline, height, 0, twoToneArmor,
                unit.SustainedBeamEnabled ? unit.SustainedBeamMuzzleOffset * UnitOutline.EffectiveSize(unit) : null);
            return surface.Commit();
        }

        if (twoToneArmor)
        {
            if (unit.Id == RuntimeUnitCatalog.CircleId) AppendCircleRobot(surface, outline, height);
            else if (unit.Id == RuntimeUnitCatalog.SquareId) AppendSquareHeavy(surface, outline, height);
            else if (unit.Id == RuntimeUnitCatalog.InterceptorId)
            {
                AppendSquareHeavy(surface, outline, height);
                AppendInterceptorLauncher(surface, height);
            }
            else if (unit.Id == RuntimeUnitCatalog.TriangleId) AppendTriangleArcher(surface, outline, height);
            else if (unit.Id == RuntimeUnitCatalog.PentagonId) AppendPentagonElite(surface, outline, height);
            else if (unit.Id == RuntimeUnitCatalog.RallyCommanderId) AppendPentagonElite(surface, outline, height, commander: true);
            else if (unit.Id == RuntimeUnitCatalog.DiamondId) AppendDiamondCavalry(surface, outline, height);
            else if (unit.Id == RuntimeUnitCatalog.HexagonId) AppendHexagonSiegeRobot(surface, outline, height);
            else if (unit.Id == RuntimeUnitCatalog.BreacherId) AppendHBreacher(surface, outline, height);
            else if (unit.Id == RuntimeUnitCatalog.LongTriangleId) AppendLongMarksman(surface, outline, height);
            else if (unit.Id == RuntimeUnitCatalog.PikemanId) AppendPikeman(surface, outline, height);
            else if (unit.Id == RuntimeUnitCatalog.ObliteratorId) AppendObliteratorAssault(surface, outline, height);
            else if (unit.Id == RuntimeUnitCatalog.PrismLanceId) AppendPrismLance(surface, outline, height);
            else if (fortress) AppendDreadnaughtFortress(surface, outline, height);
            else if (unit.Id == RuntimeUnitCatalog.TankDestroyerId)
                AppendTankDestroyer(surface, outline, height, unit, compactTurret ? null : turretMount);
            else if (unit.Id == RuntimeUnitCatalog.JackalId)
                AppendJackal(surface, outline, height, 0);
            else if (unit.Id == RuntimeUnitCatalog.LightTankId)
                AppendLightTank(surface, outline, height, unit, compactTurret ? null : turretMount);
            else if (unit.Id == RuntimeUnitCatalog.TankId)
            {
                if (enhancedTank) AppendSleekTank(surface, outline, height, !compactTurret);
                else AppendTank(surface, outline, height, !compactTurret);
            }
            else if (unit.Id == RuntimeUnitCatalog.MobileGeneratorId) AppendMobileGenerator(surface, outline, height);
            else if (unit.Id == RuntimeUnitCatalog.SiegeRamId) AppendSiegeRam(surface, outline, height);
            else if (enhancedRocket) AppendTwinRocketArmor(surface, outline, height);
            else AppendLightArtilleryArmor(surface, outline, height);
            return surface.Commit();
        }

        if (outline.IsHFrame)
        {
            float x = outline.RadiusX, z = outline.RadiusZ;
            AppendBeveledRectangle(surface, new Vector3(0f, -height * 0.04f, 0f),
                new Vector3(x * 1.38f, height * 0.86f, z * 0.46f), new Color(0.75f, 0.75f, 0.75f), SoldierSideShade);
            for (int side = -1; side <= 1; side += 2)
            {
                AppendBeveledRectangle(surface, new Vector3(side * x * 0.67f, 0f, z * 0.05f),
                    new Vector3(x * 0.66f, height, z * 1.58f), Colors.White, SoldierSideShade);
                AppendBeveledRectangle(surface, new Vector3(side * x * 0.67f, 0f, -z * 0.84f),
                    new Vector3(x * 0.66f, height * 0.90f, z * 0.32f), new Color(0.88f, 0.88f, 0.88f), SoldierSideShade);
            }
            return surface.Commit();
        }

        if (outline.IsDrillRig)
        {
            AppendDrillRig(surface, outline, height);
            return surface.Commit();
        }

        AppendPrism(surface, outline.Sides, outline.RadiusX, outline.RadiusZ, height, outline.Rotation,
            Vector3.Zero, Colors.White, customOutline: outline.IsChevron || outline.IsPike || outline.IsDreadnaught || outline.IsDeepFork ? outline : null,
            sideShade: SoldierSideShade, rimmedCap: enhancedCircle, topCapBrightness: enhancedHexagon ? 0.55f : 1f);
        if (enhancedHexagon)
            AppendHexagonSiegeArmor(surface, outline, height);
        if (unit.Shape == UnitShape.Prism)
        {
            for (int side = -1; side <= 1; side += 2)
                AppendBeveledRectangle(surface, new Vector3(side * outline.RadiusX * 0.44f, height * 0.50f, -outline.RadiusZ * 0.10f),
                    new Vector3(outline.RadiusX * 0.38f, height * 0.34f, outline.RadiusZ * 1.25f), new Color(0.77f, 0.92f, 1f));
            AppendBeveledRectangle(surface, new Vector3(0f, height * 0.35f, -outline.RadiusZ * 0.82f),
                new Vector3(outline.RadiusX * 0.40f, height * 0.30f, outline.RadiusZ * 0.20f), new Color(0.70f, 0.96f, 1f));
        }
        if (unit.Shape == UnitShape.Obliterator)
        {
            // A bright raised keel follows the tapered nose of the hull.
            AppendPrism(surface, 4, outline.RadiusX * 0.34f, outline.RadiusZ * 0.72f,
                height * 0.28f, 0f, new Vector3(0f, height * 0.57f, -outline.RadiusZ * 0.10f),
                new Color(0.65f, 0.91f, 1f));
        }
        if (outline.IsDreadnaught)
            AppendDreadnaughtDetails(surface, outline, height);
        if (outline.IsChevron)
        {
            Vector3 center = (outline.ArtilleryBarrelMount(height) + outline.ArtilleryBarrelTip(height)) * 0.5f;
            AppendBeveledRectangle(surface, center,
                new Vector3(outline.BarrelWidth, height * 0.24f, outline.BarrelLength),
                new Color(0.86f, 0.86f, 0.86f), SoldierSideShade, pitch: outline.ChevronBarrelElevation);
        }
        return surface.Commit();
    }

    // =========================================================
    // Experimental rigid infantry robot. All pieces share the same masked surface.
    // Preserve the old radius and ground-anchored height; -Z is forward.
    private static void AppendCircleRobot(SurfaceTool surface, UnitOutline outline, float height)
    {
        float x = outline.RadiusX, z = outline.RadiusZ;
        Color Steel(float shade) => new(shade, 0f, 0f);
        Color Paint(float shade) => new(0f, shade, 0f);
        Color Trim(float shade) => new(0f, 0f, shade);
        void Block(float px, float py, float pz, float w, float h, float d, Color mask, bool swing = false, bool foot = false)
        {
            const float diagonal = 0.70710678f;
            AppendPrism(surface, 4, w * x * diagonal, d * z * diagonal, h * height,
                Mathf.Pi * 0.25f, new Vector3(px * x, py * height, pz * z), mask,
                sideShade: SoldierSideShade, armorMask: true, swingPart: swing, walkPart: foot);
        }
        void Ring(float rx, float rz, float y, float h, Color mask)
        {
            AppendPrism(surface, 10, x * rx, z * rz, height * h, -Mathf.Pi * 0.5f,
                Vector3.Up * (height * y), mask, sideShade: SoldierSideShade, armorMask: true);
        }

        // Low round armored torso and oversized cylindrical helmet.
        Ring(0.53f, 0.56f, -0.07f, 0.56f, Paint(0.85f));
        Ring(0.60f, 0.60f, 0.24f, 0.15f, Trim(0.95f));
        Ring(0.62f, 0.62f, 0.40f, 0.20f, Paint(1f));

        // Chunky shoulders and boots; keep every corner within the old footprint.
        for (int side = -1; side <= 1; side += 2)
        {
            Block(side * 0.69f, 0.04f, 0.02f, 0.34f, 0.37f, 0.48f, Paint(0.92f));
            if (side > 0)
                Block(0.65f, -0.18f, -0.13f, 0.25f, 0.22f, 0.48f, Steel(0.95f), swing: true);
            else
                Block(-0.65f, -0.18f, -0.05f, 0.25f, 0.22f, 0.32f, Steel(0.95f));
            Block(side * 0.27f, -0.38f, -0.10f, 0.36f, 0.24f, 0.50f, Steel(1f), foot: true);
        }
        // Right forearm and blade share a vertex-shader pivot; chest stays rigid.
        Block(0f, -0.09f, -0.51f, 0.35f, 0.15f, 0.13f, Trim(0.90f));
        Block(0.59f, -0.21f, -0.48f, 0.14f, 0.15f, 0.33f, Steel(1f), swing: true);
        Block(0.53f, -0.20f, -0.68f, 0.14f, 0.14f, 0.20f, Trim(1f), swing: true);
    }

    // =========================================================
    // Light ranged infantry: tapered triangular armor with a central laser carbine.
    // -Z is forward. Keep the muzzle on the existing shot's center-height axis.
    // All rest geometry fits inside the original triangle; no gameplay muzzle change.
    private static void AppendTriangleArcher(SurfaceTool surface, UnitOutline outline, float height)
    {
        float x = outline.RadiusX, z = outline.RadiusZ;
        const float diagonal = 0.70710678f;
        Color Steel(float shade) => new(shade, 0f, 0f);
        Color Paint(float shade) => new(0f, shade, 0f);
        Color Trim(float shade) => new(0f, 0f, shade);
        void Block(float px, float py, float pz, float w, float h, float d, Color mask,
            bool recoil = false, bool foot = false)
        {
            AppendPrism(surface, 4, w * x * diagonal, d * z * diagonal, h * height,
                Mathf.Pi * 0.25f, new Vector3(px * x, py * height, pz * z), mask,
                sideShade: SoldierSideShade, armorMask: true, swingPart: recoil, walkPart: foot);
        }
        void Wedge(float py, float pz, float radius, float h, Color mask)
        {
            AppendPrism(surface, 3, x * radius, z * radius, h * height, outline.Rotation,
                new Vector3(0f, py * height, pz * z), mask,
                sideShade: SoldierSideShade, armorMask: true);
        }

        // Narrow underframe, swept faction shell, and pointed helmet.
        Wedge(-0.14f, 0f, 0.70f, 0.30f, Steel(0.95f));
        Wedge(0.08f, 0f, 0.88f, 0.32f, Paint(0.93f));
        Wedge(0.36f, 0.13f, 0.49f, 0.28f, Paint(1f));
        Block(0f, 0.30f, -0.21f, 0.14f, 0.09f, 0.14f, Trim(0.95f));

        // Slim articulated boots and compact rear shoulder plates.
        for (int side = -1; side <= 1; side += 2)
        {
            Block(side * 0.27f, -0.36f, 0.17f, 0.22f, 0.28f, 0.34f, Steel(0.95f), foot: true);
            Block(side * 0.43f, 0.03f, 0.23f, 0.25f, 0.25f, 0.29f, Paint(0.88f));
        }
        Block(0f, 0.02f, 0.34f, 0.28f, 0.24f, 0.20f, Steel(0.94f));
        Block(0f, 0.16f, 0.35f, 0.17f, 0.05f, 0.14f, Trim(0.86f));

        // Centered gun: fixed receiver and moving barrel/breech, all on one surface.
        // The tagged barrel slides backward on fire, without rotating.
        Block(0f, 0f, -0.30f, 0.28f, 0.24f, 0.42f, Steel(1f));
        Block(0f, 0f, -0.50f, 0.23f, 0.16f, 0.42f, Paint(0.96f), recoil: true);
        Block(0f, 0f, -0.75f, 0.12f, 0.12f, 0.28f, Steel(1f), recoil: true);
        Block(0f, 0f, -0.86f, 0.10f, 0.10f, 0.06f, Trim(1f), recoil: true);
    }

    // =========================================================
    // Fast elite assault: tapered five-sided armor and a centerline powered blade.
    // Preserve the raised keel language, -Z facing and original gameplay dimensions.
    private static void AppendObliteratorAssault(SurfaceTool surface, UnitOutline outline, float height)
    {
        // Narrow visual X only; the catalog footprint and height are unchanged.
        float x = outline.RadiusX * 0.82f, z = outline.RadiusZ;
        const float diagonal = 0.70710678f;
        Color Steel(float shade) => new(shade, 0f, 0f);
        Color Paint(float shade) => new(0f, shade, 0f);
        Color Trim(float shade) => new(0f, 0f, shade);
        void Block(float px, float py, float pz, float w, float h, float d, Color mask,
            bool thrust = false, bool foot = false)
        {
            AppendPrism(surface, 4, w * x * diagonal, d * z * diagonal, h * height,
                Mathf.Pi * 0.25f, new Vector3(px * x, py * height, pz * z), mask,
                sideShade: SoldierSideShade, armorMask: true, swingPart: thrust, walkPart: foot);
        }
        void Hull(float px, float py, float pz, float rx, float rz, float h, Color mask)
        {
            AppendPrism(surface, 5, x * rx, z * rz, height * h, outline.Rotation,
                new Vector3(px * x, py * height, pz * z), mask,
                sideShade: SoldierSideShade, armorMask: true);
        }
        // Compact waist, upright chest and high helmet: a biped, not a long cavalry hull.
        Hull(0f, -0.13f, 0.08f, 0.60f, 0.39f, 0.26f, Steel(0.96f));
        Hull(0f, 0.10f, 0.03f, 0.85f, 0.59f, 0.44f, Paint(0.94f));
        Hull(0f, 0.29f, 0.02f, 0.43f, 0.34f, 0.12f, Paint(0.98f));
        Hull(0f, 0.38f, 0.03f, 0.29f, 0.23f, 0.24f, Paint(1f));
        Block(0f, 0.38f, -0.20f, 0.23f, 0.07f, 0.035f, Trim(1f));
        for (int side = -1; side <= 1; side += 2)
        {
            Hull(side * 0.49f, 0.17f, 0.06f, 0.27f, 0.22f, 0.32f, Paint(0.96f));
            Block(side * 0.29f, -0.29f, 0.09f, 0.27f, 0.42f, 0.27f, Steel(0.95f), foot: true);
            Block(side * 0.29f, -0.42f, 0.035f, 0.36f, 0.16f, 0.36f, Paint(0.91f), foot: true);
        }
        // A single vertical spine pack replaces the wide paired rear pods.
        Block(0f, 0.09f, 0.46f, 0.34f, 0.37f, 0.25f, Steel(0.94f));
        Block(0f, 0.20f, 0.585f, 0.14f, 0.16f, 0.035f, Trim(0.88f));
        // Narrow powered dagger with a squared heel and pointed nose, not a diamond lance.
        // Guide and tagged blade remain overlapped through the short strike.
        Block(0f, 0.12f, -0.23f, 0.34f, 0.24f, 0.42f, Steel(1f));
        Block(0f, 0.12f, -0.39f, 0.20f, 0.16f, 0.52f, Paint(0.98f), thrust: true);
        Vector2[] dagger = { new(0f, -1f), new(1f, -0.24f), new(0.66f, 1f),
            new(-0.66f, 1f), new(-1f, -0.24f) };
        AppendPrism(surface, dagger.Length, x * 0.15f, z * 0.34f, height * 0.23f, 0f,
            new Vector3(0f, height * 0.12f, -z * 0.56f), Trim(1f),
            sideShade: SoldierSideShade, armorMask: true, visualOutline: dagger, swingPart: true);
    }

    // =========================================================
    // Precision beam walker: six-sided chassis, four stabilization pads,
    // paired accelerator rails and a fixed lens on the original beam axis.
    private static void AppendPrismLance(SurfaceTool surface, UnitOutline outline, float height)
    {
        float x = outline.RadiusX, z = outline.RadiusZ;
        const float diagonal = 0.70710678f;
        Color Steel(float shade) => new(shade, 0f, 0f);
        Color Paint(float shade) => new(0f, shade, 0f);
        Color Trim(float shade) => new(0f, 0f, shade);
        void Block(float px, float py, float pz, float w, float h, float d, Color mask,
            bool rail = false, bool foot = false)
        {
            AppendPrism(surface, 4, w * x * diagonal, d * z * diagonal, h * height,
                Mathf.Pi * 0.25f, new Vector3(px * x, py * height, pz * z), mask,
                sideShade: SoldierSideShade, armorMask: true, swingPart: rail, walkPart: foot);
        }
        void Hull(float py, float pz, float rx, float rz, float h, Color mask)
        {
            AppendPrism(surface, 6, x * rx, z * rz, height * h, outline.Rotation,
                new Vector3(0f, py * height, pz * z), mask,
                sideShade: SoldierSideShade, armorMask: true);
        }
        Hull(-0.13f, 0.04f, 0.76f, 0.83f, 0.36f, Steel(0.95f));
        // Metal-first main armor; smaller rear plates and emitter retain faction paint.
        Hull(0.10f, 0.04f, 0.92f, 0.89f, 0.36f, Steel(0.98f));
        Hull(0.35f, 0.26f, 0.48f, 0.41f, 0.28f, Paint(0.99f));
        Block(0f, 0.35f, 0.51f, 0.33f, 0.10f, 0.12f, Trim(0.91f));
        for (int side = -1; side <= 1; side += 2)
        {
            float px = side * 0.43f;
            Block(px, 0.16f, 0.07f, 0.34f, 0.22f, 0.92f, Steel(0.96f));
            // Rail travel is lateral on charge and axial on fire. All tagged
            // vertices remain on their own side of the centerline.
            Block(px, 0.34f, -0.14f, 0.22f, 0.24f, 1.18f, Steel(0.97f), rail: true);
            Block(px, 0.47f, -0.16f, 0.095f, 0.045f, 1.06f, Trim(0.98f), rail: true);
            Block(px, 0.33f, -0.72f, 0.17f, 0.20f, 0.10f, Steel(1f), rail: true);
            for (int end = -1; end <= 1; end += 2)
            {
                Block(side * 0.48f, -0.31f, end * 0.32f, 0.25f, 0.28f, 0.26f, Steel(0.94f), foot: true);
                Block(side * 0.48f, -0.42f, end * 0.32f, 0.33f, 0.16f, 0.34f, Paint(0.90f), foot: true);
            }
        }
        // Fixed emitter: combat muzzle is z=-0.92*RadiusZ, ground y=0.85*height.
        // The rest-pose lens face is exactly on that axis; charge orb stays at its old position.
        Block(0f, 0.35f, -0.62f, 0.35f, 0.28f, 0.36f, Steel(0.98f));
        Block(0f, 0.35f, -0.82f, 0.34f, 0.25f, 0.16f, Paint(0.97f));
        Block(0f, 0.35f, -0.90f, 0.23f, 0.18f, 0.04f, Trim(1f));
    }

    // =========================================================
    // Precision infantry: elongated wedge, rear optics pod, and a long
    // centerline laser rifle. Preserve the existing -Z firing axis and height.
    private static void AppendLongMarksman(SurfaceTool surface, UnitOutline outline, float height)
    {
        float x = outline.RadiusX, z = outline.RadiusZ;
        const float diagonal = 0.70710678f;
        Color Steel(float shade) => new(shade, 0f, 0f);
        Color Paint(float shade) => new(0f, shade, 0f);
        Color Trim(float shade) => new(0f, 0f, shade);
        void Block(float px, float py, float pz, float w, float h, float d, Color mask,
            bool recoil = false, bool foot = false)
        {
            AppendPrism(surface, 4, w * x * diagonal, d * z * diagonal, h * height,
                Mathf.Pi * 0.25f, new Vector3(px * x, py * height, pz * z), mask,
                sideShade: SoldierSideShade, armorMask: true, swingPart: recoil, walkPart: foot);
        }
        void Wedge(float py, float pz, float rx, float rz, float h, Color mask)
        {
            AppendPrism(surface, 3, x * rx, z * rz, h * height, outline.Rotation,
                new Vector3(0f, py * height, pz * z), mask,
                sideShade: SoldierSideShade, armorMask: true);
        }

        // Rear-weighted armor and pointed optical helmet, distinct from the carbine archer.
        Wedge(-0.13f, 0.10f, 0.71f, 0.62f, 0.32f, Steel(0.96f));
        Wedge(0.10f, 0.05f, 0.88f, 0.76f, 0.33f, Paint(0.94f));
        Wedge(0.36f, 0.16f, 0.45f, 0.30f, 0.28f, Paint(1f));
        Block(0f, 0.36f, -0.13f, 0.15f, 0.08f, 0.045f, Trim(1f));
        for (int side = -1; side <= 1; side += 2)
        {
            Block(side * 0.37f, 0.04f, 0.22f, 0.30f, 0.30f, 0.29f, Paint(0.91f));
            Block(side * 0.30f, -0.34f, 0.19f, 0.25f, 0.32f, 0.27f, Steel(0.97f), foot: true);
            Block(side * 0.30f, -0.43f, 0.15f, 0.30f, 0.14f, 0.31f, Paint(0.89f), foot: true);
        }
        Block(0f, 0.02f, 0.34f, 0.35f, 0.27f, 0.22f, Steel(0.92f));
        Block(0f, 0.18f, 0.35f, 0.22f, 0.06f, 0.16f, Trim(0.90f));

        // Fixed receiver, optical scope, twin cooling strips and a sliding
        // rifle assembly. The actual projectile launch remains at the old origin.
        Block(0f, 0f, -0.22f, 0.32f, 0.25f, 0.42f, Steel(1f));
        Block(0f, 0.16f, -0.25f, 0.19f, 0.09f, 0.20f, Steel(0.98f));
        Block(0f, 0.16f, -0.35f, 0.13f, 0.065f, 0.035f, Trim(1f));
        Block(0f, 0f, -0.44f, 0.26f, 0.17f, 0.45f, Paint(0.98f), recoil: true);
        Block(0f, 0f, -0.69f, 0.115f, 0.12f, 0.40f, Steel(1f), recoil: true);
        for (int side = -1; side <= 1; side += 2)
            Block(side * 0.079f, 0.015f, -0.53f, 0.035f, 0.10f, 0.24f, Trim(0.88f), recoil: true);
        Block(0f, 0f, -0.86f, 0.095f, 0.10f, 0.065f, Trim(1f), recoil: true);
    }

    // =========================================================
    // Anti-cavalry infantry: wide rear armor and a narrow centerline pike.
    // Keep the authored T-shaped silhouette and forward -Z axis.
    private static void AppendPikeman(SurfaceTool surface, UnitOutline outline, float height)
    {
        float x = outline.RadiusX, z = outline.RadiusZ;
        const float diagonal = 0.70710678f;
        Color Steel(float shade) => new(shade, 0f, 0f);
        Color Paint(float shade) => new(0f, shade, 0f);
        Color Trim(float shade) => new(0f, 0f, shade);
        void Block(float px, float py, float pz, float w, float h, float d, Color mask,
            bool thrust = false, bool foot = false)
        {
            AppendPrism(surface, 4, w * x * diagonal, d * z * diagonal, h * height,
                Mathf.Pi * 0.25f, new Vector3(px * x, py * height, pz * z), mask,
                sideShade: SoldierSideShade, armorMask: true, swingPart: thrust, walkPart: foot);
        }

        // Broad crossbar cuirass, angular helmet and reinforced shoulders.
        Block(0f, -0.14f, 0.49f, 1.10f, 0.34f, 0.58f, Steel(0.95f));
        Block(0f, 0.08f, 0.49f, 1.20f, 0.40f, 0.58f, Paint(0.92f));
        Block(0f, 0.38f, 0.47f, 0.56f, 0.24f, 0.42f, Paint(1f));
        Block(0f, 0.34f, 0.253f, 0.40f, 0.07f, 0.03f, Trim(0.98f));
        for (int side = -1; side <= 1; side += 2)
        {
            Block(side * 0.74f, 0.09f, 0.48f, 0.45f, 0.34f, 0.54f, Paint(0.96f));
            Block(side * 0.34f, -0.32f, 0.51f, 0.36f, 0.36f, 0.30f, Steel(0.95f), foot: true);
            Block(side * 0.34f, -0.42f, 0.49f, 0.48f, 0.16f, 0.37f, Paint(0.91f), foot: true);
            Block(side * 0.27f, 0.02f, 0.32f, 0.22f, 0.20f, 0.22f, Steel(0.98f));
        }
        // A telescoping central grip and energized spearhead. Moving shaft
        // overlaps the fixed guide at both ends of its short attack stroke.
        Block(0f, 0.03f, 0.16f, 0.43f, 0.25f, 0.54f, Steel(0.98f));
        Block(0f, 0.03f, -0.25f, 0.15f, 0.12f, 0.98f, Steel(1f), thrust: true);
        Block(0f, 0.03f, -0.33f, 0.27f, 0.18f, 0.18f, Paint(0.97f), thrust: true);
        AppendPrism(surface, 4, x * 0.15f, z * 0.17f, height * 0.15f, 0f,
            new Vector3(0f, height * 0.03f, -z * 0.66f), Trim(1f),
            sideShade: SoldierSideShade, armorMask: true, swingPart: true);
    }

    // =========================================================
    // Compact demolition walker. Keep both ends of the H open: two side
    // housings connected by a central crossbar, with twin sliding rams (-Z).
    private static void AppendMobileGenerator(SurfaceTool surface, UnitOutline outline, float height)
    {
        const float diagonal = 0.70710678f;
        float x = outline.RadiusX, z = outline.RadiusZ;
        Color Steel(float shade) => new(shade, 0f, 0f);
        Color Paint(float shade) => new(0f, shade, 0f);
        Color Trim(float shade) => new(0f, 0f, shade);
        void Hull(float y, float r, float h, Color mask) =>
            AppendPrism(surface, 6, x * r, z * r, height * h, outline.Rotation,
                Vector3.Up * (height * y), mask, sideShade: SoldierSideShade, armorMask: true);
        void Block(float px, float py, float pz, float w, float h, float d, Color mask) =>
            AppendPrism(surface, 4, w * x * diagonal, d * z * diagonal, h * height,
                Mathf.Pi * 0.25f, new Vector3(px * x, py * height, pz * z), mask,
                sideShade: SoldierSideShade, armorMask: true);

        // Compact hexagonal armored carrier, with four grounded drive pods.
        Hull(-0.19f, 0.77f, 0.38f, Steel(0.72f));
        Hull(0.08f, 0.92f, 0.37f, Paint(0.92f));
        Hull(0.29f, 0.75f, 0.16f, Steel(0.98f));
        Hull(0.43f, 0.49f, 0.16f, Steel(0.63f));
        Hull(0.53f, 0.39f, 0.10f, Paint(0.99f));
        for (int side = -1; side <= 1; side += 2)
        {
            for (int end = -1; end <= 1; end += 2)
            {
                Block(side * 0.50f, -0.33f, end * 0.38f, 0.30f, 0.34f, 0.32f, Steel(0.55f));
                Block(side * 0.50f, -0.14f, end * 0.38f, 0.33f, 0.13f, 0.35f, Paint(0.89f));
            }
            // Radial emitter pylons leave gaps so the central core is visible.
            Block(side * 0.46f, 0.52f, 0f, 0.19f, 0.40f, 0.25f, Steel(0.94f));
            Block(0f, 0.52f, side * 0.46f, 0.25f, 0.40f, 0.19f, Steel(0.94f));
            Block(side * 0.46f, 0.76f, 0f, 0.22f, 0.13f, 0.24f, Paint(0.98f));
            Block(0f, 0.76f, side * 0.46f, 0.24f, 0.13f, 0.22f, Paint(0.98f));
            Block(side * 0.46f, 0.84f, 0f, 0.10f, 0.045f, 0.11f, Trim(1f));
            Block(0f, 0.84f, side * 0.46f, 0.11f, 0.045f, 0.10f, Trim(1f));
            for (int vent = -1; vent <= 1; vent++)
                Block(side * 0.69f, 0.20f, vent * 0.14f, 0.09f, 0.075f, 0.09f, Steel(0.38f));
        }
        // Same animated reactor geometry and UV contract as the stationary tower.
        // Keep it last so its special UVs cannot leak into ordinary armor.
        ShieldReactorGeometry.Append(surface, Vector3.Up * (height * 0.76f),
            new Vector3(x * 0.29f, height * 0.52f, z * 0.29f), Colors.White);
    }

    // =========================================================
    private static void AppendSiegeRam(SurfaceTool surface, UnitOutline outline, float height)
    {
        const float corner = 0.70710678f;
        float x = outline.RadiusX * corner, z = outline.RadiusZ * corner;
        Color Steel(float shade) => new(shade, 0f, 0f);
        Color Paint(float shade) => new(0f, shade, 0f);
        Color Trim(float shade) => new(0f, 0f, shade);
        void Block(float px, float py, float pz, float width, float thickness, float depth, Color material, bool piston = false, bool lengthenRear = false)
        {
            // Stretch the chassis/tracks toward +Z only. The front edge, hydraulic
            // guide, piston, contact face and their attack alignment stay unchanged.
            if (lengthenRear)
            {
                pz += depth * 0.06f;
                depth *= 1.12f;
            }
            AppendPrism(surface, 4, width * x * corner, depth * z * corner, thickness * height,
                Mathf.Pi * 0.25f, new Vector3(px * x, py * height, pz * z), material,
                sideShade: SoldierSideShade, armorMask: true, swingPart: piston);
        }
        Block(0f, -0.18f, 0.08f, 1.75f, 0.42f, 1.62f, Steel(0.8f), lengthenRear: true);
        Block(0f, 0.18f, 0.22f, 1.34f, 0.54f, 1.20f, Steel(0.96f), lengthenRear: true);
        Block(0f, 0.46f, 0.25f, 0.76f, 0.08f, 0.52f, Paint(0.92f), lengthenRear: true);
        for (int side = -1; side <= 1; side += 2)
        {
            Block(side * 0.76f, -0.33f, 0.07f, 0.45f, 0.34f, 1.8f, Steel(0.36f), lengthenRear: true);
            Block(side * 0.77f, -0.04f, 0.15f, 0.42f, 0.22f, 1.58f, Paint(0.9f), lengthenRear: true);
            Block(side * 0.30f, 0.04f, -0.48f, 0.18f, 0.25f, 0.62f, Steel(0.85f));
        }
        Block(0f, 0.04f, -0.48f, 0.29f, 0.17f, 0.86f, Steel(1f), piston: true);
        Block(0f, 0.04f, -0.89f, 0.94f, 0.38f, 0.22f, Steel(0.84f), piston: true);
        Block(0f, 0.15f, -0.99f, 0.67f, 0.065f, 0.024f, Trim(0.9f), piston: true);
    }

    // =========================================================
    // Tracked siege chassis with a central armored turret and long cannon.
    // =========================================================
    // =========================================================
    // Live infantry LODs retain the canonical faction/animation UV masks.
    // Legacy primitive visual toggles already use inexpensive geometry;
    // do not replace their unmasked silhouette with enhanced robot assets.
    internal static Mesh CreateInfantryLod(UnitStats type, Material material, bool minimal)
    {
        if (material is not ShaderMaterial armor || !armor.GetShaderParameter("use_two_tone_armor").AsBool())
            return null;

        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetMaterial(material);
        const float diagonal = .70710678f;
        bool square = type.Id == RuntimeUnitCatalog.SquareId || type.Id == RuntimeUnitCatalog.InterceptorId;
        float x = type.Outline.RadiusX * (square ? diagonal : type.Id == RuntimeUnitCatalog.ObliteratorId ? .82f : 1f);
        float z = type.Outline.RadiusZ * (square ? diagonal : 1f);
        float h = type.Height;

        Color Steel(float shade) => new(shade, 0f, 0f);
        Color Paint(float shade) => new(0f, shade, 0f);
        Color Trim(float shade) => new(0f, 0f, shade);
        void Piece(int sides, float rx, float rz, float py, float px, float pz, float height,
            float rotation, Color mask, bool swing = false, bool foot = false)
        {
            var center = new Vector3(px * x, py * h, pz * z);
            if (minimal)
                AppendFlatInfantryLodPrism(surface, sides, rx * x, rz * z, height * h, rotation,
                    center, mask, swing, foot);
            else
                AppendPrism(surface, sides, rx * x, rz * z, height * h, rotation,
                    center, mask, sideShade: SoldierSideShade, armorMask: true, swingPart: swing, walkPart: foot);
        }
        void Block(float px, float py, float pz, float width, float height, float depth, Color mask,
            bool swing = false, bool foot = false) =>
            Piece(4, width * diagonal, depth * diagonal, py, px, pz, height, Mathf.Pi * .25f, mask, swing, foot);

        switch (type.Id)
        {
            case RuntimeUnitCatalog.CircleId:
                // Rounded faction shell and helmet, two boots, one asymmetric sword.
                // Merge the chest/neck, omit the tiny chest light and blade trim.
                Piece(8, minimal ? .81f : .55f, minimal ? .73f : .58f,
                    -.055f, 0f, 0f, .61f, -Mathf.Pi * .5f, Paint(.91f));
                Piece(minimal ? 6 : 8, .62f, .62f, .375f, 0f, 0f, .25f,
                    -Mathf.Pi * .5f, Paint(1f));
                for (int side = -1; side <= 1; side += 2)
                {
                    if (!minimal)
                        Block(side * .69f, .04f, .02f, .34f, .37f, .48f, Paint(.92f));
                    Block(side * .27f, -.38f, -.10f, .36f, .24f, .50f, Steel(.95f), foot: true);
                }
                if (!minimal)
                    Block(.65f, -.18f, -.13f, .25f, .22f, .48f, Steel(.95f), swing: true);
                Block(.56f, -.20f, -.55f, .16f, .16f, .46f, Trim(1f), swing: true);
                break;

            case RuntimeUnitCatalog.InterceptorId:
            case RuntimeUnitCatalog.SquareId:
                // Broad square armor, compact helmet, left shield and right hammer.
                // Keep the width distinction from Circle even without shoulder pieces.
                Block(0f, -.025f, .08f, minimal ? 1.92f : 1.22f, .55f, 1.20f, Paint(.91f));
                Block(0f, .36f, -.08f, .82f, .28f, .86f, Paint(1f));
                for (int side = -1; side <= 1; side += 2)
                {
                    if (!minimal)
                        Block(side * .75f, .07f, .08f, .46f, .38f, .78f, Paint(.96f));
                    Block(side * .33f, -.34f, .02f, .52f, .32f, .70f, Steel(.95f), foot: true);
                }
                Block(-.49f, -.02f, -.83f, .90f, .66f, .28f, Paint(.91f));
                if (!minimal)
                    Block(.69f, -.16f, -.39f, .18f, .17f, .76f, Steel(.95f), swing: true);
                Block(.69f, -.14f, -.78f, .53f, .31f, .34f, Paint(.95f), swing: true);
                if (type.Id == RuntimeUnitCatalog.InterceptorId)
                    AppendInterceptorLauncher(surface, h, minimal ? 4 : 6, simplified: true);
                break;

            case RuntimeUnitCatalog.TriangleId:
                // Preserve the actual triangular orientation and centerline
                // carbine muzzle at -0.89 * z; no change to the shot path.
                if (!minimal)
                    Piece(3, .70f, .70f, -.14f, 0f, 0f, .30f, type.Outline.Rotation, Steel(.95f));
                Piece(3, .88f, .88f, minimal ? -.025f : .08f, 0f, 0f,
                    minimal ? .53f : .32f, type.Outline.Rotation, Paint(.93f));
                Piece(3, .49f, .49f, .36f, 0f, .13f, .28f, type.Outline.Rotation, Paint(1f));
                for (int side = -1; side <= 1; side += 2)
                {
                    Block(side * .27f, -.36f, .17f, .22f, .28f, .34f, Steel(.95f), foot: true);
                    if (!minimal)
                        Block(side * .43f, .03f, .23f, .25f, .25f, .29f, Paint(.88f));
                }
                if (!minimal)
                    Block(0f, 0f, -.30f, .28f, .24f, .42f, Steel(1f));
                Block(0f, 0f, -.59f, .16f, .14f, .60f, Steel(1f), swing: true);
                break;

            case RuntimeUnitCatalog.PentagonId:
                // Pointed five-sided elite shell, compact helmet, paired boots
                // and the diagonal axe. Retain the shared shoulder-pivot tags.
                Piece(5, minimal ? .78f : .73f, minimal ? .78f : .73f,
                    -.025f, 0f, .06f, .60f, type.Outline.Rotation, Paint(.92f));
                Piece(5, .31f, .31f, .38f, 0f, .13f, .24f, type.Outline.Rotation, Paint(1f));
                for (int side = -1; side <= 1; side += 2)
                {
                    if (!minimal)
                        Piece(5, .29f, .29f, .11f, side * .49f, .08f, .32f,
                            type.Outline.Rotation + side * .30f, Paint(.97f));
                    Block(side * .32f, -.33f, .01f, .40f, .34f, .58f, Steel(.95f), foot: true);
                }
                Piece(4, .15f * diagonal, .69f * diagonal, .24f, .34f, -.29f, .13f,
                    Mathf.Pi * .25f - .42f, Steel(.98f), swing: true);
                Piece(5, .25f, .19f, .24f, .22f, -.55f, .16f,
                    type.Outline.Rotation - .20f, Paint(.97f), swing: true);
                break;

            case RuntimeUnitCatalog.HexagonId:
                // Broad hexagonal siege body, raised command head and large
                // cleaving blade. Preserve height, planted boots and swing tags.
                Piece(6, minimal ? .85f : .66f, minimal ? .81f : .66f,
                    -.025f, 0f, .07f, .61f, type.Outline.Rotation, Paint(.91f));
                Piece(6, .33f, .33f, .38f, 0f, .15f, .24f, type.Outline.Rotation, Paint(1f));
                for (int side = -1; side <= 1; side += 2)
                {
                    if (!minimal)
                        Piece(6, .29f, .29f, .04f, side * .54f, .10f, .37f,
                            type.Outline.Rotation, Paint(.96f));
                    Block(side * .39f, -.32f, -.03f, .46f, .36f, .66f, Steel(.95f), foot: true);
                }
                Piece(4, .18f * diagonal, .69f * diagonal, .27f, .18f, -.29f, .14f,
                    Mathf.Pi * .25f + .55f, Steel(1f), swing: true);
                Piece(6, .31f, .22f, .27f, .35f, -.59f, .16f, .30f,
                    Paint(.96f), swing: true);
                break;

            case RuntimeUnitCatalog.LongTriangleId:
                // Rear-weighted precision wedge, distinct from the shorter Archer.
                // Keep the long rifle's centerline and original muzzle endpoint.
                if (!minimal)
                    Piece(3, .71f, .62f, -.13f, 0f, .10f, .32f, type.Outline.Rotation, Steel(.96f));
                Piece(3, .88f, .76f, minimal ? -.0125f : .10f, 0f, .05f,
                    minimal ? .555f : .33f, type.Outline.Rotation, Paint(.94f));
                Piece(3, .45f, .30f, .36f, 0f, .16f, .28f, type.Outline.Rotation, Paint(1f));
                for (int side = -1; side <= 1; side += 2)
                {
                    if (!minimal)
                        Block(side * .37f, .04f, .22f, .30f, .30f, .29f, Paint(.91f));
                    Block(side * .30f, -.34f, .15f, .30f, .32f, .31f, Steel(.97f), foot: true);
                }
                Block(0f, 0f, -.22f, .32f, .25f, .42f, Steel(1f));
                if (!minimal)
                    Block(0f, .16f, -.25f, .19f, .09f, .20f, Steel(.98f));
                // One sliding rifle replaces the small cooling strips and muzzle cap.
                Block(0f, 0f, -.55625f, minimal ? .14f : .17f, .14f, .6725f,
                    Steel(1f), swing: true);
                break;

            case RuntimeUnitCatalog.PikemanId:
                // The rear crossbar and long centerline spear form the T silhouette.
                // Keep the spearhead and shaft in the existing thrust animation.
                Block(0f, -.015f, .49f, minimal ? 1.93f : 1.20f, .59f, .58f, Paint(.92f));
                Block(0f, .38f, .47f, .56f, .24f, .42f, Paint(1f));
                for (int side = -1; side <= 1; side += 2)
                {
                    if (!minimal)
                        Block(side * .74f, .09f, .48f, .45f, .34f, .54f, Paint(.96f));
                    Block(side * .34f, -.33f, .49f, .48f, .34f, .37f, Steel(.95f), foot: true);
                }
                Block(0f, .03f, .16f, .43f, .25f, .54f, Steel(.98f));
                Block(0f, .03f, -.25f, .15f, .12f, .98f, Steel(1f), swing: true);
                Piece(4, .15f, .17f, .03f, 0f, -.66f, .15f, 0f, Trim(1f), swing: true);
                break;

            case RuntimeUnitCatalog.BreacherId:
                // Preserve the open H: central crossbeam, independent side
                // drive pods and twin rams. Never fill the front/rear notches.
                Block(0f, -.07f, 0f, 1.48f, .46f, .44f, Steel(.96f));
                Block(0f, .26f, 0f, .86f, .48f, .42f, Paint(.94f));
                for (int side = -1; side <= 1; side += 2)
                {
                    float px = side * .67f;
                    if (minimal)
                        Block(px, .06f, .09f, .64f, .78f, 1.46f, Paint(.94f));
                    else
                    {
                        Block(px, -.09f, .09f, .64f, .48f, 1.46f, Steel(.93f));
                        Block(px, .22f, .15f, .62f, .46f, 1.34f, Paint(.94f));
                        Block(px, .08f, -.42f, .52f, .43f, .50f, Steel(.97f));
                    }
                    // Moving shaft and impact pad remain separate from fixed pods.
                    Block(px, .08f, -.57f, .29f, .23f, .55f, Steel(1f), swing: true);
                    Block(px, .08f, -.76f, .59f, .46f, .22f, Paint(.98f), swing: true);
                    // Four individual feet preserve the diagonal-pair walking tags.
                    for (int end = -1; end <= 1; end += 2)
                        Block(px, -.35f, end * .38f, .55f, .30f, .38f, Steel(.95f), foot: true);
                }
                break;

            case RuntimeUnitCatalog.DiamondId:
                // Cavalry faces +X (unlike the other infantry). Retain the
                // long diamond shell, four galloping feet and +X thrust lance.
                if (!minimal)
                    Piece(4, .69f, .72f, -.08f, -.10f, 0f, .26f, 0f, Steel(.95f));
                Piece(4, .77f, .88f, minimal ? .015f : .09f, -.09f, 0f,
                    minimal ? .45f : .30f, 0f, Paint(.94f));
                Piece(4, .29f, .34f, .37f, -.06f, 0f, .26f, 0f, Paint(1f));
                for (int front = -1; front <= 1; front += 2)
                for (int side = -1; side <= 1; side += 2)
                {
                    if (!minimal)
                        Block(front * .30f, -.09f, side * .37f, .22f, .26f, .22f, Steel(.95f));
                    Block(front * .30f, -.33f, side * .37f, .23f, .34f, .23f,
                        Steel(.95f), foot: true);
                }
                Block(.29f, .15f, 0f, .30f, .21f, .22f, Steel(1f));
                Block(.46f, .15f, 0f, .40f, .11f, .10f, Paint(.97f), swing: true);
                Piece(4, .18f, .085f, .15f, .72f, 0f, .10f, 0f, Trim(1f), swing: true);
                break;

            case RuntimeUnitCatalog.RallyCommanderId:
                // Pentagon-based support unit: the tall rear mast and faction
                // pennant are essential at distance, not disposable decoration.
                Piece(5, minimal ? .78f : .73f, minimal ? .78f : .73f,
                    -.025f, 0f, .06f, .60f, type.Outline.Rotation, Paint(.92f));
                Piece(5, .31f, .31f, .38f, 0f, .13f, .24f, type.Outline.Rotation, Paint(1f));
                for (int side = -1; side <= 1; side += 2)
                {
                    if (!minimal)
                        Piece(5, .29f, .29f, .11f, side * .49f, .08f, .32f,
                            type.Outline.Rotation + side * .30f, Paint(.97f));
                    Block(side * .32f, -.33f, .01f, .40f, .34f, .58f, Steel(.95f), foot: true);
                }
                // Preserve the canonical mast/cap height and attachment to the
                // body. A single broader painted panel replaces the two flags.
                Block(0f, minimal ? .9825f : .93f, .43f, .10f,
                    minimal ? 1.555f : 1.45f, .12f, Steel(1f));
                Block(.31f, 1.42f, .43f, .65f, .31f, .09f, Paint(1f));
                if (!minimal)
                    Block(0f, 1.68f, .43f, .20f, .16f, .20f, Trim(1f));
                Block(.55f, -.17f, -.19f, .29f, .31f, .48f, Steel(.96f));
                break;

            case RuntimeUnitCatalog.PrismLanceId:
                // Metal-first elongated six-sided hull and two moving rails.
                // Keep the emitter's exact -0.92*z / +0.35*h muzzle.
                if (!minimal)
                    Piece(6, .76f, .83f, -.13f, 0f, .04f, .36f, type.Outline.Rotation, Steel(.95f));
                Piece(6, .92f, .89f, minimal ? -.015f : .10f, 0f, .04f,
                    minimal ? .59f : .36f, type.Outline.Rotation, Steel(.98f));
                Piece(6, .48f, .41f, .35f, 0f, .26f, .28f, type.Outline.Rotation, Paint(.99f));
                for (int side = -1; side <= 1; side += 2)
                {
                    float px = side * .43f;
                    if (!minimal)
                        Block(px, .16f, .07f, .34f, .22f, .92f, Steel(.96f));
                    Block(px, .34f, -.14f, .22f, .24f, 1.18f, Steel(.97f), swing: true);
                    // Keep the luminous strips on both tiers: they move with the rails.
                    Block(px, .47f, -.16f, .095f, .045f, 1.06f, Trim(.98f), swing: true);
                    for (int end = -1; end <= 1; end += 2)
                        Block(side * .48f, -.36f, end * .32f, .33f, .28f, .34f, Steel(.94f), foot: true);
                }
                Block(0f, .35f, -.66f, .35f, .28f, .44f, Steel(.98f));
                Block(0f, .35f, -.90f, .23f, .18f, .04f, Trim(1f));
                break;

            case RuntimeUnitCatalog.ObliteratorId:
                // Keep the canonical narrower visual X, upright pentagonal
                // chest, two feet, spine pack and central thrusting dagger.
                if (!minimal)
                    Piece(5, .60f, .39f, -.13f, 0f, .08f, .26f, type.Outline.Rotation, Steel(.96f));
                Piece(5, .85f, .59f, minimal ? .03f : .10f, 0f, .03f,
                    minimal ? .58f : .44f, type.Outline.Rotation, Paint(.94f));
                Piece(5, .29f, .23f, .38f, 0f, .03f, .24f, type.Outline.Rotation, Paint(1f));
                for (int side = -1; side <= 1; side += 2)
                {
                    if (!minimal)
                        Piece(5, .27f, .22f, .17f, side * .49f, .06f, .32f,
                            type.Outline.Rotation, Paint(.96f));
                    Block(side * .29f, -.29f, .055f, .36f, .42f, .36f, Steel(.95f), foot: true);
                }
                Block(0f, .09f, .46f, .34f, .37f, .25f, Steel(.94f));
                Block(0f, .12f, -.23f, .34f, .24f, .42f, Steel(1f));
                Block(0f, .12f, -.39f, .20f, .16f, .52f, Paint(.98f), swing: true);
                Piece(5, .15f, .34f, .12f, 0f, -.56f, .23f, -Mathf.Pi * .5f, Trim(1f), swing: true);
                break;

            case RuntimeUnitCatalog.MobileGeneratorId:
                // Hexagonal carrier, four separate drive pods, four radial
                // emitter pylons and the shared animated central reactor.
                // Preserve the original core bounds and surrounding clear gap.
                Piece(6, .77f, .77f, -.19f, 0f, 0f, .38f, type.Outline.Rotation, Steel(.72f));
                Piece(6, .92f, .92f, minimal ? .13f : .08f, 0f, 0f,
                    minimal ? .47f : .37f, type.Outline.Rotation, Paint(.92f));
                if (!minimal)
                    Piece(6, .75f, .75f, .29f, 0f, 0f, .16f, type.Outline.Rotation, Steel(.98f));
                Piece(6, .49f, .49f, .46f, 0f, 0f, .24f, type.Outline.Rotation, Steel(.85f));
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int end = -1; end <= 1; end += 2)
                        Block(side * .50f, -.30f, end * .38f, .33f, .40f, .35f, Steel(.55f));
                    // Keep the four distinct pylons, not a closed cage.
                    Block(side * .46f, minimal ? .58f : .52f, 0f, .19f,
                        minimal ? .52f : .40f, .25f, Steel(.94f));
                    Block(0f, minimal ? .58f : .52f, side * .46f, .25f,
                        minimal ? .52f : .40f, .19f, Steel(.94f));
                    if (!minimal)
                    {
                        Block(side * .46f, .76f, 0f, .22f, .13f, .24f, Paint(.98f));
                        Block(0f, .76f, side * .46f, .24f, .13f, .22f, Paint(.98f));
                    }
                }
                // Reactor UV range is distinct from ordinary armor and motion tags.
                // Emit it last as on LOD0; keep the animated shader contract.
                ShieldReactorGeometry.Append(surface, Vector3.Up * (h * .76f),
                    new Vector3(x * .29f, h * .52f, z * .29f), Colors.White, minimal ? 6 : 8);
                break;

            default:
                return null;
        }
        return surface.Commit();
    }

    // Minimal tier uses flat convex prisms: 2*n side triangles and 2*(n-2)
    // cap triangles, no chamfer bands or cap-center vertices. The existing
    // face shading, Godot winding and mask/tag encoding remain identical.
    private static void AppendFlatInfantryLodPrism(SurfaceTool surface, int sides, float rx, float rz,
        float height, float rotation, Vector3 center, Color mask, bool swing, bool foot)
    {
        var top = new Vector3[sides];
        var bottom = new Vector3[sides];
        for (int i = 0; i < sides; i++)
        {
            float angle = rotation + i * Mathf.Tau / sides;
            var radial = new Vector3(Mathf.Cos(angle) * rx, 0f, Mathf.Sin(angle) * rz);
            top[i] = center + radial + Vector3.Up * (height * .5f);
            bottom[i] = center + radial + Vector3.Down * (height * .5f);
        }
        for (int i = 1; i < sides - 1; i++)
        {
            AddTriangle(surface, top[0], top[i + 1], top[i], Vector3.Up, mask,
                armorMask: true, swingPart: swing, walkPart: foot);
            AddTriangle(surface, bottom[0], bottom[i], bottom[i + 1], Vector3.Down, BottomTint * mask,
                armorMask: true, swingPart: swing, walkPart: foot);
        }
        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;
            Vector3 edge = top[next] - top[i];
            Vector3 outward = new Vector3(edge.Z, 0f, -edge.X).Normalized();
            AddQuad(surface, bottom[i], top[i], top[next], bottom[next], outward,
                SideTint(outward) * mask * SoldierSideShade,
                armorMask: true, swingPart: swing, walkPart: foot);
        }
    }

    // Reduced live Tank meshes reuse the canonical armor material and turret tags.
    internal static Mesh CreateTankLod(UnitStats type, Material material, bool minimal)
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetMaterial(material);
        const float diagonal = .70710678f;
        float x = type.Outline.RadiusX * diagonal, z = type.Outline.RadiusZ * diagonal;
        float h = type.Height;

        void Block(float px, float py, float pz, float width, float height, float length, Color mask, int turretPart = 0)
        {
            AppendPrism(surface, 4, width * x * diagonal, length * z * diagonal, height * h,
                Mathf.Pi * .25f, new Vector3(px * x, py * h, pz * z), mask,
                sideShade: SoldierSideShade, armorMask: true, turretPart: turretPart);
        }

        Vector2[] hull = { new(-.64f, -1f), new(.64f, -1f), new(1f, -.52f),
            new(1f, 1f), new(-1f, 1f), new(-1f, -.52f) };
        if (minimal)
        {
            Block(0f, -.19f, .10f, 1.97f, .61f, 1.74f, new Color(.72f, 0f, 0f));
        }
        else
        {
            AppendPrism(surface, hull.Length, x * .82f, z * .80f, h * .59f, 0f,
                new Vector3(0f, -.115f * h, .095f * z), new Color(.89f, 0f, 0f),
                sideShade: SoldierSideShade, visualOutline: hull, armorMask: true);
            for (int side = -1; side <= 1; side += 2)
                Block(side * .77f, -.31f, .10f, .43f, .37f, 1.74f, new Color(.42f, 0f, 0f));
            Block(0f, .17f, -.39f, 1.08f, .09f, .46f, new Color(0f, .82f, 0f));
        }
        Block(0f, .32f, .17f, .96f, .39f, .81f, new Color(.74f, .22f, 0f), turretPart: 1);
        Block(0f, .34f, -.56f, .23f, .17f, 1.20f, new Color(.94f, 0f, 0f), turretPart: 2);
        return surface.Commit();
    }

    // =========================================================
    // Reduced vehicle meshes use the same authored mount dimensions and
    // material channels as the canonical meshes, including recoil tags.
    internal static Mesh CreateArmoredVehicleLod(UnitStats type, UnitDefinition unit, Material material, bool minimal)
    {
        if (unit == null || material is not ShaderMaterial armor ||
            !armor.GetShaderParameter("use_two_tone_armor").AsBool()) return null;
        bool artillery = type.Id == RuntimeUnitCatalog.ChevronId;
        bool light = type.Id == RuntimeUnitCatalog.LightTankId;
        bool destroyer = type.Id == RuntimeUnitCatalog.TankDestroyerId;
        if (!artillery && !light && !destroyer) return null;

        // Custom additional/compact mounts have no authored low-detail model.
        // Preserve those edited definitions on the canonical path instead.
        var mount = PrimaryMount(unit);
        int mountCount = unit.RocketMounts?.Count ?? 0;
        if (artillery ? mountCount != 0 || !type.Outline.IsChevron
            : mountCount != 1 || mount == null || mount.Model != TurretModel.Integrated)
            return null;

        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetMaterial(material);
        const float diagonal = .70710678f;
        var outline = type.Outline;
        float x = outline.RadiusX * (artillery ? 1f : diagonal);
        float z = outline.RadiusZ * (artillery ? 1f : diagonal);
        float h = type.Height;
        Color Steel(float shade) => new(shade, 0f, 0f);
        Color Paint(float shade) => new(0f, shade, 0f);

        void Box(Vector3 center, Vector3 size, Color mask, int part = 0,
            float pitch = 0f, float yaw = 0f, float variant = 0f) =>
            AppendPrism(surface, 4, size.X * diagonal, size.Z * diagonal, size.Y,
                Mathf.Pi * .25f, center, mask, sideShade: SoldierSideShade,
                armorMask: true, turretPart: part, pitch: pitch, yaw: yaw, armorVariant: variant);
        void Block(float px, float py, float pz, float width, float height, float depth,
            Color mask, float variant = 0f) =>
            Box(new Vector3(px * x, py * h, pz * z),
                new Vector3(width * x, height * h, depth * z), mask, variant: variant);
        void Plate(float py, float pz, float rx, float height, float rz, Color mask, Vector2[] points) =>
            AppendPrism(surface, points.Length, rx * x, rz * z, height * h, 0f,
                new Vector3(0f, py * h, pz * z), mask,
                sideShade: SoldierSideShade, armorMask: true, visualOutline: points);

        if (artillery)
        {
            // Keep the original chevron outline and elevated barrel axis.
            // Omit small shoulder/trim pieces, not the recognizable chassis.
            AppendPrism(surface, outline.Sides, x, z, .78f * h, outline.Rotation,
                Vector3.Down * h * .11f, Paint(.86f), customOutline: outline,
                sideShade: SoldierSideShade, armorMask: true);
            if (!minimal)
                for (int side = -1; side <= 1; side += 2)
                    Box(new Vector3(side * x * .49f, h * .34f, -x * .10f),
                        new Vector3(x * .29f, h * .18f, x * .87f), Steel(1f),
                        yaw: -side * Mathf.Pi * .25f);
            Vector3 start = outline.ArtilleryBarrelMount(h);
            Vector3 tip = outline.ArtilleryBarrelTip(h);
            Vector3 axis = (tip - start).Normalized();
            float length = outline.BarrelLength, width = outline.BarrelWidth;
            Box(new Vector3(0f, .31f * h, start.Z + x * .06f),
                new Vector3(x * .53f, h * .23f, x * .48f), Steel(.98f));
            Box((start + tip) * .5f, new Vector3(width, h * .24f, length),
                Steel(1f), pitch: outline.ChevronBarrelElevation);
            if (!minimal)
                Box(start + axis * (length * .16f),
                    new Vector3(width * 1.48f, h * .35f, length * .30f),
                    Paint(.77f), pitch: outline.ChevronBarrelElevation);
            return surface.Commit();
        }

        Vector2[] hull = light
            ? new Vector2[] { new(-.28f,-1f), new(.28f,-1f), new(1f,-.18f),
                new(.70f,1f), new(-.70f,1f), new(-1f,-.18f) }
            : new Vector2[] { new(-.53f,-1f), new(.53f,-1f), new(1f,-.48f),
                new(1f,1f), new(-1f,1f), new(-1f,-.48f) };

        if (light)
        {
            Plate(-.14f, .02f, .80f, .60f, .85f, Steel(.90f), hull);
            if (!minimal)
                Plate(.16f, -.39f, .46f, .11f, .39f, Paint(1f), hull);
            else
                Block(0f, .16f, -.39f, .78f, .11f, .60f, Paint(1f));
        }
        else
        {
            // Broad, low metal-dominant casemate. Never substitute a rotating
            // tank-shaped turret for the fixed roof and limited-traverse mantlet.
            Plate(-.16f, .02f, .92f, .58f, .94f, Steel(.92f), hull);
            Plate(.18f, -.13f, .79f, .32f, .78f, Steel(.96f), hull);
            Block(0f, .355f, .07f, .60f, .06f, .50f, Paint(.98f));
        }
        for (int side = -1; side <= 1; side += 2)
        {
            Block(side * (light ? .74f : .76f), -.31f, .025f,
                light ? .50f : .48f, .38f, light ? 1.90f : 1.92f,
                light ? Steel(.39f) : Steel(.92f), variant: destroyer ? .125f : 0f);
            if (!minimal)
                Block(side * (light ? .74f : .76f), -.035f, -.12f, .43f, .15f, 1.18f, Paint(.96f));
        }

        float scale = UnitOutline.EffectiveSize(unit);
        Vector3 pivot = mount.Position * scale;
        Vector3 muzzle = mount.MuzzleOffset * scale;
        float barrelLength = Mathf.Max(.05f, -muzzle.Z);
        if (light)
        {
            Box(pivot + new Vector3(0f, -.04f, 0f) * scale,
                new Vector3(1.04f, .34f, 1.24f) * scale, Steel(.91f), 1);
            if (!minimal)
                Box(pivot + new Vector3(0f, .14f, .06f) * scale,
                    new Vector3(.80f, .08f, .86f) * scale, Paint(.96f), 1);
            Box(pivot + new Vector3(muzzle.X, muzzle.Y, -barrelLength * .5f),
                new Vector3(.085f * scale, .085f * scale, barrelLength), Steel(.92f), 2);
            if (!minimal)
                Box(pivot + new Vector3(muzzle.X, muzzle.Y, -barrelLength * .19f),
                    new Vector3(.16f * scale, .14f * scale, barrelLength * .30f), Steel(.78f), 2);
        }
        else
        {
            Box(pivot, new Vector3(.76f, .46f, .56f) * scale, Steel(.67f), 1);
            float rearExtension = .65f * scale;
            Box(pivot + new Vector3(muzzle.X, muzzle.Y, (rearExtension - barrelLength) * .5f),
                new Vector3(.22f * scale, .20f * scale, barrelLength + rearExtension), Steel(.97f), 2);
            // Preserve the massive sleeve and muzzle brake at both tiers.
            float sleeveFront = -barrelLength * .38f;
            Box(pivot + new Vector3(muzzle.X, muzzle.Y, (rearExtension + sleeveFront) * .5f),
                new Vector3(.36f * scale, .49f * scale, rearExtension - sleeveFront), Steel(.82f), 2);
            Box(pivot + new Vector3(muzzle.X, muzzle.Y, -barrelLength + .115f * scale),
                new Vector3(.40f, .32f, .23f) * scale, Steel(.85f), 2, variant: .25f);
        }
        return surface.Commit();
    }

    // =========================================================
    // Heavy vehicle LODs retain their role silhouettes and authored mount poses.
    // The Dreadnaught's live weapons are separate; static wreck/preview meshes
    // include those same weapons in their rest poses.
    internal static Mesh CreateHeavyVehicleLod(UnitStats type, UnitDefinition unit, Material material,
        bool minimal, bool includeIndependent)
    {
        if (unit == null || material is not ShaderMaterial armor ||
            !armor.GetShaderParameter("use_two_tone_armor").AsBool()) return null;
        bool ram = type.Id == RuntimeUnitCatalog.SiegeRamId;
        bool twin = type.Id == RuntimeUnitCatalog.TwinRocketLauncherId;
        bool dread = type.Id == RuntimeUnitCatalog.DreadnaughtId;
        if (!ram && !twin && !dread) return null;
        if ((twin && !type.Outline.IsDeepFork) || (dread && !type.Outline.IsDreadnaught)) return null;
        if (ram && (unit.RocketMounts?.Count ?? 0) != 0) return null;
        foreach (var mount in unit.RocketMounts ?? new())
            if (mount == null || mount.ReplacePrimaryWeapon || mount.AttachToPrimaryTurret ||
                (twin && (mount.IndependentAim || mount.TwinMinigunModel)) ||
                (dread && !mount.IndependentAim)) return null;

        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetMaterial(material);
        var outline = type.Outline;
        const float k = .70710678f;
        float x = outline.RadiusX * (ram ? k : 1f);
        float z = outline.RadiusZ * (ram ? k : 1f);
        float h = type.Height;
        Color Steel(float shade) => new(shade, 0f, 0f);
        Color Paint(float shade) => new(0f, shade, 0f);
        void Block(float px, float py, float pz, float w, float height, float d, Color mask,
            bool piston = false, bool rear = false, float variant = 0f)
        {
            if (rear) { pz += d * .06f; d *= 1.12f; }
            var center = new Vector3(px * x, py * h, pz * z);
            // Keep fractional armor variants on the shared bevel helper.
            if (minimal && variant == 0f)
                AppendFlatInfantryLodPrism(surface, 4, w * x * k, d * z * k, height * h,
                    Mathf.Pi * .25f, center, mask, piston, false);
            else
                AppendPrism(surface, 4, w * x * k, d * z * k, height * h,
                    Mathf.Pi * .25f, center, mask, sideShade: SoldierSideShade,
                    armorMask: true, swingPart: piston, armorVariant: variant);
        }

        if (ram)
        {
            // Rear-only extension matches the full hull. Preserve the two
            // moving piston pieces and their fixed guides/contact face.
            Block(0f, -.18f, .08f, 1.75f, .42f, 1.62f, Steel(.8f), rear: true);
            Block(0f, .18f, .22f, 1.34f, .54f, 1.20f, Steel(.96f), rear: true);
            Block(0f, .46f, .25f, .76f, .08f, .52f, Paint(.92f), rear: true);
            for (int side = -1; side <= 1; side += 2)
            {
                Block(side * .76f, -.33f, .07f, .45f, .34f, 1.8f, Steel(.36f), rear: true);
                if (!minimal)
                {
                    Block(side * .77f, -.04f, .15f, .42f, .22f, 1.58f, Paint(.9f), rear: true);
                    Block(side * .30f, .04f, -.48f, .18f, .25f, .62f, Steel(.85f));
                }
            }
            Block(0f, .04f, -.48f, .29f, .17f, .86f, Steel(1f), piston: true);
            Block(0f, .04f, -.89f, .94f, .38f, .22f, Steel(.84f), piston: true);
        }
        else if (twin)
        {
            // One continuous concave fork with an open front notch, rather
            // than a rectangular approximation that bridges the launchers.
            Vector2[] silhouette =
            {
                new(.46f,-1f), new(.78f,-1f), new(.96f,-.62f), new(1f,.40f),
                new(.70f,1f), new(-.70f,1f), new(-1f,.40f), new(-.96f,-.62f),
                new(-.78f,-1f), new(-.46f,-1f), new(-.31f,.28f), new(.31f,.28f)
            };
            AppendPrism(surface, outline.Sides, x, z, h, outline.Rotation,
                Vector3.Zero, Steel(.92f), customOutline: outline,
                sideShade: SoldierSideShade, armorMask: true, visualOutline: silhouette);
            Block(0f, .60f, .66f, 1.10f, .26f, .48f, Paint(.96f));
            if (!minimal)
                for (int side = -1; side <= 1; side += 2)
                    Block(side * .70f, .59f, .37f, .34f, .15f, .57f, Paint(.98f));
            foreach (var mount in unit.RocketMounts ?? new())
                AppendEnhancedRocketBarrel(surface, MountedRocket.LocalPose(mount, UnitOutline.EffectiveSize(unit)),
                    minimal ? UnitLodTier.Minimal : UnitLodTier.Reduced);
        }
        else
        {
            // Pointed prow, exposed track belts, tiered central citadel and
            // four weapon stations. Keep mounts at their authored heights.
            void HullLayer(float width, float length, float y, float height, Color mask)
            {
                var layer = outline with { RadiusX = x * width, RadiusZ = z * length };
                AppendPrism(surface, layer.Sides, layer.RadiusX, layer.RadiusZ, h * height,
                    layer.Rotation, new Vector3(0f, y * h, 0f), mask, customOutline: layer,
                    sideShade: SoldierSideShade, armorMask: true);
            }
            HullLayer(.71f, 1f, -.25f, .45f, Steel(.83f));
            HullLayer(.84f, .97f, .045f, .31f, Steel(.95f));
            Block(0f, .13f, -.52f, .82f, .20f, .40f, Paint(.96f));
            Block(0f, .29f, -.015f, 1.05f, .41f, .83f, Steel(.94f));
            Block(0f, .465f, 0f, .84f, .07f, .47f, Steel(.97f));
            for (int side = -1; side <= 1; side += 2)
            {
                Block(side * .74f, -.24f, .25f, .50f, .52f, 1.42f, Steel(.92f), variant: .125f);
                Block(side * .76f, .035f, .25f, .44f, .19f, 1.39f, Paint(.88f));
                // The gun station tops support the separately aimed weapon bases.
                Block(side * .68f, .18f, -.36f, .39f, .26f, .22f, Steel(.94f));
                Block(side * .68f, .18f, .64f, .39f, .26f, .22f, Steel(.94f));
                if (!minimal)
                    Block(side * .49f, .29f, .015f, .11f, .22f, .43f, Paint(.86f));
            }
            if (!minimal)
                Block(0f, .24f, .66f, .86f, .26f, .34f, Steel(.86f));
            if (includeIndependent)
            {
                float scale = UnitOutline.EffectiveSize(unit);
                foreach (var mount in unit.RocketMounts ?? new())
                    if (mount.Projectile != null || mount.TwinMinigunModel)
                        AppendDreadnaughtWeapon(surface, MountedRocket.LocalPose(mount, scale),
                            mount.TwinMinigunModel, scale, minimal ? UnitLodTier.Minimal : UnitLodTier.Reduced);
            }
        }
        return surface.Commit();
    }

    // Faceted assault tank. Keep original track centers, rest muzzle and
    // recoil tags. All detail is baked into the existing masked surface.
    private static void AppendSleekTank(SurfaceTool surface, UnitOutline outline, float height, bool integratedTurret)
    {
        const float diagonal = .70710678f;
        float x = outline.RadiusX * diagonal, z = outline.RadiusZ * diagonal;
        Color Steel(float shade) => new(shade, 0f, 0f);
        Color Paint(float shade) => new(0f, shade, 0f);
        Color Trim(float shade) => new(0f, 0f, shade);
        void Block(float px, float py, float pz, float w, float h, float d, Color mask, bool barrel = false, bool housing = false) =>
            AppendPrism(surface, 4, w * x * diagonal, d * z * diagonal, h * height,
                Mathf.Pi * .25f, new Vector3(px * x, py * height, pz * z), mask,
                sideShade: SoldierSideShade, armorMask: true, turretPart: barrel ? 2 : housing ? 1 : 0);
        void Plate(float px, float py, float pz, float rx, float h, float rz, Color mask, Vector2[] points, bool housing = false) =>
            AppendPrism(surface, points.Length, rx * x, rz * z, h * height, 0f,
                new Vector3(px * x, py * height, pz * z), mask,
                sideShade: SoldierSideShade, armorMask: true, visualOutline: points, turretPart: housing ? 1 : 0);

        // Convex cut-corner hulls with a swept nose and clipped aft shoulders.
        Vector2[] wedge = { new(-.60f,-1f), new(.60f,-1f), new(1f,-.49f),
            new(1f,.60f), new(.72f,1f), new(-.72f,1f), new(-1f,.60f), new(-1f,-.49f) };
        Vector2[] turret = { new(-.52f,-1f), new(.52f,-1f), new(1f,-.38f),
            new(1f,.42f), new(.62f,1f), new(-.62f,1f), new(-1f,.42f), new(-1f,-.38f) };
        Plate(0f,-.18f,.10f,.84f,.45f,.775f,Steel(.88f),wedge);
        Plate(0f,.065f,.05f,.78f,.24f,.79f,Steel(.95f),wedge);
        Plate(0f,.16f,-.38f,.61f,.12f,.35f,Paint(.84f),wedge);
        // Fixed collar and independently rotating turret housing.
        Plate(0f,.19f,.17f,.47f,.10f,.38f,Steel(.65f),turret);
        if (integratedTurret) Plate(0f,.32f,.17f,.51f,.39f,.425f,Steel(.98f),turret, housing: true);
        if (integratedTurret) Plate(0f,.535f,.20f,.36f,.09f,.285f,Paint(.90f),turret, housing: true);
        if (integratedTurret) Block(0f,.525f,.05f,.34f,.055f,.15f,Steel(.72f), housing: true);
        if (integratedTurret) Block(0f,.55f,-.03f,.24f,.04f,.035f,Trim(.92f), housing: true);
        if (integratedTurret) Block(0f,.34f,-.23f,.39f,.25f,.24f,Steel(.95f), housing: true);

        // Segmented recoiling barrel: original forward endpoint -1.16*z.
        if (integratedTurret) Block(0f,.34f,-.52f,.20f,.16f,1.18f,Steel(.98f),barrel:true);
        if (integratedTurret) Block(0f,.34f,-.39f,.27f,.21f,.38f,Steel(.84f),barrel:true);
        if (integratedTurret) Block(0f,.34f,-.82f,.23f,.19f,.12f,Steel(.92f),barrel:true);
        if (integratedTurret) Block(0f,.34f,-1.07f,.30f,.24f,.18f,Steel(.65f),barrel:true);
        if (integratedTurret) Block(0f,.34f,-1.153f,.16f,.12f,.014f,Steel(.28f),barrel:true);

        for (int side = -1; side <= 1; side += 2)
        {
            // Track geometry and ground contact remain at the original coordinates.
            Block(side*.77f,-.31f,.10f,.43f,.37f,1.74f,Steel(.39f));
            Plate(side*.77f,-.04f,.12f,.205f,.18f,.77f,Steel(.88f),wedge);
            // Three armored skirt segments: central faction panel, steel end plates.
            // Rear cooling grilles retain their neutral metal.
            for (int segment = 0; segment < 3; segment++)
                Plate(side*.77f,-.095f,-.38f+segment*.49f,.212f,.12f,.215f,
                    segment == 1 ? Paint(.90f) : Steel(.85f+segment*.04f),wedge);
            Block(side*.56f,.10f,-.69f,.21f,.07f,.07f,Trim(.94f));
            Block(side*.42f,.20f,.60f,.22f,.10f,.25f,Steel(.78f));
            for (int vent = 0; vent < 3; vent++)
                Block(side*.42f,.25f,.51f+vent*.075f,.17f,.035f,.035f,Steel(.48f));
        }
        // Right-side receiver casing port: shared launch anchor is (+.56*x,
        // .32*height, +.17*z) relative to the centered hull.
        if (integratedTurret) Block(.50f,.32f,.17f,.12f,.13f,.25f,Steel(.74f), housing: true);
        if (integratedTurret) Block(.565f,.32f,.17f,.018f,.074f,.17f,Steel(.25f), housing: true);
    }

    // =========================================================
    // Jackal's compact wheeled hull. The existing compact primary turret is
    // appended by the canonical mesh factory; the lower tiers retain its pose.
    internal static Mesh CreateStriderLod(UnitStats type, Material material, bool minimal)
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetMaterial(material);
        bool masked = material is ShaderMaterial armor && armor.GetShaderParameter("use_two_tone_armor").AsBool();
        AppendStrider(surface, type.Outline, type.Height, minimal ? 2 : 1, masked,
            type.SustainedBeam.Enabled ? type.SustainedBeam.Muzzle : null);
        return surface.Commit();
    }

    // =========================================================
    // Keep the legs grounded at -half height and the raised armor under +half height.
    // Same UV2 gait contract and shared leg geometry; separate armored super-heavy body.
    internal static Mesh CreateMonolithLod(UnitStats type, UnitDefinition unit, Material material, bool minimal)
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetMaterial(material);
        bool masked = material is ShaderMaterial armor && armor.GetShaderParameter("use_two_tone_armor").AsBool();
        AppendMonolith(surface, type.Outline, type.Height, unit, minimal ? 2 : 1, masked);
        return surface.Commit();
    }

    private static void AppendMonolith(SurfaceTool surface, UnitOutline outline, float height,
        UnitDefinition unit, int detail, bool masked)
    {
        float size = UnitOutline.EffectiveSize(unit);
        AppendStrider(surface, outline, height, detail, masked,
            unit.SustainedBeamEnabled ? unit.SustainedBeamMuzzleOffset * size : null,
            monolith: true,
            secondMuzzle: unit.SustainedBeamEnabled && unit.SustainedBeamSecondEmitterEnabled
                ? unit.SustainedBeamSecondMuzzleOffset * size : null);
    }

    private static void AppendStrider(SurfaceTool surface, UnitOutline outline, float height, int detail, bool masked,
        Vector3? beamMuzzle, bool monolith = false, Vector3? secondMuzzle = null)
    {
        float x = outline.RadiusX, z = outline.RadiusZ;
        Color steel = masked ? new(.83f, 0, 0) : new(.66f, .66f, .66f);
        Color charcoal = masked ? new(.57f, 0, 0) : new(.46f, .46f, .46f);
        Color paint = masked ? new(0, .96f, 0) : Colors.White;
        // UV2 holds the diagonal gait group and piece ID; UV retains the armor mask.
        // 0 body, 1 upper, 2 lower, 3 knee, 4 foot, 5 minimal straight link.
        surface.SetUV2(Vector2.Zero);

        // A tapered, armored assault chassis rather than a uniform colored puck.
        // All hull pieces are tagged as body, so the existing gait bobs them together
        // with the hips. Keep the underside and roof within the original height.
        Vector2[] hull = {
            new(.64f, -.96f), new(1f, -.43f), new(.92f, .46f), new(.60f, .94f),
            new(-.60f, .94f), new(-.92f, .46f), new(-1f, -.43f), new(-.64f, -.96f)
        };
        Vector2[] tapered = {
            new(.54f, -1f), new(1f, -.28f), new(.72f, 1f),
            new(-.72f, 1f), new(-1f, -.28f), new(-.54f, -1f)
        };
        Vector2[] shoulder = {
            new(.62f, -.98f), new(1f, -.35f), new(.77f, .90f),
            new(-.77f, .90f), new(-1f, -.35f), new(-.62f, -.98f)
        };
        // Monolith: tall faceted diamond suspended between four swept legs.
        // Keep the overall height, gait joint heights and combat envelope unchanged.
        if (monolith)
        {
            Vector2[] diamond = { new(0f,-1f), new(1f,0f), new(0f,1f), new(-1f,0f) };
            Vector2[] cutDiamond = {
                new(.13f,-1f), new(1f,-.13f), new(1f,.13f), new(.13f,1f),
                new(-.13f,1f), new(-1f,.13f), new(-1f,-.13f), new(-.13f,-1f)
            };
            var facets = detail == 0 ? cutDiamond : diamond;
            // Three connected faceted bands form a deep tapered keel, broad
            // middle and sharply narrowing crown, rather than stacked flat plates.
            DiamondBand(facets, .16f, .24f, .13f, .54f, .79f, .29f, charcoal, true, false);
            DiamondBand(facets, .54f, .79f, .29f, .58f, .84f, .36f, steel, false, false);
            DiamondBand(facets, .58f, .84f, .36f, .12f, .25f, .50f, paint, false, true);
            // Solid shoulder arms and tapered energy banks connect the narrow
            // diamond to the two authored muzzles at their unchanged rest pose.
            for (int side = -1; side <= 1; side += 2)
            {
                Hull(shoulder, .24f, .38f, .13f, side * .34f, .34f, -.10f, charcoal);
                Hull(diamond, .19f, .49f, .13f, side * .47f, .40f, -.16f, steel);
                if (detail != 2)
                    Hull(diamond, .11f, .36f, .045f, side * .47f, .4775f, -.16f, paint);
                for (int end = -1; end <= 1; end += 2)
                    Hull(null, .14f, .14f, .09f, side * .34f, .31f, end * .31f, steel, .25f,
                        detail == 0 ? 6 : 4);
                if (detail == 0)
                {
                    for (int rib = 0; rib < 3; rib++)
                        Hull(null, .075f, .045f, .029f, side * .47f, .481f, .03f + rib * .10f,
                            charcoal, .125f, 4);
                }
            }
            if (detail != 2)
            {
                Hull(diamond, .12f, .28f, .05f, 0f, .342f, -.58f, charcoal);
                Hull(diamond, .075f, .14f, .027f, 0f, .375f, -.64f, steel);
            }

            void DiamondBand(Vector2[] points, float bottomX, float bottomZ, float bottomY,
                float topX, float topZ, float topY, Color tint, bool capBottom, bool capTop)
            {
                Vector3 Bottom(Vector2 p) => new(p.X * x * bottomX, height * bottomY, p.Y * z * bottomZ);
                Vector3 Top(Vector2 p) => new(p.X * x * topX, height * topY, p.Y * z * topZ);
                for (int i = 0; i < points.Length; i++)
                {
                    int j = (i + 1) % points.Length;
                    Vector3 a = Bottom(points[i]), b = Top(points[i]), c = Top(points[j]), d = Bottom(points[j]);
                    Vector3 normal = (b - a).Cross(c - a).Normalized();
                    AddQuad(surface, a, b, c, d, normal, tint * BevelTint(normal), masked);
                    if (capBottom)
                        AddTriangle(surface, Vector3.Up * (height * bottomY), a, d, Vector3.Down, tint * BottomTint, masked);
                    if (capTop)
                        AddTriangle(surface, Vector3.Up * (height * topY), c, b, Vector3.Up, tint * TopTint, masked);
                }
            }
        }
        // LOD2 keeps a broad armored core and one readable faction crown.
        else if (detail == 2)
        {
            Hull(tapered, .54f, .63f, .17f, 0f, .355f, 0f, steel);
            Hull(tapered, .36f, .46f, .105f, 0f, .4475f, -.055f, paint);
        }
        else
        {
            // The lower belly protects the existing hip roots; the upper armor
            // narrows toward a forward-facing prow and rear power housing.
            Hull(hull, .54f, .64f, .155f, 0f, .3425f, 0f, charcoal, .125f);
            Hull(hull, .49f, .57f, .115f, 0f, .416f, -.035f, steel);
            Hull(tapered, .25f, .43f, .062f, 0f, .469f, -.025f, paint);
            for (int side = -1; side <= 1; side += 2)
            {
                Hull(shoulder, .145f, .39f, .115f, side * .435f, .395f, .015f, paint);
            }

            if (detail == 0)
            {
                // Raised angular brow / armored sensor housing, not a gun.
                Hull(tapered, .30f, .20f, .09f, 0f, .405f, -.51f, charcoal, .125f);
                Hull(tapered, .21f, .105f, .038f, 0f, .456f, -.59f, steel, .25f);
                // The exposed metallic hip covers connect the shoulder plates
                // visually to the existing leg origins without changing the gait.
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int end = -1; end <= 1; end += 2)
                        Hull(null, .125f, .145f, .078f, side * .40f, .304f,
                            end * .31f, steel, .25f, 6);
                    Hull(null, .10f, .16f, .048f, side * .22f, .449f,
                        .37f, charcoal, .125f, 4);
                }
                // Recessed rear power pack and a narrow faction-colored cap.
                Hull(tapered, .30f, .17f, .085f, 0f, .386f, .49f, charcoal, .125f);
                Hull(null, .17f, .09f, .039f, 0f, .453f, .49f, paint, .125f, 4);
            }
        }

        if (beamMuzzle is Vector3 primary) Emitter(primary);
        if (secondMuzzle is Vector3 secondary) Emitter(secondary);

        void Emitter(Vector3 muzzle)
        {
            // Compact, fixed forward emitter at the authored mount-space muzzle.
            // UV2 remains body; the rest-pose port and combat origin coincide.
            int facets = detail == 0 ? 8 : detail == 1 ? 6 : 4;
            float length = z * (monolith ? .40f : .24f);
            var alongZ = new Basis(Vector3.Right, Mathf.Pi * .5f);
            AppendPrism(surface, facets, x * (monolith ? .16f : .13f), height * .055f, length, 0f,
                muzzle + Vector3.Back * (length * .5f), steel, sideShade: SoldierSideShade,
                armorMask: masked, orientation: alongZ);
            if (detail != 2)
            {
                Color lens = masked ? new Color(0f, 0f, .85f) : Colors.White;
                float lip = z * .025f;
                AppendPrism(surface, facets, x * .082f, height * .036f, lip, 0f,
                    muzzle + Vector3.Back * (lip * .5f), lens, sideShade: SoldierSideShade,
                    armorMask: masked, orientation: alongZ);
            }
        }

        void Hull(Vector2[] points, float rx, float rz, float h, float cx, float cy,
            float cz, Color color, float variant = 0f, int sides = 6)
        {
            AppendPrism(surface, points?.Length ?? sides, x * rx, z * rz, height * h,
                points == null ? Mathf.Pi * .25f : 0f,
                new Vector3(x * cx, height * cy, z * cz), color,
                sideShade: SoldierSideShade, armorMask: masked, visualOutline: points,
                armorVariant: variant);
        }

        for (int side = -1; side <= 1; side += 2)
        for (int end = -1; end <= 1; end += 2)
        {
            Vector3 hip = new(side * x * .34f, height * .31f, end * z * .31f);
            Vector3 knee = new(side * x * (monolith ? .85f : .62f), height * .02f,
                end * z * (monolith ? .54f : .43f));
            Vector3 foot = new(side * x * (monolith ? .72f : .64f), -height * .5f + x * .055f,
                end * z * (monolith ? .72f : .64f));
            float group = side * end;
            if (monolith)
            {
                // Swept, tapered robotic spider legs. Subsegments stay in the
                // same upper/lower UV2 regions so the existing shader moves
                // their shared endpoints together, without a new skeleton.
                surface.SetUV2(new Vector2(group, 1f));
                if (detail != 2)
                {
                    Vector3 arch = hip.Lerp(knee, .45f) + new Vector3(side * x * .14f, 0f, end * z * .07f);
                    Link(hip, arch, x * .058f, steel);
                    Link(arch, knee, x * .044f, steel);
                }
                else Link(hip, knee, x * .048f, steel);
                surface.SetUV2(new Vector2(group, 2f));
                if (detail == 0)
                {
                    Vector3 shin = knee.Lerp(foot, .52f) + new Vector3(side * x * .095f, 0f, end * z * .055f);
                    Link(knee, shin, x * .043f, charcoal);
                    Link(shin, foot, x * .031f, steel);
                }
                else Link(knee, foot, x * .037f, charcoal);
                if (detail != 2)
                {
                    surface.SetUV2(new Vector2(group, 3f));
                    AppendPrism(surface, detail == 0 ? 6 : 4, x * .082f, z * .078f, x * .10f,
                        0f, knee, paint, sideShade: SoldierSideShade, armorMask: masked);
                }
            }
            else if (detail == 2)
            {
                surface.SetUV2(new Vector2(group, 5f));
                Link(hip, foot, x * .055f, steel);
            }
            else
            {
                surface.SetUV2(new Vector2(group, 1f));
                Link(hip, knee, x * .078f, steel);
                surface.SetUV2(new Vector2(group, 2f));
                Link(knee, foot, x * .049f, charcoal);
                if (detail == 0)
                {
                    surface.SetUV2(new Vector2(group, 3f));
                    AppendPrism(surface, 6, x * .11f, z * .10f, x * .13f, 0, knee, paint,
                        sideShade: SoldierSideShade, armorMask: masked);
                }
            }
            surface.SetUV2(new Vector2(group, 4f));
            AppendPrism(surface, 4, x * (monolith ? .057f : .10f), z * (monolith ? .095f : .12f),
                x * .11f, monolith ? 0f : Mathf.Pi * .25f, foot, charcoal,
                sideShade: SoldierSideShade, armorMask: masked);
        }

        surface.SetUV2(Vector2.Zero);

        void Link(Vector3 from, Vector3 to, float thickness, Color color)
        {
            Vector3 axis = from - to;
            var orientation = new Basis(new Quaternion(Vector3.Up, axis.Normalized()));
            AppendPrism(surface, 4, thickness, thickness, axis.Length(), Mathf.Pi * .25f,
                (from + to) * .5f, color, sideShade: SoldierSideShade, armorMask: masked, orientation: orientation);
        }
    }

    // =========================================================
    internal static Mesh CreateJackalLod(UnitStats type, UnitDefinition unit, Material material, bool minimal)
    {
        if (unit == null || material is not ShaderMaterial armor ||
            !armor.GetShaderParameter("use_two_tone_armor").AsBool() ||
            unit.RocketMounts?.Count != 1 || PrimaryMount(unit) is not RocketMount mount ||
            mount.Model != TurretModel.CompactCannon) return null;
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetMaterial(material);
        AppendCompactTurret(surface, mount, UnitOutline.EffectiveSize(unit));
        AppendJackal(surface, type.Outline, type.Height, minimal ? 2 : 1);
        return surface.Commit();
    }

    // =========================================================
    private static void AppendJackal(SurfaceTool surface, UnitOutline outline, float height, int detail)
    {
        const float diagonal = .70710678f;
        float x = outline.RadiusX * diagonal, z = outline.RadiusZ * diagonal, h = height;
        Color Steel(float shade) => new(shade, 0f, 0f);
        Color Paint(float shade) => new(0f, shade, 0f);
        Color Trim(float shade) => new(0f, 0f, shade);
        void Block(float px, float py, float pz, float w, float ht, float d, Color mask)
            => AppendPrism(surface, 4, w * x * diagonal, d * z * diagonal, ht * h,
                Mathf.Pi * .25f, new Vector3(px * x, py * h, pz * z), mask,
                sideShade: SoldierSideShade, armorMask: true);

        // Low narrow chassis with exposed four-wheel silhouette and a swept nose.
        Vector2[] hull = { new(-.42f,-1f), new(.42f,-1f), new(1f,-.45f),
            new(.92f,.82f), new(.55f,1f), new(-.55f,1f), new(-.92f,.82f), new(-1f,-.45f) };
        if (detail == 2)
            Block(0f,-.12f,0f,1.12f,.43f,1.72f,Steel(.85f));
        else
            AppendPrism(surface, hull.Length, .66f*x, .91f*z, .43f*h, 0f,
                new Vector3(0f,-.12f*h,0f), Steel(.86f),
                sideShade: SoldierSideShade, armorMask: true, visualOutline: hull);
        // Faction-painted armored hood and compact rear equipment deck.
        Block(0f,.13f,-.40f,.94f,.12f,.76f,Paint(.98f));
        if (detail < 2)
            Block(0f,.09f,.38f,.94f,.16f,.64f,Steel(.62f));

        for (int side = -1; side <= 1; side += 2)
        for (int axle = -1; axle <= 1; axle += 2)
        {
            // Centered vertically so all tiers touch the same ground plane.
            // Rotate the shared prism about local Z: the wheel axle is X.
            float px = side*.75f*x, py = -.26f*h, pz = axle*.61f*z;
            int sides = detail == 0 ? 8 : detail == 1 ? 6 : 4;
            if (detail == 2)
                Block(side*.75f,-.26f,axle*.61f,.42f,.48f,.46f,Steel(.32f));
            else
                AppendPrism(surface, sides, .24f*h, .23f*z, .42f*x, 0f,
                    new Vector3(px,py,pz), Steel(.32f), sideShade: SoldierSideShade,
                    armorMask: true, orientation: new Basis(Vector3.Back, Mathf.Pi*.5f));
            if (detail == 0)
            {
                AppendPrism(surface, 6, .12f*h, .12f*z, .06f*x, 0f,
                    new Vector3(px+side*.20f*x,py,pz), Steel(.92f),
                    armorMask: true, orientation: new Basis(Vector3.Back, Mathf.Pi*.5f));
                Block(side*.74f,.03f,axle*.61f,.45f,.10f,.47f,Paint(.88f));
            }
        }
        if (detail == 0)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Block(side*.35f,.19f,-.74f,.15f,.055f,.07f,Trim(.86f));
                Block(side*.33f,.19f,.48f,.16f,.07f,.28f,Steel(.43f));
            }
            Block(0f,.205f,.47f,.43f,.08f,.25f,Paint(.87f));
        }
    }

    // =========================================================
    // Light armor: pointed glacis, swept track pods, low arrowhead turret.
    // Keep the shared outline conservative and bake all parts into one surface.
    private static void AppendLightTank(SurfaceTool surface, UnitOutline outline, float height,
        UnitDefinition unit, RocketMount mount)
    {
        const float diagonal = .70710678f;
        float x = outline.RadiusX * diagonal, z = outline.RadiusZ * diagonal;
        Color Steel(float shade) => new(shade, 0f, 0f);
        Color Paint(float shade) => new(0f, shade, 0f);
        Color Trim(float shade) => new(0f, 0f, shade);
        Vector2[] arrow = { new(-.28f,-1f), new(.28f,-1f), new(1f,-.18f),
            new(.82f,.74f), new(.46f,1f), new(-.46f,1f), new(-.82f,.74f), new(-1f,-.18f) };
        Vector2[] pod = { new(-.45f,-1f), new(.45f,-1f), new(1f,-.50f),
            new(1f,.70f), new(.60f,1f), new(-.60f,1f), new(-1f,.70f), new(-1f,-.50f) };
        void Plate(float px, float py, float pz, float rx, float h, float rz, Color mask, Vector2[] points) =>
            AppendPrism(surface, points.Length, rx * x, rz * z, h * height, 0f,
                new Vector3(px * x, py * height, pz * z), mask, sideShade: SoldierSideShade,
                armorMask: true, visualOutline: points);
        void Block(Vector3 center, Vector3 dimensions, Color mask, int part = 0) =>
            AppendPrism(surface, 4, dimensions.X * diagonal, dimensions.Z * diagonal, dimensions.Y,
                Mathf.Pi * .25f, center, mask, sideShade: SoldierSideShade,
                armorMask: true, turretPart: part);

        Plate(0f,-.22f,.04f,.80f,.44f,.85f,Steel(.81f),arrow);
        Plate(0f,.025f,-.025f,.76f,.27f,.86f,Steel(.94f),arrow);
        Plate(0f,.16f,-.39f,.46f,.11f,.39f,Paint(1f),arrow);
        Plate(0f,.17f,.10f,.40f,.10f,.35f,Steel(.62f),arrow);
        for (int side = -1; side <= 1; side += 2)
        {
            Plate(side*.74f,-.315f,.025f,.25f,.37f,.95f,Steel(.39f),pod);
            Plate(side*.74f,-.075f,.07f,.25f,.14f,.86f,Steel(.91f),pod);
            Plate(side*.74f,.01f,-.37f,.23f,.10f,.34f,Paint(.98f),pod);
            Plate(side*.74f,.01f,.51f,.20f,.10f,.25f,Steel(.84f),pod);
            Block(new Vector3(side*.53f*x,.13f*height,-.65f*z),
                new Vector3(.16f*x,.045f*height,.07f*z),Trim(.90f));
            for (int vent = 0; vent < 3; vent++)
                Block(new Vector3(side*.34f*x,.16f*height,(.55f+vent*.09f)*z),
                    new Vector3(.20f*x,.035f*height,.04f*z),Steel(.46f));
        }
        if (mount == null) return;
        float size = UnitOutline.EffectiveSize(unit);
        Vector3 pivot = mount.Position * size;
        Vector3 muzzle = mount.MuzzleOffset * size;
        void TurretPlate(Vector3 offset, float rx, float h, float rz, Color mask) =>
            AppendPrism(surface, arrow.Length, rx * size, rz * size, h * size, 0f,
                pivot + offset * size, mask, sideShade: SoldierSideShade,
                armorMask: true, visualOutline: arrow, turretPart: 1);

        TurretPlate(new Vector3(0,-.04f,0), .52f,.34f,.62f,Steel(.91f));
        TurretPlate(new Vector3(0,.14f,.06f), .40f,.08f,.43f,Paint(.96f));
        Block(pivot + new Vector3(0,.18f,-.12f)*size,
            new Vector3(.30f,.035f,.05f)*size,Trim(.90f),1);
        float length = Mathf.Max(.05f,-muzzle.Z);
        // Slim autocannon with a compact breech, narrow tube and small muzzle collar.
        // Preserve the actual rotating/recoiling muzzle endpoint.
        Block(pivot + new Vector3(muzzle.X,muzzle.Y,-length*.5f),
            new Vector3(.085f*size,.085f*size,length),Steel(.92f),2);
        Block(pivot + new Vector3(muzzle.X,muzzle.Y,-length*.19f),
            new Vector3(.16f*size,.14f*size,length*.30f),Steel(.78f),2);
        Block(pivot + new Vector3(muzzle.X,muzzle.Y,-length+.045f*size),
            new Vector3(.12f,.12f,.09f)*size,Steel(.65f),2);
        Block(pivot + mount.CasingPortOffset*size,
            new Vector3(.10f,.08f,.18f)*size,Steel(.32f),1);
    }

    // Fixed low casemate with a narrow-traverse gun and moving mantlet.
    private static void AppendTankDestroyer(SurfaceTool surface, UnitOutline outline, float height,
        UnitDefinition unit, RocketMount mount)
    {
        const float diagonal = .70710678f;
        float x = outline.RadiusX * diagonal, z = outline.RadiusZ * diagonal;
        Color Steel(float shade) => new(shade, 0f, 0f);
        Color Paint(float shade) => new(0f, shade, 0f);
        Color Trim(float shade) => new(0f, 0f, shade);
        Vector2[] hull = { new(-.53f,-1f), new(.53f,-1f), new(1f,-.48f),
            new(1f,.62f), new(.70f,1f), new(-.70f,1f), new(-1f,.62f), new(-1f,-.48f) };
        Vector2[] roof = { new(-.46f,-1f), new(.46f,-1f), new(1f,-.25f),
            new(.80f,.76f), new(.56f,1f), new(-.56f,1f), new(-.80f,.76f), new(-1f,-.25f) };
        // Fractional armor variants retain the existing integer material and turret tags.
        void Plate(float px, float py, float pz, float rx, float h, float rz, Color mask, Vector2[] points, float variant = 0f) =>
            AppendPrism(surface, points.Length, rx*x, rz*z, h*height, 0f,
                new Vector3(px*x, py*height, pz*z), mask, sideShade: SoldierSideShade,
                armorMask: true, visualOutline: points, armorVariant: variant);
        void Block(Vector3 center, Vector3 dimensions, Color mask, int part = 0, float variant = 0f) =>
            AppendPrism(surface, 4, dimensions.X*diagonal, dimensions.Z*diagonal, dimensions.Y,
                Mathf.Pi*.25f, center, mask, sideShade: SoldierSideShade, armorMask: true, turretPart: part, armorVariant: variant);

        // Wider, low casemate with broad shoulders; track centers and ground contact stay fixed.
        Plate(0,-.23f,.02f,.92f,.42f,.94f,Steel(.92f),hull);
        Plate(0,.015f,0,.89f,.24f,.93f,Steel(.94f),hull);
        // Metal-dominant casemate; faction paint is reserved for the smaller upper plate.
        Plate(0,.155f,-.13f,.79f,.25f,.78f,Steel(.96f),roof);
        Plate(0,.295f,-.10f,.67f,.09f,.60f,Steel(.91f),roof);
        Plate(0,.355f,.07f,.34f,.06f,.29f,Paint(.98f),roof);
        for (int side = -1; side <= 1; side += 2)
        {
            Plate(side*.76f,-.31f,.02f,.24f,.38f,.96f,Steel(.92f),hull,variant: .125f);
            Plate(side*.76f,-.065f,.03f,.23f,.18f,.90f,Steel(.94f),hull);
            for (int segment = 0; segment < 3; segment++)
                Plate(side*.76f,.045f,-.53f+segment*.51f,.22f,.11f,.235f,
                    segment == 2 ? Steel(.91f) : Paint(.96f),hull,variant: segment == 1 ? .125f : 0f);
            Block(new Vector3(side*.51f*x,.29f*height,-.74f*z),
                new Vector3(.20f*x,.065f*height,.08f*z),Trim(.92f));
            for (int vent = 0; vent < 3; vent++)
                Block(new Vector3(side*.36f*x,.155f*height,(.51f+vent*.12f)*z),
                    new Vector3(.24f*x,.04f*height,.045f*z),Steel(.92f),variant: .125f);
        }
        if (mount == null) return;
        float size = UnitOutline.EffectiveSize(unit);
        Vector3 pivot = mount.Position*size, muzzle = mount.MuzzleOffset*size;
        Block(pivot, new Vector3(.76f,.46f,.56f)*size,Steel(.67f),1);
        Block(pivot + new Vector3(0,.08f,-.22f)*size,
            new Vector3(.54f,.24f,.18f)*size,Steel(.93f),1);
        float length = Mathf.Max(.05f,-muzzle.Z);
        // Extend the recoiling tube back to the hull center as well as forward.
        // Its front face remains at the authored muzzle; the fixed mantlet pivot is unchanged.
        float rearExtension = .65f*size;
        Block(pivot + new Vector3(muzzle.X,muzzle.Y,(rearExtension-length)*.5f),
            new Vector3(.22f*size,.20f*size,length+rearExtension),Steel(.97f),2);
        float sleeveFront = -length*.38f;
        Block(pivot + new Vector3(muzzle.X,muzzle.Y,(rearExtension+sleeveFront)*.5f),
            new Vector3(.36f*size,.49f*size,rearExtension-sleeveFront),Steel(.82f),2);
        Block(pivot + new Vector3(muzzle.X,muzzle.Y,-length*.65f),
            new Vector3(.28f*size,.26f*size,length*.12f),Steel(.94f),2,variant: .25f);
        Block(pivot + new Vector3(muzzle.X,muzzle.Y,-length+.115f*size),
            new Vector3(.40f,.32f,.23f)*size,Steel(.85f),2,variant: .25f);
        Block(pivot + mount.CasingPortOffset*size,
            new Vector3(.10f,.09f,.18f)*size,Steel(.92f),1,variant: .125f);
    }

    private static void AppendTank(SurfaceTool surface, UnitOutline outline, float height, bool integratedTurret)
    {
        const float diagonal = .70710678f;
        float x = outline.RadiusX * diagonal, z = outline.RadiusZ * diagonal;
        Color steel = new(.91f, 0f, 0f), tracks = new(.39f, 0f, 0f);
        Color paint = new(0f, .92f, 0f), trim = new(0f, 0f, .90f);
        void Block(float px, float py, float pz, float w, float h, float d, Color color, bool barrel = false, bool housing = false) =>
            AppendPrism(surface, 4, w * x * diagonal, d * z * diagonal, h * height,
                Mathf.Pi * .25f, new Vector3(px * x, py * height, pz * z), color,
                sideShade: SoldierSideShade, armorMask: true, turretPart: barrel ? 2 : housing ? 1 : 0);

        Block(0f, -.18f, .1f, 1.68f, .45f, 1.55f, steel);
        Block(0f, .12f, -.36f, 1.45f, .22f, .68f, steel);
        Block(0f, .17f, .17f, .91f, .10f, .74f, tracks);
        if (integratedTurret) Block(0f, .32f, .17f, 1.02f, .39f, .85f, steel, housing: true);
        if (integratedTurret) Block(0f, .54f, .20f, .72f, .08f, .57f, paint, housing: true);
        if (integratedTurret) Block(0f, .34f, -.52f, .20f, .16f, 1.18f, steel, barrel: true);
        if (integratedTurret) Block(0f, .34f, -1.07f, .30f, .24f, .18f, tracks, barrel: true);
        for (int side = -1; side <= 1; side += 2)
        {
            Block(side * .77f, -.31f, .10f, .43f, .37f, 1.74f, tracks);
            Block(side * .77f, -.04f, .12f, .41f, .18f, 1.54f, paint);
            Block(side * .56f, .10f, -.69f, .21f, .07f, .07f, trim);
        }
    }

    private static void AppendRoofMinigun(SurfaceTool surface, RocketMount roof, RocketMount primary, float size)
    {
        const float corner = .70710678f;
        Vector3 pivot = (primary.Position + roof.Position) * size;
        void Block(Vector3 offset, Vector3 dimensions, Color tint, int part) =>
            AppendPrism(surface, 4, dimensions.X * size * corner, dimensions.Z * size * corner,
                dimensions.Y * size, Mathf.Pi * .25f, pivot + offset * size, tint,
                sideShade: SoldierSideShade, armorMask: true, turretPart: part);

        Block(Vector3.Down * .025f, new Vector3(.24f, .09f, .24f), new Color(.64f, 0f, 0f), 1);
        Block(new Vector3(0f, .055f, .025f), new Vector3(.19f, .15f, .24f), new Color(.85f, 0f, 0f), 3);
        Block(new Vector3(0f, .055f, -.25f), new Vector3(.09f, .08f, .37f), new Color(.66f, 0f, 0f), 3);
        Block(new Vector3(0f, .055f, -.42f), new Vector3(.13f, .12f, .06f), new Color(.85f, 0f, 0f), 3);
    }

    private static void AppendCompactTurret(SurfaceTool surface, RocketMount mount, float size)
    {
        const float diagonal = .70710678f;
        Vector3 pivot = mount.Position * size;
        Vector3 scale = mount.ModelScale * size;
        Vector3 muzzle = mount.MuzzleOffset * size;
        AppendPrism(surface, 4, Mathf.Abs(scale.X) * .4f, Mathf.Abs(scale.Z) * .32f,
            Mathf.Abs(scale.Y) * .34f, Mathf.Pi * .25f, pivot, new Color(0f, .92f, 0f),
            armorMask: true, turretPart: 1);
        float length = Mathf.Max(.05f, -muzzle.Z);
        AppendPrism(surface, 4, Mathf.Abs(scale.X) * .13f * diagonal, length * diagonal,
            Mathf.Abs(scale.Y) * .14f, Mathf.Pi * .25f, pivot + new Vector3(muzzle.X, muzzle.Y, -length * .5f),
            new Color(.92f, 0f, 0f), armorMask: true, turretPart: 2);
    }

    private static void AppendHBreacher(SurfaceTool surface, UnitOutline outline, float height)
    {
        float x = outline.RadiusX, z = outline.RadiusZ;
        const float diagonal = 0.70710678f;
        Color Steel(float shade) => new(shade, 0f, 0f);
        Color Paint(float shade) => new(0f, shade, 0f);
        Color Trim(float shade) => new(0f, 0f, shade);
        void Block(float px, float py, float pz, float w, float h, float d, Color mask,
            bool ram = false, bool foot = false)
        {
            AppendPrism(surface, 4, w * x * diagonal, d * z * diagonal, h * height,
                Mathf.Pi * 0.25f, new Vector3(px * x, py * height, pz * z), mask,
                sideShade: SoldierSideShade, armorMask: true, swingPart: ram, walkPart: foot);
        }

        // Low crossbeam and angular command housing; no bridge across the open ends.
        Block(0f, -0.07f, 0f, 1.48f, 0.46f, 0.44f, Steel(0.96f));
        Block(0f, 0.21f, 0f, 0.86f, 0.38f, 0.42f, Paint(0.94f));
        Block(0f, 0.435f, 0.01f, 0.54f, 0.13f, 0.33f, Paint(1f));
        Block(0f, 0.28f, -0.205f, 0.48f, 0.075f, 0.025f, Trim(0.96f));

        for (int side = -1; side <= 1; side += 2)
        {
            float px = side * 0.67f;
            // Separate armored drive pods and rear power cells.
            Block(px, -0.09f, 0.09f, 0.64f, 0.48f, 1.46f, Steel(0.93f));
            Block(px, 0.22f, 0.15f, 0.62f, 0.46f, 1.34f, Paint(0.94f));
            Block(px, 0.405f, 0.45f, 0.40f, 0.14f, 0.48f, Paint(0.99f));
            Block(px, 0.18f, 0.815f, 0.38f, 0.12f, 0.03f, Trim(0.83f));

            // Fixed hydraulic casing and moving shaft. The shaft overlaps
            // the casing even at full extension; ram faces never close the notch.
            Block(px, 0.08f, -0.42f, 0.52f, 0.43f, 0.50f, Steel(0.97f));
            Block(px, 0.08f, -0.57f, 0.29f, 0.23f, 0.55f, Steel(1f), ram: true);
            Block(px, 0.08f, -0.74f, 0.59f, 0.46f, 0.20f, Paint(0.98f), ram: true);
            Block(px, 0.08f, -0.84f, 0.46f, 0.30f, 0.06f, Steel(1f), ram: true);
            Block(px, 0.23f, -0.79f, 0.35f, 0.055f, 0.13f, Trim(0.93f), ram: true);

            // Four low ground-contact pads. Fore/hind and side signs select
            // diagonal pairs in the shared shader without extra mesh attributes.
            for (int end = -1; end <= 1; end += 2)
            {
                Block(px, -0.31f, end * 0.38f, 0.34f, 0.28f, 0.30f, Steel(0.94f), foot: true);
                Block(px, -0.42f, end * 0.38f, 0.55f, 0.16f, 0.38f, Steel(1f), foot: true);
            }
        }
    }

    // =========================================================
    // Fast mechanical lancer. Diamond's long axis and forward direction are +X.
    // Low, four-legged mount with a pointed rider pod and centerline energy lance.
    // Coordinates are normalized to the existing elongated rhombus and height.
    private static void AppendDiamondCavalry(SurfaceTool surface, UnitOutline outline, float height)
    {
        float x = outline.RadiusX, z = outline.RadiusZ;
        const float diagonal = 0.70710678f;
        Color Steel(float shade) => new(shade, 0f, 0f);
        Color Paint(float shade) => new(0f, shade, 0f);
        Color Trim(float shade) => new(0f, 0f, shade);
        void Block(float px, float py, float pz, float length, float h, float width, Color mask,
            bool thrust = false, bool foot = false)
        {
            AppendPrism(surface, 4, length * x * diagonal, width * z * diagonal, h * height,
                Mathf.Pi * 0.25f, new Vector3(px * x, py * height, pz * z), mask,
                sideShade: SoldierSideShade, armorMask: true, swingPart: thrust, walkPart: foot);
        }
        void Diamond(float px, float py, float rx, float rz, float h, Color mask)
        {
            AppendPrism(surface, 4, x * rx, z * rz, height * h, 0f,
                new Vector3(px * x, py * height, 0f), mask,
                sideShade: SoldierSideShade, armorMask: true);
        }

        // Narrow undercarriage and long, swept faction armor with a tapered rear.
        Diamond(-0.10f, -0.08f, 0.69f, 0.72f, 0.26f, Steel(0.95f));
        Diamond(-0.09f, 0.09f, 0.77f, 0.88f, 0.30f, Paint(0.94f));
        Diamond(-0.13f, 0.27f, 0.48f, 0.52f, 0.16f, Paint(0.98f));
        Diamond(-0.06f, 0.40f, 0.23f, 0.28f, 0.20f, Paint(1f));
        Block(0.13f, 0.39f, 0f, 0.055f, 0.065f, 0.23f, Trim(0.98f));

        // Four independent-looking piston legs. All four use the existing foot tag;
        // the shader distinguishes fore/hind and left/right by the local vertex signs.
        for (int front = -1; front <= 1; front += 2)
        for (int side = -1; side <= 1; side += 2)
        {
            Block(front * 0.30f, -0.09f, side * 0.37f, 0.22f, 0.26f, 0.22f, Steel(0.95f));
            Block(front * 0.30f, -0.28f, side * 0.37f, 0.12f, 0.34f, 0.15f, Steel(0.99f), foot: true);
            Block(front * 0.30f, -0.42f, side * 0.37f, 0.23f, 0.16f, 0.23f, Paint(0.93f), foot: true);
        }
        // Rear propulsion pack and faction energy vents (no extra particles).
        Block(-0.43f, 0.12f, 0f, 0.25f, 0.20f, 0.34f, Steel(0.91f));
        Block(-0.54f, 0.21f, 0f, 0.08f, 0.045f, 0.24f, Trim(0.85f));

        // A central lance slides along +X on actual melee/trample contact.
        // The receiver overlaps the tagged moving haft throughout its travel.
        Block(0.29f, 0.15f, 0f, 0.30f, 0.21f, 0.22f, Steel(1f));
        Block(0.46f, 0.15f, 0f, 0.40f, 0.11f, 0.10f, Paint(0.97f), thrust: true);
        AppendPrism(surface, 4, x * 0.18f, z * 0.085f, height * 0.10f, 0f,
            new Vector3(x * 0.72f, height * 0.15f, 0f), Trim(1f),
            sideShade: SoldierSideShade, armorMask: true, swingPart: true);
    }

    // =========================================================
    // Elite assault infantry. Five-sided chest, angular pauldrons and
    // a broad energy axe; retain the original radius, height and -Z facing.
    private static void AppendPentagonElite(SurfaceTool surface, UnitOutline outline, float height, bool commander = false)
    {
        float x = outline.RadiusX, z = outline.RadiusZ;
        const float diagonal = 0.70710678f;
        Color Steel(float shade) => new(shade, 0f, 0f);
        Color Paint(float shade) => new(0f, shade, 0f);
        Color Trim(float shade) => new(0f, 0f, shade);
        void Block(float px, float py, float pz, float w, float h, float d, Color mask,
            bool swing = false, bool foot = false, float yaw = 0f)
        {
            AppendPrism(surface, 4, w * x * diagonal, d * z * diagonal, h * height,
                Mathf.Pi * 0.25f, new Vector3(px * x, py * height, pz * z), mask,
                sideShade: SoldierSideShade, yaw: yaw, armorMask: true, swingPart: swing, walkPart: foot);
        }
        void Plate(float px, float py, float pz, float radius, float h, Color mask, float yaw = 0f)
        {
            AppendPrism(surface, 5, x * radius, z * radius, height * h, outline.Rotation,
                new Vector3(px * x, py * height, pz * z), mask,
                sideShade: SoldierSideShade, yaw: yaw, armorMask: true);
        }

        // Layered pentagonal cuirass and compact pointed command helmet.
        Plate(0f, -0.17f, 0.08f, 0.61f, 0.30f, Steel(0.95f));
        Plate(0f, 0.06f, 0.06f, 0.73f, 0.38f, Paint(0.91f));
        Plate(0f, 0.25f, 0.10f, 0.49f, 0.12f, Paint(0.98f));
        Plate(0f, 0.38f, 0.13f, 0.31f, 0.24f, Paint(1f));
        Block(0f, 0.36f, -0.105f, 0.16f, 0.07f, 0.09f, Trim(0.98f));
        Block(0f, 0.09f, -0.56f, 0.16f, 0.12f, 0.10f, Trim(0.86f));

        // Swept angular shoulders and plated mechanical legs.
        for (int side = -1; side <= 1; side += 2)
        {
            Plate(side * 0.49f, 0.11f, 0.08f, 0.29f, 0.32f, Paint(0.97f), side * 0.30f);
            Block(side * 0.32f, -0.31f, 0.06f, 0.31f, 0.38f, 0.42f, Steel(0.94f), foot: true);
            Block(side * 0.32f, -0.40f, -0.01f, 0.40f, 0.20f, 0.58f, Paint(0.92f), foot: true);
        }
        Block(-0.54f, -0.08f, -0.06f, 0.28f, 0.26f, 0.34f, Steel(0.96f));
        Plate(0f, 0.12f, 0.43f, 0.26f, 0.24f, Steel(0.91f));
        Block(0f, 0.26f, 0.43f, 0.25f, 0.05f, 0.16f, Trim(0.85f));

        if (commander)
        {
            // A rear mast and rigid faction pennant rise above the infantry line.
            Block(0f, 0.93f, 0.43f, 0.10f, 1.45f, 0.12f, Steel(1f));
            Block(0.29f, 1.42f, 0.43f, 0.61f, 0.31f, 0.09f, Paint(1f));
            Block(0.50f, 1.47f, 0.43f, 0.28f, 0.19f, 0.09f, Paint(0.88f));
            Block(0f, 1.68f, 0.43f, 0.20f, 0.16f, 0.20f, Trim(1f));
            Block(0.55f, -0.17f, -0.19f, 0.29f, 0.31f, 0.48f, Steel(0.96f));
            return;
        }

        // Tagged axe and mechanical arm share a shoulder pivot at (0.48, 0.04).
        // A short diagonal haft overlaps the arm and keeps the axe assembled.
        Block(0.46f, 0.16f, -0.09f, 0.22f, 0.20f, 0.34f, Steel(1f), swing: true, yaw: -0.25f);
        Block(0.34f, 0.24f, -0.29f, 0.12f, 0.12f, 0.59f, Steel(0.98f), swing: true, yaw: -0.42f);
        // Faceted axe head and raised cutting edge, visibly different from Square's hammer.
        Vector2[] axe = { new(-0.85f, -0.70f), new(0.76f, -0.90f), new(1f, -0.22f),
            new(0.86f, 0.58f), new(-0.25f, 0.82f), new(-0.70f, 0.26f) };
        AppendPrism(surface, axe.Length, x * 0.23f, z * 0.18f, height * 0.15f, 0f,
            new Vector3(x * 0.22f, height * 0.24f, -z * 0.55f), Paint(0.97f),
            sideShade: SoldierSideShade, yaw: -0.20f, armorMask: true, visualOutline: axe, swingPart: true);
        Block(0.37f, 0.24f, -0.58f, 0.075f, 0.13f, 0.25f, Trim(1f), swing: true, yaw: -0.20f);
    }

    // =========================================================
    // Strong infantry: broad squared armor, a shield and a short impact hammer.
    // The outline stores the square's corner radius, not its half-width.
    // All rest-pose detail fits inside the original square and height.
    private static void AppendInterceptorLauncher(SurfaceTool surface, float height, int sides = 8, bool simplified = false)
    {
        var pose = InterceptorLauncher.LocalPose(height);
        Vector3 Ring(int side, float radius, float z)
        {
            float angle = side * Mathf.Tau / sides;
            return pose * new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, z);
        }
        void Band(float start, float end, float inner, float outer, Color mask)
        {
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = Ring(i, inner, start), b = Ring(i + 1, inner, start);
                Vector3 c = Ring(i + 1, outer, end), d = Ring(i, outer, end);
                AddQuad(surface, a, d, c, b, (d - a).Cross(b - a).Normalized(), mask, armorMask: true);
            }
        }
        // Lower tiers retain the exact launch axis, muzzle height and a
        // recessed dark mouth. Reduce radial facets and merge the barrel rings.
        // The canonical eight-sided launcher continues through the original bands.
        if (simplified)
        {
            if (sides > 4)
            {
                Band(0f, -.28f * height, .39f * height, .39f * height, new Color(0f, .93f, 0f));
                Band(-.28f * height, -height, .39f * height, .31f * height, new Color(.91f, 0f, 0f));
            }
            else
                Band(0f, -height, .39f * height, .31f * height, new Color(.74f, .22f, 0f));
            Band(-height, -height, .31f * height, .19f * height, new Color(.86f, 0f, 0f));
            // Fan the dark inner face explicitly instead of a degenerate quad.
            Vector3 recess = pose * new Vector3(0f, 0f, -.84f * height);
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = Ring(i, .19f * height, -height);
                Vector3 b = Ring(i + 1, .19f * height, -height);
                AddTriangle(surface, a, recess, b, (recess - a).Cross(b - a).Normalized(),
                    new Color(.45f, 0f, 0f), armorMask: true);
            }
            return;
        }
        Band(0f, -0.28f * height, 0.39f * height, 0.39f * height, new Color(0f, 0.93f, 0f));
        Band(-0.28f * height, -0.28f * height, 0.39f * height, 0.31f * height, new Color(0f, 0.76f, 0f));
        Band(-0.28f * height, -0.87f * height, 0.31f * height, 0.27f * height, new Color(0.91f, 0f, 0f));
        Band(-0.87f * height, -0.87f * height, 0.27f * height, 0.33f * height, new Color(0.74f, 0f, 0f));
        Band(-0.87f * height, -height, 0.33f * height, 0.31f * height, new Color(0.93f, 0f, 0f));
        Band(-height, -height, 0.31f * height, 0.19f * height, new Color(0f, 0f, 0.9f));
        Band(-height, -0.84f * height, 0.19f * height, 0f, new Color(0.45f, 0f, 0f));
    }

    // Infantry-scale tapered armor, two boots, and one fixed shoulder tube.
    // All three visual tiers use the same authored mount pose and local -Z muzzle.
    private static void AppendAntiTankInfantry(SurfaceTool surface, UnitOutline outline, float height,
        UnitDefinition unit, int lod)
    {
        float x = outline.RadiusX, z = outline.RadiusZ;
        const float k = .70710678f;
        Color Steel(float grade) => new(grade, 0f, 0f);
        Color Paint(float grade) => new(0f, grade, 0f);
        Color Trim(float grade) => new(0f, 0f, grade);
        void Block(float px, float py, float pz, float w, float h, float d, Color mask, bool foot = false)
        {
            var center = new Vector3(px * x, py * height, pz * z);
            if (lod == 2)
                AppendFlatInfantryLodPrism(surface, 4, w * x * k, d * z * k, h * height,
                    Mathf.Pi * .25f, center, mask, false, foot);
            else
                AppendPrism(surface, 4, w * x * k, d * z * k, h * height, Mathf.Pi * .25f,
                    center, mask, sideShade: SoldierSideShade, armorMask: true, walkPart: foot);
        }

        // A short, broad nose hints at ranged infantry without becoming an Archer triangle.
        Vector2[] tapered = { new(-.29f, -.70f), new(.29f, -.70f), new(.65f, -.25f),
            new(.65f, .57f), new(-.65f, .57f), new(-.65f, -.25f) };
        AppendPrism(surface, 6, x, z, height * (lod == 0 ? .40f : .60f), 0f,
            Vector3.Up * (height * (lod == 0 ? .04f : -.06f)), Paint(.90f),
            sideShade: SoldierSideShade, armorMask: true, visualOutline: tapered);
        if (lod == 0)
            Block(0f, -.19f, .06f, .98f, .30f, .95f, Steel(.90f));
        Block(0f, .36f, -.05f, .74f, .28f, .72f, Paint(1f));
        for (int side = -1; side <= 1; side += 2)
        {
            Block(side * .31f, -.36f, .04f, .40f, .28f, .54f, Steel(.96f), foot: true);
            if (lod == 0)
            {
                Block(side * .31f, -.25f, .04f, .36f, .08f, .48f, Paint(.84f), foot: true);
                Block(side * .56f, -.04f, .12f, .26f, .28f, .48f, Paint(.92f));
            }
        }
        if (lod == 0)
            Block(0f, .32f, -.42f, .53f, .075f, .045f, Trim(.95f));

        foreach (var mount in unit.RocketMounts ?? new())
        {
            if (mount == null || mount.IndependentAim) continue;
            Transform3D pose = MountedRocket.LocalPose(mount, UnitOutline.EffectiveSize(unit));
            Vector3 dimensions = new(pose.Basis.X.Length(), pose.Basis.Y.Length(), pose.Basis.Z.Length());
            Basis orientation = pose.Basis.Orthonormalized() * new Basis(Vector3.Right, Mathf.Pi * .5f);
            int sides = lod == 0 ? 10 : lod == 1 ? 6 : 4;
            AppendPrism(surface, sides, dimensions.X * .5f, dimensions.Y * .5f, dimensions.Z,
                0f, pose * (MountedRocket.Muzzle * .5f), Steel(.93f),
                sideShade: SoldierSideShade, armorMask: true, orientation: orientation);
            if (lod == 0)
            {
                AppendPrism(surface, sides, dimensions.X * .56f, dimensions.Y * .56f, dimensions.Z * .12f,
                    0f, pose * (MountedRocket.Muzzle * .88f), Paint(.96f),
                    sideShade: SoldierSideShade, armorMask: true, orientation: orientation);
                AppendPrism(surface, sides, dimensions.X * .34f, dimensions.Y * .34f, dimensions.Z * .012f,
                    0f, pose * MountedRocket.Muzzle, Steel(.18f),
                    sideShade: SoldierSideShade, armorMask: true, orientation: orientation);
            }
        }
    }

    internal static Mesh CreateAntiTankInfantryLod(UnitStats type, UnitDefinition definition, Material material, bool minimal)
    {
        if (material is not ShaderMaterial armor || !armor.GetShaderParameter("use_two_tone_armor").AsBool())
            return null;
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetMaterial(material);
        AppendAntiTankInfantry(surface, type.Outline, type.Height, definition, minimal ? 2 : 1);
        return surface.Commit();
    }

    private static void AppendSquareHeavy(SurfaceTool surface, UnitOutline outline, float height)
    {
        const float diagonal = 0.70710678f;
        float x = outline.RadiusX * diagonal, z = outline.RadiusZ * diagonal;
        Color Steel(float shade) => new(shade, 0f, 0f);
        Color Paint(float shade) => new(0f, shade, 0f);
        Color Trim(float shade) => new(0f, 0f, shade);
        void Block(float px, float py, float pz, float w, float h, float d, Color mask,
            bool swing = false, bool foot = false)
        {
            AppendPrism(surface, 4, w * x * diagonal, d * z * diagonal, h * height,
                Mathf.Pi * 0.25f, new Vector3(px * x, py * height, pz * z), mask,
                sideShade: SoldierSideShade, armorMask: true, swingPart: swing, walkPart: foot);
        }

        // A compact square helmet and broad layered faction-colored torso.
        Block(0f, -0.15f, 0.10f, 1.04f, 0.36f, 1.05f, Steel(0.93f));
        Block(0f, 0.04f, 0.08f, 1.22f, 0.43f, 1.20f, Paint(0.87f));
        Block(0f, 0.36f, -0.08f, 0.82f, 0.28f, 0.86f, Paint(1f));
        Block(0f, 0.30f, -0.52f, 0.67f, 0.09f, 0.07f, Trim(0.96f));
        Block(0f, 0.08f, 0.70f, 0.76f, 0.24f, 0.23f, Paint(0.77f));

        for (int side = -1; side <= 1; side += 2)
        {
            Block(side * 0.75f, 0.07f, 0.08f, 0.46f, 0.38f, 0.78f, Paint(0.96f));
            Block(side * 0.33f, -0.34f, 0.02f, 0.52f, 0.32f, 0.70f, Steel(0.95f), foot: true);
            Block(side * 0.33f, -0.24f, -0.02f, 0.48f, 0.12f, 0.66f, Paint(0.81f), foot: true);
        }

        // A tall, beveled left shield, with a recessed-looking dark rim.
        Block(-0.62f, -0.11f, -0.40f, 0.35f, 0.28f, 0.57f, Steel(0.98f));
        Block(-0.49f, -0.02f, -0.80f, 0.90f, 0.66f, 0.27f, Steel(0.98f));
        Block(-0.49f, 0.01f, -0.93f, 0.73f, 0.53f, 0.12f, Paint(0.91f));
        Block(-0.49f, 0.15f, -0.986f, 0.42f, 0.07f, 0.028f, Trim(0.90f));

        // Right arm, handle and impact head share a single shader pivot.
        Block(0.70f, -0.17f, -0.17f, 0.32f, 0.25f, 0.56f, Steel(1f), swing: true);
        Block(0.69f, -0.16f, -0.54f, 0.14f, 0.15f, 0.64f, Steel(0.95f), swing: true);
        Block(0.69f, -0.14f, -0.78f, 0.53f, 0.31f, 0.34f, Paint(0.95f), swing: true);
        Block(0.69f, -0.14f, -0.94f, 0.35f, 0.18f, 0.10f, Trim(0.97f), swing: true);
    }

    // =========================================================
    // Fast mobile rocket platform: keep the open fork silhouette and unchanged
    // circular gameplay footprint. All armor is baked into the existing body mesh.
    private static void AppendTwinRocketArmor(SurfaceTool surface, UnitOutline outline, float height)
    {
        Color Steel(float shade) => new(shade, 0f, 0f);
        Color Paint(float shade) => new(0f, shade, 0f);
        Color Trim(float shade) => new(0f, 0f, shade);
        float x = outline.RadiusX, z = outline.RadiusZ;
        // Render-only outline: slimmer forward tips, swept shoulders and a
        // deeper central notch. Keep the compiled UnitOutline/collision intact.
        Vector2[] silhouette =
        {
            new(0.46f, -1f), new(0.78f, -1f), new(0.96f, -0.62f), new(1f, 0.40f),
            new(0.70f, 1f), new(-0.70f, 1f), new(-1f, 0.40f), new(-0.96f, -0.62f),
            new(-0.78f, -1f), new(-0.46f, -1f), new(-0.31f, 0.28f), new(0.31f, 0.28f)
        };
        // Neutral layered gunmetal chassis; rear deck and shoulder caps carry faction paint.
        AppendPrism(surface, outline.Sides, x, z, height * 0.30f, outline.Rotation,
            Vector3.Down * height * 0.35f, Steel(0.78f), customOutline: outline,
            sideShade: SoldierSideShade, armorMask: true, visualOutline: silhouette);
        AppendPrism(surface, outline.Sides, x, z, height * 0.70f, outline.Rotation,
            Vector3.Up * height * 0.15f, Steel(0.98f), customOutline: outline,
            sideShade: SoldierSideShade, armorMask: true, visualOutline: silhouette);

        void Box(Vector3 center, Vector3 size, Color mask, float yaw = 0f)
        {
            const float k = 0.70710678f;
            AppendPrism(surface, 4, size.X * k, size.Z * k, size.Y, Mathf.Pi * 0.25f,
                center, mask, 0.16f, sideShade: SoldierSideShade, yaw: yaw, armorMask: true);
        }

        // Angular raised rear deck behind the notch; no crossbar over the opening.
        Box(new Vector3(0f, height * 0.53f, z * 0.65f),
            new Vector3(x * 1.22f, height * 0.20f, z * 0.54f), Steel(0.87f));
        Box(new Vector3(0f, height * 0.67f, z * 0.68f),
            new Vector3(x * 0.76f, height * 0.12f, z * 0.38f), Paint(1f));
        Box(new Vector3(0f, height * 0.743f, z * 0.68f),
            new Vector3(x * 0.40f, height * 0.035f, z * 0.11f), Trim(0.85f));

        for (int side = -1; side <= 1; side += 2)
        {
            // Mirrored swept chassis rails echo the tapered outline; actual
            // launchers remain aligned with their independent authored poses.
            float sweep = -side * Mathf.DegToRad(7f);
            Box(new Vector3(side * x * 0.69f, height * 0.47f, z * 0.03f),
                new Vector3(x * 0.34f, height * 0.18f, z * 1.38f), Steel(0.90f), sweep);
            Box(new Vector3(side * x * 0.70f, height * 0.59f, z * 0.37f),
                new Vector3(x * 0.34f, height * 0.15f, z * 0.57f), Paint(0.98f), sweep);
            // One readable dark vent per shoulder, rather than many tiny details.
            Box(new Vector3(side * x * 0.70f, height * 0.674f, z * 0.45f),
                new Vector3(x * 0.20f, height * 0.025f, z * 0.13f), Steel(0.26f), sweep);
        }
    }

    // =========================================================
    // Fixed rocket mount geometry follows the authored pose (including yaw/scale).
    // The rectangular muzzle collar is open at local -Z; the real shot origin
    // stays exactly at MountedRocket.Muzzle, not at a new decorative offset.
    private static void AppendEnhancedRocketBarrel(SurfaceTool surface, Transform3D pose, UnitLodTier tier = UnitLodTier.Full)
    {
        const float k = 0.70710678f;
        Vector3 scale = new(pose.Basis.X.Length(), pose.Basis.Y.Length(), pose.Basis.Z.Length());
        Basis orientation = pose.Basis.Orthonormalized();
        Color Steel(float shade) => new(shade, 0f, 0f);
        Color Paint(float shade) => new(0f, shade, 0f);
        Color Trim(float shade) => new(0f, 0f, shade);
        void Box(Vector3 center, Vector3 size, Color mask)
        {
            Vector3 dimensions = size * scale;
            AppendPrism(surface, 4, dimensions.X * k, dimensions.Z * k,
                dimensions.Y, Mathf.Pi * 0.25f, pose * center, mask,
                0.16f, sideShade: SoldierSideShade, armorMask: true, orientation: orientation);
        }

        if (tier == UnitLodTier.Minimal)
        {
            // Single tube to the exact local -1 muzzle with a dark face.
            Box(new Vector3(0f, 0f, -.49f), new Vector3(.92f, 1f, .98f), Steel(.90f));
            Box(new Vector3(0f, 0f, -.99f), new Vector3(.65f, .70f, .02f), Steel(.30f));
            return;
        }
        Box(new Vector3(0f, 0f, -0.44f), new Vector3(0.83f, 0.90f, 0.88f), Steel(0.90f));
        Box(new Vector3(0f, 0f, -0.19f), new Vector3(1.12f, 1.16f, 0.38f), Paint(0.96f));
        if (tier == UnitLodTier.Full)
            Box(new Vector3(0f, 0.49f, -0.57f), new Vector3(0.31f, 0.09f, 0.31f), Trim(0.90f));
        // Four tapered rim faces and inner walls: one small open muzzle, no extra
        // nodes, and no geometry beyond the original local z = -1 endpoint.
        Vector3 Point(float x, float y, float z) => pose * new Vector3(x, y, z);
        Vector3 Normal(Vector3 normal) => (pose.Basis.Inverse().Transposed() * normal).Normalized();
        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Color mask) =>
            AddQuad(surface, a, b, c, d, Normal(n), mask, armorMask: true);
        const float outerX = 0.55f, outerY = 0.60f, innerX = 0.30f, innerY = 0.33f;
        // Clockwise as viewed from outside, after AddQuad's winding reversal.
        Vector2[] outer = { new(-outerX, -outerY), new(-outerX, outerY), new(outerX, outerY), new(outerX, -outerY) };
        Vector2[] inner = { new(-innerX, -innerY), new(-innerX, innerY), new(innerX, innerY), new(innerX, -innerY) };
        for (int i = 0; i < 4; i++)
        {
            int next = (i + 1) % 4;
            Vector2 a = outer[i], b = outer[next], c = inner[i], d = inner[next];
            Vector3 frontA = Point(a.X * 0.89f, a.Y * 0.87f, -1f),
                frontB = Point(b.X * 0.89f, b.Y * 0.87f, -1f);
            Vector3 backA = Point(a.X, a.Y, -0.78f), backB = Point(b.X, b.Y, -0.78f);
            Vector3 holeA = Point(c.X, c.Y, -1f), holeB = Point(d.X, d.Y, -1f);
            Vector3 deepA = Point(c.X, c.Y, -0.87f), deepB = Point(d.X, d.Y, -0.87f);
            Vector2 outward = (a + b).Normalized();
            Vector3 n = new(outward.X, outward.Y, 0f);
            Face(frontA, frontB, holeB, holeA, Vector3.Forward, Steel(0.98f));
            // Derive the sloped outer-wall normal in mount-local space.
            Vector3 slopedNormal = new(n.X, n.Y, -0.28f);
            Face(backA, backB, frontB, frontA, slopedNormal.Normalized(), Steel(0.75f));
            Face(holeA, holeB, deepB, deepA, -n, Steel(0.27f));
            Face(backB, backA, Point(c.X, c.Y, -0.78f), Point(d.X, d.Y, -0.78f),
                Vector3.Back, Steel(0.53f));
        }
    }

    // =========================================================
    // Compact light artillery: retain the original chevron silhouette and exact
    // authored barrel axis, but add a shallow layered hull and selective armor.
    // One shared triangle surface; no independently animated parts or nodes.
    private static void AppendLightArtilleryArmor(SurfaceTool surface, UnitOutline outline, float height)
    {
        Color Steel(float shade) => new(shade, 0f, 0f);
        Color Paint(float shade) => new(0f, shade, 0f);
        Color Trim(float shade) => new(0f, 0f, shade);
        void Box(Vector3 center, Vector3 size, Color mask, float pitch = 0f, float yaw = 0f)
        {
            const float inverseSqrtTwo = 0.70710678f;
            AppendPrism(surface, 4, size.X * inverseSqrtTwo, size.Z * inverseSqrtTwo,
                size.Y, Mathf.Pi * 0.25f, center, mask, 0.16f, sideShade: SoldierSideShade,
                yaw: yaw, pitch: pitch, armorMask: true);
        }

        float x = outline.RadiusX;
        // Faction-painted main hull distinguishes mobile units from neutral-metal buildings.
        // Keep the original ground contact and all existing dimensions.
        AppendPrism(surface, outline.Sides, x, outline.RadiusZ, height * 0.78f, outline.Rotation,
            Vector3.Down * height * 0.11f, Paint(0.86f), customOutline: outline,
            sideShade: SoldierSideShade, armorMask: true);
        float deck = height * 0.28f;
        // Swept shoulder pods run along the two original chevron arms.
        // Scale from the authored width so this respects size multiplier changes.
        for (int side = -1; side <= 1; side += 2)
        {
            float yaw = -side * Mathf.Pi * 0.25f;
            Box(new Vector3(side * x * 0.49f, deck + height * 0.06f, -x * 0.10f),
                new Vector3(x * 0.29f, height * 0.18f, x * 0.87f), Steel(1f), yaw: yaw);
            Box(new Vector3(side * x * 0.49f, deck + height * 0.18f, -x * 0.10f),
                new Vector3(x * 0.23f, height * 0.12f, x * 0.68f), Paint(0.94f), yaw: yaw);
            Box(new Vector3(side * x * 0.70f, deck + height * 0.12f, x * 0.13f),
                new Vector3(x * 0.17f, height * 0.09f, x * 0.13f), Trim(0.85f));
        }
        // Low central gun saddle, rather than a tall heavy turret.
        Vector3 mount = outline.ArtilleryBarrelMount(height);
        Vector3 tip = outline.ArtilleryBarrelTip(height);
        Vector3 axis = (tip - mount).Normalized();
        float length = outline.BarrelLength, width = outline.BarrelWidth;
        float pitch = outline.ChevronBarrelElevation;
        Box(new Vector3(0f, deck + height * 0.03f, mount.Z + x * 0.06f),
            new Vector3(x * 0.53f, height * 0.23f, x * 0.48f), Steel(0.98f));
        Box(mount + axis * (length * 0.49f),
            new Vector3(width, height * 0.24f, length * 0.98f), Steel(1f), pitch);
        Box(mount + axis * (length * 0.16f),
            new Vector3(width * 1.48f, height * 0.35f, length * 0.30f), Paint(0.77f), pitch);
        Vector3 top = new Basis(Vector3.Right, pitch) * Vector3.Up;
        Box(mount + axis * (length * 0.48f) + top * (height * 0.132f),
            new Vector3(width * 0.46f, height * 0.036f, length * 0.34f), Trim(0.90f), pitch);
        Box(mount + axis * (length * 0.86f),
            new Vector3(width * 1.35f, height * 0.32f, length * 0.20f), Paint(0.92f), pitch);
        // End face ends exactly at the existing muzzle; no launch-origin change.
        Box(tip - axis * (length * 0.012f),
            new Vector3(width * 0.74f, height * 0.18f, length * 0.024f), Steel(0.20f), pitch);
    }

    // =========================================================
    // Six beveled-look deck plates sit over a darkened cap. Built once per type
    // so the existing faction MultiMesh, FX2 cracks and hit colours still work.
    // All detail stays inside the original hexagonal footprint.
    // =========================================================
    // Tier-3 siege infantry: six-sided armored torso, two planted piston legs,
    // a recessed power core and a broad blade on a central rotary bearing.
    // Rest pose and blade orbit stay inside the original circular clearance.
    private static void AppendHexagonSiegeRobot(SurfaceTool surface, UnitOutline outline, float height)
    {
        float x = outline.RadiusX, z = outline.RadiusZ;
        const float diagonal = 0.70710678f;
        Color Steel(float shade) => new(shade, 0f, 0f);
        Color Paint(float shade) => new(0f, shade, 0f);
        Color Trim(float shade) => new(0f, 0f, shade);
        void Block(float px, float py, float pz, float w, float h, float d, Color mask,
            bool swing = false, bool foot = false, float yaw = 0f)
        {
            AppendPrism(surface, 4, w * x * diagonal, d * z * diagonal, h * height,
                Mathf.Pi * 0.25f, new Vector3(px * x, py * height, pz * z), mask,
                sideShade: SoldierSideShade, yaw: yaw, armorMask: true, swingPart: swing, walkPart: foot);
        }
        void Hex(float px, float py, float pz, float radius, float h, Color mask, bool swing = false)
        {
            AppendPrism(surface, 6, x * radius, z * radius, height * h, outline.Rotation,
                new Vector3(px * x, py * height, pz * z), mask,
                sideShade: SoldierSideShade, armorMask: true, swingPart: swing);
        }

        Hex(0f, -0.19f, 0.08f, 0.60f, 0.30f, Steel(0.95f));
        Hex(0f, 0.02f, 0.07f, 0.66f, 0.34f, Paint(0.89f));
        Hex(0f, 0.20f, 0.07f, 0.56f, 0.16f, Paint(0.98f));
        // Broad shoulders preserve the hexagonal silhouette, with dark mechanical gaps.
        for (int side = -1; side <= 1; side += 2)
        {
            Hex(side * 0.54f, 0.04f, 0.10f, 0.29f, 0.37f, Paint(0.96f));
            Block(side * 0.39f, -0.30f, 0.05f, 0.30f, 0.40f, 0.49f, Steel(0.92f), foot: true);
            Block(side * 0.39f, -0.40f, -0.03f, 0.46f, 0.20f, 0.66f, Paint(0.90f), foot: true);
            Block(side * 0.39f, -0.29f, -0.24f, 0.25f, 0.06f, 0.19f, Trim(0.78f), foot: true);
            Block(side * 0.27f, 0.29f, 0.43f, 0.22f, 0.09f, 0.20f, Steel(0.91f));
        }
        // Low hexagonal command head with recessed visor and a rear power pack.
        Hex(0f, 0.38f, 0.15f, 0.33f, 0.24f, Paint(1f));
        Block(0f, 0.37f, -0.17f, 0.40f, 0.07f, 0.06f, Trim(0.97f));
        Block(0f, 0.17f, 0.63f, 0.35f, 0.16f, 0.20f, Steel(0.90f));
        Block(0f, 0.24f, 0.63f, 0.22f, 0.06f, 0.13f, Trim(0.85f));

        // Central bearing and angled arm. All marked parts rotate around the
        // origin in XZ; the weapon stays connected throughout the cleave.
        Hex(0f, 0.26f, 0f, 0.19f, 0.14f, Steel(1f));
        Block(0.18f, 0.27f, -0.29f, 0.18f, 0.12f, 0.66f, Steel(1f), swing: true, yaw: 0.55f);
        // Broad faceted blade with a luminous cutting edge, not a second FX emitter.
        Vector2[] blade = { new(-0.92f, -0.25f), new(-0.35f, -0.85f), new(0.82f, -0.70f),
            new(1f, 0.15f), new(0.45f, 0.76f), new(-0.80f, 0.48f) };
        AppendPrism(surface, blade.Length, x * 0.31f, z * 0.22f, height * 0.14f, 0f,
            new Vector3(x * 0.35f, height * 0.27f, -z * 0.59f), Paint(0.96f),
            sideShade: SoldierSideShade, yaw: 0.30f, armorMask: true, visualOutline: blade, swingPart: true);
        AppendPrism(surface, blade.Length, x * 0.25f, z * 0.17f, height * 0.045f, 0f,
            new Vector3(x * 0.35f, height * 0.35f, -z * 0.61f), Trim(0.92f),
            sideShade: SoldierSideShade, yaw: 0.30f, armorMask: true, visualOutline: blade, swingPart: true);
    }

    private static void AppendHexagonSiegeArmor(SurfaceTool surface, UnitOutline outline, float height)
    {
        float deck = height * 0.5f;
        float plateBaseY = deck + height * 0.008f;
        float plateTopY = deck + height * 0.050f;
        var sideTint = new Color(0.57f, 0.57f, 0.57f);
        var innerTint = new Color(0.68f, 0.68f, 0.68f);
        var centerTint = new Color(0.66f, 0.66f, 0.66f);

        for (int i = 0; i < 6; i++)
        {
            Vector2 cornerA = outline.Vertex(i);
            Vector2 cornerB = outline.Vertex((i + 1) % 6);
            // Trim each wedge on both spoke edges, leaving six readable dark seams.
            Vector2 innerA = (cornerA * 0.37f).Lerp(cornerB * 0.37f, 0.11f);
            Vector2 innerB = (cornerB * 0.37f).Lerp(cornerA * 0.37f, 0.11f);
            Vector2 outerA = (cornerA * 0.81f).Lerp(cornerB * 0.81f, 0.055f);
            Vector2 outerB = (cornerB * 0.81f).Lerp(cornerA * 0.81f, 0.055f);

            Vector3 topInnerA = new(innerA.X, plateTopY, innerA.Y);
            Vector3 topInnerB = new(innerB.X, plateTopY, innerB.Y);
            Vector3 topOuterA = new(outerA.X, plateTopY, outerA.Y);
            Vector3 topOuterB = new(outerB.X, plateTopY, outerB.Y);
            Vector3 lowInnerA = new(innerA.X, plateBaseY, innerA.Y);
            Vector3 lowInnerB = new(innerB.X, plateBaseY, innerB.Y);
            Vector3 lowOuterA = new(outerA.X, plateBaseY, outerA.Y);
            Vector3 lowOuterB = new(outerB.X, plateBaseY, outerB.Y);

            // The two forward plates catch a little more light to indicate facing.
            Color topTint = i == 0 || i == 5
                ? Colors.White : new Color(0.92f, 0.92f, 0.92f);
            AddQuad(surface, topInnerA, topInnerB, topOuterB, topOuterA, Vector3.Up, topTint);

            Vector3 edge = topOuterB - topOuterA;
            Vector3 outward = new Vector3(edge.Z, 0f, -edge.X).Normalized();
            AddQuad(surface, lowOuterA, topOuterA, topOuterB, lowOuterB, outward, sideTint);
            AddQuad(surface, lowInnerB, topInnerB, topInnerA, lowInnerA, -outward, innerTint);
        }

        // Shallow darker central hexagon, without glow or an extra material.
        Vector3 center = new(0f, deck + height * 0.014f, 0f);
        for (int i = 0; i < 6; i++)
        {
            Vector2 a = outline.Vertex(i) * 0.29f;
            Vector2 b = outline.Vertex((i + 1) % 6) * 0.29f;
            AddTriangle(surface, center,
                new Vector3(b.X, center.Y, b.Y), new Vector3(a.X, center.Y, a.Y),
                Vector3.Up, centerTint);
        }
    }

    // =========================================================
    // Raised deck armor, narrow prow ridge, vents and side insets are baked once
    // into the shared Dreadnaught mesh. They do not change its combat footprint.
    private static void AppendDreadnaughtFortress(SurfaceTool surface, UnitOutline outline, float height)
    {
        float x = outline.RadiusX, z = outline.RadiusZ;
        const float diagonal = .70710678f;
        Color Steel(float shade) => new(shade, 0f, 0f);
        Color Paint(float shade) => new(0f, shade, 0f);
        Color Trim(float shade) => new(0f, 0f, shade);
        void Block(float px, float py, float pz, float w, float h, float d, Color mask, float variant = 0f)
            => AppendPrism(surface, 4, w * x * diagonal, d * z * diagonal, h * height,
                Mathf.Pi * .25f, new Vector3(px * x, py * height, pz * z), mask,
                sideShade: SoldierSideShade, armorMask: true, armorVariant: variant);
        void HullLayer(float width, float length, float y, float h, Color mask, float variant = 0f)
        {
            var layer = outline with { RadiusX = x * width, RadiusZ = z * length };
            AppendPrism(surface, layer.Sides, layer.RadiusX, layer.RadiusZ, height * h, layer.Rotation,
                new Vector3(0f, y * height, 0f), mask, customOutline: layer,
                sideShade: SoldierSideShade, armorMask: true, armorVariant: variant);
        }

        // Tier one: narrow chassis between two visibly separate, tall track belts.
        // Keep the pointed prow and existing authoritative XZ envelope.
        HullLayer(.71f, 1f, -.25f, .45f, Steel(.83f), .125f);
        for (int side = -1; side <= 1; side += 2)
        {
            Block(side * .74f, -.24f, .25f, .50f, .52f, 1.42f, Steel(.92f), .125f);
            // Exposed raised tread bars around the outer face, not concealed by the hull.
            for (int tread = 0; tread < 8; tread++)
                Block(side * .957f, -.27f, -.35f + tread * .178f,
                    .075f, .39f, .080f, Steel(.91f), tread % 2 == 0 ? .25f : .125f);
            for (int wheel = 0; wheel < 4; wheel++)
            {
                // Low faceted road-wheel hubs sit inside the track silhouette.
                AppendPrism(surface, 8, height * .13f, height * .13f, x * .045f, 0f,
                    new Vector3(side * .986f * x, -.24f * height, (-.23f + wheel * .31f) * z),
                    Steel(.76f), sideShade: SoldierSideShade, armorMask: true,
                    orientation: new Basis(Vector3.Forward, Mathf.Pi * .5f), armorVariant: .25f);
            }
            Block(side * .76f, .035f, .25f, .44f, .19f, 1.39f, Steel(.88f));
            for (int skirt = 0; skirt < 3; skirt++)
                Block(side * .82f, .035f, -.20f + skirt * .46f, .30f, .22f, .36f,
                    skirt == 1 ? Paint(.96f) : Steel(.95f), skirt == 2 ? .25f : 0f);
        }

        // Tier two: substantial glacis and shoulder armor, recessed from the tracks.
        HullLayer(.84f, .97f, .045f, .31f, Steel(.95f));
        Block(0f, .13f, -.52f, .82f, .20f, .40f, Paint(.96f));
        Block(0f, .07f, -.80f, .34f, .18f, .24f, Steel(.98f), .25f);
        for (int side = -1; side <= 1; side += 2)
        {
            // Four turret stations are separated from the central superstructure.
            Block(side * .68f, .18f, -.36f, .39f, .26f, .22f, Steel(.94f));
            Block(side * .68f, .18f, .64f, .39f, .26f, .22f, Steel(.94f));
            Block(side * .68f, .295f, -.36f, .31f, .03f, .18f, Paint(.96f));
            Block(side * .68f, .295f, .64f, .31f, .03f, .18f, Paint(.96f));
            Block(side * .40f, .21f, -.60f, .15f, .05f, .06f, Trim(.95f));
        }

        // Tier three: a tall, chamfered central citadel and raised cannon ring.
        // The rear engine deck steps down below the upper command block.
        Block(0f, .29f, -.015f, 1.05f, .41f, .83f, Steel(.94f));
        Block(0f, .34f, -.43f, .68f, .20f, .11f, Paint(.98f));
        Block(0f, .465f, 0f, .84f, .07f, .47f, Steel(.97f), .25f);
        Block(0f, .24f, .66f, .86f, .26f, .34f, Steel(.86f));
        for (int side = -1; side <= 1; side += 2)
        {
            Block(side * .49f, .29f, .015f, .11f, .22f, .43f, Paint(.86f), .125f);
            Block(side * .37f, .41f, -.31f, .18f, .11f, .12f, Paint(.96f));
            Block(side * .32f, .415f, .34f, .18f, .12f, .15f, Steel(.96f), .25f);
            for (int vent = 0; vent < 3; vent++)
                Block(side * .20f, .38f, .56f + vent * .08f, .29f, .035f, .045f, Steel(.85f), .125f);
        }
    }

    // =========================================================
    // One weapon geometry contract for placement portraits, wrecks and independently aiming live mounts.
    internal static Mesh CreateDreadnaughtWeapon(Vector3 dimensions, bool minigun, float hullScale, Color tint,
        UnitLodTier tier = UnitLodTier.Full)
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetMaterial(CreatePreviewArmor(tint, true, wreck: false));
        AppendDreadnaughtWeapon(surface, new Transform3D(Basis.FromScale(dimensions), Vector3.Zero), minigun, hullScale, tier);
        return surface.Commit();
    }

    private static void AppendDreadnaughtWeapon(SurfaceTool surface, Transform3D pose, bool minigun, float hullScale,
        UnitLodTier tier = UnitLodTier.Full)
    {
        const float diagonal = .70710678f;
        Vector3 dims = new(pose.Basis.X.Length(), pose.Basis.Y.Length(), pose.Basis.Z.Length());
        Basis orientation = pose.Basis.Orthonormalized();
        Color Steel(float shade) => new(shade, 0f, 0f);
        Color Paint(float shade) => new(0f, shade, 0f);
        void Block(Vector3 offset, Vector3 size, Color mask, float variant = 0f)
            => AppendPrism(surface, 4, size.X * diagonal, size.Z * diagonal, size.Y,
                Mathf.Pi * .25f, pose.Origin + orientation * offset, mask,
                sideShade: SoldierSideShade, armorMask: true, orientation: orientation, armorVariant: variant);

        if (minigun)
        {
            Vector3 scale = new(dims.X / .16f, dims.Y / .16f, dims.Z / 1.35f);
            void GunBlock(Vector3 offset, Vector3 size, Color mask, float variant = 0f)
                => Block(offset * scale, size * scale, mask, variant);
            if (tier == UnitLodTier.Full)
                GunBlock(new Vector3(0f, -.25f, 0f), new Vector3(1.16f, .15f, 1.10f), Steel(.83f), .125f);
            GunBlock(Vector3.Zero, new Vector3(1.10f, .58f, 1.02f), Steel(.94f));
            if (tier != UnitLodTier.Minimal)
                GunBlock(new Vector3(0f, .31f, .08f), new Vector3(.77f, .10f, .67f), Paint(.98f));
            if (tier == UnitLodTier.Full)
                GunBlock(new Vector3(0f, .015f, -.47f), new Vector3(.76f, .32f, .24f), Steel(.97f), .25f);
            for (int side = -1; side <= 1; side += 2)
            {
                GunBlock(new Vector3(side * .19f, 0f, -.675f),
                    new Vector3(.16f, .16f, 1.35f), Steel(.96f), .25f);
                if (tier == UnitLodTier.Full)
                    GunBlock(new Vector3(side * .19f, 0f, -1.26f),
                        new Vector3(.23f, .23f, .18f), Steel(.9f));
            }
            return;
        }

        void Housing(Vector3 offset, Vector3 size, Color mask, float variant = 0f)
            => Block(offset * hullScale, size * hullScale, mask, variant);
        if (tier == UnitLodTier.Full)
            Housing(new Vector3(0f, -.55f, 0f), new Vector3(2.25f, .68f, 2.10f), Steel(.77f), .125f);
        Housing(Vector3.Zero, new Vector3(2.28f, 1.02f, 2.08f), Steel(.97f));
        if (tier != UnitLodTier.Minimal)
            Housing(new Vector3(0f, .54f, .13f), new Vector3(1.56f, .13f, 1.32f), Paint(.97f));
        if (tier == UnitLodTier.Full)
            Housing(new Vector3(0f, .02f, -.88f), new Vector3(1.32f, .68f, .50f), Steel(.94f), .25f);
        float length = dims.Z;
        Block(new Vector3(0f, 0f, -length * .5f), new Vector3(dims.X * .68f, dims.Y * .68f, length), Steel(.97f), .25f);
        if (tier != UnitLodTier.Minimal)
            Block(new Vector3(0f, 0f, -length * .21f), new Vector3(dims.X * 1.30f, dims.Y * 1.30f, length * .42f), Steel(.91f));
        if (tier == UnitLodTier.Full)
            Block(new Vector3(0f, 0f, -length * .69f), new Vector3(dims.X * .92f, dims.Y * .92f, length * .10f), Steel(.94f));
        Block(new Vector3(0f, 0f, -length * .965f), new Vector3(dims.X * 1.30f, dims.Y * 1.30f, length * .07f), Steel(.93f));
    }

    private static void AppendDreadnaughtDetails(SurfaceTool surface, UnitOutline outline, float height)
    {
        float x = outline.RadiusX, z = outline.RadiusZ, deck = height * 0.5f;
        float lower = deck + height * 0.012f, upper = deck + height * 0.065f;

        // Inset convex plate follows the wedge nose without covering the corner turrets.
        ReadOnlySpan<Vector2> plate =
        [
            new(0f, -0.78f), new(0.43f, -0.29f), new(0.43f, 0.39f),
            new(0.31f, 0.53f), new(-0.31f, 0.53f),
            new(-0.43f, 0.39f), new(-0.43f, -0.29f)
        ];
        for (int i = 0; i < plate.Length; i++)
        {
            int next = (i + 1) % plate.Length;
            Vector2 a = plate[i], b = plate[next];
            Vector3 outerA = new(a.X * x, lower, a.Y * z);
            Vector3 outerB = new(b.X * x, lower, b.Y * z);
            Vector3 topA = new(a.X * x * 0.94f, upper, a.Y * z * 0.94f);
            Vector3 topB = new(b.X * x * 0.94f, upper, b.Y * z * 0.94f);
            Vector3 outward = new(outerB.Z - outerA.Z, 0f, outerA.X - outerB.X);
            outward = outward.Normalized();
            AddTriangle(surface, new Vector3(0f, upper, 0f), topB, topA,
                Vector3.Up, new Color(0.91f, 0.96f, 1f));
            AddQuad(surface, outerA, topA, topB, outerB,
                outward, new Color(0.72f, 0.84f, 0.97f));
        }

        // A restrained keel along the pointed front breaks up the otherwise flat prow.
        AppendBeveledRectangle(surface,
            new Vector3(0f, deck + height * 0.038f, -z * 0.76f),
            new Vector3(x * 0.12f, height * 0.075f, z * 0.23f),
            new Color(0.91f, 0.95f, 1f), SoldierSideShade);

        // Two deck rails and short vents give the large hull readable detail from above.
        for (int side = -1; side <= 1; side += 2)
        {
            AppendBeveledRectangle(surface,
                new Vector3(side * x * 0.78f, deck + height * 0.018f, z * 0.14f),
                new Vector3(x * 0.19f, height * 0.036f, z * 0.35f),
                new Color(0.82f, 0.90f, 1f), SoldierSideShade);
            for (int vent = 0; vent < 2; vent++)
            {
                AppendBeveledRectangle(surface,
                    new Vector3(side * x * 0.65f, deck + height * 0.019f, z * (0.39f + vent * 0.12f)),
                    new Vector3(x * 0.28f, height * 0.038f, z * 0.055f),
                    new Color(0.57f, 0.69f, 0.82f), SoldierSideShade);
            }

            // Flat vertical side armor panels add depth without widening the hull.
            float panelX = side * (x + 0.008f);
            for (int panel = 0; panel < 2; panel++)
            {
                float zStart = z * (0.08f + panel * 0.34f);
                float zEnd = zStart + z * 0.23f;
                if (side < 0) (zStart, zEnd) = (zEnd, zStart);
                Vector3 bottomA = new(panelX, -height * 0.24f, zStart);
                Vector3 topA = new(panelX, height * 0.06f, zStart);
                Vector3 topB = new(panelX, height * 0.06f, zEnd);
                Vector3 bottomB = new(panelX, -height * 0.24f, zEnd);
                AddQuad(surface, bottomA, topA, topB, bottomB, new Vector3(side, 0f, 0f),
                    new Color(0.55f, 0.65f, 0.78f));
            }
        }
    }

    private static void AppendDrillRig(SurfaceTool surface, UnitOutline outline, float height)
    {
        float x = outline.RadiusX, z = outline.RadiusZ;
        AppendBeveledRectangle(surface, new Vector3(0f, 0f, z * 0.11f),
            new Vector3(x * 2f, height, z * 1.22f), Colors.White, SoldierSideShade);

        var steel = new Color(0.78f, 0.78f, 0.78f);
        var baseCenter = new Vector3(0f, height * 0.08f, -z * 0.55f);
        AppendBeveledRectangle(surface, baseCenter,
            new Vector3(x * 0.72f, height * 0.62f, z * 0.24f), steel * 0.75f, SoldierSideShade);

        const int facets = 6;
        float radius = x * 0.34f;
        var tip = new Vector3(0f, baseCenter.Y, -outline.DrillLengthFromOrigin);
        for (int i = 0; i < facets; i++)
        {
            float first = Mathf.Tau * i / facets, second = Mathf.Tau * (i + 1) / facets;
            Vector3 a = baseCenter + new Vector3(Mathf.Cos(first), Mathf.Sin(first), 0f) * radius;
            Vector3 b = baseCenter + new Vector3(Mathf.Cos(second), Mathf.Sin(second), 0f) * radius;
            Vector3 normal = (tip - a).Cross(b - a).Normalized();
            AddTriangle(surface, a, tip, b, normal, steel * Mathf.Lerp(0.58f, 1f, (normal.Y + 1f) * 0.5f));
        }
    }

    public static void AppendBeveledRectangle(SurfaceTool surface, Vector3 center, Vector3 size, Color tint,
        float sideShade = 1f, float pitch = 0f)
    {
        const float inverseSqrtTwo = 0.70710678f;
        AppendPrism(surface, 4, size.X * inverseSqrtTwo, size.Z * inverseSqrtTwo,
            size.Y, Mathf.Pi * 0.25f, center, tint, 0.16f, sideShade: sideShade, pitch: pitch);
    }

    internal static void AppendRocketBarrel(SurfaceTool surface, Transform3D pose)
    {
        const float inverseSqrtTwo = 0.70710678f;
        Vector3 size = new(pose.Basis.X.Length(), pose.Basis.Y.Length(), pose.Basis.Z.Length());
        AppendPrism(surface, 4, size.X * inverseSqrtTwo, size.Z * inverseSqrtTwo, size.Y, Mathf.Pi * 0.25f,
            pose * (MountedRocket.Muzzle * 0.5f), new Color(0.77f, 0.77f, 0.77f), sideShade: SoldierSideShade,
            orientation: pose.Basis.Orthonormalized());
    }

    private static void AppendPrism(SurfaceTool surface, int sides, float radiusX, float radiusZ,
        float height, float rotation, Vector3 center, Color tint, float rectangleInset = 0f,
        UnitOutline? customOutline = null, float sideShade = 1f, bool rimmedCap = false,
        float yaw = 0f, float topCapBrightness = 1f, float pitch = 0f, bool armorMask = false,
        Vector2[] visualOutline = null, bool swingPart = false, bool walkPart = false, int turretPart = 0,
        Basis? orientation = null, float armorVariant = 0f)
    {
        // Mount orientation or artillery pitch is baked once, never per soldier.
        bool rotated = orientation.HasValue || pitch != 0f;
        Basis tilt = orientation ?? (pitch == 0f ? Basis.Identity : new Basis(Vector3.Right, pitch));
        Vector3 Point(Vector3 p) => rotated ? center + tilt * (p - center) : p;
        Vector3 Normal(Vector3 n) => rotated ? tilt * n : n;
        void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Color color) =>
            AddTriangle(surface, Point(a), Point(b), Point(c), Normal(normal), color, armorMask, swingPart, walkPart, turretPart, armorVariant);
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Color color) =>
            AddQuad(surface, Point(a), Point(b), Point(c), Point(d), Normal(normal), color, armorMask, swingPart, walkPart, turretPart, armorVariant);
        float half = height * 0.5f;
        float bevelRise = Mathf.Min(height * 0.16f, Mathf.Min(radiusX, radiusZ) * 0.15f);
        float insetDistance = Mathf.Min(radiusX, radiusZ) * TopInsetFraction;
        float insetX = TopInsetFraction, insetZ = TopInsetFraction;
        if (rectangleInset > 0f)
        {
            insetDistance = rectangleInset;
            insetX = Mathf.Min(TopInsetFraction, rectangleInset / (radiusX * 0.70710678f));
            insetZ = Mathf.Min(TopInsetFraction, rectangleInset / (radiusZ * 0.70710678f));
        }
        var top = new Vector3[sides];
        var shoulder = new Vector3[sides];
        var bottom = new Vector3[sides];

        // Each concave outline uses an interior point that sees every edge of its cap.
        Vector3 cap = Vector3.Zero;
        bool concaveFork = customOutline?.IsDeepFork == true;
        if (!concaveFork && customOutline is UnitOutline outline)
            cap.Z = outline.IsDreadnaught ? 0f : outline.IsPike ? radiusZ * 0.32f : -radiusZ * 0.44f;
        for (int i = 0; i < sides; i++)
        {
            float angle = rotation + i * Mathf.Tau / sides;
            float x = Mathf.Cos(angle) * radiusX, z = Mathf.Sin(angle) * radiusZ;
            if (visualOutline != null)
            {
                x = visualOutline[i].X * radiusX;
                z = visualOutline[i].Y * radiusZ;
            }
            else if (customOutline.HasValue)
            {
                Vector2 vertex = customOutline.Value.Vertex(i);
                x = vertex.X;
                z = vertex.Y;
            }
            if (yaw != 0f)
            {
                Vector2 yawRotated = new Vector2(x, z).Rotated(yaw);
                x = yawRotated.X;
                z = yawRotated.Y;
            }
            top[i] = center + new Vector3(Mathf.Lerp(x, cap.X, insetX), half, Mathf.Lerp(z, cap.Z, insetZ));
            shoulder[i] = center + new Vector3(x, half - bevelRise, z);
            bottom[i] = center + new Vector3(x, -half, z);
        }

        if (concaveFork) AppendForkCaps(surface, top, bottom, tint, armorMask);
        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;
            Vector3 edge = shoulder[next] - shoulder[i];
            Vector3 outward = new Vector3(edge.Z, 0f, -edge.X).Normalized();

            if (rimmedCap)
            {
                Vector3 capCenter = center + Vector3.Up * half;
                Vector3 recess = Vector3.Down * (height * 0.035f);
                Vector3 inner = capCenter.Lerp(top[i], 0.84f) + recess;
                Vector3 innerNext = capCenter.Lerp(top[next], 0.84f) + recess;
                Quad(inner, innerNext, top[next], top[i], Vector3.Up, Colors.White * tint);
                Triangle(capCenter + recess, innerNext, inner, Vector3.Up, tint * 0.68f);
            }
            else if (!concaveFork)
                Triangle(center + cap + Vector3.Up * half, top[next], top[i], Vector3.Up, TopTint * tint * topCapBrightness);
            if (!concaveFork) Triangle(center + cap + Vector3.Down * half, bottom[i], bottom[next], Vector3.Down, BottomTint * tint);

            Quad(bottom[i], shoulder[i], shoulder[next], bottom[next],
                outward, SideTint(outward) * tint * sideShade);
            Vector3 bevelNormal = (outward * bevelRise + Vector3.Up * insetDistance).Normalized();
            Quad(shoulder[i], top[i], top[next], shoulder[next],
                bevelNormal, BevelTint(outward) * tint * Mathf.Lerp(1f, sideShade, 0.5f));
        }
    }

    // Triangulate the concave cap once per shared mesh so the notch stays open.
    private static void AppendForkCaps(SurfaceTool surface, Vector3[] top, Vector3[] bottom, Color tint, bool armorMask)
    {
        var outline = new Vector2[bottom.Length];
        for (int i = 0; i < outline.Length; i++) outline[i] = new Vector2(bottom[i].X, bottom[i].Z);
        int[] triangles = Geometry2D.TriangulatePolygon(outline);
        for (int i = 0; i < triangles.Length; i += 3)
        {
            int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
            if ((top[b] - top[a]).Cross(top[c] - top[a]).Y < 0f) (b, c) = (c, b);
            AddTriangle(surface, top[a], top[b], top[c], Vector3.Up, tint, armorMask);
            AddTriangle(surface, bottom[a], bottom[c], bottom[b], Vector3.Down, BottomTint * tint, armorMask);
        }
    }

    // =========================================================
    private static float SideBrightness(Vector3 outward)
    {
        // Fixed fake northwest sun, with no run-time lighting or per-instance material cost.
        return Mathf.Clamp(0.73f - 0.10f * outward.X - 0.12f * outward.Z, 0.58f, 0.86f);
    }

    private static Color SideTint(Vector3 outward)
    {
        float brightness = SideBrightness(outward);
        return new Color(brightness, brightness, brightness);
    }

    private static Color BevelTint(Vector3 outward)
    {
        // Extra intermediate tone makes the top chamfer read as a softened edge.
        float brightness = Mathf.Lerp(SideBrightness(outward), 1f, 0.58f);
        return new Color(brightness, brightness, brightness);
    }

    private static void AddQuad(SurfaceTool surface, Vector3 a, Vector3 b, Vector3 c, Vector3 d,
        Vector3 normal, Color tint, bool armorMask = false, bool swingPart = false, bool walkPart = false, int turretPart = 0, float armorVariant = 0f)
    {
        AddTriangle(surface, a, b, c, normal, tint, armorMask, swingPart, walkPart, turretPart, armorVariant);
        AddTriangle(surface, a, c, d, normal, tint, armorMask, swingPart, walkPart, turretPart, armorVariant);
    }

    private static void AddTriangle(SurfaceTool surface, Vector3 a, Vector3 b, Vector3 c,
        Vector3 normal, Color tint, bool armorMask = false, bool swingPart = false, bool walkPart = false, int turretPart = 0, float armorVariant = 0f)
    {
        surface.SetNormal(normal);
        if (armorMask)
        {
            // Store material kind + baked face brightness in UV; COLOR remains
            // white so the existing instance RGB and fracture alpha survive.
            float kind = (tint.R > 0f ? 1f : tint.G > 0f ? 2f : 3f) + armorVariant;
            // Negative kinds mark the arm; +4 marks boots. Material stays the same.
            float taggedKind = turretPart > 0 ? 4f + turretPart * 4f + kind : swingPart ? -kind : walkPart ? kind + 4f : kind;
            surface.SetUV(new Vector2(taggedKind, Mathf.Max(tint.R, Mathf.Max(tint.G, tint.B))));
            surface.SetColor(Colors.White);
        }
        else surface.SetColor(tint);
        // Preserve the project's existing Godot clockwise front-face convention.
        surface.AddVertex(a);
        surface.AddVertex(c);
        surface.AddVertex(b);
    }
}
