// Cached, single-surface faceted aircraft; +Z is the existing flight-forward axis.
using Godot;

namespace MassiveRts;

internal static class AirframeMeshes
{
    private static Mesh interceptor, bomber, support, repairDrone, repairPod;
    private enum Model { Interceptor, Bomber, Support, RepairDrone, RepairPod }
    private static ShaderMaterial armor;
    internal static ShaderMaterial Armor => armor ??= new ShaderMaterial
    {
        Shader = GD.Load<Shader>("res://GAMEPLAY/COMBAT/AIR/AirframeArmor.gdshader")
    };

    internal static Mesh Get(bool heavy) =>
        heavy ? (bomber ??= Build(Model.Bomber)) : (interceptor ??= Build(Model.Interceptor));

    internal static Mesh Support => support ??= Build(Model.Support);
    internal static Mesh RepairDrone => repairDrone ??= Build(Model.RepairDrone);
    internal static Mesh RepairPod => repairPod ??= Build(Model.RepairPod);
    internal static readonly Vector3 SupportWingtip = new(6f, 0f, -0.80f);

    // UnitLodMeshes owns the per-canonical-airframe cache. Match the existing
    // enhanced mesh choice, including an editor draft's CanBombGround setting.
    internal static Mesh CreateLod(UnitDefinition unit, Material material, bool minimal) =>
        Build(unit.CanBombGround ? Model.Bomber : Model.Interceptor,
            minimal ? UnitLodTier.Minimal : UnitLodTier.Reduced, material);

    private static Mesh Build(Model model, UnitLodTier tier = UnitLodTier.Full, Material material = null)
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        // Full/support meshes keep their original material assignment behavior.
        // Lower deployable tiers share the aircraft material used by live batches.
        if (material != null) surface.SetMaterial(material);
        bool full = tier == UnitLodTier.Full;
        bool minimal = tier == UnitLodTier.Minimal;
        // Same six mask channels as the Tank Destroyer; no separate shader.
        const float Steel = 1f, Charcoal = 1.125f, Exposed = 1.25f,
            Paint = 2f, SecondaryPaint = 2.125f, Trim = 3f;

