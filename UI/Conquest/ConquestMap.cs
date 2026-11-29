// Presents the strategic world and maps camera input to territory and army selections.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

internal partial class ConquestMap : Control
{
    private sealed record Landmark(Node3D Root, MeshInstance3D Model, MeshInstance3D Accent);
    private sealed record ArmyMarker(Landmark Landmark)
    {
        public string Territory { get; set; }
        public Tween Movement { get; set; }
        public MeshInstance3D Ring { get; init; }
        public Label Caption { get; init; }
    }

    private readonly Dictionary<string, PanelContainer> labels = new();
    private readonly Dictionary<string, Label> names = new();
    private readonly Dictionary<string, Label> subtitles = new();
    private readonly Dictionary<string, Vector3> labelPositions = new();
    private readonly Dictionary<string, Landmark> factories = new();
    private readonly Dictionary<string, ArmyMarker> markers = new();
    private readonly Dictionary<Color, StandardMaterial3D> signalMaterials = new();
    private readonly HashSet<string> reachable = new();
    private readonly ConquestPresentation settings;
    private ConquestCampaign campaign;
    private Node3D world;
    private Camera3D camera;
    private ConquestLandscape landscape;
    private Vector3 focus;
    private Vector3 targetFocus;
    private float targetZoom;
    private float yaw;
    private bool dragging;
    private bool labelsDirty = true;
    private string hovered;
    private string selected;
    private string selectedArmy;
    public bool ModalOpen { get; set; }

    public event Action<string> TerritorySelected;
    public event Action<string> ArmySelected;

    private static readonly Vector3 Center = new(ConquestWorld.Size.X / 2, 10, ConquestWorld.Size.Y / 2);
    private static readonly Color Pending = new("ffad78");
    private static readonly Color MoveColor = new("83d8ce");
    private static readonly Color White = new("eaf8ff");
    private readonly StandardMaterial3D steel = new() { AlbedoColor = new Color("394553"), Metallic = .48f, Roughness = .57f };
    private BoxMesh factoryMesh;
    private CylinderMesh armyMesh;
    private CylinderMesh reactorMesh;
    private TorusMesh ringMesh;
    private MeshInstance3D route;
    private readonly ImmediateMesh routeMesh = new();

    public ConquestMap() : this(new ConquestPresentation()) { }

    internal ConquestMap(ConquestPresentation settings) => this.settings = settings;

