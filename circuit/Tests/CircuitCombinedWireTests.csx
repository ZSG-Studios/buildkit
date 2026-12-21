/// <summary>Drives combined inputs through the host wire mutations and delivery lane.</summary>
public static class CircuitCombinedWireTests
{
	public static string Run()
	{
		var caller = Connection.Local;
		if ( !Networking.IsHost || caller is null || Connection.All.Count() != 1 )
			return "Combined wire tests require a disposable solo host.";
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			CircuitLimits.Links().Clear();
			var first = (CircuitConstant)Part( rig, caller, "input.constant" );
			var second = (CircuitConstant)Part( rig, caller, "input.constant" );
			Value( first, -2 );
			Value( second, 5 );
			CheckCaps( check, rig, caller, first, second );
			for ( var mode = CircuitCombine.Sum; mode <= CircuitCombine.Max; mode++ )
			{
				var target = Part( rig, caller, "gate.add" );
				var group = 41000 + 10 * mode;
				var expected = mode == CircuitCombine.Sum ? 3 : mode == CircuitCombine.Min ? -2 : 5;
				var after = mode == CircuitCombine.Sum ? 16 : mode == CircuitCombine.Min ? 5 : 11;
				Value( first, -2 );
				check.True( Link( caller, first, target, 0, group ).Ok, "single wire before promotion " + mode );
				var add = Link( caller, second, target, mode, group + 1 );
				check.True( add.Ok && add.Object.IsValid(), "promote input into mode " + mode + ": " + add.Reason );
				if ( !add.Ok || !add.Object.IsValid() ) continue;
				Numeric( check, rig, target, 2, mode, expected, "initial aggregate" );
				Value( first, 11 );
				Numeric( check, rig, target, 2, mode, after, "update recomputes aggregate" );
				var tokens = CircuitSystem.State().UndoTokens;
				tokens.Undone( new UndoEvent { Client = caller, Objects = new List<GameObject> { add.Object } } );
				Numeric( check, rig, target, 1, 0, 11, "undo restores the original single mode and live value" );
				check.True( Wire( target, first ) is not null && Wire( target, second ) is null, "undo keeps only the original driver" );
			}

			CheckEdits( check, rig, caller, first, second );
			CheckOutputIdentity( check, rig, caller );
			CheckBoolean( check, rig, caller, CircuitCombine.Any );
			CheckBoolean( check, rig, caller, CircuitCombine.All );
		}
		finally
		{
			rig.Dispose();
			CircuitLimits.Links().Clear();
		}
		return check.Result();
	}

	/// <summary>Optional separate check with one actual guest who owns the fixture target.</summary>
	public static string OtherOwnerCap()
	{
		var caller = Connection.Local;
		var guest = Connection.All.FirstOrDefault( peer => !peer.IsHost );
		if ( !Networking.IsHost || caller is null || guest is null || Connection.All.Count() != 2 )
			return "The separate target-owner cap check requires a disposable host and one real guest.";

		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var policy = CircuitPolicy.Current();
		var savedPlayerCap = policy.MaxWiresPerPlayer;
		try
		{
			var first = Part( rig, caller, "input.constant" );
			var second = Part( rig, caller, "input.constant" );
			var target = Part( rig, guest, "gate.add" );
			if ( !OwnedLink( caller, first, target, CircuitCombine.Single, 41410 ).Ok )
				return "The host must be authorized to link the guest-owned target before testing its cap.";
			var ownerCount = CircuitLimits.Wires( guest );
			if ( target.Owner != guest || ownerCount <= CircuitLimits.Wires( caller ) )
				return "The guest target owner must be at a cap above the caller's current wire count.";
			policy.MaxWiresPerPlayer = ownerCount;
			CheckDeniedPromotion( check, caller, second, target, 41411, "circuit.refuse.wire_limit", "separate target-owner cap" );
		}
		finally
		{
			policy.MaxWiresPerPlayer = savedPlayerCap;
			rig.Dispose();
		}
		return check.Result();
	}

	static void CheckCaps( CircuitCheck check, CircuitTestRig rig, Connection caller, CircuitConstant first, CircuitConstant second )
	{
		var policy = CircuitPolicy.Current();
		var componentCap = policy.MaxWiresPerComponent;
		var playerCap = policy.MaxWiresPerPlayer;
		var linkRate = policy.LinksPerSecond;
		try
		{
			var target = Part( rig, caller, "gate.add" );
			var seed = OwnedLink( caller, first, target, CircuitCombine.Single, 41400 );
			check.True( seed.Ok && seed.Object.IsValid(), "initial single wire fits the normal caps: " + seed.Reason );
			if ( !seed.Ok || !seed.Object.IsValid() ) return;

			policy.MaxWiresPerComponent = 1;
			CheckDeniedPromotion( check, caller, second, target, 41401, "circuit.refuse.too_many_wires", "per-component cap" );
			policy.MaxWiresPerComponent = componentCap;
			policy.MaxWiresPerPlayer = CircuitLimits.Wires( caller );
			check.True( policy.MaxWiresPerPlayer > 0, "the first wire is charged to the caller" );
			var rate = CircuitLimits.Links().Count( caller.Id );
			CheckDeniedPromotion( check, caller, second, target, 41402, "circuit.refuse.wire_limit", "caller cap" );
			check.Equal( rate, CircuitLimits.Links().Count( caller.Id ), "caller cap refusal does not spend a rate slot" );
			policy.MaxWiresPerPlayer = playerCap;

			check.True( rate > 0, "the initial request leaves an observable rate charge" );
			if ( rate > 0 )
			{
				policy.LinksPerSecond = rate;
				CheckDeniedPromotion( check, caller, second, target, 41403, "circuit.refuse.too_fast", "link rate" );
				policy.LinksPerSecond = linkRate;
			}
			var retry = OwnedLink( caller, second, target, CircuitCombine.Sum, 41404 );
			check.True( retry.Ok && retry.Object.IsValid(), "the same promotion fits the restored normal limits: " + retry.Reason );
			if ( !retry.Ok || !retry.Object.IsValid() ) return;
			Numeric( check, rig, target, 2, CircuitCombine.Sum, 3, "promotion under normal limits" );
			CircuitSystem.State().UndoTokens.Undone( new UndoEvent { Client = caller,
				Objects = new List<GameObject> { retry.Object } } );
			Numeric( check, rig, target, 1, CircuitCombine.Single, -2, "undo restores the single wire after the limit controls" );
		}
		finally
		{
			policy.MaxWiresPerComponent = componentCap;
			policy.MaxWiresPerPlayer = playerCap;
			policy.LinksPerSecond = linkRate;
		}
	}

	static void CheckDeniedPromotion( CircuitCheck check, Connection caller, CircuitComponent second, CircuitComponent target,
		int group, string reason, string label )
	{
		var initial = target.WireInto( "A" );
		var snapshot = CircuitCableView.Snapshot( target );
		var current = target.Input( "A" )?.Number;
		var undoCount = CircuitSystem.State().UndoTokens.TrackedObjects;
		var result = OwnedLink( caller, second, target, CircuitCombine.Sum, group );
		check.True( !result.Ok && !result.Object.IsValid() && result.Reason == reason, label + " refuses promotion: " + result.Reason );
		check.True( initial is not null && initial.Combine == CircuitCombine.Single && target.Wires.Count == 1 &&
			target.WireInto( "A" ) == initial && CircuitCableView.Snapshot( target ) == snapshot &&
			(target.Input( "A" )?.Number ?? double.NaN) == (current ?? double.NaN) &&
			CircuitSystem.State().UndoTokens.TrackedObjects == undoCount, label + " leaves the single wire, signal, revision and undo state intact" );
	}

	static CircuitHostResult OwnedLink( Connection caller, CircuitComponent source, CircuitComponent target, int mode, int group ) =>
		CircuitLimits.Link( new CircuitLinkRequest { Caller = caller, Source = source, Output = "Out",
			Target = target, Input = "A", Combine = mode, Group = group } );

	static void CheckEdits( CircuitCheck check, CircuitTestRig rig, Connection caller, CircuitConstant first, CircuitConstant second )
	{
		var target = Part( rig, caller, "gate.add" );
		var spare = (CircuitConstant)Part( rig, caller, "input.constant" );
		Value( first, 11 );
		Value( second, 5 );
		if ( !Link( caller, first, target, 0, 41100 ).Ok || !Link( caller, second, target, 3, 41101 ).Ok )
		{
			check.True( false, "could not seed the two-driver edit fixture" );
			return;
		}
		var original = Wire( target, first );
		var sibling = Wire( target, second );
		var snapshot = CircuitCableView.Snapshot( target );
		var count = CircuitSystem.State().UndoTokens.TrackedObjects;
		check.True( !Link( caller, second, target, 3, 41102 ).Ok, "duplicate endpoint refused" );
		check.True( !Link( caller, spare, target, 4, 41103 ).Ok, "different aggregate mode refused" );
		check.True( !Link( caller, spare, target, 0, 41104 ).Ok, "ordinary link cannot replace all drivers" );
		check.True( !Link( caller, spare, target, 1, 41105, "B" ).Ok, "boolean mode refused on a numeric input" );
		var preview = new CircuitBatch { Source = spare };
		preview.Preview( target, true );
		check.True( !CircuitWiring.Batch( new CircuitLinkRequest { Caller = caller, Source = spare,
			Target = target, Inputs = new[] { "B", "A" }, Preview = preview.Ends, Group = 41106 } ).Ok,
			"a batch touching a combined input is refused in full" );
		check.True( CircuitWiring.Unlink( caller, target, "A" ) is not null, "ambiguous legacy unlink refused" );
		check.True( snapshot == CircuitCableView.Snapshot( target ) &&
			count == CircuitSystem.State().UndoTokens.TrackedObjects && Wire( target, first ) == original &&
			Wire( target, second ) == sibling && target.WireInto( "B" ) is null,
			"refusals leave revisions, exact wire identities, the vacant input and undo state unchanged" );

		if ( original is null || sibling is null ) return;
		var priorGuard = CircuitBuildGuard.Current();
		var denied = second.GameObject;
		var consulted = false;
		try
		{
			CircuitBuildGuard.Install( ( Connection actor, GameObject part, bool duplicate ) =>
			{
				if ( part != denied ) return true;
				consulted = true;
				return false;
			} );
			var removal = Edit( caller, target, first, original, 41107 );
			check.True( CircuitWiring.UnlinkExact( removal ) == "circuit.refuse.not_yours" && consulted,
				"removing one driver rechecks its retained sibling" );
			consulted = false;
			var move = Edit( caller, target, first, original, 41107 );
			move.Input = "B";
			check.True( CircuitWiring.Rewire( move ).Reason == "circuit.refuse.not_yours" && consulted,
				"moving one driver rechecks its former sibling" );
			check.True( snapshot == CircuitCableView.Snapshot( target ) && Wire( target, first ) == original &&
				Wire( target, second ) == sibling && target.WireInto( "B" ) is null &&
				count == CircuitSystem.State().UndoTokens.TrackedObjects, "denied edits preserve both wires and undo state" );
		}
		finally { CircuitBuildGuard.Install( priorGuard ); }

		var stale = Edit( caller, target, first, original, 41107 );
		var style = Edit( caller, target, first, original, 41108 );
		style.Path = new CircuitRoute { Paint = 6 };
		var result = CircuitWiring.Rewire( style );
		check.True( result.Ok && result.Object.IsValid(), "restyle the exact first driver: " + result.Reason );
		if ( result.Ok && result.Object.IsValid() )
		{
			check.True( Wire( target, first )?.Route?.Paint == 6 && Wire( target, second ) == sibling,
				"restyling touches only the selected wire" );
			Numeric( check, rig, target, 2, 3, 16, "restyle preserves aggregate" );
			check.True( CircuitWiring.UnlinkExact( stale ) is not null, "stale exact unlink reports refusal" );
			check.True( Wire( target, first )?.Route?.Paint == 6 && Wire( target, second ) == sibling,
				"stale exact unlink leaves both drivers intact" );
			CircuitSystem.State().UndoTokens.Undone( new UndoEvent { Client = caller,
				Objects = new List<GameObject> { result.Object } } );
			check.True( (Wire( target, first )?.Route?.Paint ?? 0) == 0 && Wire( target, second ) == sibling,
				"restyle undo restores only the selected wire" );
		}

		var toRemove = Wire( target, first );
		if ( toRemove is null ) return;
		Value( spare, 9 );
		var swap = Edit( caller, target, first, toRemove, 41110 );
		swap.Source = spare;
		var swapped = CircuitWiring.Rewire( swap );
		check.True( swapped.Ok && swapped.Object.IsValid(), "rewire substitutes one driver in the same combined input" );
		if ( swapped.Ok && swapped.Object.IsValid() )
		{
			Numeric( check, rig, target, 2, CircuitCombine.Sum, 14, "replacement source contributes its value" );
			check.True( Wire( target, first ) is null && Wire( target, spare ) is not null && Wire( target, second ) == sibling,
				"replacement source leaves the second driver in place" );
			CircuitSystem.State().UndoTokens.Undone( new UndoEvent { Client = caller,
				Objects = new List<GameObject> { swapped.Object } } );
			Numeric( check, rig, target, 2, CircuitCombine.Sum, 16, "rewire undo restores both live contributions" );
			check.True( Wire( target, spare ) is null && Wire( target, second ) == sibling, "rewire undo leaves the sibling untouched" );
		}

		toRemove = Wire( target, first );
		if ( toRemove is null ) return;
		check.Equal( null, CircuitWiring.UnlinkExact( Edit( caller, target, first, toRemove, 41109 ) ), "fresh exact unlink accepted" );
		rig.Run( 2, 0.02f );
		check.True( Wire( target, first ) is null && Wire( target, second ) == sibling, "exact unlink leaves the sibling driver" );
		check.Equal( 5.0, CircuitTestRig.Number( target ), "removal recomputes from the surviving driver" );
	}

	static void CheckOutputIdentity( CircuitCheck check, CircuitTestRig rig, Connection caller )
	{
		var splitter = Part( rig, caller, "gate.vector_split" );
		var combined = Part( rig, caller, "gate.add" );
		var branch = Part( rig, caller, "gate.add" );
		rig.Feed( splitter, "In", new Vector3( 3, 8, 0 ) );
		splitter.RunEvaluate();
		var x = CircuitWiring.Link( new CircuitLinkRequest { Caller = caller, Source = splitter, Output = "X",
			Target = combined, Input = "A", Group = 41300 } );
		var y = CircuitWiring.Link( new CircuitLinkRequest { Caller = caller, Source = splitter, Output = "Y",
			Target = combined, Input = "A", Combine = 3, Group = 41301 } );
		var fanout = CircuitWiring.Link( new CircuitLinkRequest { Caller = caller, Source = splitter, Output = "X",
			Target = branch, Input = "A", Group = 41302 } );
		check.True( x.Ok && y.Ok && fanout.Ok, "two outputs from the same source remain distinct and preserve output fanout" );
		if ( !x.Ok || !y.Ok || !fanout.Ok ) return;
		Numeric( check, rig, combined, 2, 3, 11, "one device supplies two distinct outputs" );
		check.Equal( 3.0, CircuitTestRig.Number( branch ), "same output drives another target" );
		var xWire = combined.Wires.FirstOrDefault( wire => wire.IsLive && wire.Input == "A" &&
			wire.Source == splitter && wire.Output == "X" );
		check.True( xWire is not null, "the X connection has its own record" );
		if ( xWire is null ) return;
		var remove = Edit( caller, combined, splitter, xWire, 41303 );
		check.Equal( null, CircuitWiring.UnlinkExact( remove ), "unlink only X from the combined input" );
		rig.Run( 2, 0.02f );
		check.True( combined.Wires.Count == 1 && combined.Wires[0].Output == "Y",
			"the other output of the same component survives exact unlink" );
		check.Equal( 8.0, CircuitTestRig.Number( combined ), "combined input keeps the Y value" );
		check.Equal( 3.0, CircuitTestRig.Number( branch ), "unrelated X fanout keeps its value" );
	}

	static void CheckBoolean( CircuitCheck check, CircuitTestRig rig, Connection caller, int mode )
	{
		var first = Part( rig, caller, "gate.not" );
		var second = Part( rig, caller, "gate.not" );
		var target = Part( rig, caller, "gate.not" );
		rig.Feed( first, "A", false );
		rig.Feed( second, "A", true );
		first.RunEvaluate();
		second.RunEvaluate();
		var group = 41200 + mode * 10;
		if ( !Link( caller, first, target, 0, group ).Ok || !Link( caller, second, target, mode, group + 1 ).Ok )
		{
			check.True( false, "could not seed the boolean mode " + mode );
			return;
		}
		rig.Run( 2, 0.02f );
		check.Equal( mode == CircuitCombine.All, CircuitTestRig.Bool( target ), "NOT of aggregate with one high driver " + mode );
		rig.Feed( second, "A", false );
		rig.Run( 2, 0.02f );
		check.True( !CircuitTestRig.Bool( target ), "NOT of aggregate with both high " + mode );
		rig.Feed( first, "A", true );
		rig.Feed( second, "A", true );
		rig.Run( 2, 0.02f );
		check.True( CircuitTestRig.Bool( target ), "NOT of aggregate with both low " + mode );
	}

	static CircuitComponent Part( CircuitTestRig rig, Connection caller, string id )
	{
		var part = rig.Spawn( id );
		Ownable.Set( part.GameObject, caller );
		return part;
	}

	static void Value( CircuitConstant part, float number )
	{
		part.Value = number;
		part.RunEvaluate();
	}

	static CircuitWire Wire( CircuitComponent target, CircuitComponent source ) =>
		target.Wires.FirstOrDefault( wire => wire.IsLive && wire.Input == "A" && wire.Source == source && wire.Output == "Out" );

	static CircuitHostResult Link( Connection caller, CircuitComponent source, CircuitComponent target, int mode, int group, string input = "A" ) =>
		CircuitWiring.Link( new CircuitLinkRequest { Caller = caller, Source = source, Output = "Out",
			Target = target, Input = input, Combine = mode, Group = group } );

	static CircuitRewireRequest Edit( Connection caller, CircuitComponent target, CircuitComponent source, CircuitWire wire, int group ) =>
		new CircuitRewireRequest { Caller = caller, OriginalTarget = target, OriginalInput = "A", OriginalSource = source,
			OriginalOutput = wire.Output, Snapshot = CircuitCableView.Snapshot( target ), Shape = CircuitWireTool.Shape( wire.Route ),
			OriginalPaint = wire.Route?.Paint ?? 0, Source = source, Output = wire.Output, Target = target, Input = "A", Group = group };

	static void Numeric( CircuitCheck check, CircuitTestRig rig, CircuitComponent target, int count, int mode, double expected, string label )
	{
		rig.Run( 2, 0.02f );
		var wires = target.Wires.Where( wire => wire.IsLive && wire.Input == "A" ).ToArray();
		check.True( wires.Length == count && wires.All( wire => wire.Combine == mode ), label + " exact count and mode " + mode );
		check.Equal( expected, CircuitTestRig.Number( target ), label + " delivered value" );
	}
}