        // Convex XZ outlines; pronounced bevel ring, closed underside and flat caps.
        // Baked face shades keep the current inexpensive unshaded look.
        void Plate(Vector2[] outline, float bottomY, float topY, float kind, float shade, bool rotor = false)
        {
            Vector2 center = Vector2.Zero;
            foreach (var p in outline) center += p;
            center /= outline.Length;
            float shoulderY = Mathf.Lerp(bottomY, topY, 0.48f);
            Vector3 At(Vector2 p, float y) => new(p.X, y, p.Y);
            void Triangle(Vector3 a, Vector3 b, Vector3 c, float light)
            {
                Vector3 normal = (c - a).Cross(b - a).Normalized();
                foreach (var v in new[] { a, b, c })
                {
                    surface.SetNormal(normal);
                    surface.SetColor(Colors.White);
                    // Directional baked contrast gives volume without real lights.
                    float side = 1f - Mathf.Abs(normal.Y);
                    float directional = Mathf.Clamp(1f - side * (0.12f + 0.11f * normal.X + 0.13f * normal.Z), 0.66f, 1f);
                    surface.SetUV(new Vector2(rotor ? kind + 4 : kind, shade * light * directional));
                    surface.AddVertex(v);
                }
            }
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float light)
            {
                Triangle(a, b, c, light);
                Triangle(a, c, d, light);
            }
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 p = outline[i], q = outline[(i + 1) % outline.Length];
                Vector3 a = At(p, bottomY), b = At(q, bottomY);
                if (!full)
                {
                    // One sloped side ring, no redundant center vertices on
                    // convex caps. 4*n-4 triangles, same extreme planform.
                    float inset = minimal ? 0f : .12f;
                    Vector3 upperP = At(p.Lerp(center, inset), topY);
                    Vector3 upperQ = At(q.Lerp(center, inset), topY);
                    Quad(a, b, upperQ, upperP, .76f);
                    if (i > 0 && i < outline.Length - 1)
                    {
                        Triangle(At(outline[0], bottomY), b, a, .63f);
                        Triangle(At(outline[0].Lerp(center, inset), topY), upperP, upperQ, 1f);
                    }
                    continue;
                }
                Vector3 c = At(q, shoulderY), d = At(p, shoulderY);
                Vector3 e = At(p.Lerp(center, 0.18f), topY), f = At(q.Lerp(center, 0.18f), topY);
                Triangle(At(center, bottomY), b, a, 0.63f);
                Quad(a, b, c, d, 0.67f);
                Quad(d, c, f, e, 0.84f);
                Triangle(At(center, topY), e, f, 1f);
            }
        }

        // Centered rectangular hull parts, bevels produced by the same builder.
        void Block(float x, float z, float width, float length, float bottom, float top, float kind, float shade = 1f, bool rotor = false)
        {
            float w = width * 0.5f, l = length * 0.5f;
            Plate(new[] { new Vector2(x-w,z-l), new Vector2(x+w,z-l),
                new Vector2(x+w,z+l), new Vector2(x-w,z+l) }, bottom, top, kind, shade, rotor);
        }

        void SidePlate(int side, Vector2[] points, float bottom, float top, float kind, float shade = 1f)
        {
            // Mirror both outline and winding so all caps/sides remain consistently oriented.
            if (side < 0)
            {
                System.Array.Reverse(points);
                for (int i = 0; i < points.Length; i++) points[i].X = -points[i].X;
            }
            Plate(points, bottom, top, kind, shade);
        }

        // Lower tiers are authored assemblies rather than merely hiding a
        // few decorative parts. Preserve the full airframe's exact AABB,
        // +Z nose, wingtip and weapon/exhaust attachment coordinates.
        if (!full && model == Model.Interceptor)
        {
            Plate(new[] { new Vector2(-.27f,-.75f), new Vector2(.27f,-.75f),
                new Vector2(.36f,.40f), new Vector2(0f,1.48f), new Vector2(-.36f,.40f) },
                -.20f, .32f, Steel, 1f);
            if (minimal)
            {
                // Compact canopy and a single faction chevron.
                Block(0f,.36f,.29f,.60f,.25f,.56f,Exposed,.88f);
                Plate(new[] { new Vector2(-.17f,-.58f), new Vector2(.17f,-.58f),
                    new Vector2(0f,1.24f) }, .29f,.35f,Paint,.96f);
            }
            else
            {
                Plate(new[] { new Vector2(-.19f,-.60f), new Vector2(.19f,-.60f),
                    new Vector2(.25f,.24f), new Vector2(0f,1.30f), new Vector2(-.25f,.24f) },
                    .25f,.39f,SecondaryPaint,.98f);
                Plate(new[] { new Vector2(-.15f,-.20f), new Vector2(.15f,-.20f),
                    new Vector2(.19f,.43f), new Vector2(0f,.94f), new Vector2(-.19f,.43f) },
                    .32f,.52f,Charcoal,1f);
                Block(0f,.41f,.18f,.30f,.49f,.56f,Exposed,.84f);
            }
            Block(0f,-.52f,.40f,.46f,-.20f,.23f,Charcoal,.96f);
            if (!minimal)
                Block(0f,-.735f,.24f,.03f,-.10f,.10f,Trim,.85f);
            for (int side = -1; side <= 1; side += 2)
            {
                SidePlate(side,new[] { new Vector2(.20f,-.29f), new Vector2(.50f,-.31f),
                    new Vector2(1.72f,-.97f), new Vector2(.37f,.63f) },
                    -.105f,.095f,Steel,1f);
                Block(side*.42f,.44f,.20f,.56f,-.12f,.20f,Exposed,.91f);
                if (!minimal)
                {
                    SidePlate(side,new[] { new Vector2(.43f,-.23f),new Vector2(.66f,-.34f),
                        new Vector2(1.31f,-.73f),new Vector2(.47f,.39f) },
                        .064f,.145f,Paint,.93f);
                    SidePlate(side,new[] { new Vector2(1.28f,-.72f),new Vector2(1.72f,-.97f),
                        new Vector2(1.40f,-.59f) },.07f,.115f,Trim,.75f);
                    Block(side*.42f,.665f,.10f,.11f,-.045f,.045f,Charcoal,.95f);
                    Block(side*.27f,-.45f,.23f,.52f,-.20f,.32f,Charcoal,.96f);
                }
            }
            return surface.Commit();
        }
        if (!full && model == Model.Bomber)
        {
            Plate(new[] { new Vector2(-.67f,-.75f),new Vector2(.67f,-.75f),
                new Vector2(.79f,.45f),new Vector2(0f,1.70f),new Vector2(-.79f,.45f) },
                -.30f,.53f,Steel,1f);
            if (minimal)
            {
                Block(0f,.40f,.62f,1.16f,.49f,.79f,Charcoal,.94f);
                Plate(new[] { new Vector2(-.48f,-.60f),new Vector2(.48f,-.60f),
                    new Vector2(0f,1.42f) },.49f,.61f,Paint,.92f);
            }
            else
            {
                Plate(new[] { new Vector2(-.52f,-.61f),new Vector2(.52f,-.61f),
                    new Vector2(.62f,.37f),new Vector2(0f,1.45f),new Vector2(-.62f,.37f) },
                    .44f,.61f,SecondaryPaint,.98f);
                Plate(new[] { new Vector2(-.35f,-.34f),new Vector2(.35f,-.34f),
                    new Vector2(.39f,.62f),new Vector2(0f,1.14f),new Vector2(-.39f,.62f) },
                    .53f,.76f,Charcoal,.96f);
                Block(0f,.66f,.30f,.24f,.70f,.79f,Exposed,.84f);
                Block(0f,-.08f,.48f,.92f,-.36f,-.28f,Charcoal,.96f);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                SidePlate(side,new[] { new Vector2(.44f,-.58f),new Vector2(1.03f,-1.16f),
                    new Vector2(3.10f,-.62f),new Vector2(.55f,.87f) },
                    -.18f,.14f,Steel,1f);
                // One broad nacelle at minimal detail, retaining the rear port.
                Block(side*.94f,-.24375f,.48f,1.3075f,-.23f,minimal ? .61f : .48f,Charcoal,.98f);
                Block(side*.33f,-.07f,.14f,1.10f,-.44f,-.24f,Exposed,.86f);
                if (!minimal)
                {
                    SidePlate(side,new[] { new Vector2(.65f,-.51f),new Vector2(1.08f,-.94f),
                        new Vector2(2.22f,-.54f),new Vector2(.70f,.56f) },
                        .10f,.30f,Paint,.89f);
                    Block(side*.94f,-.16f,.42f,1.08f,.36f,.61f,SecondaryPaint,.98f);
                    Block(side*.94f,-.875f,.28f,.045f,-.045f,.20f,Trim,.94f);
                }
            }
            return surface.Commit();
        }

        if (model == Model.Support)
        {
            // Transport / support aircraft: original approximately 12 x 11
            // silhouette, thicker closed hull, swept wings and dual nacelles.
            Plate(new[] { new Vector2(-0.72f,-4.8f), new Vector2(0.72f,-4.8f),
                new Vector2(1.15f,-1.6f), new Vector2(1.10f,3.4f),
                new Vector2(0.45f,5.2f), new Vector2(-0.45f,5.2f),
                new Vector2(-1.10f,3.4f), new Vector2(-1.15f,-1.6f) },
                -0.83f, 0.94f, Steel, 1f);
            Block(0f, -0.25f, 1.45f, 6.7f, 0.78f, 1.19f, Paint, 0.92f);
            Plate(new[] { new Vector2(-0.65f,2.5f), new Vector2(0.65f,2.5f),
                new Vector2(0.56f,3.8f), new Vector2(0.24f,4.65f),
                new Vector2(-0.24f,4.65f), new Vector2(-0.56f,3.8f) },
                0.82f, 1.40f, Steel, 0.98f);
            Block(0f, 3.85f, 0.82f, 0.44f, 1.22f, 1.44f, Trim, 0.82f);
            for (int side = -1; side <= 1; side += 2)
            {
                SidePlate(side, new[] { new Vector2(0.85f,-1.9f), new Vector2(2.7f,-1.72f),
                    new Vector2(6f,-0.80f), new Vector2(5.85f,0.10f), new Vector2(1.05f,2.15f) },
                    -0.34f, 0.32f, Steel, 0.98f);
                SidePlate(side, new[] { new Vector2(1.50f,-1.25f), new Vector2(2.65f,-1.34f),
                    new Vector2(4.90f,-0.67f), new Vector2(1.55f,1.38f) },
                    0.24f, 0.47f, Paint, 0.94f);
                SidePlate(side, new[] { new Vector2(5.43f,-0.84f), new Vector2(6f,-0.80f),
                    new Vector2(5.85f,0.10f) }, 0.26f, 0.36f, Trim, 0.83f);
                Block(side * 2.05f, -0.16f, 1.0f, 3.25f, -0.65f, 0.83f, Steel);
                Block(side * 2.05f, -0.10f, 0.66f, 1.6f, 0.74f, 1.02f, Paint, 0.9f);
                Block(side * 2.05f, -1.77f, 0.74f, 0.26f, -0.40f, 0.48f, Steel, 0.55f);
                Block(side * 2.05f, -1.92f, 0.49f, 0.06f, -0.22f, 0.31f, Trim, 0.83f);
                SidePlate(side, new[] { new Vector2(0.53f,-4.55f), new Vector2(2.45f,-4.38f),
                    new Vector2(2.25f,-3.65f), new Vector2(0.62f,-2.98f) },
                    -0.06f, 0.26f, Steel, 0.92f);
                Block(side * 0.58f, -3.85f, 0.24f, 1.35f, 0.68f, 1.45f, Steel, 0.94f);
                Block(side * 0.58f, -3.85f, 0.22f, 0.56f, 1.38f, 1.53f, Paint, 0.95f);
            }
            Block(0f, -0.20f, 1.02f, 2.65f, -0.93f, -0.72f, Steel, 0.52f);
        }
        else if (model == Model.RepairPod)
        {
            // Reinforced octagonal delivery capsule, landing skids and luminous lid.
            Plate(new[] { new Vector2(-.75f,-1.02f), new Vector2(.75f,-1.02f),
                new Vector2(1.02f,-.75f), new Vector2(1.02f,.75f),
                new Vector2(.75f,1.02f), new Vector2(-.75f,1.02f),
                new Vector2(-1.02f,.75f), new Vector2(-1.02f,-.75f) },
                -.58f, .48f, Steel, .94f);
            Block(0f, 0f, 1.55f, 1.55f, .40f, .71f, Paint, .94f);
            Block(0f, 0f, .92f, .92f, .67f, .83f, Steel, 1f);
            Block(0f, 0f, .69f, .19f, .80f, .86f, Trim, .85f);
            Block(0f, 0f, .19f, .69f, .80f, .86f, Trim, .85f);
            for (int side = -1; side <= 1; side += 2)
            {
                Block(side * .78f, 0f, .42f, 1.90f, -.78f, -.48f, Steel, .65f);
                Block(side * .95f, 0f, .23f, 1.18f, -.39f, .33f, Paint, .92f);
                for (int end = -1; end <= 1; end += 2)
                {
                    Block(side * .78f, end * .78f, .34f, .34f, -.55f, .58f, Steel, .93f);
                    Block(side * .78f, end * .78f, .22f, .22f, .53f, .64f, Trim, .90f);
                }
            }
            Block(0f, .98f, .66f, .13f, -.22f, .12f, Steel, .65f);
            Block(0f, .99f, .44f, .10f, -.10f, .02f, Trim, .95f);
        }
        else if (model == Model.RepairDrone)
        {
            // Compact quad-style support drone with twin counter-rotating
            // two-blade rotors. Tagged blade vertices spin in SupportArmor.
            Block(0f, 0f, 0.62f, 0.46f, -0.14f, 0.14f, Steel, 1f);
            Block(0f, 0.01f, 0.42f, 0.32f, 0.09f, 0.22f, Paint, 0.94f);
            Block(0f, 0.16f, 0.22f, 0.06f, 0.18f, 0.24f, Trim, 0.91f);
            Block(0f, -0.02f, 0.20f, 0.19f, -0.19f, -0.11f, Trim, 0.74f);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 0.38f;
                Block(x * 0.67f, 0f, 0.32f, 0.12f, -0.035f, 0.055f, Steel, 0.82f);
                Block(x, 0f, 0.19f, 0.20f, -0.05f, 0.16f, Steel);
                Block(x, 0f, 0.15f, 0.15f, 0.12f, 0.19f, Paint);
                Block(x, 0f, 0.065f, 0.065f, 0.18f, 0.24f, Steel);
                Block(x, 0f, 0.44f, 0.067f, 0.235f, 0.265f, Steel, 1f, rotor: true);
                Block(x, 0f, 0.067f, 0.44f, 0.239f, 0.269f, Steel, 0.88f, rotor: true);
                Block(x, 0f, 0.085f, 0.085f, 0.26f, 0.28f, Trim, 0.85f);
            }
        }
        else if (model == Model.Interceptor)
        {
            // Long narrow spine, pointed +Z nose, raised faceted cockpit.
            Plate(new[] { new Vector2(-0.27f,-0.75f), new Vector2(0.27f,-0.75f),
                new Vector2(0.36f,0.40f), new Vector2(0f,1.48f), new Vector2(-0.36f,0.40f) },
                -0.20f, 0.32f, Steel, 1f);
            // Faction spine inset sits on the metal shell, not the entire fuselage.
            Plate(new[] { new Vector2(-0.19f,-0.60f), new Vector2(0.19f,-0.60f),
                new Vector2(0.25f,0.24f), new Vector2(0f,1.30f), new Vector2(-0.25f,0.24f) },
                0.25f, 0.39f, SecondaryPaint, 0.98f);
            Plate(new[] { new Vector2(-0.15f,-0.20f), new Vector2(0.15f,-0.20f),
                new Vector2(0.19f,0.43f), new Vector2(0f,0.94f), new Vector2(-0.19f,0.43f) },
                0.32f, 0.52f, Charcoal, 1f);
            Block(0f, 0.41f, 0.18f, 0.30f, 0.49f, 0.56f, Exposed, 0.90f);
            // Central nozzle aligned to the actual single V-wing flame (-0.75 Z).
            Block(0f, -0.52f, 0.40f, 0.44f, -0.20f, 0.23f, Charcoal, 0.98f);
            Block(0f, -0.735f, 0.24f, 0.03f, -0.10f, 0.10f, Trim, 0.85f);

            for (int side = -1; side <= 1; side += 2)
            {
                // Tip exactly at the authored XZ trail anchor (1.72, -0.97).
                SidePlate(side, new[] { new Vector2(0.20f,-0.29f), new Vector2(0.50f,-0.31f),
                    new Vector2(1.72f,-0.97f), new Vector2(0.37f,0.63f) },
                    -0.105f, 0.095f, Steel, 1f);
                // Raised swept faction panel and a darker root shoulder.
                SidePlate(side, new[] { new Vector2(0.43f,-0.23f), new Vector2(0.66f,-0.34f),
                    new Vector2(1.31f,-0.73f), new Vector2(0.47f,0.39f) },
                    0.064f, 0.145f, Paint, 0.93f);
                if (full)
                    SidePlate(side, new[] { new Vector2(0.32f,-0.22f), new Vector2(0.55f,-0.25f),
                        new Vector2(0.36f,0.49f) }, 0.10f, 0.24f, Exposed, 0.86f);
                if (!minimal)
                    SidePlate(side, new[] { new Vector2(1.28f,-0.72f), new Vector2(1.72f,-0.97f),
                        new Vector2(1.40f,-0.59f) }, 0.07f, 0.115f, Exposed, 0.88f);
                // Gun front is at the existing tracer origin (+/-0.42, 0, +0.72).
                Block(side*0.42f, 0.44f, 0.20f, 0.53f, -0.12f, 0.20f, Charcoal, 0.96f);
                Block(side*0.42f, 0.665f, 0.10f, 0.11f, -0.045f, 0.045f, Exposed, 0.96f);
                Block(side*0.27f, -0.45f, 0.23f, 0.52f, -0.20f, 0.28f, Steel, 0.96f);
                if (full)
                {
                    Block(side*0.27f, -0.43f, 0.16f, 0.34f, 0.24f, 0.32f, SecondaryPaint, 0.98f);
                    Block(side*0.27f, -0.705f, 0.15f, 0.055f, -0.085f, 0.11f, Charcoal, 0.94f);
                }
            }
        }
        else
        {
            // Broad, thicker armored flying wing. Forward nose stays at +1.70.
            Plate(new[] { new Vector2(-0.67f,-0.75f), new Vector2(0.67f,-0.75f),
                new Vector2(0.79f,0.45f), new Vector2(0f,1.70f), new Vector2(-0.79f,0.45f) },
                -0.30f, 0.53f, Steel, 1f);
            Plate(new[] { new Vector2(-0.52f,-0.61f), new Vector2(0.52f,-0.61f),
                new Vector2(0.62f,0.37f), new Vector2(0f,1.45f), new Vector2(-0.62f,0.37f) },
                0.44f, 0.61f, SecondaryPaint, 0.98f);
            Plate(new[] { new Vector2(-0.35f,-0.34f), new Vector2(0.35f,-0.34f),
                new Vector2(0.39f,0.62f), new Vector2(0f,1.14f), new Vector2(-0.39f,0.62f) },
                0.53f, 0.76f, Charcoal, 0.96f);
            Block(0f, 0.66f, 0.30f, 0.24f, 0.70f, 0.79f, Exposed, 0.88f);

            for (int side = -1; side <= 1; side += 2)
            {
                // Broad wing keeps the original 3.1-unit half-span and rear notch.
                SidePlate(side, new[] { new Vector2(0.44f,-0.58f), new Vector2(1.03f,-1.16f),
                    new Vector2(3.10f,-0.62f), new Vector2(0.55f,0.87f) },
                    -0.18f, 0.14f, Steel, 1f);
                SidePlate(side, new[] { new Vector2(0.65f,-0.51f), new Vector2(1.08f,-0.94f),
                    new Vector2(2.22f,-0.54f), new Vector2(0.70f,0.56f) },
                    0.10f, 0.30f, Paint, 0.89f);
                // Heavy wing-root armor and segmented outer wing plates.
                if (!minimal)
                    SidePlate(side, new[] { new Vector2(0.52f,-0.39f), new Vector2(0.98f,-0.70f),
                        new Vector2(1.55f,-0.39f), new Vector2(0.64f,0.55f) },
                        0.23f, 0.39f, Exposed, 0.82f);
                if (full)
                {
                    SidePlate(side, new[] { new Vector2(1.95f,-0.56f), new Vector2(2.60f,-0.57f),
                        new Vector2(2.13f,-0.12f) }, 0.11f, 0.20f, SecondaryPaint, 0.98f);
                    SidePlate(side, new[] { new Vector2(2.52f,-0.70f), new Vector2(3.10f,-0.62f),
                        new Vector2(2.58f,-0.32f) }, 0.115f, 0.16f, Exposed, 0.88f);
                }
                // Large twin nacelles, dark exhaust collars and glowing aft panels.
                Block(side*0.94f, -0.23f, 0.48f, 1.28f, -0.23f, 0.48f, Charcoal, 0.98f);
                Block(side*0.94f, -0.16f, 0.42f, 1.08f, 0.36f, 0.54f, Steel, 0.94f);
                Block(side*0.94f, -0.17f, 0.31f, 0.55f, 0.50f, 0.61f, SecondaryPaint, 0.98f);
                if (full)
                    for (int vent = 0; vent < 3; vent++)
                        Block(side*0.94f, 0.15f + vent * 0.09f, 0.24f, 0.035f,
                            0.535f, 0.565f, Charcoal, 0.98f);
                Block(side*0.94f, -0.82f, 0.38f, 0.12f, -0.14f, 0.30f, Exposed, 0.86f);
                Block(side*0.94f, -0.875f, 0.28f, 0.045f, -0.045f, 0.20f, Trim);
                // Raised underside rails frame a dark bay without changing payload origin.
                Block(side*0.33f, -0.07f, 0.14f, 1.10f, -0.42f, -0.24f, Charcoal, 0.96f);
                Block(side*0.26f, -0.43f, 0.055f, 0.24f, -0.44f, -0.41f, Exposed, 0.84f);
            }
            Block(0f, -0.08f, 0.48f, 0.92f, -0.36f, -0.28f, Charcoal, 0.96f);
        }
        return surface.Commit();
    }
}
