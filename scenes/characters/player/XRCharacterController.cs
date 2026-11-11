using Godot;
using System.Collections.Generic;

[Tool]
[GlobalClass]
public partial class XRCharacterController : XROrigin3D
{
    private OpenXRInterface _xrInterface;
    public bool IsXRActive { get; private set; }
    /// <summary>
    /// Distance the player can deviate before fading starts.
    /// </summary>
    [Export(PropertyHint.Range, "0.01,1.0,0.01,suffix:m")]
    public float MaxDistance { get; set; } = 0.1f;

    /// <summary>
    /// Additional distance until the view is completely black.
    /// </summary>
    [Export(PropertyHint.Range, "0.01,1.0,0.01,suffix:m")]
    public float FadeDistance { get; set; } = 0.2f;

    /// <summary>
    /// Target height of the player's eyes above the character's feet, in meters.
    /// </summary>
    [Export(PropertyHint.Range, "0.5,2.0,0.01,suffix:m")]
    public float HeadHeight { get; set; } = 1.6f;
    [Export]
    public bool AutoCalibrateHeight = true;
    public bool CalibratedHeight { get; private set; }
    /// <summary>
    /// Reference to the FadeEffect node.
    /// </summary>
    [Export]
    public FadeEffect FadeEffect { get; set; }

    private CharacterBody3D _characterBody;
    private XRCamera3D _camera;

    public override string[] _GetConfigurationWarnings()
    {
        var warnings = new List<string>();

        var parent = GetParent();
        if (parent == null || parent is not CharacterBody3D)
        {
            warnings.Add("This node must be a child of a CharacterBody3D node.");
        }

        var cameraNode = GetNodeOrNull("XRCamera3D");
        if (cameraNode == null || cameraNode is not XRCamera3D)
        {
            warnings.Add("This node must have an XRCamera3D child node.");
        }

        return warnings.ToArray();
    }

    public void _CalibrateHeight()
    {
        XRPositionalTracker headTracker = XRServer.GetTracker("head") as XRPositionalTracker;
        if (headTracker == null)
        {
            return;
        }
        XRPose headPose = headTracker.GetPose("default");
        if (headPose == null || !headPose.HasTrackingData)
        {
            return;
        }
        Transform3D headTransform = headPose.GetAdjustedTransform();
        float trackedHeadHeight = headTransform.Origin.Y;
        float heightAdjustment = HeadHeight - trackedHeadHeight;
        Vector3 position = Position;
        position.Y = heightAdjustment;
        Position = position;
        CalibratedHeight = true;
    }
    private void _onSessionVisible()
    {
        if (AutoCalibrateHeight && !CalibratedHeight)
        {
            _CalibrateHeight();
        }
    }

    private void _onPoseRecentered()
    {
        if (AutoCalibrateHeight)
        {
            CalibratedHeight = false;
            _CalibrateHeight();
        }
    }

    public override void _Ready()
    {
        if (Engine.IsEditorHint())
        {
            return;
        }

        _characterBody = GetParent() as CharacterBody3D;
        _camera = GetNodeOrNull<XRCamera3D>("XRCamera3D");
        var desktopCamera = GetNodeOrNull<Camera3D>("../Camera3D");
        _xrInterface = XRServer.FindInterface("OpenXR") as OpenXRInterface;
        IsXRActive = _xrInterface != null && _xrInterface.IsInitialized();
        GetViewport().UseXR = IsXRActive;
        SetPhysicsProcess(IsXRActive);
        if (IsXRActive)
        {
            GD.Print("OpenXR initialized successfully");

            // Turn off v-sync!
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);

            _camera?.MakeCurrent();
            _xrInterface.SessionVisible += _onSessionVisible;
            _xrInterface.PoseRecentered += _onPoseRecentered;
            if (AutoCalibrateHeight)
            {
                _CalibrateHeight();
            }
        }
        else
        {
            GD.Print("OpenXR unavailable: using desktop mouse and keyboard controls.");
            desktopCamera?.MakeCurrent();
        }

    }

    public override void _ExitTree()
    {
        if (_xrInterface != null)
        {
            _xrInterface.SessionVisible -= _onSessionVisible;
            _xrInterface.PoseRecentered -= _onPoseRecentered;
        }
    }


    public override void _PhysicsProcess(double delta)
    {
        if (Engine.IsEditorHint() || !IsXRActive)
        {
            return;
        }

        if (_characterBody == null || _camera == null)
        {
            return;
        }

        if (AutoCalibrateHeight && !CalibratedHeight)
        {
            _CalibrateHeight();
        }

        // 1. Obtain camera transform in the local space of the CharacterBody3D
        Transform3D cameraTransform = Transform * _camera.Transform;

        // 2. Determine target position on the horizontal XZ plane
        Vector3 newPosition = cameraTransform.Origin * new Vector3(1.0f, 0.0f, 1.0f);
        // Convert target position to world space
        newPosition = _characterBody.GlobalTransform * newPosition;

        // 3. Move the character body toward target position using collision detection
        Vector3 originalPosition = _characterBody.GlobalPosition;
        _characterBody.MoveAndCollide(newPosition - originalPosition);

        // 4. Check actual distance moved (accounting for collision stops)
        Vector3 deltaMovement = _characterBody.GlobalPosition - originalPosition;

        // 5. Convert actual movement into CharacterBody local space
        deltaMovement = _characterBody.GlobalBasis.Inverse() * deltaMovement;

        // 6. Counter-shift XROrigin in the opposite direction
        Position -= deltaMovement;

        // 7. Determine forward vector on horizontal plane (flatten Y)
        Vector3 forward = cameraTransform.Basis.Z * new Vector3(1.0f, 0.0f, 1.0f);


        // Skip rotation if looking straight up/down
        if (forward.LengthSquared() > 0.0001f)
        {

            // Create a pure rotation transform looking along forward vector
            cameraTransform.Origin = Vector3.Zero;
            Transform3D rotationTransform = cameraTransform.LookingAt(forward, Vector3.Up, true);

            // 8. Apply this rotation to our CharacterBody's basis
            _characterBody.Basis = rotationTransform.Basis * _characterBody.Basis;

            // Apply the inverse rotation to our origin
            Transform = rotationTransform.Inverse() * Transform;


        }
        // 9. Anti-clipping: Calculate distance between physical head and collided body
        float distance = (_characterBody.GlobalPosition - newPosition).Length();

        // 10. Compute and apply fade-to-black
        float fade = Mathf.Clamp((distance - MaxDistance) / FadeDistance, 0.0f, 1.0f);
        if (FadeEffect != null)
        {
            FadeEffect.Fade = fade;
        }
    }
}
