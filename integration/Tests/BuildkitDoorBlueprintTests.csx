/// <summary>Copy a currently open panel. Only its own pasted wire can reopen it.</summary>
public static class BuildkitDoorBlueprintTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( -2 );
		try
		{
			var source = (CircuitConstant)rig.Circuit( "input.constant", Vector3.Zero, "bk_door_source" );
			var go = rig.Prop( new Vector3( 128, 0, 0 ), "bk_door_panel" );
			var prop = go.GetComponent<Prop>();
			prop.Tint = Tint();
			go.WorldScale = Scale();
			var position = go.WorldPosition;
			var result = CircuitSpawner.Spawn( new CircuitSpawnRequest
			{
				Caller = rig.Caller, Entry = "control.fading_door", WeldTo = go,
				Surface = new Transform( position, Rotation.Identity )
			} );
			if ( result.Object.IsValid() && result.Object != go ) rig.Track( new[] { result.Object } );
			var door = go.GetComponent<CircuitFadingDoor>();
			check.True( result.Ok && result.Object.IsValid() && result.Object != go && door.IsValid(),
				"attach to owned prop with separate undo marker " + result.Reason );
			if ( !door.IsValid() ) return check.Result();
			check.True( go.GetComponent<Prop>() == prop && door.Owner == rig.Caller &&
				(go.WorldPosition - position).Length < 0.01f && State( door, false ), "attach preserves owned prop" );
			door.Seconds = 17;
			check.True( rig.Wire( source, "Out", door, "Open" ) is null, "wire door" );
			CircuitSystem.Step( 0 );
			source.Value = 1;
			CircuitSystem.Step( 0 );
			check.True( State( door, true ), "original open before copy" );
			var data = rig.Copy( source.GameObject );
			check.True( data is not null && rig.LastCount == 2, "copy both " + rig.LastReason );
			if ( data is null || rig.LastCount != 2 ) return check.Result();
			var roots = rig.Paste( new Vector3( 0, 0, 500 ) );
			var copy = BuildkitRig.CircuitOn( roots, "bk_door_panel" ) as CircuitFadingDoor;
			var sender = BuildkitRig.CircuitOn( roots, "bk_door_source" ) as CircuitConstant;
			check.True( roots.Count == 2 && copy.IsValid() && sender.IsValid(), "paste pair " + rig.LastReason );
			if ( !copy.IsValid() || !sender.IsValid() ) return check.Result();
			CircuitSystem.Step( 0 );
			CircuitSystem.Step( 0 );
			check.True( copy.GameObject != go && sender != source && copy.Owner == rig.Caller && copy.Seconds == 17,
				"distinct owned panel retains delay" );
			check.True( copy.WireInto( "Open" )?.Source == sender && door.WireInto( "Open" )?.Source == source && sender.Value == 1 && copy.Input( "Open" ).IsOn,
				"remapped high signal" );
			check.True( State( copy, false ) && State( door, true ), "no replay or hidden pasted collision" );
			door.RunThink( 18 );
			sender.Value = 0;
			CircuitSystem.Step( 0 );
			sender.Value = 1;
			CircuitSystem.Step( 0 );
			check.True( State( copy, true ) && State( door, false ) && go.GetComponent<Prop>() == prop && door.Owner == rig.Caller && (go.WorldPosition - position).Length < 0.01f, "fresh edge affects copy alone" );
			copy.Enabled = false;
			check.True( State( copy, false ), "disabling copy restores panel" );
		}
		finally
		{
			rig.Clean();
		}
		return check.Result();
	}

	static Color Tint() => new Color( 0.2f, 0.4f, 0.6f, 0.8f );
	static Vector3 Scale() => new Vector3( 0.5f, 1.25f, 1.5f );

	static bool Match( Color c, float alpha ) => MathF.Abs( c.r - 0.2f ) < 0.01f &&
		MathF.Abs( c.g - 0.4f ) < 0.01f && MathF.Abs( c.b - 0.6f ) < 0.01f && MathF.Abs( c.a - alpha ) < 0.01f;

	static bool State( CircuitFadingDoor door, bool open )
	{
		door.AdvanceFade( 0.2f );
		var go = door.GameObject;
		var prop = go.GetComponent<Prop>();
		var model = go.Components.Get<ModelRenderer>( FindMode.EverythingInSelf );
		var box = go.Components.Get<BoxCollider>( FindMode.EverythingInSelf );
		var body = go.GetComponent<Rigidbody>();
		var centre = go.WorldTransform.PointToWorld( Model.Cube.Bounds.Center );
		var walked = open ? CircuitDoorWalk.Through( go, centre, go.WorldRotation.Forward )
			: CircuitDoorWalk.Stopped( go, centre, go.WorldRotation.Forward );
		return walked && prop.IsValid() && prop.Model == Model.Cube && Match( prop.Tint, 0.8f ) &&
			model.IsValid() && model.Enabled && Match( model.Tint, open ? 0.44f : 0.8f ) &&
			door.IsOpen == open && door.Output( "IsOpen" ).IsOn == open &&
			body.IsValid() && body.PhysicsBody is not null && body.PhysicsBody.Enabled && body.Tags.Has( "noclip" ) == open &&
			box.IsValid() && box.Enabled &&
			(box.Scale - Model.Cube.Bounds.Size).Length < 0.01f &&
			(box.Center - Model.Cube.Bounds.Center).Length < 0.01f && (go.WorldScale - Scale()).Length < 0.01f;
	}
}
