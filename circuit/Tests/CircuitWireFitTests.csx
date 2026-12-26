/// <summary>What the Wire tool says before a connection: exact first, converted with a note, refused with what fits.</summary>
public static class CircuitWireFitTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		CircuitPort Out( CircuitType type ) => new( "Out", type, false, false );
		CircuitPort In( string id, CircuitType type ) => new( id, type, true, false );

		var all = new[] { CircuitType.Number, CircuitType.Bool, CircuitType.String, CircuitType.Vector, CircuitType.Angle, CircuitType.Entity, CircuitType.Array, CircuitType.Table };
		foreach ( var from in all )
			foreach ( var to in all )
			{
				var kind = CircuitWireFit.Kind( Out( from ), In( "A", to ) );
				var note = CircuitWireFit.Note( Out( from ), In( "A", to ) );
				var expected = CircuitTypes.Exact( from, to ) ? CircuitWireFitKind.Exact
					: CircuitTypes.Compatible( from, to ) ? CircuitWireFitKind.Converted : CircuitWireFitKind.Refused;
				check.Equal( expected, kind, $"{from} into {to}" );
				check.Equal( kind == CircuitWireFitKind.Exact, note is null, $"{from} into {to} has a note unless exact" );
				if ( kind == CircuitWireFitKind.Refused ) check.Equal( CircuitTypes.Refusal( from, to ), note, $"{from} into {to} says what fits" );
			}

		check.Equal( "circuit.wire.note.found", CircuitWireFit.Note( Out( CircuitType.Entity ), In( "On", CircuitType.Bool ) ), "a found player turns it on" );

		var number = Out( CircuitType.Number );
		number.Value = CircuitValue.Of( 3.0 );
		var rig = new CircuitTestRig();
		try
		{
			var constant = (CircuitConstant)rig.Spawn( "input.constant" );
			var add = rig.Spawn( "gate.add", Vector3.Left * 40f );
			// A preview is always between real parts, so it can ask what is secret.
			var text = CircuitWireFit.Preview( constant, number, add, In( "Text", CircuitType.String ) );
			check.Equal( number.Value.ToString(), text[0], "what the output holds" );
			check.Equal( number.Value.To( CircuitType.String ).ToString(), text[1], "what the wire would deliver" );
			check.Equal( "", CircuitWireFit.Preview( constant, number, add, In( "Who", CircuitType.Entity ) )[1], "nothing for a refused input" );
			var rows = CircuitWireFit.Rows( constant.Ports.FindOutput( "Out" ), add );
			check.Equal( add.Ports.Inputs.Count, rows.Count, "every input is listed" );
			check.True( rows.Zip( rows.Skip( 1 ), ( a, b ) => a.Kind <= b.Kind ).All( ordered => ordered ), "exact, then converted, then refused" );
			var from = CircuitWireFit.Rows( add.Ports.FindInput( "A" ), constant );
			check.True( from.Count == 2 && from[0].Input == "Out" && from[0].Kind == CircuitWireFitKind.Exact &&
				from[1].Input == "Text" && from[1].Kind == CircuitWireFitKind.Converted, "both outputs while an input is picked, the number first" );

			constant.Secret = true;
			var secret = CircuitWireFit.Preview( constant, constant.Ports.FindOutput( "Out" ), add, add.Ports.FindInput( "A" ) );
			check.True( secret[0] == CircuitSecrets.Stars && secret[1] == CircuitSecrets.Stars, "a secret shows stars" );

			// Sandbox's own parts, by its own links.
			var lamp = rig.Object( "lamp", Vector3.Forward * 80f );
			var light = lamp.AddComponent<PointLightEntity>();
			check.True( CircuitSandboxWire.Find( lamp ) == light, "a Sandbox light is found" );
			check.True( CircuitSandboxWire.Find( constant.GameObject ) is null, "a Circuit part is not a Sandbox part" );
			check.Equal( "circuit.refuse.secret", CircuitSandboxWire.Connect( constant, "Out", light, "Toggle", out _ ), "no secret into a lamp" );
			constant.Secret = false;
			check.True( CircuitSandboxWire.Connect( constant, "Out", light, "Toggle", out var link ) is null, "a number wires to a light" );
			var pair = link.IsValid() ? link.GetComponent<ManualLink>() : null;
			check.True( pair is not null && pair.SignalTarget == light && pair.Body.IsValid(), "through a ManualLink pair" );
			check.Equal( "circuit.refuse.duplicate_wire", CircuitSandboxWire.Connect( constant, "Out", light, "Toggle", out _ ), "only once" );
			check.Equal( "circuit.refuse.unavailable", CircuitSandboxWire.Connect( constant, "Out", light, "Nope", out _ ), "an unknown input is refused" );
			var stock = rig.Object( "button", Vector3.Right * 80f );
			var button = stock.AddComponent<ButtonEntity>();
			check.True( CircuitSandboxWire.ConnectButton( button, add, "A", out var cable ) is null && cable.IsValid(), "a Sandbox button wires to an input" );
			var receiver = add.GameObject.GetComponents<CircuitWireReceiver>().FirstOrDefault();
			check.True( receiver is not null && receiver.Port == "A", "through a receiver on the part" );
			if ( receiver is not null ) receiver.In = true;
			check.Equal( 1.0, add.Ports.FindInput( "A" ).Value.Number, "a press arrives as 1" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}
}
