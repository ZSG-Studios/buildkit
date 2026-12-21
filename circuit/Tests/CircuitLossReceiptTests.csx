/// <summary>Client preview state only. A first click cannot authorize a destructive edit.</summary>
public static class CircuitLossReceiptTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var place = new CircuitPlacer( true );
		try
		{
			var source = rig.Spawn( "input.button" );
			var gate = rig.Spawn( "gate.and" );
			var other = rig.Spawn( "gate.and" );
			var sink = rig.Spawn( "gate.not" );
			check.Equal( null, rig.Wire( source, "Out", gate, "A" ), "incoming" );
			check.Equal( null, rig.Wire( gate, "Out", sink, "A" ), "outgoing" );
			CircuitSystem.Step( 0.02f );
			var input = gate.WireInto( "A" );
			var output = sink.WireInto( "A" );
			var rows = $"input.button [{source.GameObject.Id}].Out → gate.and [{gate.GameObject.Id}].A\n" +
				$"gate.and [{gate.GameObject.Id}].Out → gate.not [{sink.GameObject.Id}].A";
			place.Choose( "gate.or" );
			place.Editing = true;
			var p = place.Preview;
			check.True( p.Update( gate, place.Entry, null, 1 ) && p.Matches( gate, "gate.or", null, 1 ), "current target" );
			check.True( !p.Matches( other, "gate.or", null, 1 ) && !p.Matches( gate, "gate.and", null, 1 ) &&
				!p.Matches( gate, "gate.or", "{}", 1 ) && !p.Matches( gate, "gate.or", null, 2 ), "exact proposal only" );
			check.Equal( "−?  ·  gate.and → gate.or", p.Summary, "no guessed count" );

			var cancelled = p.Press();
			check.True( cancelled != Guid.Empty && !p.Waiting && p.LossRows is null, "first click cannot confirm" );
			place.Editing = false;
			check.True( !p.Receive( cancelled, rows ) && !p.Waiting && !p.HasTarget && p.LossRows is null, "late after reload" );
			place.Editing = true;
			p.Update( gate, "gate.or", null, 1 );
			var changedEntry = p.Press();
			place.Choose( "gate.and" );
			place.Choose( "gate.or" );
			check.True( !p.HasTarget && !p.Receive( changedEntry, rows ) && !p.Waiting, "switching entries clears outstanding request" );
			p.Update( gate, "gate.or", null, 1 );
			var swapped = p.Press();
			p.Update( other, "gate.or", null, 1 );
			check.True( !p.Receive( swapped, rows ) && !p.Waiting && p.LossRows is null, "same function, different target" );
			p.Update( gate, "gate.or", null, 1 );
			check.True( !p.Receive( swapped, rows ), "switching back cannot revive the request" );

			var early = p.Press();
			var latest = p.Press();
			check.True( early != Guid.Empty && latest != Guid.Empty && early != latest && !p.Waiting, "rapid clicks remain requests" );
			check.True( !p.Receive( early, rows ) && !p.Receive( Guid.Empty, rows ) && !p.Waiting, "old and empty nonces fail" );
			check.True( p.Receive( latest, rows ) && p.Waiting && p.LossRows == rows, "exact receipt arms" );
			check.Equal( "−2  ·  gate.and → gate.or", p.Summary, "count from receipt" );
			check.True( !p.Receive( latest, "" ) && p.LossRows == rows && p.Waiting, "duplicate cannot replace rows" );
			check.True( p.Update( gate, "gate.or", null, 1 ) && p.Waiting, "identical frame preserves receipt" );
			check.True( p.Press() == latest && !p.Waiting && p.LossRows is null, "one confirmation consumes the nonce" );
			check.True( !p.Receive( latest, rows ) && !p.Waiting, "consumed nonce cannot rearm" );

			var stale = p.Press();
			gate.WireRevision++;
			check.True( !p.Receive( stale, rows ) && !p.Waiting, "revision change invalidates request despite same listing" );
			p.Update( gate, "gate.or", null, 1 );
			var armed = p.Press();
			check.True( p.Receive( armed, rows ), "rearm with current revision" );
			gate.WireRevision++;
			check.True( !p.Waiting && p.LossRows is null && p.Press() != armed, "stale receipt cannot confirm before refresh" );

			p.Update( other, "gate.or", null, 1 );
			var missing = p.Press();
			check.True( !p.Receive( missing, null ) && !p.Waiting && p.LossRows is null, "missing rows fail closed" );
			check.True( !p.Receive( missing, "" ), "invalid payload consumes its request" );
			var empty = p.Press();
			check.True( p.Receive( empty, "" ) && p.Waiting && p.LossRows == "" && p.Summary.Contains( "−0" ), "zero losses are explicit" );
			p.Update( other, "gate.or", "{}", 1 );
			check.True( !p.Waiting && p.LossRows is null && !p.Receive( empty, "" ), "settings change discards receipt" );

			// Use the clock overloads exclusively during this sequence.
			var now = Math.Floor( Time.NowDouble );
			var slow = p.Press( now );
			check.True( p.Receive( slow, "", now + 5.75 ) && p.WaitingAt( now + 5.99 ), "late valid reply" );
			check.True( !p.WaitingAt( now + 6 ) && !p.WaitingAt( now + 6.01 ), "expiry measured from request" );
			var retry = p.Press( now + 6.01 );
			check.True( retry != Guid.Empty && retry != slow && !p.Receive( retry, "", now + 12.02 ), "expired click starts a new request that also expires" );

			p.Update( gate, "gate.and", null, 1 );
			check.True( !p.Removes && p.Press() == Guid.Empty && !p.Waiting && p.LossRows is null, "unchanged function needs no receipt" );
			var magnet = rig.Spawn( "physics.magnet" );
			check.True( p.Update( magnet, "physics.magnet", "{\"Strength\":10}", 1 ) && !p.Removes &&
				p.Press() == Guid.Empty && !p.Waiting, "ordinary settings remain single-click" );
			check.True( p.Update( magnet, "physics.magnet", "{\"Multiple\":true}", 1 ) && p.Removes &&
				p.Press() != Guid.Empty && !p.Waiting, "mode change still needs a receipt" );
			check.True( input is not null && output is not null && gate.WireInto( "A" ) == input &&
				sink.WireInto( "A" ) == output && input.IsLive && output.IsLive, "preview leaves both wire objects intact" );
			return check.Result();
		}
		finally
		{
			place.Editing = false;
			rig.Dispose();
		}
	}
}
