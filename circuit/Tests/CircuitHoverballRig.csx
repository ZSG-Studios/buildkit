/// <summary>
/// Test helper for circuit/Tests/CircuitHoverballProof.ps1: a prop with a Hoverball welded under it
/// by the host's own spawn call, optionally carrying a welded load, left to real physics.
/// </summary>
public static class CircuitHoverballRig
{
	static readonly List<GameObject> made = new();
	static readonly List<GameObject> frames = new();
	static readonly List<float> heights = new();

	/// <summary>Builds one rig in lane <paramref name="lane"/> and switches it on. "" or what was refused.</summary>
	public static string Build( int lane, float strength, float load, int count = 1 )
	{
		var player = Player.FindForConnection( Connection.Local );
		if ( !player.IsValid() ) return "no local player";
		var at = player.WorldPosition + new Vector3( 400, (lane - 4) * 100, 150 );

		var frame = Box( at, new Vector3( 60, 60, 12 ), 100 );
		Game.ActiveScene.RunEvent<Global.ISpawnEvents>( x => x.OnPostSpawn( new Global.ISpawnEvents.PostSpawnData
		{
			Transform = frame.WorldTransform,
			Player = Connection.Local,
			Objects = new List<GameObject> { frame }
		} ) );

		var set = new List<CircuitHoverball>();
		for ( var n = 0; n < count; n++ )
		{
			CircuitLimits.Reset();
			var offset = count == 1 ? Vector3.Zero : Vector3.Forward * (n * 30 - (count - 1) * 15);
			var result = CircuitHost.Hooks().Spawn( new CircuitSpawnRequest { Caller = Connection.Local, Entry = "physics.hoverball",
				Surface = new Transform( at + Vector3.Down * 6 + offset, Rotation.LookAt( Vector3.Down, Vector3.Forward ) ), WeldTo = frame } );
			if ( !result.Ok ) return "hoverball: " + result.Reason;
			Ownable.Set( result.Object, Connection.Local );
			result.Object.NetworkSpawn( true, null );
			made.Add( result.Object );
			set.Add( result.Object.GetComponent<CircuitHoverball>() );
		}

		if ( load > 0 )
		{
			var weight = Box( at + Vector3.Up * 16, new Vector3( 30, 30, 20 ), load );
			CircuitPhysics.Join( weight, frame, true );
		}

		foreach ( var ball in set )
		{
			ball.Strength = strength;
			ball.On = true;
		}

		frames.Add( frame );
		heights.Add( at.z );
		return "";
	}

	/// <summary>Knocks every frame downwards at the same speed, loads included.</summary>
	public static void Knock( float speed )
	{
		foreach ( var go in made )
			if ( go.IsValid() && go.Components.Get<Rigidbody>() is { } body ) body.Velocity += Vector3.Down * speed;
	}

	/// <summary>For each rig, how far it is below the height it was switched on at.</summary>
	public static string Read() => string.Join( " ", frames.Select( ( frame, i ) => $"{heights[i] - frame.WorldPosition.z:0.##}" ) );

	/// <summary>A camera in front of the row of rigs for a screenshot, as its object id.</summary>
	public static string Look()
	{
		var middle = frames.Aggregate( Vector3.Zero, ( sum, frame ) => sum + frame.WorldPosition ) / frames.Count;
		var camera = new GameObject( true, "circuit_hover_camera" );
		var view = camera.AddComponent<CameraComponent>();
		view.IsMainCamera = false;
		view.Priority = -10;
		view.FieldOfView = 80;
		camera.WorldPosition = middle + new Vector3( -520, 0, 180 );
		camera.WorldRotation = Rotation.LookAt( middle - camera.WorldPosition );
		made.Add( camera );
		return camera.Id.ToString();
	}

	public static void Cleanup()
	{
		foreach ( var go in made )
			if ( go.IsValid() && !go.IsDestroyed ) go.Destroy();
		made.Clear();
		frames.Clear();
		heights.Clear();
		CircuitLimits.Reset();
	}

	static GameObject Box( Vector3 at, Vector3 size, float mass )
	{
		var go = new GameObject( false, "circuit_hover_frame" );
		go.WorldTransform = new Transform( at, Rotation.Identity, size / 50f );
		go.Tags.Add( "removable" );
		go.AddComponent<ModelRenderer>().Model = Model.Load( "models/dev/box.vmdl" );
		go.AddComponent<BoxCollider>().Scale = Vector3.One * 50;
		go.AddComponent<Rigidbody>().MassOverride = mass;
		Ownable.Set( go, Connection.Local );
		go.NetworkSpawn( true, null );
		made.Add( go );
		return go;
	}
}
