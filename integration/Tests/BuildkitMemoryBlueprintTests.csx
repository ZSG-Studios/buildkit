/// <summary>A high Store samples settled Data once on paste, regardless of which root was copied first.</summary>
public static class BuildkitMemoryBlueprintTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( -3 );
		try
		{
			var clock = (CircuitButton)rig.Circuit( "input.button", Vector3.Zero, "bl_clock" );
			var data = (CircuitConstant)rig.Circuit( "input.constant", Vector3.Left * 96f, "bl_data" );
			var reset = (CircuitConstant)rig.Circuit( "input.constant", Vector3.Right * 96f, "bl_reset" );
			var latch = (CircuitLatchGate)rig.Circuit( "gate.latch", Vector3.Forward * 96f, "bl_latch" );
			var count = (CircuitCounterGate)rig.Circuit( "gate.counter", Vector3.Forward * 96f + Vector3.Left * 96f, "bl_count" );
			var flip = (CircuitToggleGate)rig.Circuit( "gate.toggle", Vector3.Forward * 96f + Vector3.Right * 96f, "bl_flip" );
			clock.Toggle = true;
			count.Step = 3;
			data.Value = 17;
			Settle();
			check.Equal( null, rig.Wire( data, "Out", latch, "Data" ), "wire Data" );
			check.Equal( null, rig.Wire( clock, "Out", latch, "Store" ), "wire Store" );
			check.Equal( null, rig.Wire( clock, "Out", count, "Increment" ), "wire Increment" );
			check.Equal( null, rig.Wire( clock, "Out", flip, "In" ), "wire In" );
			foreach ( var gate in new CircuitComponent[] { latch, count, flip } )
				check.Equal( null, rig.Wire( reset, "Out", gate, "Reset" ), "wire Reset " + gate.CatalogId );
			if ( check.Result() != "" ) return check.Result();
			Settle();
			Press( clock );
			Memory( check, latch, count, flip, 17, 3, true, "original first edge" );
			Press( clock );
			Press( clock );
			data.Value = 43;
			Settle();
			Memory( check, latch, count, flip, 17, 6, false, "original second edge, changed Data" );
			check.True( clock.IsOn && latch.Store && count.Increment && flip.In && latch.Data == 43, "original held high" );
			if ( check.Result() != "" ) return check.Result();
			var seeds = new List<GameObject> { clock.GameObject, data.GameObject, reset.GameObject,
				latch.GameObject, count.GameObject, flip.GameObject };
			var saved = latch.Output( "Out" ).Number;
			var total = count.Output( "Count" ).Number;
			var on = flip.Output( "Out" ).IsOn;
			Log.Info( $"memoryBL original held Data={latch.Data} Latch={saved} Counter={total} Toggle={on}" );
			foreach ( var fromButton in new[] { true, false } )
			{
				var label = fromButton ? "button" : "latch";
				Inspect( check, rig, seeds, fromButton ? clock.GameObject : latch.GameObject, label, fromButton ? 480f : 960f );
				Settle();
				check.True( seeds.All( x => x.IsValid() && !x.IsDestroyed ), label + " kept all original roots" );
				if ( !seeds.All( x => x.IsValid() && !x.IsDestroyed ) ) break;
				check.True( clock.IsOn && data.Value == 43 && reset.Value == 0 && latch.Store && count.Increment && flip.In &&
					Wiring( clock, data, reset, latch, count, flip ), label + " independent original wiring" );
				Memory( check, latch, count, flip, 17, 6, false, label + " original after copy edits and undo" );
			}
		}
		finally { rig.Clean(); }
		Initial( check, true );
		Initial( check, false );
		return check.Result();
	}

	// A dedicated counter receives only Latch.Out. Never wire it to Reset: a
	// transient high during activation must still be visible after Reset settles.
	static void Initial( BuildkitCheck check, bool heldReset )
	{
		var label = heldReset ? "initial Reset" : "initial zero";
		var rig = new BuildkitRig( -2 );
		try
		{
			var witness = (CircuitCounterGate)rig.Circuit( "gate.counter", Vector3.Zero, "bm_witness" );
			var original = (CircuitLatchGate)rig.Circuit( "gate.latch", Vector3.Forward * 96f, "bm_latch" );
			var value = (CircuitConstant)rig.Circuit( "input.constant", Vector3.Left * 96f, "bm_data" );
			var trigger = (CircuitButton)rig.Circuit( "input.button", Vector3.Right * 96f, "bm_store" );
			var clear = (CircuitConstant)rig.Circuit( "input.constant", Vector3.Forward * -96f, "bm_reset" );
			trigger.Toggle = true;
			value.Value = heldReset ? 43 : 0;
			clear.Value = heldReset ? 1 : 0;
			Settle();
			check.Equal( null, rig.Wire( original, "Out", witness, "Increment" ), label + " monitor" );
			check.Equal( null, rig.Wire( value, "Out", original, "Data" ), label + " Data" );
			check.Equal( null, rig.Wire( trigger, "Out", original, "Store" ), label + " Store" );
			check.Equal( null, rig.Wire( clear, "Out", original, "Reset" ), label + " Reset" );
			Settle();
			Press( trigger );
			check.True( original.Store && original.Reset == heldReset && original.Data == value.Value &&
				original.Output( "Out" ).Number == 0 && witness.Output( "Count" ).Number == 0, label + " source silent" );

			// Copy from the listener so it attaches before the latch and can catch an early edge.
			var text = rig.Copy( witness.GameObject );
			var complete = !string.IsNullOrEmpty( text ) && rig.LastReason is null && rig.LastCount == 5;
			check.True( complete, label + " connected copy " + rig.LastCount + " " + rig.LastReason );
			if ( !complete ) return;
			var roots = rig.Paste( Vector3.Up * 480f );
			rig.Track( roots );
			var counter = BuildkitRig.CircuitOn( roots, "bm_witness" ) as CircuitCounterGate;
			var latch = BuildkitRig.CircuitOn( roots, "bm_latch" ) as CircuitLatchGate;
			var data = BuildkitRig.CircuitOn( roots, "bm_data" ) as CircuitConstant;
			var clock = BuildkitRig.CircuitOn( roots, "bm_store" ) as CircuitButton;
			var reset = BuildkitRig.CircuitOn( roots, "bm_reset" ) as CircuitConstant;
			var valid = roots.Count == 5 && counter.IsValid() && latch.IsValid() && data.IsValid() && clock.IsValid() &&
				reset.IsValid() && counter != witness && latch != original && data != value && clock != trigger && reset != clear &&
				counter.WireInto( "Increment" )?.Source == latch && counter.WireInto( "Reset" ) is null &&
				latch.WireInto( "Data" )?.Source == data && latch.WireInto( "Store" )?.Source == clock &&
				latch.WireInto( "Reset" )?.Source == reset;
			check.True( valid, label + " remapped paste " + rig.LastReason );
			if ( !valid ) return;
			var order = string.Join( ",", roots.Select( x => x.Name ) );
			var firstCount = counter.Output( "Count" ).Number;
			Log.Info( $"memoryBM {label} order={order} initial downstream={firstCount}" );
			check.True( roots.IndexOf( counter.GameObject ) < roots.IndexOf( latch.GameObject ), label + " listener first" );
			if ( heldReset )
				check.True( roots.IndexOf( data.GameObject ) < roots.IndexOf( clock.GameObject ) &&
					roots.IndexOf( clock.GameObject ) < roots.IndexOf( reset.GameObject ), label + " Data then Store then Reset" );
			check.Equal( 0.0, firstCount, label + " no startup pulse" );
			Settle();
			check.True( latch.Store && latch.Reset == heldReset && latch.Data == value.Value && clock.Toggle && clock.IsOn,
				label + " initial levels" );
			check.Equal( 0.0, latch.Output( "Out" ).Number, label + " initial latch" );
			check.Equal( 0.0, counter.Output( "Count" ).Number, label + " no transient pulse" );

			data.Value = 89;
			Settle();
			check.True( latch.Store && latch.Data == 89 && latch.Reset == heldReset, label + " changed Data while held" );
			check.Equal( 0.0, latch.Output( "Out" ).Number, label + " no deferred sample" );
			if ( heldReset )
			{
				reset.Value = 0;
				Settle();
				check.True( !latch.Reset && latch.Store && latch.Output( "Out" ).Number == 0, label + " release no replay" );
			}
			check.Equal( 0.0, counter.Output( "Count" ).Number, label + " no downstream edge while held" );
			Press( clock );
			check.True( !latch.Store && !counter.Increment, label + " rearmed low" );
			Press( clock );
			check.Equal( 89.0, latch.Output( "Out" ).Number, label + " fresh capture" );
			check.Equal( 1.0, counter.Output( "Count" ).Number, label + " exactly one downstream edge" );
			check.True( original.Store && original.Reset == heldReset && original.Data == (heldReset ? 43 : 0) &&
				original.Output( "Out" ).Number == 0 && witness.Output( "Count" ).Number == 0, label + " original unchanged" );
		}
		finally { rig.Clean(); }
	}

	static void Settle()
	{
		CircuitSystem.Step( 0 );
		CircuitSystem.Step( 0 );
	}

	static void Press( CircuitButton button )
	{
		button.Push( true );
		button.Push( false );
		Settle();
	}

	static bool Wiring( CircuitButton clock, CircuitConstant data, CircuitConstant reset,
		CircuitLatchGate latch, CircuitCounterGate count, CircuitToggleGate flip )
	{
		return latch.WireInto( "Data" )?.Source == data && latch.WireInto( "Store" )?.Source == clock &&
			count.WireInto( "Increment" )?.Source == clock && flip.WireInto( "In" )?.Source == clock &&
			latch.WireInto( "Reset" )?.Source == reset && count.WireInto( "Reset" )?.Source == reset &&
			flip.WireInto( "Reset" )?.Source == reset;
	}

	static void Memory( BuildkitCheck check, CircuitLatchGate latch, CircuitCounterGate count, CircuitToggleGate flip,
		double stored, double total, bool on, string label )
	{
		check.Equal( stored, latch.Output( "Out" ).Number, label + " Latch" );
		check.Equal( total, count.Output( "Count" ).Number, label + " Counter" );
		check.Equal( on, flip.Output( "Out" ).IsOn, label + " Toggle" );
	}

	static void Inspect( BuildkitCheck check, BuildkitRig rig, List<GameObject> seeds, GameObject anchor, string label, float height )
	{
		var session = BlueprintCallers.For( rig.Caller );
		var old = session.Clip;
		var text = rig.Copy( anchor );
		var fresh = !string.IsNullOrEmpty( text ) && rig.LastReason is null && rig.LastCount == 6 &&
			session.CopyJob is null && session.Clip != old && session.Clip?.Data?.Text == text;
		check.True( fresh, label + " six-root connected copy " + rig.LastCount + " " + rig.LastReason );
		if ( !fresh ) return;
		GameObject token = null;
		var result = BlueprintHost.Hooks().Paste( new BlueprintPasteRequest
		{
			Caller = rig.Caller, Player = rig.Player, Point = rig.Base + Vector3.Up * height,
			Frozen = true, KeepConstraints = true,
			OnUndo = ( GameObject go ) => { token = go; return true; }
		} );
		var job = session.Job;
		check.True( !result.Refused && job != null, label + " paste " + result.Reason );
		if ( result.Refused || job is null ) return;
		job.RunToEnd();
		var roots = job.Roots.ToList();
		rig.Track( roots );
		if ( token.IsValid() ) rig.Track( new[] { token } );
		var bundle = token.IsValid() ? BlueprintUndoBundle.Find( token ) : null;
		var scoped = job.IsDone && !job.IsCancelled && job.Spawned == 6 && roots.Count == 6 &&
			roots.Distinct().Count() == 6 && roots.All( x => x.IsValid() && !seeds.Contains( x ) ) &&
			bundle.IsValid() && bundle == job.Bundle && bundle.OwnerId == rig.Caller.Id && bundle.Holder == token &&
			!bundle.IsRemoved && bundle.Members.Count == 6 && roots.All( x => bundle.Members.Contains( x ) );
		check.True( scoped, label + " six distinct roots in owned bundle " + job.Refusal );
		if ( !scoped ) return;
		Settle();
		var clock = BuildkitRig.CircuitOn( roots, "bl_clock" ) as CircuitButton;
		var data = BuildkitRig.CircuitOn( roots, "bl_data" ) as CircuitConstant;
		var reset = BuildkitRig.CircuitOn( roots, "bl_reset" ) as CircuitConstant;
		var latch = BuildkitRig.CircuitOn( roots, "bl_latch" ) as CircuitLatchGate;
		var count = BuildkitRig.CircuitOn( roots, "bl_count" ) as CircuitCounterGate;
		var flip = BuildkitRig.CircuitOn( roots, "bl_flip" ) as CircuitToggleGate;
		var valid = clock.IsValid() && data.IsValid() && reset.IsValid() && latch.IsValid() && count.IsValid() && flip.IsValid() &&
			Wiring( clock, data, reset, latch, count, flip );
		check.True( valid, label + " remapped all seven inputs" );
		if ( valid )
		{
			var stored = latch.Output( "Out" ).Number;
			var total = count.Output( "Count" ).Number;
			var on = flip.Output( "Out" ).IsOn;
			var order = string.Join( ",", roots.Select( x => x.Name ) );
			Log.Info( $"memoryBL copy anchor={label} order={order} held={clock.IsOn} Data={latch.Data} Latch={stored} Counter={total} Toggle={on}" );
			check.True( clock.Toggle && clock.IsOn && latch.Store && count.Increment && flip.In && latch.Data == 43 &&
				count.Step == 3 && reset.Value == 0, label + " held inputs and settings" );
			check.Equal( 43.0, stored, label + " first high Store samples settled Data" );
			data.Value = 0;
			Settle();
			check.True( latch.Data == 0 && latch.Store, label + " zero Data delivered while high" );
			Memory( check, latch, count, flip, stored, total, on, label + " falling Data is not a Store edge" );
			data.Value = 71;
			CircuitSystem.MarkDirty( count );
			CircuitSystem.MarkDirty( flip );
			Settle();
			check.True( latch.Data == 71 && latch.Store && count.Increment && flip.In, label + " data changed under high" );
			Memory( check, latch, count, flip, stored, total, on, label + " no repeated edge" );
			reset.Value = 1;
			Settle();
			Memory( check, latch, count, flip, 0, 0, false, label + " reset held high" );
			reset.Value = 0;
			Settle();
			Memory( check, latch, count, flip, 0, 0, false, label + " reset release no replay" );
			Press( clock );
			check.True( !latch.Store && !count.Increment && !flip.In, label + " rearmed low" );
			Memory( check, latch, count, flip, 0, 0, false, label + " falling edge" );
			Press( clock );
			Memory( check, latch, count, flip, 71, 3, true, label + " new rising edge" );

			// Zero is a real sample. A later nonzero value must not complete a phantom pending Store.
			Press( clock );
			data.Value = 0;
			Settle();
			check.True( !latch.Store && latch.Data == 0, label + " zero ready before next edge" );
			Press( clock );
			check.True( latch.Store && latch.Data == 0, label + " Store rises on zero" );
			Memory( check, latch, count, flip, 0, 6, false, label + " stored zero" );
			data.Value = 89;
			Settle();
			check.True( latch.Store && latch.Data == 89, label + " nonzero Data delivered without release" );
			Memory( check, latch, count, flip, 0, 6, false, label + " held Store retains zero" );
		}
		check.Equal( 1, BlueprintUndoBundle.Undone( new UndoEvent { Objects = new List<GameObject> { token } } ), label + " targeted undo" );
		check.True( bundle.IsRemoved && roots.All( x => !x.IsValid() || x.IsDestroyed ||
			(!x.Enabled && BlueprintRemoval.IsPending( x )) ), label + " undo immediately retires every copy" );
		check.True( OriginalsLive( seeds ), label + " originals live at undo handoff" );

		// Both anchor orders share a removal window. Let queued roots use ordinary bounded turns.
		var driver = BlueprintPasteDriver.Find( Game.ActiveScene );
		for ( int turn = 0; turn < 16 && !BuildkitRig.AllGone( roots ) && driver.IsValid(); turn++ )
		{
			driver.StepRemoval( false );
			check.True( OriginalsLive( seeds ), label + " originals live during removal turn " + turn );
		}
		check.True( BuildkitRig.AllGone( roots ), label + " only copied assembly removed" );
	}

	static bool OriginalsLive( List<GameObject> seeds ) =>
		seeds.All( x => x.IsValid() && !x.IsDestroyed && x.Enabled && !BlueprintRemoval.IsPending( x ) );
}
