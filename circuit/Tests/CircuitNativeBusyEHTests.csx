/// <summary>Real native reset commits share one removal window; a busy target keeps its live graph.</summary>
public static class CircuitNativeBusyEHTests
{
	sealed class Fixture
	{
		public CircuitConstant Source;
		public CircuitConstant Named;
		public CircuitAddGate Gate;
		public ManualLink End;
		public GameObject Peer;
		public SignalConnection Signal;
		public CircuitWire NamedWire;
	}

	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var first = Make( check, rig, 7, 11 );
			var second = Make( check, rig, 13, 17 );
			rig.Run( 4, 0.02f );
			check.True( Intact( first, 7, 11 ) && Intact( second, 13, 17 ), "both distinct targets carry live native and Circuit signals" );
			if ( !Intact( first, 7, 11 ) || !Intact( second, 13, 17 ) ) return check.Result();

			var caller = Connection.Local;
			var initial = CircuitNativeReset.Signature( first.Gate );
			var expected = CircuitNativeReset.Signature( second.Gate );
			check.True( !string.IsNullOrEmpty( initial ) && !string.IsNullOrEmpty( expected ),
				"both real confirmations begin with valid signatures" );
			var lane = CircuitSystem.State().Removal;
			var window = lane.Windows;
			var queue = CircuitRemoval.Queue();
			var roots = queue.Destroyed;
			var objects = queue.ObjectsDestroyed;
			var taken = queue.Taken;
			var queued = queue.PendingCount;
			var items = lane.Items;
			var committed = CircuitNativeReset.Commit( first.Gate, caller, initial );
			check.Equal( null, committed, "first real commit in the normal window" );
			if ( committed is not null ) return check.Result();
			check.True( !first.End.IsValid() && first.Source.Out.Connections.Count == 0 &&
				!first.Gate.IsWired( "B" ) && lane.Windows == window && lane.Items == items + 1 &&
				queue.Destroyed == roots && queue.ObjectsDestroyed == objects,
				"first commit charges the current window without counting a queued root" );

			// Select the time-exhausted branch deterministically. No policy or clock override.
			// The real first commit already charged one item; use the accounting API only if time remains.
			check.True( lane.LimitMs > 0, "normal removal time budget is present" );
			if ( lane.Has() ) lane.ChargeMs( lane.LimitMs );
			check.True( !lane.Has() && lane.Windows == window, "same window already spent" );
			var spent = lane.Spent;
			var pending = lane.Pending;
			items = lane.Items;
			var revision = second.Gate.WireRevision;
			var ends = second.Gate.WireEnds;
			var refused = CircuitNativeReset.Commit( second.Gate, caller, expected );
			check.Equal( "circuit.refuse.too_fast", refused, "second real commit rejected in the same window" );
			check.True( Intact( second, 13, 17 ) && second.Gate.WireRevision == revision &&
				second.Gate.WireEnds == ends && CircuitNativeReset.Signature( second.Gate ) == expected,
				"busy leaves native carriers, signal, Circuit wire, endpoints, values and layout signature unchanged" );
			check.True( lane.Windows == window && lane.Items == items && lane.Spent == spent &&
				lane.Pending == pending && queue.Destroyed == roots && queue.ObjectsDestroyed == objects &&
				queue.Taken == taken && queue.PendingCount == queued && !queue.Draining,
				"refusal neither takes queue credit nor advances the budget" );
			if ( refused is null ) return check.Result();

			rig.Run( 1, 0.02f );
			check.Equal( window + 1, lane.Windows, "one real normal step opens the retry window" );
			check.True( lane.Has(), "normal step permits a new commit" );
			var fresh = CircuitNativeReset.Signature( second.Gate );
			check.Equal( expected, fresh, "fresh confirmation sees the same intact target" );
			check.Equal( null, CircuitNativeReset.Commit( second.Gate, caller, fresh ), "fresh normal-step commit succeeds" );
			check.True( !second.End.IsValid() && (!second.Peer.IsValid() || second.Peer.IsDestroyed) &&
				second.Source.Out.Connections.Count == 0 && second.Gate.WireInto( "B" ) is null &&
				queue.Destroyed == roots && queue.ObjectsDestroyed == objects,
				"retry retires the exact native pair and named wire without queued root accounting" );
			rig.Run( 1, 0.02f );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	static Fixture Make( CircuitCheck check, CircuitTestRig rig, int nativeValue, int namedValue )
	{
		var source = (CircuitConstant)rig.Spawn( "input.constant" );
		var named = (CircuitConstant)rig.Spawn( "input.constant" );
		var gate = (CircuitAddGate)rig.Spawn( "gate.add" );
		source.Value = nativeValue;
		named.Value = namedValue;
		var end = new GameObject( source.GameObject, true, "link" ).AddComponent<ManualLink>();
		var peer = new GameObject( gate.GameObject, true, "link" ).AddComponent<ManualLink>();
		end.Body = peer.GameObject;
		peer.Body = end.GameObject;
		foreach ( var link in new[] { end, peer } )
		{
			link.SignalSource = source;
			link.SignalOutputId = "Out";
			link.SignalTarget = gate;
			link.SignalInputId = "A";
		}
		var signal = new SignalConnection { Target = gate, Input = "A" };
		source.Out.Connections.Add( signal );
		source.Out.Emit( source, (float)nativeValue );
		check.Equal( null, rig.Wire( named, "Out", gate, "B" ), "named sibling admission" );
		return new Fixture
		{
			Source = source, Named = named, Gate = gate, End = end, Peer = peer.GameObject, Signal = signal,
			NamedWire = gate.WireInto( "B" )
		};
	}

	static bool Intact( Fixture fixture, int nativeValue, int namedValue )
	{
		if ( !fixture.End.IsValid() || !fixture.End.Active || !fixture.Peer.IsValid() || fixture.Peer.IsDestroyed ) return false;
		var peer = fixture.Peer.GetComponent<ManualLink>( true );
		return peer.IsValid() && peer.Active && peer.Body == fixture.End.GameObject &&
			fixture.Source.Out.Connections.Count == 1 && fixture.Source.Out.Connections[0] == fixture.Signal &&
			fixture.NamedWire is not null && fixture.NamedWire.IsLive && fixture.NamedWire.Source == fixture.Named &&
			fixture.Gate.WireInto( "B" ) == fixture.NamedWire && fixture.Gate.Input( "A" ).Number == nativeValue &&
			fixture.Gate.Input( "B" ).Number == namedValue && CircuitTestRig.Number( fixture.Gate ) == nativeValue + namedValue;
	}
}