    public override void _Ready()
    {
        world = new Node3D { Name = "StrategicWorld" };
        AddChild(world);
        world.AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("142831"),
                AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("a3bacb"),
                AmbientLightEnergy = .48f, FogEnabled = true, FogLightColor = new Color("304455"), FogDensity = .00022f
            }
        });
        world.AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-41, -48, 0), LightColor = new Color("ffe8ce"),
            LightEnergy = 1.18f, ShadowEnabled = true, DirectionalShadowMaxDistance = 3150
        });
        landscape = new ConquestLandscape(world, settings);
        factoryMesh = new BoxMesh { Size = new Vector3(30, 13, 21) };
        armyMesh = new CylinderMesh { TopRadius = 7, BottomRadius = 10, Height = 4, RadialSegments = 6 };
        reactorMesh = new CylinderMesh { TopRadius = 3.5f, BottomRadius = 3.5f, Height = 12, RadialSegments = 6 };
        ringMesh = new TorusMesh { InnerRadius = 10.5f, OuterRadius = 12, Rings = 20, RingSegments = 10 };
        camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Far = 6000, Current = true };
        world.AddChild(camera);
        route = new MeshInstance3D
        {
            Mesh = routeMesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false
        };
        world.AddChild(route);

        foreach (var region in ConquestWorld.Territories.Values)
        {
            var label = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
            label.AddThemeStyleboxOverride("panel", LabelFrame());
            var rows = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            rows.AddThemeConstantOverride("separation", 0);
            var name = TacticalHudStyle.Label(region.Name, 14, White, HorizontalAlignment.Center);
            var subtitle = TacticalHudStyle.Label("", 11, White, HorizontalAlignment.Center);
            rows.AddChild(name);
            rows.AddChild(subtitle);
            label.AddChild(rows);
            AddChild(label);
            labels.Add(region.Id, label);
            names.Add(region.Id, name);
            subtitles.Add(region.Id, subtitle);
            labelPositions.Add(region.Id, landscape.Geography.Point(region.Center + new Vector2(-10, -20), 15));
        }
        Resized += () => { targetZoom = Mathf.Clamp(targetZoom, settings.CloseZoom, WideZoom()); labelsDirty = true; };
        MouseExited += () => { dragging = false; SetHover(null); };
        ResetView();
        focus = targetFocus;
        camera.Size = targetZoom;
        Pose();
    }

    private static StyleBoxFlat LabelFrame() => new()
    {
        BgColor = new Color("0c1825e8"), BorderColor = new Color("5d829e"), BorderWidthBottom = 1,
        CornerDetail = 1, CornerRadiusTopLeft = 8, CornerRadiusBottomRight = 8,
        ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 3, ContentMarginBottom = 3
    };

    private float WideZoom()
    {
        float aspect = Size.X / Mathf.Max(1, Size.Y);
        return Mathf.Clamp(Mathf.Max(710, 1160 / Mathf.Max(.45f, aspect)), 710, 2450);
    }

    public void ResetView()
    {
        targetFocus = Center;
        yaw = 0;
        targetZoom = WideZoom();
        labelsDirty = true;
    }

    private void Pose()
    {
        float pitch = Mathf.DegToRad(settings.Pitch), angle = Mathf.DegToRad(yaw);
        Vector3 back = new(Mathf.Sin(angle), 0, Mathf.Cos(angle));
        camera.Position = focus + (back * Mathf.Cos(pitch) + Vector3.Up * Mathf.Sin(pitch)) * 1450;
        camera.LookAt(focus, Vector3.Up);
    }

    public override void _Process(double delta)
    {
        if (camera == null) return;
        if (!ModalOpen && GetViewport().GuiGetFocusOwner() is not LineEdit)
        {
            float x = Axis(Key.A, Key.D, Key.Left, Key.Right);
            float z = Axis(Key.W, Key.S, Key.Up, Key.Down);
            if (x != 0 || z != 0) Pan(new Vector2(x, z).Normalized() * ((float)delta * camera.Size * .70f));
            float rotate = Axis(Key.Q, Key.E, Key.Q, Key.E);
            if (rotate != 0)
            {
                SetHover(null);
                yaw = Mathf.PosMod(yaw + rotate * (float)delta * 52, 360);
                labelsDirty = true;
            }
        }
        float blend = 1 - Mathf.Exp(-settings.CameraResponse * (float)delta);
        bool moving = focus.DistanceSquaredTo(targetFocus) > .001f || Mathf.Abs(camera.Size - targetZoom) > .03f;
        if (moving)
        {
            focus = focus.Lerp(targetFocus, blend);
            camera.Size = Mathf.Lerp(camera.Size, targetZoom, blend);
        }
        bool reproject = moving || labelsDirty;
        if (reproject)
        {
            Pose();
            ProjectLabels();
            labelsDirty = false;
        }
    }

    private static float Axis(Key negative, Key positive, Key negativeAlt, Key positiveAlt) =>
        (Input.IsPhysicalKeyPressed(positive) || Input.IsPhysicalKeyPressed(positiveAlt) ? 1 : 0) -
        (Input.IsPhysicalKeyPressed(negative) || Input.IsPhysicalKeyPressed(negativeAlt) ? 1 : 0);

    private void Pan(Vector2 movement)
    {
        SetHover(null);
        Vector3 back = new(Mathf.Sin(Mathf.DegToRad(yaw)), 0, Mathf.Cos(Mathf.DegToRad(yaw)));
        Vector3 right = Vector3.Up.Cross(back);
        targetFocus += right * movement.X + back * movement.Y;
        targetFocus = targetFocus.Clamp(new Vector3(-80, Center.Y, -80), new Vector3(1160, Center.Y, 750));
    }

    // =========================================================
    // Interface controls consume their own input. The full-screen map receives the rest.
    public override void _GuiInput(InputEvent input)
    {
        if (campaign == null || ModalOpen) return;
        if (input is InputEventMouseMotion motion)
        {
            if (dragging) Pan(-motion.Relative * (camera.Size / Mathf.Max(Size.Y, 1)));
            else SetHover(Pick(motion.Position));
            AcceptEvent();
        }
        if (input is not InputEventMouseButton mouse) return;
        if (mouse.ButtonIndex is MouseButton.Right or MouseButton.Middle)
        {
            dragging = mouse.Pressed;
            SetHover(null);
            AcceptEvent();
        }
        else if (mouse.Pressed && mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            SetHover(null);
            targetZoom = Mathf.Clamp(targetZoom * (mouse.ButtonIndex == MouseButton.WheelUp ? .85f : 1.18f),
                settings.CloseZoom, WideZoom());
            AcceptEvent();
        }
        else if (mouse.Pressed && mouse.ButtonIndex == MouseButton.Left && !dragging)
        {
            string army = null;
            float nearest = 23 * 23;
            foreach (var (id, marker) in markers)
            {
                var position = marker.Landmark.Root.GlobalPosition + Vector3.Up * 8;
                if (camera.IsPositionBehind(position)) continue;
                float distance = camera.UnprojectPosition(position).DistanceSquaredTo(mouse.Position);
                if (distance >= nearest) continue;
                nearest = distance;
                army = id;
            }
            if (army != null) ArmySelected?.Invoke(army);
            else if (Pick(mouse.Position) is { } territory) TerritorySelected?.Invoke(territory);
            AcceptEvent();
        }
    }

    private string Pick(Vector2 screen)
    {
        Vector3 from = camera.ProjectRayOrigin(screen);
        var query = PhysicsRayQueryParameters3D.Create(from, from + camera.ProjectRayNormal(screen) * camera.Far, 1);
        query.HitBackFaces = true;
        var hit = camera.GetWorld3D().DirectSpaceState.IntersectRay(query);
        return hit.TryGetValue("collider", out var collider) && collider.AsGodotObject() is StaticBody3D surface
            ? surface.GetMeta("territory_id").AsString() : null;
    }

    private void SetHover(string id)
    {
        if (hovered == id) return;
        hovered = id;
        if (campaign != null) UpdateBorders();
    }

    // =========================================================
    // Update render state from the authoritative snapshot; mesh and label nodes are reused.
    public void SetCampaign(ConquestCampaign value, string territoryId, string armyId)
    {
        var old = campaign;
        campaign = value;
        selected = territoryId;
        selectedArmy = armyId;
        reachable.Clear();
        if (armyId != null && value.Armies.TryGetValue(armyId, out var army) && army.Faction == ConquestFaction.Blue)
            foreach (string neighbor in ConquestWorld.Territories[army.TerritoryId].Neighbors)
                if (value.MoveBlocked(armyId, neighbor) == null) reachable.Add(neighbor);

        foreach (var (id, owner) in value.Owners)
        {
            var tint = FactionColor(owner);
            if (old == null || old.Owners[id] != owner)
            {
                landscape.SetOwner(id, tint, owner != ConquestFaction.Neutral);
                names[id].Text = $"◆  {ConquestWorld.Territories[id].Name}";
                names[id].AddThemeColorOverride("font_color", tint.Lightened(.55f));
            }
            var site = value.SiteAt(id);
            string subtitle = value.Pending?.TerritoryId == id ? "Encounter pending" : owner.ToString();
            if (site?.Fabricator == true) subtitle += " · Fabricator";
            TacticalHudStyle.Set(subtitles[id], subtitle);
            if (old == null || old.SiteAt(id) != site || old.Owners[id] != owner)
                UpdateFactory(id, site, tint);
        }
        foreach (string id in markers.Keys.Where(id => !value.Armies.ContainsKey(id)).ToArray())
        {
            var marker = markers[id];
            marker.Movement?.Kill();
            marker.Landmark.Root.QueueFree();
            marker.Caption.QueueFree();
            markers.Remove(id);
        }
        foreach (var armyState in value.Armies.Values) UpdateArmy(armyState);
        UpdateBorders();
        UpdateRoute();
        ProjectLabels();
    }

    private void UpdateBorders()
    {
        foreach (var border in landscape.Borders)
        {
            int first = BorderPriority(border.First), second = BorderPriority(border.Second);
            string id = first >= second ? border.First : border.Second;
            int priority = Math.Max(first, second);
            Color color = FactionColor(campaign.Owners[id]);
            border.Material.AlbedoColor = priority switch
            {
                5 => Pending, 4 => White, 3 => color.Lightened(.57f),
                2 => color.Lerp(MoveColor, .55f), _ => color.Darkened(.18f)
            };
        }
    }

    private int BorderPriority(string id)
    {
        if (id == null) return -1;
        if (id == campaign.Pending?.TerritoryId) return 5;
        if (id == selected) return 4;
        if (id == hovered) return 3;
        if (reachable.Contains(id)) return 2;
        return campaign.Owners[id] != ConquestFaction.Neutral ? 1 : 0;
    }

    // =========================================================
    // Preview only a legal move to the selected district. This line never issues an order.
    private void UpdateRoute()
    {
        route.Visible = selected != null && reachable.Contains(selected);
        if (!route.Visible) return;
        Vector2 from = ConquestWorld.Territories[campaign.Armies[selectedArmy].TerritoryId].Center + new Vector2(-17, 18);
        Vector2 to = ConquestWorld.Territories[selected].Center;
        Vector2 forward = (to - from).Normalized();
        Vector2 side = forward.Orthogonal();
        Color color = campaign.IsDefended(selected, ConquestFaction.Blue) ? Pending : MoveColor;
        routeMesh.ClearSurfaces();
        routeMesh.SurfaceBegin(Mesh.PrimitiveType.Triangles, new StandardMaterial3D
        {
            CullMode = BaseMaterial3D.CullModeEnum.Disabled, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = color
        });
        for (int i = 1; i <= 13; i++)
        {
            Vector2 a = from.Lerp(to, i / 16f), b = from.Lerp(to, (i + .55f) / 16f);
            RoutePoint(a + side * 1.2f); RoutePoint(b + side * 1.2f); RoutePoint(a - side * 1.2f);
            RoutePoint(a - side * 1.2f); RoutePoint(b + side * 1.2f); RoutePoint(b - side * 1.2f);
        }
        Vector2 head = from.Lerp(to, .89f);
        RoutePoint(head + side * 5 - forward * 7);
        RoutePoint(head + forward * 4);
        RoutePoint(head - side * 5 - forward * 7);
        routeMesh.SurfaceEnd();
    }

    private void RoutePoint(Vector2 point) => routeMesh.SurfaceAddVertex(landscape.Geography.Point(point, 5));

    private void ProjectLabels()
    {
        if (campaign == null) return;
        bool detail = camera.Size < 680;
        foreach (var (id, label) in labels)
        {
            bool showSubtitle = detail || id == selected || id == campaign.Pending?.TerritoryId;
            if (subtitles[id].Visible != showSubtitle)
            {
                subtitles[id].Visible = showSubtitle;
                label.ResetSize();
            }
            Place(label, labelPositions[id], new Vector2(0, -10));
        }
        foreach (var marker in markers.Values) ProjectCaption(marker);
    }

    private void ProjectCaption(ArmyMarker marker) =>
        Place(marker.Caption, marker.Landmark.Root.GlobalPosition + Vector3.Up * 15, new Vector2(17, 0));

    private void Place(Control control, Vector3 point, Vector2 offset)
    {
        Vector2 screen = camera.UnprojectPosition(point);
        control.Visible = !camera.IsPositionBehind(point) && new Rect2(Vector2.Zero, Size).HasPoint(screen);
        if (control.Visible) control.Position = (screen - control.Size / 2 + offset).Round();
    }

    private StandardMaterial3D Signal(Color color)
    {
        if (signalMaterials.TryGetValue(color, out var material)) return material;
        material = new StandardMaterial3D { AlbedoColor = color, EmissionEnabled = true, Emission = color, EmissionEnergyMultiplier = .48f };
        signalMaterials.Add(color, material);
        return material;
    }

    private Landmark CreateLandmark(Vector3 position, Mesh mesh, Mesh accent)
    {
        var root = new Node3D { Position = position };
        world.AddChild(root);
        var model = new MeshInstance3D { Mesh = mesh, MaterialOverride = steel };
        var light = new MeshInstance3D { Mesh = accent, Position = Vector3.Up * 10 };
        root.AddChild(model);
        root.AddChild(light);
        return new(root, model, light);
    }

    private void UpdateFactory(string id, ConquestSite site, Color tint)
    {
        bool operating = site?.Fabricator == true;
        bool building = site?.Order != null && site.Order.UnitId == null;
        if (!operating && !building)
        {
            if (factories.Remove(id, out var removed)) removed.Root.QueueFree();
            return;
        }
        if (!factories.TryGetValue(id, out var marker))
        {
            var p = ConquestWorld.Territories[id].Center + new Vector2(23, 20);
            marker = CreateLandmark(landscape.Geography.Point(p, 5.4f), factoryMesh, reactorMesh);
            var foundation = new MeshInstance3D
            {
                Mesh = factoryMesh, MaterialOverride = steel, Position = new Vector3(0, -4, 0),
                Scale = new Vector3(1.28f, .52f, 1.37f)
            };
            marker.Model.AddChild(foundation);
            for (int side = -1; side <= 1; side += 2)
            {
                marker.Model.AddChild(new MeshInstance3D
                {
                    Mesh = factoryMesh, MaterialOverride = steel, Position = new Vector3(side * 16, 4, 4),
                    Scale = new Vector3(.32f, .9f, .70f)
                });
            }
            factories.Add(id, marker);
        }
        marker.Model.Visible = operating;
        marker.Accent.MaterialOverride = Signal(operating ? tint : MoveColor.Darkened(.32f));
        marker.Accent.Scale = operating ? Vector3.One : new Vector3(1.6f, .30f, 1.6f);
    }

    private void UpdateArmy(ConquestArmy army)
    {
        var center = ConquestWorld.Territories[army.TerritoryId].Center + new Vector2(-17, 18);
        Vector3 destination = landscape.Geography.Point(center, 7);
        var tint = FactionColor(army.Faction);
        if (!markers.TryGetValue(army.Id, out var marker))
        {
            var landmark = CreateLandmark(destination, armyMesh, armyMesh);
            landmark.Accent.Scale = new Vector3(.62f, .65f, .62f);
            landmark.Accent.RotationDegrees = new Vector3(0, 30, 0);
            var ring = new MeshInstance3D { Mesh = ringMesh };
            landmark.Root.AddChild(ring);
            var caption = TacticalHudStyle.Label("", 12, tint.Lightened(.55f));
            caption.AddThemeColorOverride("font_outline_color", new Color("081221"));
            caption.AddThemeConstantOverride("outline_size", 5);
            AddChild(caption);
            marker = new ArmyMarker(landmark) { Territory = army.TerritoryId, Ring = ring, Caption = caption };
            markers.Add(army.Id, marker);
        }
        if (marker.Territory != army.TerritoryId)
        {
            var root = marker.Landmark.Root;
            Vector3 start = root.Position;
            marker.Movement?.Kill();
            marker.Movement = CreateTween();
            marker.Movement.TweenMethod(Callable.From<float>(t =>
            {
                Vector3 p = start.Lerp(destination, t);
                root.Position = landscape.Geography.Point(new Vector2(p.X, p.Z), 7 + Mathf.Sin(t * Mathf.Pi) * 8);
                ProjectCaption(marker);
            }), 0f, 1f, .56).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
            marker.Territory = army.TerritoryId;
        }
        marker.Landmark.Accent.MaterialOverride = Signal(tint);
        marker.Ring.MaterialOverride = Signal(army.Id == selectedArmy ? White : tint.Darkened(.28f));
        TacticalHudStyle.Set(marker.Caption, $"{army.Roster.Values.Sum(count => (long)count):N0}" + (army.MovesLeft > 0 ? "  ›" : ""));
    }

    internal static Color FactionColor(ConquestFaction faction) => faction switch
    {
        ConquestFaction.Blue => new Color("52bbf9"),
        ConquestFaction.Red => new Color("f36b71"),
        _ => new Color("a7aa97")
    };
}
