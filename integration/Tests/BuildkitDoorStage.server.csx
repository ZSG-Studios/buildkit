/// <summary>
/// Item 105's play scene with real physics: a frozen and a loose fading door on the ground, each
/// with a button, a keypad, a Sign, a turret, a welded prop, a rope with a weight and a wire with
/// bends on it. Run by BuildkitDoorTwoPlayer.ps1; not a Test.ps1 suite. Steps return "" when right.
/// </summary>
public static class BuildkitDoorStage
{
	static readonly List<GameObject> made = new();
	static readonly List<string> problems = new();
	static readonly List<Leaf> leaves = new();
	static readonly Dictionary<string, Vector3> marks = new();
	static readonly Frame frame = new();

	public static string Build()
	{
		Clear();
		var player = Player.FindForConnection( Connection.Local );
		if ( !Networking.IsHost || !player.IsValid() ) return "needs a hosting player";
		frame.origin = player.WorldPosition;
		var yaw = Rotation.FromYaw( player.WorldRotation.Angles().yaw );
		frame.forward = yaw.Forward;
		frame.left = yaw.Left;
		Door( "frozen", 300, 150, false );
		Door( "loose", 300, -150, true );
		return string.Join( "; ", problems );
	}

	static void Door( string name, float ahead, float side, bool loose )
	{
		var go = new GameObject( true, "door105_" + name );
		go.WorldPosition = At( ahead, side, 56 );
		go.WorldRotation = Rotation.LookAt( -frame.forward );
		go.WorldScale = new Vector3( 0.2f, 2.4f, 2.2f );
		go.AddComponent<Prop>().Model = Model.Cube;
		go.AddComponent<BoxCollider>().Scale = 50; // The cube has no physics of its own.
		var body = go.GetOrAddComponent<Rigidbody>();
		body.MassOverride = 200;
		body.MotionEnabled = loose;
		Ownable.Set( go, Connection.Local );
		go.NetworkSpawn( true, null );
		made.Add( go );

		var button = Place( "input.button", At( ahead - 8, side + 40, 45 ), go );
		var pad = Place( "input.keypad", At( ahead - 8, side - 40, 55 ), go ) as CircuitKeypad;
		var lamp = Place( "display.lamp", At( ahead - 80, side + 100, 20 ), null );
		var source = Place( "input.constant", At( ahead - 80, side - 100, 20 ), null ) as CircuitConstant;
		if ( source.IsValid() ) { source.Value = 0; source.RunEvaluate(); }
		var door = Place( "control.fading_door", go.WorldPosition, go ) as CircuitFadingDoor;
		if ( door.IsValid() ) door.Activation = CircuitDoorActivation.Hold;
		Wire( source, "Out", door, "Open", null );

		var path = new CircuitRoute { Visible = true, Width = 0.4f };
		foreach ( var at in new[] { At( ahead - 7, side - 20, 90 ), At( ahead - 7, side + 20, 25 ) } )
			path.Points.Add( new CircuitBend { Anchor = go, Offset = go.WorldTransform.PointToLocal( at ) } );
		Wire( button, "Out", lamp, "On", path );

		var sign = SignServerHost.Spawn( Connection.Local, SignDesign.Default(),
			new Transform( At( ahead - 7, side, 60 ), Rotation.LookAt( -frame.forward ) ), go );
		if ( sign.IsValid() ) made.Add( sign );
		else problems.Add( name + ": no Sign" );

		var turret = Turret( At( ahead - 14, side + 25, 20 ), go );
		if ( turret is null ) problems.Add( name + ": no turret (is the turret addon in this project?)" );

		var welded = Block( "door105_welded_" + name, At( ahead, side, 122 ), 0.3f );
		Weld( welded, go );

		// Straight below its hook, so it hangs still.
		var weight = Block( "door105_weight_" + name, At( ahead - 14, side - 55, 30 ), 0.2f );
		var from = new GameObject( go, true, "rope105" );
		from.WorldPosition = At( ahead - 14, side - 55, 90 );
		var to = new GameObject( weight, true, "rope105" );
		var rope = from.AddComponent<SpringJoint>();
		rope.Body = to;
		rope.MaxLength = from.WorldPosition.Distance( to.WorldPosition );
		rope.MinLength = rope.MaxLength;
		rope.RestLength = rope.MaxLength;
		rope.Frequency = 0;
		rope.Damping = 0;

		leaves.Add( new Leaf { Name = name, Object = go, Door = door, Source = source, Pad = pad } );
	}

	/// <summary>Opens or shuts both doors.</summary>
	public static string Set( bool open )
	{
		foreach ( var leaf in leaves )
		{
			if ( !leaf.Source.IsValid() ) return "no source";
			leaf.Source.Value = open ? 1 : 0;
			leaf.Source.RunEvaluate();
		}
		return "";
	}

