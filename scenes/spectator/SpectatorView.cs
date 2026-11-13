using Godot;

public partial class SpectatorView : Control
{
	private Camera3D _thirdPersonCamera;
	private Camera3D _previewCamera;
	private SubViewport _hmdViewport;
	private Camera3D _targetCamera;

	private Transform3D _previousPose;
	private bool _poseInitialized;

	[Export]
	public float SmoothDelay { get; set; } = 0.125f;
	private void OnFovChanged(double value)
	{
		_previewCamera.Fov = (float)value;
	}
	public override void _Ready()
	{
		_thirdPersonCamera = GetNode<Camera3D>("ThirdPersonCamera");
		_previewCamera = GetNode<Camera3D>(
			"Frame/FirstPersonContainer/FirstPersonViewport/StabilizedCamera"
		);

		// BaseLevel creates the player when World enters the scene tree.
		_hmdViewport = GetNode<SubViewport>("HMD");
		var player = _hmdViewport.GetNode("World").FindChild("Player", true, false) as Player;

		if (player == null)
		{
			GD.PushError("SpectatorView could not find the runtime Player.");
			return;
		}

		var xrController = player.GetNode<XRCharacterController>("XROrigin3D");

		_targetCamera = xrController.IsXRActive
			? player.GetNode<Camera3D>("XROrigin3D/XRCamera3D")
			: player.GetNode<Camera3D>("Camera3D");

		// Start the preview at the player's camera instead of at the origin.
		_previewCamera.GlobalTransform = _targetCamera.GlobalTransform;

		var fovSlider = GetNode<HSlider>("FOVSlider");
		fovSlider.SetValueNoSignal(_previewCamera.Fov);
		fovSlider.ValueChanged += OnFovChanged;
	}

	public override void _Input(InputEvent @event)
	{
		// HMD has no SubViewportContainer to forward desktop mouse events.
		if (_hmdViewport != null && !_hmdViewport.UseXR && @event is InputEventMouseMotion)
			_hmdViewport.PushInput(@event, inLocalCoords: true);
	}

	public override void _Process(double delta)
	{
		if (!GodotObject.IsInstanceValid(_targetCamera))
			return;

		Vector3 targetPosition = _targetCamera.GlobalPosition;

		// A fixed camera that rotates to look at the player.
		if (_thirdPersonCamera.GlobalPosition.DistanceSquaredTo(targetPosition) > 0.001f)
			_thirdPersonCamera.LookAt(targetPosition, Vector3.Up);
		// Work in the followed camera's parent space.
		Transform3D adjusted = _targetCamera.Transform;

		// Remove roll while keeping the direction the player is looking.
		Vector3 forward = -adjusted.Basis.Z.Normalized();
		if (Mathf.Abs(forward.Dot(Vector3.Up)) < 0.999f)
		{
			adjusted.Basis = Basis.LookingAt(forward, Vector3.Up);
		}

		// Start at the current pose, so the preview doesn't fly in from elsewhere.
		if (!_poseInitialized)
		{
			_previousPose = adjusted;
			_poseInitialized = true;
		}

		float weight = 1.0f - Mathf.Exp(
			-(float)delta / Mathf.Max(SmoothDelay, 0.001f)
		);

		_previousPose.Origin = _previousPose.Origin.Lerp(adjusted.Origin, weight);
		_previousPose.Basis = _previousPose.Basis.Slerp(adjusted.Basis, weight);

		// Convert from the camera's parent space into world space.
		var origin = (Node3D)_targetCamera.GetParent();
		_previewCamera.GlobalTransform = origin.GlobalTransform * _previousPose;
	}
}
