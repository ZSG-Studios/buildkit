// Exercise the stock helper used by CircuitSpawnTool.ForwardApply without equipping a tool.
[HiddenToolMode]
public sealed class CircuitMotionConfiguration : ToolMode
{
	public static void Configure( Component target, string settings ) => ApplyConfiguration( target, settings );
}

/// <summary>Original endpoints and delivered values for one real Motion Sensor connection.</summary>
public sealed class CircuitMotionLink
{
	public CircuitComponent Sink;
	public CircuitWire Wire;
	public Guid Reset;
	public CircuitPort From;
	public CircuitPort To;
	public CircuitValue Sample;
	public string Ends;
	public int Revision;
}

/// <summary>Both display and axis settings use the normal host edit path on the wired sensor.</summary>
public static class CircuitMotionLinksTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var caller = Connection.Local;
		var hooks = CircuitHost.Hooks();
		if ( caller is null || hooks.Link is null || hooks.Edit is null ) return "local host hooks required";
		try
		{
			var sensor = (CircuitGps)rig.Spawn( "sensor.gps", new Vector3( 128, 256, 384 ) );
			var root = sensor.GameObject;
			Ownable.Set( root, caller );
			var links = new List<CircuitMotionLink>();
			var names = new[] { "Position", "X", "Y", "Z", "Angle", "Pitch", "Yaw", "Roll", "Speed", "Velocity" };
			check.Equal( names.Length, sensor.Ports.Outputs.Count, "all Motion Sensor outputs" );
			foreach ( var name in names )
			{
				var vector = name == "Position" || name == "Velocity";
				var target = name == "Angle" ? "gate.angle_split" : vector ? "gate.vector_split" : "gate.add";
				var input = target == "gate.add" ? "A" : "In";
				var sink = rig.Spawn( target );
				Ownable.Set( sink.GameObject, caller );
				var result = hooks.Link( new CircuitLinkRequest { Caller = caller, Source = sensor,
					Output = name, Target = sink, Input = input } );
				if ( !result.Ok ) return "link " + name + " refused " + result.Reason;
				var wire = sink.WireInto( input );
				if ( wire is null ) return "missing " + name + " wire";
				links.Add( new CircuitMotionLink { Sink = sink, Wire = wire, Reset = wire.ResetId,
					From = sensor.Ports.FindOutput( name ), To = sink.Ports.FindInput( input ),
					Ends = sink.WireEnds, Revision = sink.WireRevision } );
			}

			var ends = sensor.WireEnds;
			var revision = sensor.WireRevision;
			var movement = new Vector3( 3, -4, 12 );
			sensor.WorldRotation = new Angles( 17, 58, 23 ).ToRotation();
			rig.Run( 1, 0.25f );
			sensor.WorldPosition += movement;
			rig.Run( 1, 0.25f );
			foreach ( var link in links ) link.Sample = link.From.Value;
			check.True( sensor.ReadoutMode == CircuitMotionFace.Position && !sensor.Relative, "initial settings" );
			Verify( check, sensor, links, true, "before edit" );
			Motion( check, sensor, movement * 4f, "world" );

			var place = new CircuitPlacer( false );
			place.Choose( "sensor.gps" );
			var draft = CircuitPartSettings.For( place ) as CircuitSpeedometerDraft;
			if ( draft is null ) return "missing Motion Sensor settings";
			var request = new CircuitEditRequest { Caller = caller, Target = sensor, Entry = place.Entry, Scale = 1f,
				Hooks = new CircuitPlaceHooks { Apply = ( part, data ) => CircuitMotionConfiguration.Configure( part, data ) } };
			draft.ReadoutMode = CircuitMotionFace.Rotation;
			request.Settings = place.Settings;
			var reason = hooks.Edit( request );
			if ( reason is not null ) return "display edit refused " + reason;
			check.True( sensor.ReadoutMode == CircuitMotionFace.Rotation && !sensor.Relative, "display only" );
			check.True( sensor.GameObject == root && root.GetComponent<CircuitGps>() == sensor &&
				sensor.WireRevision == revision && sensor.WireEnds == ends, "display retains original source and endpoints" );
			Verify( check, sensor, links, true, "display only" );

			draft.Relative = true;
			request.Settings = place.Settings;
			reason = hooks.Edit( request );
			if ( reason is not null ) return "axes edit refused " + reason;
			check.True( sensor.Relative && sensor.ReadoutMode == CircuitMotionFace.Rotation, "local axes retain display" );
			Verify( check, sensor, links, true, "axes before next sample" );

			// Velocity changes basis at the next measurement. Keep the same world displacement.
			sensor.WorldRotation = new Angles( -12, 107, 31 ).ToRotation();
			sensor.WorldPosition += movement;
			rig.Run( 1, 0.25f );
			Motion( check, sensor, sensor.WorldRotation.Inverse * (movement * 4f), "local" );
			Verify( check, sensor, links, false, "moving with local axes" );
			check.True( sensor.GameObject == root && root.GetComponent<CircuitGps>() == sensor &&
				sensor.WireRevision == revision && sensor.WireEnds == ends, "axes retain original source and endpoints" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	static void Verify( CircuitCheck check, CircuitGps sensor, List<CircuitMotionLink> links, bool unchanged, string stage )
	{
		foreach ( var link in links )
		{
			var output = link.From.Id;
			var input = link.To.Id;
			var sink = link.Sink;
			check.True( link.Wire.IsLive && link.Wire.Source == sensor && link.Wire.ResetId == link.Reset &&
				link.Wire.Output == output && link.Wire.Input == input && sink.Wires.Count == 1 &&
				sink.WireInto( input ) == link.Wire && sink.WireRevision == link.Revision && sink.WireEnds == link.Ends &&
				link.Ends == $"in:{input}={sensor.GameObject.Id}/{output}" &&
				sensor.WireEnds.Contains( $"out:{output}={sink.GameObject.Id}/{input}" ) &&
				sensor.Ports.FindOutput( output ) == link.From && sink.Ports.FindInput( input ) == link.To,
				stage + " same wire and ports " + output );
			check.True( link.From.Value.Same( link.To.Value ) && (!unchanged || link.Sample.Same( link.From.Value )),
				stage + " delivered " + output );
		}
	}

	static void Motion( CircuitCheck check, CircuitGps sensor, Vector3 velocity, string stage )
	{
		var position = sensor.WorldPosition;
		var angles = sensor.WorldRotation.Angles();
		check.Near( position, sensor.Output( "Position" ).Vector, 0.001f, stage + " position" );
		check.Near( position, new Vector3( (float)sensor.Output( "X" ).Number, (float)sensor.Output( "Y" ).Number,
			(float)sensor.Output( "Z" ).Number ), 0.001f, stage + " XYZ" );
		check.True( sensor.Output( "Angle" ).Angle == angles, stage + " world rotation" );
		check.Near( angles.pitch, (float)sensor.Output( "Pitch" ).Number, 0.001f, stage + " pitch" );
		check.Near( angles.yaw, (float)sensor.Output( "Yaw" ).Number, 0.001f, stage + " yaw" );
		check.Near( angles.roll, (float)sensor.Output( "Roll" ).Number, 0.001f, stage + " roll" );
		check.Near( velocity, sensor.Output( "Velocity" ).Vector, 0.001f, stage + " velocity" );
		check.Equal( 52.0, sensor.Output( "Speed" ).Number, stage + " speed" );
	}
}
