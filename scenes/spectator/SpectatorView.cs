using Godot;

public partial class SpectatorView : Control
{
	private Camera3D _thirdPersonCamera;
	private Camera3D _previewCamera;
	private SubViewport _hmdViewport;
	private Camera3D _targetCamera;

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

		// Smooth only the spectator preview, never the actual XR camera.
		float weight = 1.0f - Mathf.Exp(-8.0f * (float)delta);
		_previewCamera.GlobalTransform = _previewCamera.GlobalTransform.InterpolateWith(
			_targetCamera.GlobalTransform,
			weight
		);
	}
}
