using Godot;
using System.Collections.Generic;

[Tool]
[GlobalClass]
public partial class XRCharacterController : XROrigin3D
{
    private XRInterface _xrInterface;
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

    public override void _Ready()
    {
        _xrInterface = XRServer.FindInterface("OpenXR");
        if (_xrInterface != null && _xrInterface.IsInitialized())
        {
            GD.Print("OpenXR initialized successfully");

            // Turn off v-sync!
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);

            // Change our main viewport to output to the HMD
            GetViewport().UseXR = true;

            // Do not let the desktop spectator camera compete with the tracked XR camera.
            var desktopCamera = GetNodeOrNull<Camera3D>("../Camera3D");
            if (desktopCamera != null)
            {
                desktopCamera.Current = false;
            }
        }
        else
        {
            GD.Print("OpenXR not initialized, please check if your headset is connected");
        }
        if (Engine.IsEditorHint())
        {
            return;
        }

        _characterBody = GetParent() as CharacterBody3D;
        _camera = GetNodeOrNull<XRCamera3D>("XRCamera3D");
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Engine.IsEditorHint())
        {
            return;
        }

        if (_characterBody == null || _camera == null)
        {
            return;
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

        // 7. Rotate the CharacterBody horizontally to face the same way as the headset
        Vector3 forward = cameraTransform.Basis.Z * new Vector3(1.0f, 0.0f, 1.0f);
        Transform3D rotationTransform = Transform3D.Identity.LookingAt(forward, Vector3.Up, true);

        // In C#, modify and reassign the struct to avoid CS1612
        Transform3D bodyTransform = _characterBody.Transform;
        bodyTransform.Basis = rotationTransform.Basis;
        _characterBody.Transform = bodyTransform;

        // 8. Apply inverse rotation to XROrigin to maintain orientation consistency
        Transform = rotationTransform.Inverse() * Transform;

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
