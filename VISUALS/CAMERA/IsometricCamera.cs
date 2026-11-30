// Orthographic orbit with screen-relative pan and an optional perspective fly camera.
using Godot;
namespace MassiveRts;

public partial class IsometricCamera : Camera3D
{
    internal static readonly float DefaultTilt = Mathf.RadToDeg(Mathf.Atan2(850f, 989.9495f));
    private float tiltDegrees = DefaultTilt;
    private bool looking;
    private Input.MouseModeEnum previousMouseMode;
    internal bool FreeRoam { get; private set; }

    private Vector3 focus = Vector3.Zero;
    internal Vector3 AudioFocus => focus;
    private Vector3 velocity;
    private const float MinimumZoomSize = 15f;
    private float targetSize = 180;
    internal bool IsFullyZoomedIn => !FreeRoam && Projection == ProjectionType.Orthogonal &&
        targetSize <= MinimumZoomSize && Size <= MinimumZoomSize;
    private Vector2? zoomCursor;
    private float yawDegrees = 45f;
    private Vector3 screenRight, screenBack, orbitOffset;
    private const float FastPanMultiplier = 3f;

    internal float YawDegrees => yawDegrees;
    internal float TiltDegrees => tiltDegrees;

    public float MaximumZoomSize { get; set; } = 2000f;
    public bool MapOverviewEnabled { get; set; }
    public bool ArrowsAlwaysPan { get; set; }
    public bool TopDown { get; set; }
    public bool SuspendPanWhileEditingText { get; set; }

    public override void _Ready()
    {
        Projection = ProjectionType.Orthogonal; Size = targetSize; Far = MapOverviewEnabled ? Mathf.Max(6000f, MaximumZoomSize * 2f) : 6000f;
        SetYawDegrees(yawDegrees);
    }

    // =========================================================
    // 0° looks along the world Z axis, while 45° reproduces the original diagonal.
    // Recalculate pan axes only when the user changes camera rotation.
    public void SetYawDegrees(float degrees)
    {
        if (!float.IsFinite(degrees)) return;
        yawDegrees = Mathf.PosMod(degrees, 360f);
        float radians = Mathf.DegToRad(yawDegrees);
        float sine = Mathf.Sin(radians), cosine = Mathf.Cos(radians);
        screenRight = new Vector3(cosine, 0f, -sine);
        screenBack = new Vector3(sine, 0f, cosine);
        UpdateOrbit();
    }

    internal void SetTiltDegrees(float degrees)
    {
        if (!float.IsFinite(degrees)) return;
        tiltDegrees = Mathf.Clamp(degrees, 15f, 85f);
        UpdateOrbit();
    }

    private void UpdateOrbit()
    {
        float radians = Mathf.DegToRad(tiltDegrees);
        const float distance = 1304.7988f;
        orbitOffset = distance * (screenBack * Mathf.Cos(radians) + Vector3.Up * Mathf.Sin(radians));
        if (!FreeRoam) Reposition();
    }

    internal void SetFreeRoam(bool enabled)
    {
        if (FreeRoam == enabled) return;
        FreeRoam = enabled;
        zoomCursor = null;
        velocity = Vector3.Zero;
        if (enabled)
        {
            float distance = Size * 0.5f / Mathf.Tan(Mathf.DegToRad(Fov * 0.5f));
            Position = focus + Basis.Z * distance;
            Projection = ProjectionType.Perspective;
        }
        else
        {
            ReleaseLook();
            Projection = ProjectionType.Orthogonal;
            Size = targetSize;
            Reposition();
        }
    }

    private void ReleaseLook()
    {
        if (!looking) return;
        looking = false;
        Input.MouseMode = previousMouseMode;
    }

