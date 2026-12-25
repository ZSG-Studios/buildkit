/// <summary>Stands in for a protection addon: answers Sandbox's tool question for the object it sits on.</summary>
public sealed class CircuitTestRefuser : Component, IToolgunEvent
{
	public bool Refuse { get; set; } = true;
	public Connection Asked { get; set; }

	public void OnToolgunSelect( IToolgunEvent.SelectEvent e )
	{
		Asked = e.User;
		if ( Refuse ) e.Cancelled = true;
	}
}

/// <summary>
/// A change to a device asks Sandbox's tool question for every device it names, on the host and wherever the player
/// aims. A refusal leaves everything as it was. Using a device stays open.
/// </summary>
public static class CircuitToolSelectTests
{
	const string Denied = "circuit.refuse.not_yours";

	public static string Run()
	{
		var caller = Connection.Local;
		if ( !Networking.IsHost || caller is null ) return "Requires the local playing host";
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var limits = CircuitPolicy.Current().Components;
		var reach = limits.MaxPressDistance;
		try
		{
			CircuitLimits.Links().Clear();
			CircuitChipUploads.Compiles().Clear();
			var source = Part( rig, caller, "input.constant" );
			var other = Part( rig, caller, "input.constant" );
			var target = Part( rig, caller, "gate.add" );
			// The question goes to the root, so a device inside a protected build is covered too.
			var build = rig.Object( "circuit_test_build" );
			Ownable.Set( build, caller );
			target.GameObject.SetParent( build );
			var guard = build.AddComponent<CircuitTestRefuser>();
			var sourceGuard = source.GameObject.AddComponent<CircuitTestRefuser>();
			sourceGuard.Refuse = false;

			check.Equal( Denied, Link( caller, source, target, "A" ).Reason, "wire into a protected device" );
			check.True( guard.Asked == caller, "the listener is told who asks" );
			guard.Refuse = false;
			sourceGuard.Refuse = true;
			check.Equal( Denied, Link( caller, source, target, "A" ).Reason, "wire out of a protected device" );
			check.Equal( Denied, Batch( caller, source, target ).Reason, "several wires at once, protected source" );
			sourceGuard.Refuse = false;
			guard.Refuse = true;
			check.Equal( Denied, Batch( caller, source, target ).Reason, "several wires at once, protected target" );
			check.Equal( 0, target.Wires.Count, "refused wires leave nothing behind" );

			guard.Refuse = false;
			var linked = Link( caller, source, target, "A" );
			check.True( linked.Ok, "a listener that allows changes nothing: " + linked.Reason );
			if ( !linked.Ok ) return check.Result();
			var wire = target.WireInto( "A" );
			foreach ( var part in new[] { guard, sourceGuard } )
			{
				var end = part == guard ? "target" : "source";
				var added = Link( caller, source, target, "B", part == guard ? 42010 : 42011 );
				check.True( added.Ok, "a second wire to undo: " + added.Reason );
				var second = target.WireInto( "B" );
				part.Refuse = true;
				check.Equal( Denied, CircuitWiring.Unlink( caller, target, "A" ), "unlink, protected " + end );
				check.Equal( Denied, CircuitLimits.Unwire( caller, source, "Out" ), "clear an output, protected " + end );
				var edit = Edit( caller, target, source, wire );
				check.Equal( Denied, CircuitWiring.UnlinkExact( edit ), "remove one wire, protected " + end );
				edit.Source = other;
				check.Equal( Denied, CircuitWiring.Rewire( edit ).Reason, "move a wire, protected " + end );
				CircuitSystem.State().UndoTokens.Undone( new UndoEvent { Client = caller, Objects = new List<GameObject> { added.Object } } );
				check.True( second is not null && target.WireInto( "A" ) == wire && target.WireInto( "B" ) == second && target.Wires.Count == 2,
					"both wires stay, also after an undo, protected " + end );
				part.Refuse = false;
				check.Equal( null, CircuitWiring.Unlink( caller, target, "B" ), "unlink once " + end + " allows" );
			}

			guard.Refuse = true;
			var applied = 0;
			check.Equal( Denied, CircuitHost.Hooks().Edit( new CircuitEditRequest { Caller = caller, Target = target, Entry = target.CatalogId,
				Scale = 1f, Hooks = new CircuitPlaceHooks { Apply = ( part, data ) => { applied++; } } } ), "settings of a protected device" );
			check.Equal( 0, applied, "no setting was applied" );
			check.True( !CircuitHost.Hooks().CanBuild( caller, target.GameObject ), "names and unused inputs of a protected device" );
			guard.Refuse = false;
			check.True( CircuitHost.Hooks().CanBuild( caller, target.GameObject ), "open again once the listener allows" );

			var chip = Part( rig, caller, "chip" ) as CircuitChipComponent;
			chip.GameObject.AddComponent<CircuitTestRefuser>();
			check.Equal( Denied, CircuitChipUploads.Reset( new CircuitChipRequest { Caller = caller, Target = chip } ).Reason, "a protected chip" );

			var button = Part( rig, caller, "input.button" ) as CircuitButton;
			var buttonGuard = button.GameObject.AddComponent<CircuitTestRefuser>();
			// Reach and sight are not the point here.
			limits.MaxPressDistance = 0;
			button.PressFrom( caller, true );
			check.True( button.IsOn && buttonGuard.Asked is null, "pressing a protected button works and asks nothing" );
			button.PressFrom( caller, false );

			check.Equal( null, CircuitWiring.Unlink( caller, target, "A" ), "unlink works again" );
		}
		finally
		{
			limits.MaxPressDistance = reach;
			rig.Dispose();
			CircuitLimits.Links().Clear();
			CircuitChipUploads.Compiles().Clear();
		}
		return check.Result();
	}

	static CircuitComponent Part( CircuitTestRig rig, Connection caller, string id )
	{
		var part = rig.Spawn( id );
		Ownable.Set( part.GameObject, caller );
		return part;
	}

	static CircuitHostResult Link( Connection caller, CircuitComponent source, CircuitComponent target, string input, int group = 42000 ) =>
		CircuitWiring.Link( new CircuitLinkRequest { Caller = caller, Source = source, Output = "Out", Target = target, Input = input, Group = group } );

	static CircuitHostResult Batch( Connection caller, CircuitComponent source, CircuitComponent target )
	{
		var preview = new CircuitBatch { Source = source };
		preview.Preview( target, true );
		return CircuitWiring.Batch( new CircuitLinkRequest { Caller = caller, Source = source, Target = target,
			Inputs = new[] { "A", "B" }, Preview = preview.Ends, Group = 42001 } );
	}

	static CircuitRewireRequest Edit( Connection caller, CircuitComponent target, CircuitComponent source, CircuitWire wire ) =>
		new CircuitRewireRequest { Caller = caller, OriginalTarget = target, OriginalInput = "A", OriginalSource = source,
			OriginalOutput = wire.Output, Snapshot = CircuitCableView.Snapshot( target ), Shape = CircuitWireTool.Shape( wire.Route ),
			OriginalPaint = wire.Route?.Paint ?? 0, Source = source, Output = wire.Output, Target = target, Input = "A", Group = 42002 };
}
