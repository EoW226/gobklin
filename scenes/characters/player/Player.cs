
using System;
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

    [ExportGroup("PID", "Pid")]
    [Export(PropertyHint.Range, "0.01,1.0,0.01,suffix:m")]
    public float PidPropotionalGain { get; set; } = 0.8f;
    [Export(PropertyHint.Range, "0.01,1.0,0.01,suffix:m")]
    public float PidIntegralGain { get; set; } = 0.1f;
    [Export(PropertyHint.Range, "0.01,1.0,0.01,suffix:m")]
    public float PidIntegralSaturation { get; set; } = 1.0f;
    [Export(PropertyHint.Range, "0.01,1.0,0.01,suffix:m")]
    public float PidDerivativeGain { get; set; } = 0.2f;
    private Camera3D _camera;
    private CollisionShape3D _bodyCollision;
    private CapsuleShape3D _bodyShape;

    private RayCast3D _rayCast;

    private Vector2 _inputDir = Vector2.Zero;
    private bool _xrActive;

    // PID tracking
    private float valueLast = 0.0f;
    private bool derivativeInitialised = false;
    private float integralStored = 0.0f;

    private float _calculatePid(float delta, float currentValue, float targetValue)
    {
        float error = currentValue - targetValue;

        // p
        float p = PidPropotionalGain * error;

        // i
        integralStored = Math.Clamp(integralStored + (error * delta), -PidIntegralSaturation, PidIntegralSaturation);
        float i = PidIntegralGain * integralStored;

        // d
        float valueRateOfChange = (currentValue - valueLast) / delta;
        valueLast = currentValue;
        float d = 0f;
        if (derivativeInitialised)
        {
            d = PidDerivativeGain * valueRateOfChange;

        }
        else
        {
            derivativeInitialised = true;
        }



        return p + i + d;
    }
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
        _rayCast = GetNode<RayCast3D>("FloorRayCast");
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

        // Apply our standing up logic
        if (_rayCast.IsColliding())
        {
            // Get collision point in char local space
            var point = GlobalTransform.Inverse() * _rayCast.GetCollisionPoint();
            float pidFactor = _calculatePid((float)delta, point.Y, 0.0f);
            Velocity += GlobalBasis.Y * pidFactor;
        }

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

        Vector3 rayPosition = _rayCast.Position;
        rayPosition.Y = playerHeight - UpperBodyHeight;
        _rayCast.Position = rayPosition;
        Vector3 rayTarget = _rayCast.TargetPosition;
        rayTarget.Y = -rayPosition.Y;
        _rayCast.TargetPosition = rayTarget;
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
        // if (!IsOnFloor())
        {
            Velocity = new Vector3(
                Velocity.X,
                Velocity.Y - Gravity * delta,
                Velocity.Z
            );
        }
    }
}
