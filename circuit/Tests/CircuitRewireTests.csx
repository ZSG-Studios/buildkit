/// <summary>Host coverage for editing one live cable as a single undoable action.</summary>
public static class CircuitRewireTests
{
	static readonly Vector3 bendOffset = new( 1, 3, 5 );

	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var caller = Connection.Local;
		try
		{
			CircuitLimits.Links().Clear();
			var original = Source( rig, caller, 13, Vector3.Left * 40 );
			var replacement = Source( rig, caller, 29, Vector3.Right * 40 );
			var sibling = Source( rig, caller, 0, Vector3.Up * 40 );
			var oldTarget = Target( rig, caller, Vector3.Forward * 64 );
			var newTarget = Target( rig, caller, Vector3.Forward * 128 );
			var support = rig.Object( "circuit_test_rewire_anchor", Vector3.Forward * 24 );
			Ownable.Set( support, caller );

			var seed = new CircuitRoute { Paint = 2, Width = 0.4f, Visible = true };
			seed.Points.Add( new CircuitBend { Anchor = support, Offset = bendOffset } );
			var edited = new CircuitRoute { Paint = 6, Width = 0.8f, Visible = true };
			var index = CircuitSystem.State().UndoTokens;
			check.True( CircuitHost.Hooks().Rewire is not null, "the rewire host hook is registered" );
			if ( CircuitHost.Hooks().Rewire is null ) return check.Result();
			check.True( Link( caller, original, oldTarget, "A", 13001, seed ).Ok &&
				Link( caller, sibling, oldTarget, "B", 13002 ).Ok &&
				Link( caller, sibling, newTarget, "B", 13003 ).Ok, "seed original cable and both sibling inputs" );
			var edges = rig.Spawn( "gate.counter", Vector3.Forward * 192 );
			Ownable.Set( edges.GameObject, caller );
			check.True( CircuitWiring.Link( new CircuitLinkRequest { Caller = caller, Source = oldTarget,
				Output = "Out", Target = edges, Input = "Increment", Group = 13019 } ).Ok,
				"install a counter to catch a false-to-true output replay" );
			rig.Run( 1, 0 );
			check.Equal( 1.0, CircuitTestRig.Number( edges, "Count" ), "initial live signal makes exactly one edge" );
			var oldSibling = oldTarget.WireInto( "B" );
			var newSibling = newTarget.WireInto( "B" );
			var oldWire = oldTarget.WireInto( "A" );
			check.True( Carries( oldTarget, "A", original, 13 ) && Carries( oldTarget, "B", sibling, 0 ) &&
				Carries( newTarget, "B", sibling, 0 ) && SameShape( oldWire?.Route, seed ), "start with three live signals and an anchored route" );
			if ( oldWire is null || oldSibling is null || newSibling is null ) return check.Result();

			var request = Edit( caller, oldTarget, replacement, newTarget, "B", edited, 13004 );
			Refused( check, request, "circuit.refuse.stale_preview", "occupied destination" );
			request = Edit( caller, oldTarget, replacement, newTarget, "A", edited, 13005 );
			request.Caller = null;
			Refused( check, request, "circuit.refuse.unavailable", "absent caller" );
			request = Edit( caller, oldTarget, replacement, newTarget, "A", edited, 13006 );
			request.Snapshot += "/stale";
			Refused( check, request, "circuit.refuse.stale_preview", "stale original snapshot" );
			request = Edit( caller, oldTarget, replacement, newTarget, "A", edited, 13007 );
			request.TargetSnapshot += "/stale";
			Refused( check, request, "circuit.refuse.stale_preview", "stale destination snapshot" );
			request = Edit( caller, oldTarget, replacement, newTarget, "A", edited, 13008 );
			request.Shape += "/stale";
			Refused( check, request, "circuit.refuse.stale_preview", "stale route shape with current endpoints" );
			Refused( check, Edit( caller, oldTarget, original, oldTarget, "A", seed, 13009 ), "circuit.refuse.stale_preview", "unchanged cable" );

			var plain = new CircuitRoute { Paint = 4 };
			check.True( Link( caller, sibling, newTarget, "A", 13015, plain ).Ok &&
				newTarget.WireInto( "A" )?.Route?.Paint == 4 &&
				CircuitWireTool.Shape( newTarget.WireInto( "A" )?.Route ) == "", "painted plain wire has an empty shape" );
			request = Edit( caller, newTarget, sibling, newTarget, "A", edited, 13016 );
			request.OriginalPaint = 5;
			Refused( check, request, "circuit.refuse.stale_preview", "stale paint with matching empty shape and revision" );
			check.Equal( null, CircuitWiring.Unlink( caller, newTarget, "A" ), "retire plain paint control" );
			rig.Run( 1, 0 );

			var staleAfterRestyle = Edit( caller, oldTarget, replacement, newTarget, "A", edited, 13020 );
			var style = Apply( check, Edit( caller, oldTarget, original, oldTarget, "A", edited, 13010 ), "restyle cable" );
			rig.Run( 1, 0 );
			check.True( Carries( oldTarget, "A", original, 13 ) && SameShape( oldTarget.WireInto( "A" )?.Route, edited ),
				"style-only edit publishes paint and width while retaining the signal" );
			Refused( check, staleAfterRestyle, "circuit.refuse.stale_preview", "receipt from before a real style edit" );
			Undo( index, caller, style );
			rig.Run( 1, 0 );
			check.True( Carries( oldTarget, "A", original, 13 ) && SameShape( oldTarget.WireInto( "A" )?.Route, seed ),
				"style-only undo restores original anchored route and signal" );

			var sourceSwap = Apply( check, Edit( caller, oldTarget, replacement, oldTarget, "A", edited, 13011 ), "replace source" );
			rig.Run( 1, 0 );
			check.True( Carries( oldTarget, "A", replacement, 29 ) && SameShape( oldTarget.WireInto( "A" )?.Route, edited ),
				"same-input source swap delivers the replacement signal" );
			Undo( index, caller, sourceSwap );
			rig.Run( 1, 0 );
			check.True( Carries( oldTarget, "A", original, 13 ) && SameShape( oldTarget.WireInto( "A" )?.Route, seed ),
				"source swap undo restores original source and style" );
			var makePlain = Apply( check, Edit( caller, oldTarget, original, oldTarget, "A", plain, 13021 ), "convert last custom route to plain" );
			var view = oldTarget.GameObject.GetComponent<CircuitCableView>( true );
			check.True( (!view.IsValid() || view.Paths.Count == 0) &&
				(oldTarget.WirePaints ?? "").Contains( original.GameObject.Id.ToString( "N" ) + ":4" ) &&
				Carries( oldTarget, "A", original, 13 ), "plain wire keeps its paint and signal and drops the view path" );
			Undo( index, caller, makePlain );
			rig.Run( 1, 0 );
			view = oldTarget.GameObject.GetComponent<CircuitCableView>( true );
			check.True( view.IsValid() && view.Paths.Count == 1 && view.Paths[0] == oldTarget.WireInto( "A" ) &&
				SameShape( oldTarget.WireInto( "A" )?.Route, seed ), "undo restores the saved custom path on the live wire" );
			check.Equal( 1.0, CircuitTestRig.Number( edges, "Count" ), "style and same-input source swaps and undos emit no false replay" );
			sibling.Value = 7;
			sibling.RunEvaluate();
			rig.Run( 1, 0 );

			var move = Apply( check, Edit( caller, oldTarget, replacement, newTarget, "A", edited, 13012 ), "move to vacant target" );
			rig.Run( 1, 0 );
			check.True( Empty( oldTarget ) && Carries( newTarget, "A", replacement, 29 ) &&
				SameShape( newTarget.WireInto( "A" )?.Route, edited ), "move retires old input and delivers to new input" );
			Undo( index, caller, move );
			rig.Run( 1, 0 );
			check.True( Empty( newTarget ) && Carries( oldTarget, "A", original, 13 ) &&
				SameShape( oldTarget.WireInto( "A" )?.Route, seed ), "one undo restores both sides of the move" );
			var oldAfterUndo = State( oldTarget );
			var newAfterUndo = State( newTarget );
			check.Equal( 0, Undo( index, caller, move ), "duplicate undo is inert" );
			check.True( State( oldTarget ) == oldAfterUndo && State( newTarget ) == newAfterUndo, "duplicate undo preserves both revisions" );

			move = Apply( check, Edit( caller, oldTarget, replacement, newTarget, "A", edited, 13013 ), "move again" );
			check.True( Link( caller, sibling, oldTarget, "A", 13014 ).Ok, "another edit occupies the old input" );
			rig.Run( 1, 0 );
			var reused = oldTarget.WireInto( "A" );
			var moved = newTarget.WireInto( "A" );
			var blockedOld = State( oldTarget );
			var blockedNew = State( newTarget );
			check.Equal( 0, Undo( index, caller, move ), "unsafe paired undo does not commit a partial change" );
			check.True( oldTarget.WireInto( "A" ) == reused && newTarget.WireInto( "A" ) == moved &&
				State( oldTarget ) == blockedOld && State( newTarget ) == blockedNew &&
				Carries( oldTarget, "A", sibling, 7 ) && Carries( newTarget, "A", replacement, 29 ),
				"occupied old input and moved wire both survive refused undo" );

			check.Equal( null, CircuitWiring.Unlink( caller, oldTarget, "A" ), "vacate old input for the independent later-edit guard" );
			var back = Apply( check, Edit( caller, newTarget, original, oldTarget, "A", edited, 13022 ), "move in the reverse direction" );
			rig.Run( 1, 0 );
			check.True( Empty( newTarget ) && Carries( oldTarget, "A", original, 13 ), "reverse move starts with one live cable" );
			var later = Apply( check, Edit( caller, oldTarget, original, oldTarget, "A", plain, 13023 ), "make a later style edit on the moved cable" );
			check.True( later.IsValid() && SameShape( oldTarget.WireInto( "A" )?.Route, plain ), "later style is live" );
			blockedOld = State( oldTarget );
			blockedNew = State( newTarget );
			check.Equal( 0, Undo( index, caller, back ), "superseded moved cable prevents paired undo" );
			check.True( State( oldTarget ) == blockedOld && State( newTarget ) == blockedNew &&
				Empty( newTarget ) && Carries( oldTarget, "A", original, 13 ) &&
				SameShape( oldTarget.WireInto( "A" )?.Route, plain ), "later style and vacant source-side input survive refused undo" );

			var olderMove = Apply( check, Edit( caller, oldTarget, replacement, newTarget, "A", edited, 13024 ), "move for same-style replay control" );
			var applied = newTarget.WireInto( "A" );
			var intermediate = Apply( check, Edit( caller, newTarget, replacement, newTarget, "A", plain, 13025 ), "commit a different style" );
			var returnStyle = Apply( check, Edit( caller, newTarget, replacement, newTarget, "A", edited, 13026 ), "commit the prior-looking style again" );
			rig.Run( 1, 0 );
			check.True( intermediate.IsValid() && returnStyle.IsValid() && newTarget.WireInto( "A" ) == applied &&
				Empty( oldTarget ) && Carries( newTarget, "A", replacement, 29 ) && SameShape( applied?.Route, edited ),
				"two fresh commits leave the original wire object and an equal-looking style" );
			blockedOld = State( oldTarget );
			blockedNew = State( newTarget );
			check.Equal( 0, Undo( index, caller, olderMove ), "equal-looking later commits do not revive an older move token" );
			check.True( State( oldTarget ) == blockedOld && State( newTarget ) == blockedNew &&
				newTarget.WireInto( "A" ) == applied && Empty( oldTarget ) && Carries( newTarget, "A", replacement, 29 ),
				"equal-looking later style remains on the moved wire" );
			check.True( oldTarget.WireInto( "B" ) == oldSibling && newTarget.WireInto( "B" ) == newSibling &&
				Carries( oldTarget, "B", sibling, 7 ) && Carries( newTarget, "B", sibling, 7 ),
				"all edits and undos preserve both sibling wires and signals" );
		}
		finally
		{
			CircuitLimits.Links().Clear();
			rig.Dispose();
		}
		return check.Result();
	}

	/// <summary>Run independently on an empty disposable private host with one real guest.</summary>
	public static string GuestDenied()
	{
		var host = Connection.Local;
		var scene = Game.ActiveScene;
		var check = new CircuitCheck();
		var guest = Connection.All.FirstOrDefault( x => !x.IsHost );
		if ( !Networking.IsHost || host is null || guest is null || Connection.All.Count() != 2 ||
			!scene.IsValid() || scene.Name != "testing_scene" || scene.GetAllComponents<CircuitComponent>().Any() ||
			CircuitSystem.State().UndoTokens.TrackedObjects != 0 )
			return "Requires an empty disposable host and one guest.";

		var rig = new CircuitTestRig();
		try
		{
			var original = Source( rig, host, 23, Vector3.Left * 40 );
			var replacement = Source( rig, guest, 29, Vector3.Right * 40 );
			var oldTarget = Target( rig, guest, Vector3.Forward * 64 );
			var newTarget = Target( rig, guest, Vector3.Forward * 128 );
			check.True( !OwnableExtensions.HasAccess( original.GameObject, guest ) &&
				OwnableExtensions.HasAccess( replacement.GameObject, guest ) &&
				OwnableExtensions.HasAccess( oldTarget.GameObject, guest ) &&
				OwnableExtensions.HasAccess( newTarget.GameObject, guest ), "only the existing source denies the real guest" );
			check.True( Link( host, original, oldTarget, "A", 13017 ).Ok, "host installs the fixture cable" );
			rig.Run( 1, 0 );
			if ( !Carries( oldTarget, "A", original, 23 ) )
			{
				check.True( false, "protected source drives the existing cable before the request" );
				return check.Result();
			}
			Refused( check, Edit( guest, oldTarget, replacement, newTarget, "A", new CircuitRoute { Paint = 3 }, 13018 ),
				"circuit.refuse.not_yours", "guest cannot replace or move a protected existing source" );
		}
		finally
		{
			rig.Dispose();
		}
		return check.Result();
	}

	static CircuitConstant Source( CircuitTestRig rig, Connection caller, float value, Vector3 position )
	{
		var part = (CircuitConstant)rig.Spawn( "input.constant", position );
		Ownable.Set( part.GameObject, caller );
		part.Value = value;
		part.RunEvaluate();
		return part;
	}

	static CircuitComponent Target( CircuitTestRig rig, Connection caller, Vector3 position )
	{
		var part = rig.Spawn( "gate.add", position );
		Ownable.Set( part.GameObject, caller );
		return part;
	}

	static CircuitHostResult Link( Connection caller, CircuitComponent source, CircuitComponent target, string input, int group, CircuitRoute path = null ) =>
		CircuitWiring.Link( new CircuitLinkRequest { Caller = caller, Source = source, Output = "Out", Target = target,
			Input = input, Group = group, WirePaint = path?.Paint ?? 0, Path = path } );

	static CircuitRewireRequest Edit( Connection caller, CircuitComponent original, CircuitComponent source,
		CircuitComponent target, string input, CircuitRoute path, int group ) =>
		new CircuitRewireRequest { Caller = caller, OriginalTarget = original, OriginalInput = "A",
			Snapshot = CircuitCableView.Snapshot( original ), Shape = CircuitWireTool.Shape( original.WireInto( "A" )?.Route ),
			OriginalPaint = original.WireInto( "A" )?.Route?.Paint ?? 0,
			Source = source, Output = "Out", Target = target, Input = input,
			TargetSnapshot = target == original ? null : CircuitCableView.Snapshot( target ), Path = path, Group = group };

	static bool SameShape( CircuitRoute actual, CircuitRoute expected ) =>
		actual is not null && actual.Paint == expected.Paint && actual.Visible == expected.Visible &&
		actual.Width == expected.Width && CircuitWireTool.Shape( actual ) == CircuitWireTool.Shape( expected );

	static bool Carries( CircuitComponent target, string input, CircuitComponent source, double value )
	{
		var wire = target.WireInto( input );
		return wire is not null && wire.IsLive && wire.Source == source && wire.Output == "Out" &&
			(target.Input( input )?.Number ?? double.NaN) == value;
	}

	static bool Empty( CircuitComponent target ) =>
		target.WireInto( "A" ) is null && (target.Input( "A" )?.Number ?? double.NaN) == 0;

	static string State( CircuitComponent part ) =>
		$"{CircuitCableView.Snapshot( part )}/{part.WireSources}/{part.WirePaints}/{part.Input( "A" )?.Number}/{part.Input( "B" )?.Number}";

	static void Refused( CircuitCheck check, CircuitRewireRequest request, string expected, string label )
	{
		var index = CircuitSystem.State().UndoTokens;
		var tracked = index.TrackedObjects;
		var original = request.OriginalTarget;
		var target = request.Target;
		var originalState = State( original );
		var targetState = State( target );
		var oldWire = original.WireInto( request.OriginalInput );
		var otherWire = target.WireInto( request.Input );
		var oldShape = CircuitWireTool.Shape( oldWire?.Route );
		var newShape = CircuitWireTool.Shape( otherWire?.Route );
		var result = CircuitHost.Hooks().Rewire( request );
		check.True( !result.Ok && !result.Object.IsValid() && !string.IsNullOrEmpty( result.Reason ), label + " refused" );
		if ( expected is not null ) check.Equal( expected, result.Reason, label + " reason" );
		var owner = request.Caller ?? Connection.Local;
		check.True( tracked == index.TrackedObjects && index.TokenFor( owner.Id, request.Group ) is null,
			label + " makes no token" );
		check.True( State( original ) == originalState && State( target ) == targetState &&
			original.WireInto( request.OriginalInput ) == oldWire && target.WireInto( request.Input ) == otherWire &&
			CircuitWireTool.Shape( oldWire?.Route ) == oldShape && CircuitWireTool.Shape( otherWire?.Route ) == newShape,
			label + " leaves both endpoints, style, signals and revisions intact" );
	}

	static GameObject Apply( CircuitCheck check, CircuitRewireRequest request, string label )
	{
		var index = CircuitSystem.State().UndoTokens;
		var tracked = index.TrackedObjects;
		var result = CircuitHost.Hooks().Rewire( request );
		check.True( result.Ok && result.New && result.Object.IsValid() && index.TrackedObjects == tracked + 1 &&
			index.TokenFor( request.Caller.Id, request.Group )?.GameObject == result.Object,
			label + " produces exactly one owned undo token: " + result.Reason );
		return result.Object;
	}

	static int Undo( CircuitWireUndo index, Connection caller, GameObject token )
	{
		if ( !token.IsValid() ) return 0;
		return index.Undone( new UndoEvent { Client = caller, Objects = new List<GameObject> { token } } );
	}
}
