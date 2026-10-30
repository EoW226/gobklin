using Godot;
using System;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography.X509Certificates;



public partial class DirectMovementFunction : Node3D
{

	[Export] public XRController3D Controller;
	[Export] public CharacterBody3D CharacterBody;

	[Export] public Vector2 MaxSpeed { get; set; } = new Vector2(3.0f, 5.0f);
	public override void _EnterTree()
	{
		Node3D parent = GetParentNode3D();
		while (parent != null)
		{
			if (Controller == null && parent is XRController3D)
			{
				Controller = (XRController3D)parent;
			}
			else if (CharacterBody == null && parent is CharacterBody3D)
			{
				CharacterBody = (CharacterBody3D)parent;
			}
			parent = parent.GetParentNode3D();
		}

		base._EnterTree();
	}


	// Called when the node enters the scene tree for the first time.
	public override void _Ready()
	{
	}



	// Called every frame. 'delta' is the elapsed time since the previous frame.
	public override void _Process(double delta)
	{
	}

	public override void _PhysicsProcess(double delta)
	{
		if (Controller == null || CharacterBody == null) return;


		Vector2 input = Controller.GetVector2("movement") * new Vector2(1.0f, -1.0f);
		base._PhysicsProcess(delta);
	}

}
