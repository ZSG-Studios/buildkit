/// <summary>Stock Sandbox output into a numbered Chip slot. Emit and check in
/// one host call because ButtonEntity republishes IsPressed every fixed tick.</summary>
public static class CircuitNativeButtonTests
{
	static ManualLink Connect( ButtonEntity button, Component target, string input )
	{
		var a = new GameObject( button.GameObject, false, "link" );
		var b = new GameObject( target.GameObject, false, "link" );
		var left = a.AddComponent<ManualLink>();
		var right = b.AddComponent<ManualLink>();
		left.Body = b;
		right.Body = a;
		foreach ( var link in new[] { left, right } )
		{
			link.SignalSource = button;
			link.SignalOutputId = "Pressed";
			link.SignalTarget = target;
			link.SignalInputId = input;
		}
		b.NetworkSpawn( true, null );
		a.NetworkSpawn( true, null );
		button.Pressed.Connections.Add( new SignalConnection { Target = target, Input = input } );
		return left;
	}

	public static string Run()
	{
		var caller = Connection.Local;
		if ( !Networking.IsHost || caller is null || !caller.IsHost || Connection.All.Count() != 1 )
			return "requires disposable solo host";
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		try
		{
			var root = rig.Circuit.Object( "circuit_test_native_button", new Vector3( 1024, 2048, 6200 ) );
			Ownable.Set( root, caller );
			var button = root.AddComponent<ButtonEntity>();
			var chip = rig.Chip( "@inputs A B\n@outputs Out\nOut = A", root.WorldPosition + Vector3.Up * 48f );
			var other = rig.Circuit.Spawn( "gate.not", root.WorldPosition + Vector3.Up * 96f );
			Ownable.Set( other.GameObject, caller );
			root.NetworkSpawn( true, null );
			chip.GameObject.NetworkSpawn( true, null );
			other.GameObject.NetworkSpawn( true, null );
			var selected = Connect( button, chip, "In1" );
			var partner = selected.Body;
			var keep = Connect( button, other, "A" );
			var rows = button.Pressed.Connections;
			// Exercise a skipped removal window explicitly instead of inheriting the last host frame.
			CircuitSystem.Step( 0.02f, true );
			var lane = CircuitSystem.State().Removal;
			var skipped = lane.Windows;
			check.True( lane.Skipped && !lane.Has(), "catch-up blocks pair retirement" );
			button.Pressed.Emit( button, true );
			check.True( chip.In1 == 1 && chip.In2 == 0 && other.Input( "A" ).IsOn, "Pressed reaches slot one and sibling" );
			var old = chip.PortSpec;
			var review = new CircuitChipRequest { Target = chip, Caller = caller,
				Bundle = new CircuitChipBundle { Source = "@inputs B A\n@outputs Out\nOut = A" }.Pack() };
			CircuitChipUploads.Compiles().Clear();
			var preview = CircuitChipUploads.Upload( review );
			check.Equal( "circuit.refuse.chip_layout", preview.Reason, "stock input requires confirmation" );
			check.True( chip.PortSpec == old && selected.Active && keep.Active && rows.Count == 2 && chip.In1 == 1,
				"preview leaves held signal and both links intact" );
			if ( string.IsNullOrEmpty( review.NativeReview ) ) return check.Result() + " missing native preview";
			check.True( CircuitNativeReset.Commit( chip, null, review.NativeReview ) is not null &&
				rows.Count == 2 && selected.Active && keep.Active, "anonymous reset cannot remove a stock output" );
			var busy = CircuitChipUploads.Upload( review );
			check.Equal( "circuit.refuse.too_fast", busy.Reason, "confirmed reorder waits for removal capacity" );
			check.True( lane.Windows == skipped && chip.PortSpec == old && selected.Active && selected.Body == partner &&
				partner.IsValid() && keep.Active && rows.Count == 2 && chip.In1 == 1 && other.Input( "A" ).IsOn &&
				CircuitNativeReset.Signature( chip ) == review.NativeReview, "busy window preserves held links and the exact review" );

			// Advance Circuit alone. A real frame would let ButtonEntity republish its physical state.
			rig.Run( 1 );
			check.True( lane.Windows == skipped + 1 && !lane.Skipped && lane.Has(), "ordinary step opens a healthy removal window" );
			var result = CircuitChipUploads.Upload( review );
			check.Equal( null, result.Reason, "confirmed stock input reorder" );
			check.True( chip.PortSpec != old && chip.Ports.Inputs[0].Id == "B" && chip.Ports.Inputs[1].Id == "A",
				"input order changed" );
			check.True( !selected.IsValid() && (!partner.IsValid() || partner.IsDestroyed) &&
				keep.Active && keep.Body.IsValid() && !keep.Body.IsDestroyed, "only selected reciprocal pair retires" );
			check.True( rows.Count == 1 && rows[0].Target == other && rows[0].Input == "A" &&
				other.Input( "A" ).IsOn && chip.In1 == 0 && chip.In2 == 0, "only sibling remains held" );
			button.Pressed.Emit( button, false );
			check.True( !other.Input( "A" ).IsOn, "stock low still delivered" );
			button.Pressed.Emit( button, true );
			check.True( other.Input( "A" ).IsOn && chip.In1 == 0 && chip.In2 == 0, "stock high cannot leak into reordered slots" );
			chip.In1 = 4;
			check.True( chip.Input( "B" ).Number == 4 && chip.Input( "A" ).Number == 0, "reassigned slot remains usable" );
		}
		finally
		{
			CircuitChipUploads.Compiles().Clear();
			rig.Dispose();
		}
		return check.Result();
	}
}
