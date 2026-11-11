
using Godot;

[Tool]
public partial class Player : CharacterBody3D
{
    private const float MaxAngleLookUp = 1.3F;
    private const float MaxAngleLookDown = -1.3F;

    [Export] public float Acceleration { get; set; } = 20.0f;
    [Export] public float JumpForce { get; set; } = 4.5f;
    [Export] public float Gravity { get; set; } = 9.8f;
    [Export] public float MouseSensitivity { get; set; } = 0.002f;
    [Export] public float RunSpeed { get; set; } = 5.0f;
    [Export] public float WalkSpeed { get; set; } = 3.0f;
    [Export] public XRController3D MovementController { get; set; }

    [Export] public float UpperBodyHeight = 1.0f;
    [Export] public float UpperBodyRadius = .3f;
    [Export] public float UpperBodyHeadOffset = .2f;

    private Camera3D _camera;
    private CollisionShape3D _bodyCollision;
    private CapsuleShape3D _bodyShape;
    private Vector2 _inputDir = Vector2.Zero;
    private bool _xrActive;

    public override void _Ready()
    {
        // The child XR controller selects the camera before the parent's _Ready runs.
        _xrActive = GetNode<XRCharacterController>("XROrigin3D").IsXRActive;
        _camera = _xrActive
            ? GetNode<Camera3D>("XROrigin3D/XRCamera3D")
            : GetNode<Camera3D>("%Camera3D");

        _bodyCollision = GetNode<CollisionShape3D>("BodyCollisionShape");
        // Shape resources can be shared by scene instances; resize only this player.
        _bodyShape = (CapsuleShape3D)_bodyCollision.Shape.Duplicate();
        _bodyCollision.Shape = _bodyShape;
        if (!_xrActive)
        {
            Input.MouseMode = Input.MouseModeEnum.Captured;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_xrActive)
        {
            UpdateBodyHeight();
        }

        _inputDir = Input.GetVector(
            "strafe_left",
            "strafe_right",
            "backward",
            "forward"
        );
        CheckJumpInput();
        ProcessGravity((float)delta);

        if (_xrActive && MovementController != null)
        {
            _inputDir = MovementController.GetVector2("movement");
        }

        Vector3 input3DSpace = new Vector3(
            _inputDir.X,
            0,
            -_inputDir.Y
        );

        float targetSpeed = Input.IsActionPressed("run")
            ? RunSpeed
            : WalkSpeed;
        Vector3 desiredVelocity =
            Transform.Basis * input3DSpace * targetSpeed;

        float accelerationStep = Acceleration * (float)delta;

        if (input3DSpace == Vector3.Zero)
        {
            Velocity = new Vector3(
                Mathf.MoveToward(Velocity.X, 0, accelerationStep),
                Velocity.Y,
                Mathf.MoveToward(Velocity.Z, 0, accelerationStep)
            );
        }
        else
        {
            Velocity = new Vector3(
                Mathf.MoveToward(
                    Velocity.X,
                    desiredVelocity.X,
                    accelerationStep
                ),
                Velocity.Y,
                Mathf.MoveToward(
                    Velocity.Z,
                    desiredVelocity.Z,
                    accelerationStep
                )
            );
        }

        MoveAndSlide();
    }

    private void UpdateBodyHeight()
    {
        var tracker = XRServer.GetTracker("head") as XRPositionalTracker;
        var pose = tracker?.GetPose("default");
        if (pose == null || !pose.HasTrackingData)
        {
            return;
        }

        Transform3D cameraTransform = GlobalTransform.AffineInverse() * _camera.GlobalTransform;
        float playerHeight = cameraTransform.Origin.Y + UpperBodyHeadOffset;
        if (_bodyShape.Height != UpperBodyHeight)
            _bodyShape.Height = UpperBodyHeight;
        if (_bodyShape.Radius != UpperBodyRadius)
            _bodyShape.Radius = UpperBodyRadius;
        Vector3 position = _bodyCollision.Position;
        position.Y = playerHeight - UpperBodyHeight * 0.5f;
        _bodyCollision.Position = position;
    }

    public override void _Input(InputEvent @event)
    {
        if (_xrActive)
        {
            return;
        }

        if (@event is InputEventMouseMotion mouseMotion)
        {
            RotateY(-mouseMotion.Relative.X * MouseSensitivity);

            _camera.RotateX(
                -mouseMotion.Relative.Y * MouseSensitivity
            );

            Vector3 cameraRotation = _camera.Rotation;
            cameraRotation.X = Mathf.Clamp(
                cameraRotation.X,
                MaxAngleLookDown,
                MaxAngleLookUp
            );

            _camera.Rotation = cameraRotation;
        }
    }

    private void CheckJumpInput()
    {
        if (IsOnFloor() && Input.IsActionJustPressed("jump"))
        {
            Velocity = new Vector3(
                Velocity.X,
                JumpForce,
                Velocity.Z
            );
        }
    }

    private void ProcessGravity(float delta)
    {
        if (!IsOnFloor())
        {
            Velocity = new Vector3(
                Velocity.X,
                Velocity.Y - Gravity * delta,
                Velocity.Z
            );
        }
    }
}
