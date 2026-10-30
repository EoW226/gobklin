
using Godot;
using System;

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

    private Camera3D _camera;
    private Vector2 _inputDir = Vector2.Zero;
    private bool _xrActive;

    public override void _Ready()
    {
        _camera = GetNode<Camera3D>("%Camera3D");

        // The child XR controller selects the camera before the parent's _Ready runs.
        _xrActive = GetNode<XRCharacterController>("XROrigin3D").IsXRActive;
        if (!_xrActive)
        {
            Input.MouseMode = Input.MouseModeEnum.Captured;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        _inputDir = Input.GetVector(
            "strafe_left",
            "strafe_right",
            "backward",
            "forward"
        );
        CheckJumpInput();
        ProcessGravity((float)delta);

        Vector3 input3DSpace = new Vector3(
            _inputDir.X,
            0,
            -_inputDir.Y
        );

        if (MovementController != null)
        {
            _inputDir = MovementController.GetVector2("movement") * new Vector2(1.0f, 1.0f);
        }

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
