/// <summary>Authored Circuit bodies face outward along local X.</summary>
public static class CircuitField
{
	public const string Root = "circuit/field/";
	/// <summary>The body of every part Circuit no longer has: the Indicator's, dark and without any lettering.</summary>
	public const string RemovedBody = Root + "indicator.vmdl";
	static readonly Dictionary<string,CircuitLookEntry> resolved = new();

	public static string Reading( CircuitComponent c )
	{
		if ( c is CircuitGps motion && motion.ReadoutMode == CircuitMotionFace.Speed ) return $"{c.Output( "Speed" ).Number:0.0} u/s";
		if ( c is CircuitGps rotation && rotation.ReadoutMode == CircuitMotionFace.Rotation ) return $"{c.Output( "Pitch" ).Number:0}°  {c.Output( "Yaw" ).Number:0}°  {c.Output( "Roll" ).Number:0}°";
		if ( c is CircuitGps ) return $"{c.Output( "X" ).Number:0}  {c.Output( "Y" ).Number:0}  {c.Output( "Z" ).Number:0}";
		if ( c is CircuitGyroscope ) return $"{c.Output( "Pitch" ).Number:0}  {c.Output( "Yaw" ).Number:0}  {c.Output( "Roll" ).Number:0}";
		if ( c is CircuitSpeedometer ) return $"{c.Output( "Speed" ).Number:0.0}";
		if ( c is CircuitTargetFinder ) return c.Output( "Found" ).IsOn ? $"{c.Output( "Count" ).Number:0} @ {c.Output( "Distance" ).Number:0}" : "SEARCH";
		if ( c is CircuitRanger ) return c.Output( "Hit" ).IsOn ? $"{c.Output( "Distance" ).Number:0.0}" : "NO HIT";
		if ( c is CircuitHoverball hover ) return hover.On ? $"Z {hover.Target:0}" : "OFF";
		if ( c is CircuitWeldLatch ) return c.Output( "Welded" ).IsOn ? "WELDED" : c.Output( "NoCollided" ).IsOn ? "FILTER" : "OPEN";
		if ( c is CircuitPulseGate pulse ) return pulse.Frequency;
		if ( c is CircuitWirelessRadio radio ) return radio.Conflicts.Length > 0 ? $"BUSY {radio.Conflicts}" : $"{radio.Channel:000}   {(radio.Shared ? "PUBLIC" : "LOCAL")}";
		if ( c is CircuitNumpadInput n ) return $"{n.Pad}   {(n.IsOn ? "ON" : "OFF")}";
		if ( c is CircuitForcer force ) return force.LastForce.Length > 0 ? $"{force.LastForce.Length:0}" : "";
		if ( c is CircuitVectorThruster thruster ) return thruster.LastForce.Length > 0 ? $"{thruster.LastForce.Length:0}" : "";
		return null;
	}

	/// <summary>Map only registered bodies, independently of the local mount.</summary>
	public static string PathFor( string id, int district ) => CircuitDistrict.Path( PathFor( id ), district );

	public static string PathFor( string id )
	{
		if ( CircuitExtensions.Find( id ) is not null || CircuitLooks.Metadata( id ) is null ) return null;
		if ( id == "input.microphone" || id == "output.voice_speaker" || id == "gate.voice_command" ) return RemovedBody;
		if ( id.StartsWith( "gate." ) ) return Root + "gate.vmdl";
		if ( CircuitTvSize.Screen( id ) ) return Root + "monitor.vmdl";
		if ( id == "display.camera" ) return Root + "cctv.vmdl";
		if ( id == "input.numpad_output" ) return Root + "numpad.vmdl";
		if ( id == "chip" ) return Root + "chip.vmdl";
		return Root + id.Substring( id.IndexOf( '.' ) + 1 ) + ".vmdl";
	}

	/// <summary>Attachments use a single field asset name, never a caller-supplied path.</summary>
	public static bool Available( string slug )
	{
		if ( string.IsNullOrEmpty( slug ) || slug.Length > 64 ) return false;
		for ( int i = 0; i < slug.Length; i++ )
		{
			var c = slug[i];
			if ( c != '_' && (c < 'a' || c > 'z') && (c < '0' || c > '9') ) return false;
		}
		return CircuitLooks.Model( Root + slug + ".vmdl" ) is not null;
	}

	public static CircuitLookEntry Resolve( CircuitLookEntry metadata, int district = 0 )
	{
		if ( metadata is null || string.IsNullOrEmpty( metadata.Id ) ) return null;
		var id = metadata.Id;
		if ( !CircuitDistrict.Valid( district ) || CircuitExtensions.Find( id ) is not null ) return null;
		var key = district == 0 ? id : id + ":" + district;
		if ( resolved.TryGetValue( key, out var cached ) && cached.Model() is not null ) return cached;
		var path = CircuitDistrict.Path( PathFor( id ), district );
		var model = CircuitLooks.Model( path );
		if ( model is null ) return null;
		var b = model.Bounds.Size;
		if ( b.x <= 0 || b.y <= 0 || b.z <= 0 ) return null;
		// Conduits cross the mounting plane. The collider and aim grid follow the casting.
		var size = id == "input.keypad" ? new Vector3( 7, 1.81f, 10 ) :
			id == "input.button" ? new Vector3( 4.98f, 2.525f, 6.06f ) : new Vector3( b.y, b.x, b.z );
		return resolved[key] = new CircuitLookEntry
		{
			Id = id, ModelPath = path, Size = size, Tint = Color.White, Name = metadata.Name,
			NameSize = metadata.NameSize, Face = metadata.Face, FaceColor = metadata.FaceColor
		};
	}

	public static bool Uses( GameObject go, string slug ) =>
		go.IsValid() && CircuitDistrict.Matches( go.GetComponent<ModelRenderer>()?.Model, Root + slug + ".vmdl" );

	public static Transform Place( Transform surface, CircuitLookEntry look )
	{
		var pad = look.Id == "input.keypad";
		var pivot = pad ? 0.82f : look.Id == "input.button" ? 0.99f : look.Size.y * 0.5f - look.Model().Bounds.Center.x;
		return new Transform( surface.Position + surface.Rotation.Forward * pivot, surface.Rotation, 1f );
	}

	// The casting, not its rear conduit, defines the local box for both clearance and physics.
	public static Vector3 ColliderCenter( CircuitLookEntry look )
	{
		if ( look.Field && look.Id == "input.keypad" ) return new Vector3( 0.085f, 0, 0 );
		if ( look.Field && look.Id == "input.button" ) return new Vector3( 0.2725f, 0, 0 );
		return look.Model().Bounds.Center;
	}

	public static Vector3 ColliderSize( CircuitLookEntry look )
	{
		if ( look.Field && look.Id == "input.keypad" ) return new Vector3( 1.81f, 7f, 10f );
		if ( look.Field && look.Id == "input.button" ) return new Vector3( 2.525f, 4.98f, 6.06f );
		return look.Model().Bounds.Size;
	}

	public static void Fit( CircuitLookEntry look, ModelRenderer renderer, BoxCollider box )
	{
		if ( look is null || !look.Field ) return;
		if ( look.Id.StartsWith( "gate." ) ) renderer.MaterialGroup = look.Id.Replace( '.', '_' );
		if ( look.Id != "input.keypad" && look.Id != "input.button" ) return;
		box.Center = ColliderCenter( look );
		box.Scale = ColliderSize( look );
	}
}
