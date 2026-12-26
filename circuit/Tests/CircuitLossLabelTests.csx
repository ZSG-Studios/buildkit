/// <summary>Test the loss receipt formatter without creating panels, devices or network state.</summary>
public static class CircuitLossLabelTests
{
	const string Button = "12345678-1111-4000-8000-000000000001";
	const string Gate = "87654321-2222-4000-8000-000000000002";
	const string Twin = "12345678-1111-4000-8000-00000000000a";

	public static string Run()
	{
		var check = new CircuitCheck();
		CheckFamilies( check );
		var native = $"* Button [{Button}].Pressed → gate.and [{Gate}].B";
		var loop = $"gate.and [{Gate}].Out → gate.and [{Gate}].A";
		var plain = $"input.button [{Button}].Out → gate.and [{Gate}].B";
		check.Equal( 0, CircuitLossLabels.Format( null ).Count, "no receipt has no labels" );
		check.Equal( 0, CircuitLossLabels.Format( "" ).Count, "zero losses have no labels" );
		var id = Guid.NewGuid();
		foreach ( var kind in new[] { "SpotLight", "Thruster", "Wheel" } )
			check.True( CircuitLossLabels.Format( $"* gate.not [{Guid.NewGuid()}].Out → {kind} [{id}].Reverse" )[0].Contains( "→ " + (kind == "SpotLight" ? "Light" : kind) + ".Reverse\n" ), "Sandbox part has a short name: " + kind );
		var simple = CircuitLossLabels.Format( native + "\n" + loop + "\n" + plain );
		check.Equal( 3, simple.Count, "one label per connection in receipt order" );
		if ( simple.Count == 3 )
		{
			check.Equal( "* Button.Pressed → AND.B\n12345678 → 87654321", simple[0], "native marker, readable names and endpoint order" );
			check.Equal( "AND.Out → AND.A\n87654321 → 87654321", simple[1], "self-loop repeats the same short identity" );
			check.Equal( "Button.Out → AND.B\n12345678 → 87654321", simple[2], "ordinary wire keeps both port names without native marker" );
		}

		var light = $"* gate.and [{Gate}].Out → PointLight [12345678-abcd-4000-8000-000000000003].On";
		var nearby = CircuitLossLabels.Format( native + "\n" + light );
		check.Equal( "* Button.Pressed → AND.B\n123456781111 → 87654321", nearby.FirstOrDefault(),
			"expand just the conflicting prefix on an earlier row" );
		check.Equal( "* AND.Out → Light.On\n87654321 → 12345678abcd", nearby.LastOrDefault(),
			"distinguish stock endpoints across directions at twelve digits" );

		// These two identities differ only in their last digit. The collision appears
		// on the opposite end of a later row, after the first label would be emitted.
		var reverse = $"gate.and [{Gate}].Out → input.button [{Twin}].Enable_2";
		var crossed = $"input.button [{Twin}].Out → input.button [{Button}].Enable_2";
		var labels = CircuitLossLabels.Format( plain + "\n" + reverse + "\n" + crossed );
		check.Equal( 3, labels.Count, "a collision never merges rows" );
		if ( labels.Count == 3 )
		{
			var first = Button.Replace( "-", "" );
			var second = Twin.Replace( "-", "" );
			check.Equal( $"Button.Out → AND.B\n{first} → 87654321", labels[0], "first collision expands through last digit" );
			check.Equal( $"AND.Out → Button.Enable_2\n87654321 → {second}", labels[1], "target direction and exact port suffix" );
			check.Equal( $"Button.Out → Button.Enable_2\n{second} → {first}", labels[2], "reuse expanded IDs without swapping ends" );
		}
		check.Equal( simple.FirstOrDefault(), CircuitLossLabels.Format( native ).FirstOrDefault(),
			"previous receipt collisions cannot lengthen a later receipt" );

		foreach ( var bad in new[] { "not a connection", $"Button [bad].Out → gate.and [{Gate}].A",
			$"gate.and [{Gate}].Out → missing target" } )
		{
			var mixed = CircuitLossLabels.Format( bad + "\n" + native );
			check.Equal( 2, mixed.Count, "malformed row preserves receipt length" );
			check.Equal( bad, mixed.FirstOrDefault(), "malformed row remains verbatim" );
			check.Equal( simple.FirstOrDefault(), mixed.LastOrDefault(), "following valid row still formats" );
		}
		return check.Result();
	}

	// Independent expected captions, including the catalogue IDs for alternate modes.
	// Exercise both ends without deriving the expected name from the formatter or menu.
	static void CheckFamilies( CircuitCheck check )
	{
		Family( check, "Button", "input.button" );
		Family( check, "Keypad", "input.keypad" );
		Family( check, "Numpad", "input.numpad input.numpad_output" );
		Family( check, "Seat Controller", "input.pod" );
		Family( check, "Constant", "input.constant" );
		Family( check, "Camera", "display.camera" );
		Family( check, "Screen", "display.text_screen display.console_screen display.digital_screen display.monitor display.gauge display.graph display.progress" );
		Family( check, "Light", "display.lamp display.indicator" );
		Family( check, "Speaker", "display.sound_emitter" );
		Family( check, "Motion Sensor", "sensor.gps sensor.gyroscope sensor.speedometer" );
		Family( check, "Range Sensor", "sensor.ranger" );
		Family( check, "Target Finder", "sensor.target_finder" );
		Family( check, "Force Beam", "physics.forcer" );
		Family( check, "Vector Thruster", "physics.vector_thruster" );
		Family( check, "Hoverball", "physics.hoverball" );
		Family( check, "Hydraulic Controller", "physics.hydraulic" );
		Family( check, "Adjustable Weight", "physics.weight" );
		Family( check, "Weld Latch", "physics.latch" );
		Family( check, "Servo", "physics.servo" );
		Family( check, "Magnet", "physics.magnet" );
		Family( check, "Radio", "comms.radio" );
		Family( check, "Data Connector", "comms.plug comms.socket" );
	}

	static void Family( CircuitCheck check, string name, string ids )
	{
		foreach ( var id in ids.Split( ' ' ) )
		{
			var outgoing = $"{id} [{Button}].Out → gate.and [{Gate}].B";
			var incoming = $"gate.and [{Gate}].Out → {id} [{Button}].On";
			var labels = CircuitLossLabels.Format( outgoing + "\n" + incoming );
			check.Equal( 2, labels.Count, id + " retains both connection rows" );
			check.Equal( $"{name}.Out → AND.B\n12345678 → 87654321", labels.FirstOrDefault(), id + " source caption" );
			check.Equal( $"AND.Out → {name}.On\n87654321 → 12345678", labels.LastOrDefault(), id + " destination caption" );
		}
	}
}
