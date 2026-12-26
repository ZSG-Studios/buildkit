/// <summary>
/// What hangs on a fading door stays on it: the body is never disabled, only held and let through.
/// Parts welded to it let players pass and can still be aimed at; other welded props stay solid.
/// No frame passes inside one test call, so the joints never reach the physics here: that welds hold
/// through real openings is for the door scene in play, BuildkitDoorTwoPlayer.ps1.
/// </summary>
public static class CircuitDoorAttachedTests
{
	public static string Run()
	{
		var rig = new CircuitTestRig();
		var check = new CircuitCheck();
		try
		{
			foreach ( var movable in new[] { true, false } )
			{
				var at = new Vector3( 3200, movable ? -2400 : -2200, 4672 );
				var root = Door( rig, at, movable, out var door, out var box, out var body );
				var part = (CircuitButton)rig.Spawn( "input.button", at + Vector3.Forward * 32 );
				Ownable.Set( part.GameObject, Connection.Local );
				// The rig's part is bare; a placed one has a shape to stop players and to be aimed at.
				part.GameObject.AddComponent<BoxCollider>().Scale = new Vector3( 4, 12, 12 );
				var joint = Weld( part.GameObject, root );

				var other = rig.Keep( new GameObject( false, "circuit_test_welded" ) );
				other.WorldPosition = at + Vector3.Up * 40;
				var shape = other.AddComponent<BoxCollider>();
				shape.Scale = new Vector3( 8, 8, 8 );
				other.AddComponent<Rigidbody>();
				var bond = Weld( other, root );
				other.Enabled = true;

				var source = (CircuitConstant)rig.Spawn( "input.constant" );
				Ownable.Set( source.GameObject, Connection.Local );
				Drive( source, 0 );
				door.Activation = CircuitDoorActivation.Hold;
				check.Equal( null, rig.Wire( source, "Out", door, "Open" ), "Open wired" );

				var name = movable ? "movable door: " : "frozen door: ";
				var doorAt = root.WorldTransform;
				var partAt = part.WorldTransform;
				var otherAt = other.WorldTransform;
				var faults = new HashSet<string>();
				void Need( bool right, string what ) { if ( !right ) faults.Add( what ); }
				var held = true;
				var shut = true;
				for ( var i = 0; i < 50; i++ )
				{
					Drive( source, 1 );
					Need( door.IsOpen, "door open" );
					Need( body.PhysicsBody is { Enabled: true, MotionEnabled: false }, "body held" );
					Need( box.Enabled, "door shape on" );
					Need( root.Tags.Has( "noclip" ), "door tagged" );
					Need( part.GameObject.Tags.Has( "noclip" ), "welded part tagged" );
					Need( !other.Tags.Has( "noclip" ), "welded prop not tagged" );
					// A plain prop welded to the door stays solid, as in the release: it opens only itself.
					Need( CircuitDoorWalk.Stopped( other, other.WorldPosition, Vector3.Right ), "welded prop still stops players" );
					Need( CircuitDoorWalk.Through( root, at, Vector3.Right ), "walk through the door" );
					Need( CircuitDoorWalk.Through( part.GameObject, part.WorldPosition, Vector3.Right ), "walk through the welded part" );
					Need( Aims( root, part.GameObject ), "aim at the welded part" );
					held &= joint.Body == root && bond.Body == root && body.MotionEnabled == movable &&
						root.WorldTransform == doorAt && part.WorldTransform == partAt && other.WorldTransform == otherAt;
					Drive( source, 0 );
					door.RunThink( 1f );
					shut &= !door.IsOpen && body.PhysicsBody.Enabled && body.PhysicsBody.MotionEnabled == movable &&
						!root.Tags.Has( "noclip" ) && !part.GameObject.Tags.Has( "noclip" ) && CircuitDoorWalk.Stopped( root, at, Vector3.Right ) &&
						CircuitDoorWalk.Stopped( part.GameObject, part.WorldPosition, Vector3.Right );
				}
				check.True( faults.Count == 0, name + "open lets players through with the body and shapes on: " + string.Join( ", ", faults ) );
				check.True( held, name + "opening moves nothing and leaves the welds and the door's motion as they were" );
				check.True( shut, name + "closed is solid again with its old motion" );

				// Removing a part while open leaves it solid.
				Drive( source, 1 );
				joint.Destroy();
				door.RunThink( 0f );
				door.GameObject.Enabled = false;
				check.True( !part.GameObject.Tags.Has( "noclip" ) && !root.Tags.Has( "noclip" ), name + "removing the door restores everything" );
				door.GameObject.Enabled = true;

				// A copy taken while open carries the tags and is solid once it loads.
				Drive( source, 0 );
				Drive( source, 1 );
				var saved = root.Serialize();
				check.True( saved.ToJsonString().Contains( "circuit_pass_door" ) && body.MotionEnabled == movable,
					name + "a copy keeps the saved motion" );
			}
		}
		finally { rig.Dispose(); }

		return check.Result();
	}

	static GameObject Door( CircuitTestRig rig, Vector3 at, bool movable, out CircuitFadingDoor door, out BoxCollider box, out Rigidbody body )
	{
		var root = rig.Keep( new GameObject( false, "circuit_test_attached_door" ) );
		root.WorldPosition = at;
		Ownable.Set( root, Connection.Local );
		var prop = root.AddComponent<Prop>();
		prop.IsStatic = true;
		prop.Model = Model.Cube;
		box = root.AddComponent<BoxCollider>();
		box.Scale = Model.Cube.Bounds.Size;
		body = root.GetOrAddComponent<Rigidbody>();
		body.MotionEnabled = movable;
		door = root.AddComponent<CircuitFadingDoor>();
		door.CatalogId = "control.fading_door";
		root.Enabled = true;
		return root;
	}

	static FixedJoint Weld( GameObject part, GameObject to )
	{
		var joint = part.GetOrAddComponent<FixedJoint>();
		joint.Body = to;
		return joint;
	}

	// A tool's aim trace, which they don't. From the part's own side: the door is behind it.
	static bool Aims( GameObject door, GameObject part )
	{
		var middle = part.WorldPosition;
		return door.Scene.Trace.Ray( middle + Vector3.Forward * 30, middle ).Run().GameObject == part;
	}

	static void Drive( CircuitConstant source, float value )
	{
		source.Value = value;
		CircuitSystem.Step( 0 );
		CircuitSystem.Step( 0 );
	}
}