	/// <summary>Remembers where everything on the doors is now.</summary>
	public static string Mark()
	{
		marks.Clear();
		foreach ( var place in Places() ) marks[place.Key] = place.Value;
		return marks.Count >= 16 ? "" : $"only {marks.Count} things to compare";
	}

	/// <summary>What has moved more than a unit since <see cref="Mark"/>, or is gone, and doors in the wrong state.</summary>
	public static string Judge( bool open )
	{
		var wrong = new List<string>();
		var now = Places();
		foreach ( var mark in marks )
		{
			var name = mark.Key;
			var at = mark.Value;
			if ( !now.TryGetValue( name, out var here ) ) wrong.Add( name + " is gone" );
			else if ( here.Distance( at ) > 1f ) wrong.Add( $"{name} moved {here.Distance( at ):0.0}" );
		}
		foreach ( var leaf in leaves )
			if ( leaf.Door?.IsOpen != open ) wrong.Add( $"{leaf.Name} door open={leaf.Door?.IsOpen}" );
		return string.Join( "; ", wrong );
	}

	/// <summary>Each hanging weight still has its rope: the joint is there, on, and no longer than it was made.</summary>
	public static string Ropes()
	{
		var wrong = new List<string>();
		foreach ( var leaf in leaves )
		{
			var rope = leaf.Object.IsValid() ? leaf.Object.GetComponentsInChildren<SpringJoint>( true ).FirstOrDefault( x => x.GameObject.Name == "rope105" ) : null;
			if ( !rope.IsValid() || !rope.Active || !rope.Body.IsValid() ) wrong.Add( leaf.Name + ": the weight came off its rope" );
			else if ( rope.WorldPosition.Distance( rope.Body.WorldPosition ) > rope.MaxLength + 5f ) wrong.Add( $"{leaf.Name}: the weight hangs {rope.WorldPosition.Distance( rope.Body.WorldPosition ):0} from its rope's end, not {rope.MaxLength:0}" );
		}
		return leaves.Count == 2 ? string.Join( "; ", wrong ) : "no doors";
	}

	/// <summary>The host aims at a keypad, sets its PIN and enters it, as the doors are now.</summary>
	public static string UseKeypads()
	{
		var player = Player.FindLocalPlayer();
		var wrong = new List<string>();
		foreach ( var leaf in leaves )
		{
			if ( !leaf.Pad.IsValid() ) { wrong.Add( leaf.Name + ": no keypad" ); continue; }
			CircuitKeypadHost.Hooks().Submit( new CircuitKeypadRequest { Pad = leaf.Pad, Caller = Connection.Local, Action = CircuitKeypad.Configure, Entry = 10007 } );
			CircuitKeypadHost.Hooks().Submit( new CircuitKeypadRequest { Pad = leaf.Pad, Caller = Connection.Local, Action = CircuitKeypad.Enter, Entry = 10007 } );
			if ( leaf.Pad.Output( "Grant" )?.IsOn != true ) wrong.Add( leaf.Name + ": the keypad did not grant" );
			if ( leaf.Pad.AimedKey( player ) == -2 ) wrong.Add( leaf.Name + ": the keypad cannot be aimed at from here" );
			player.WorldPosition += frame.left * -300;
		}
		return string.Join( "; ", wrong );
	}

	/// <summary>Stands the local player before a keypad and returns where to look, "x y z".</summary>
	public static string Front( int door )
	{
		var leaf = leaves[door];
		if ( !leaf.Pad.IsValid() ) return "";
		var at = leaf.Pad.WorldPosition - frame.forward * 50;
		var look = leaf.Pad.WorldPosition;
		return at.x.ToString( "0", System.Globalization.CultureInfo.InvariantCulture ) + " " + at.y.ToString( "0", System.Globalization.CultureInfo.InvariantCulture ) + " " + frame.origin.z.ToString( "0", System.Globalization.CultureInfo.InvariantCulture ) + " " + look.x.ToString( "0", System.Globalization.CultureInfo.InvariantCulture ) + " " + look.y.ToString( "0", System.Globalization.CultureInfo.InvariantCulture ) + " " + look.z.ToString( "0", System.Globalization.CultureInfo.InvariantCulture );
	}

	/// <summary>A start before a door's middle and the way through it: "x y z dx dy".</summary>
	public static string Gate( int door )
	{
		var at = leaves[door].Object.WorldPosition - frame.forward * 70;
		return at.x.ToString( "0", System.Globalization.CultureInfo.InvariantCulture ) + " " + at.y.ToString( "0", System.Globalization.CultureInfo.InvariantCulture ) + " " + (frame.origin.z + 1).ToString( "0", System.Globalization.CultureInfo.InvariantCulture ) + " " + frame.forward.x.ToString( "0.###", System.Globalization.CultureInfo.InvariantCulture ) + " " + frame.forward.y.ToString( "0.###", System.Globalization.CultureInfo.InvariantCulture );
	}

