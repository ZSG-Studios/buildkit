/// <summary>Test helpers: a surface to place on, screens and cleanup. Test-only, never published.</summary>
public static class SignFixture
{
	/// <summary>Clear of the floor and within the player's reach and sight, as the host requires.</summary>
	public static Vector3 Origin() => Player.FindLocalPlayer().WorldPosition + new Vector3( -300, 0, 150 );

	public static SignDesign Design( string text )
	{
		var design = SignDesign.Default();
		design.Lines[0].Text = text;
		return design;
	}

	/// <summary>A frozen cube prop with a body.</summary>
	public static GameObject Prop( Vector3 position )
	{
		var go = new GameObject( false, "sign_test_prop" );
		go.Tags.Add( "removable" );
		go.WorldPosition = position;
		var prop = go.AddComponent<Prop>();
		prop.Model = Model.Cube;
		var collider = go.AddComponent<BoxCollider>();
		collider.Scale = Model.Cube.Bounds.Size;
		var body = go.AddComponent<Rigidbody>();
		body.MotionEnabled = false;
		go.Enabled = true;
		return go;
	}

	public static SignRequest Request( GameObject target, SignDesign design ) => new SignRequest
	{
		Caller = Connection.Local,
		Target = target,
		Position = target.IsValid() ? target.WorldPosition + Vector3.Forward * Model.Cube.Bounds.Maxs.x : Origin(),
		Normal = Vector3.Forward,
		ViewForward = -Vector3.Forward,
		Design = design?.Write()
	};

	/// <summary>Default policy, no rate history.</summary>
	public static void Reset()
	{
		SignServerHost.Policy().Reset();
		SignRate.Clear();
	}

	public static void Destroy( GameObject go )
	{
		if ( go.IsValid() ) go.DestroyImmediate();
	}
}