    public override void _ExitTree() => ReleaseLook();

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut) ReleaseLook();
    }

    public override void _Input(InputEvent input)
    {
        if (!looking) return;
        if (input is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: false })
        {
            ReleaseLook();
            GetViewport().SetInputAsHandled();
        }
        else if (input is InputEventMouseMotion motion)
        {
            const float sensitivity = 0.003f;
            Rotation = new Vector3(
                Mathf.Clamp(Rotation.X - motion.Relative.Y * sensitivity, -1.55f, 1.55f),
                Rotation.Y - motion.Relative.X * sensitivity, 0f);
            GetViewport().SetInputAsHandled();
        }
    }
    // =========================================================
    public void Frame(float battlefieldSize)
    {
        zoomCursor = null;
        targetSize = Mathf.Clamp(battlefieldSize, 30, Mathf.Min(1800f, MaximumZoomSize));
    }
    internal void PanTo(Vector3 point)
    {
        zoomCursor = null;
        velocity = Vector3.Zero;
        if (FreeRoam) Position += point - focus;
        focus = point;
        if (!FreeRoam) Reposition();
    }

    public void SetOpeningView(Vector3 center, float zoom, float yaw)
    {
        focus = center;
        Frame(zoom);
        Size = targetSize;
        SetYawDegrees(yaw);
    }


    public override void _UnhandledInput(InputEvent input)
    {
        if (FreeRoam)
        {
            if (input is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
            {
                previousMouseMode = Input.MouseMode;
                Input.MouseMode = Input.MouseModeEnum.Captured;
                looking = true;
                GetViewport().SetInputAsHandled();
            }
            return;
        }
        if (MapOverviewEnabled && input is InputEventKey key && key.Pressed && !key.Echo && key.PhysicalKeycode == Key.Home)
        {
            focus = velocity = Vector3.Zero;
            zoomCursor = null;
            targetSize = MaximumZoomSize;
            GetViewport().SetInputAsHandled();
        }
        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel)
        {
            // UI can leave wheel events unhandled when a scroll container reaches its limit.
            if (GetViewport().GuiGetHoveredControl() != null) return;
            float nextSize = wheel.ButtonIndex == MouseButton.WheelUp
                ? Mathf.Max(MinimumZoomSize, targetSize * 0.88f)
                : Mathf.Min(MaximumZoomSize, targetSize / 0.88f);
            if (nextSize != targetSize)
            {
                zoomCursor = wheel.Position;
                targetSize = nextSize;
            }
        }
    }
    // =========================================================
    public override void _Process(double delta)
    {
        float dt = (float)delta;
        Vector2 arrows = new(
            (Input.IsPhysicalKeyPressed(Key.Right) ? 1 : 0) - (Input.IsPhysicalKeyPressed(Key.Left) ? 1 : 0),
            (Input.IsPhysicalKeyPressed(Key.Down) ? 1 : 0) - (Input.IsPhysicalKeyPressed(Key.Up) ? 1 : 0));
        Vector2 letters = new(
            (Input.IsPhysicalKeyPressed(Key.D) ? 1 : 0) - (Input.IsPhysicalKeyPressed(Key.A) ? 1 : 0),
            (Input.IsPhysicalKeyPressed(Key.S) ? 1 : 0) - (Input.IsPhysicalKeyPressed(Key.W) ? 1 : 0));
        bool focused = SuspendPanWhileEditingText && GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit or Button;
        Vector2 input = focused ? (ArrowsAlwaysPan ? arrows : Vector2.Zero) : (arrows + letters).Clamp(-Vector2.One, Vector2.One);
        if (FreeRoam)
        {
            if (GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit) return;
            float climb = (Input.IsPhysicalKeyPressed(Key.E) ? 1f : 0f) - (Input.IsPhysicalKeyPressed(Key.Q) ? 1f : 0f);
            Vector3 direction = Basis.X * input.X + Basis.Z * input.Y + Vector3.Up * climb;
            float speed = Mathf.Clamp(Size * 0.5f, 12f, 160f);
            if (Input.IsPhysicalKeyPressed(Key.Shift)) speed *= FastPanMultiplier;
            Position += direction.LimitLength() * speed * dt;
            return;
        }
        // Match free-roam's Shift boost while retaining zoom-relative speed and smoothing.
        float panSpeed = Size * (Input.IsPhysicalKeyPressed(Key.Shift) ? FastPanMultiplier : 1f);
        Vector3 desired = (screenRight * input.X + screenBack * input.Y).LimitLength() * panSpeed;
        velocity = velocity.Lerp(desired, 1 - Mathf.Exp(-10 * dt)); focus += velocity * dt;
        float nextSize = Mathf.Lerp(Size, targetSize, 1 - Mathf.Exp(-10 * dt));
        if (Mathf.IsEqualApprox(nextSize, targetSize)) nextSize = targetSize;
        if (zoomCursor is Vector2 cursor && nextSize != Size)
        {
            // Orthographic rays are parallel. Compensate the zoom-induced ray shift
            // on the XZ plane; this preserves the screen anchor at any terrain height
            // without raycasting terrain or changing the camera's focus height.
            Vector3 before = ProjectRayOrigin(cursor);
            Vector3 direction = ProjectRayNormal(cursor);
            Size = nextSize;
            Vector3 shift = before - ProjectRayOrigin(cursor);
            if (Mathf.Abs(direction.Y) > .0001f)
            {
                shift -= direction * (shift.Y / direction.Y);
                focus += new Vector3(shift.X, 0f, shift.Z);
            }
        }
        else Size = nextSize;
        if (Size == targetSize) zoomCursor = null;
        Reposition();
    }
    private void Reposition()
    {
        // Move the camera back at overview scales so the near side of the map stays in front of it.
        float distanceScale = MapOverviewEnabled ? Mathf.Max(1f, Size / 1500f) : 1f;
        Position = focus + (TopDown ? Vector3.Up * orbitOffset.Length() : orbitOffset) * distanceScale;
        LookAt(focus, TopDown ? -screenBack : Vector3.Up);
    }
}