	/// <summary>How far past a door a place is; negative is still in front.</summary>
	public static float Past( int door, float x, float y ) =>
		Vector3.Dot( new Vector3( x, y, 0 ) - leaves[door].Object.WorldPosition.WithZ( 0 ), frame.forward );

	public static string Clear()
	{
		foreach ( var go in made )
			if ( go.IsValid() ) go.Destroy();
		made.Clear();
		problems.Clear();
		leaves.Clear();
		marks.Clear();
		return "";
	}

	static Dictionary<string, Vector3> Places()
	{
		var places = new Dictionary<string, Vector3>();
		var index = 0;
		foreach ( var go in made )
		{
			index++;
			if ( go.IsValid() ) places[$"{index} {go.Name}"] = go.WorldPosition;
		}
		foreach ( var go in made )
		{
			var parts = go.IsValid() ? go.GetComponent<CircuitLamp>() : null;
			var wire = parts.IsValid() ? parts.WireInto( "On" ) : null;
			if ( wire?.Route?.Points is null ) continue;
			for ( var i = 0; i < wire.Route.Points.Count; i++ )
				places[$"bend {i} of {go.Name} {parts.WorldPosition.y:0}"] = wire.Route.Points[i].Resolve( Vector3.Zero );
		}
		return places;
	}

	static Vector3 At( float ahead, float side, float up ) => frame.origin + frame.forward * ahead + frame.left * side + Vector3.Up * up;

	static CircuitComponent Place( string id, Vector3 at, GameObject weld )
	{
		CircuitLimits.Reset();
		var result = CircuitHost.Hooks().Spawn( new CircuitSpawnRequest { Caller = Connection.Local, Entry = id,
			Surface = new Transform( at, Rotation.LookAt( -frame.forward ) ), WeldTo = weld } );
		var part = result.Ok && result.Object.IsValid() ? result.Object.GetComponentInChildren<CircuitComponent>( true ) : null;
		// A fading door goes onto the prop itself.
		if ( result.Ok && id == "control.fading_door" ) part = weld.GetComponent<CircuitComponent>();
		if ( !part.IsValid() )
		{
			problems.Add( $"{id}: {result.Reason ?? "no part"}" );
			return null;
		}

		if ( result.Object.IsValid() && result.Object != weld )
		{
			made.Add( result.Object );
			// The spawner hands a part over switched off; whoever places it switches it on.
			Ownable.Set( result.Object, Connection.Local );
			result.Object.Enabled = true;
			if ( !result.Object.Network.Active ) result.Object.NetworkSpawn( true, null );
		}
		return part;
	}

	static GameObject Turret( Vector3 at, GameObject door )
	{
		var go = GameObject.GetPrefab( "turret/kestrel.prefab" )?.Clone( new Transform( at, Rotation.LookAt( -frame.forward ) ) );
		if ( !go.IsValid() ) return null;
		go.BreakFromPrefab();
		go.WorldScale = 0.6f;
		Ownable.Set( go, Connection.Local );
		go.NetworkSpawn( true, null );
		made.Add( go );
		Weld( go, door );
		return go;
	}

	static GameObject Block( string name, Vector3 at, float scale )
	{
		var go = new GameObject( true, name );
		go.WorldPosition = at;
		go.WorldScale = scale;
		go.AddComponent<Prop>().Model = Model.Cube;
		go.AddComponent<BoxCollider>().Scale = 50; // The cube has no physics of its own.
		go.GetOrAddComponent<Rigidbody>().MassOverride = 10;
		Ownable.Set( go, Connection.Local );
		go.NetworkSpawn( true, null );
		made.Add( go );
		return go;
	}

	// The way Sandbox's weld tool and Sign hold two things: a joint on a child of one.
	static void Weld( GameObject part, GameObject to )
	{
		var weld = new GameObject( part, true, "weld105" );
		var joint = weld.AddComponent<FixedJoint>();
		joint.Attachment = Joint.AttachmentMode.Auto;
		joint.Body = to;
		joint.EnableCollision = false;
		joint.LinearFrequency = 0;
		joint.AngularFrequency = 0;
	}

	static void Wire( CircuitComponent source, string output, CircuitComponent target, string input, CircuitRoute path )
	{
		if ( !source.IsValid() || !target.IsValid() ) return;
		CircuitLimits.Reset();
		var result = CircuitWiring.Link( new CircuitLinkRequest { Caller = Connection.Local, Source = source, Output = output,
			Target = target, Input = input, Path = path } );
		if ( !result.Ok ) problems.Add( $"{source.CatalogId}.{output} > {target.CatalogId}.{input}: {result.Reason}" );
	}

	sealed class Frame
	{
		public Vector3 origin, forward, left;
	}

	sealed class Leaf
	{
		public string Name;
		public GameObject Object;
		public CircuitFadingDoor Door;
		public CircuitConstant Source;
		public CircuitKeypad Pad;
	}
}
