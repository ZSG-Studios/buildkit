/// <summary>Both held clocks must settle as one Counter sample without a transient Count edge.</summary>
public static class BuildkitCounterParityTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		Case( check, false );
		Case( check, true );
		return check.Result();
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

	static bool Linked( CircuitCounterGate count, CircuitCounterGate witness, CircuitButton up,
		CircuitButton down, CircuitConstant reset )
	{
		return count.WireInto( "Increment" )?.Source == up && count.WireInto( "Decrement" )?.Source == down &&
			count.WireInto( "Reset" )?.Source == reset && witness.WireInto( "Increment" )?.Source == count &&
			witness.WireInto( "Increment" )?.Output == "Count" && witness.WireInto( "Reset" ) is null &&
			witness.WireInto( "Decrement" ) is null;
	}

	static void Counts( BuildkitCheck check, CircuitCounterGate count, CircuitCounterGate witness,
		double value, double edges, string label )
	{
		check.Equal( value, count.Output( "Count" ).Number, label + " Count" );
		check.Equal( edges, witness.Output( "Count" ).Number, label + " downstream edges" );
	}

	static void Case( BuildkitCheck check, bool early )
	{
		var label = early ? "early Reset" : "cancel";
		var rig = new BuildkitRig( -3 );
		try
		{
			var witness = (CircuitCounterGate)rig.Circuit( "gate.counter", Vector3.Zero, "bp_edges" );
			var count = (CircuitCounterGate)rig.Circuit( "gate.counter", Vector3.Forward * 96f, "bp_sum" );
			var reset = (CircuitConstant)rig.Circuit( "input.constant", Vector3.Forward * -96f, "bp_clear" );
			var up = (CircuitButton)rig.Circuit( "input.button", Vector3.Left * 96f, "bp_up" );
			var down = (CircuitButton)rig.Circuit( "input.button", Vector3.Right * 96f, "bp_down" );
			up.Toggle = true;
			down.Toggle = true;
			count.Step = 3.5f;
			// Raise the two independent source levels under Reset so no source pulse is carried into the test.
			reset.Value = 1;
			Settle();
			check.Equal( null, rig.Wire( count, "Count", witness, "Increment" ), label + " wire witness" );
			check.Equal( null, rig.Wire( reset, "Out", count, "Reset" ), label + " wire Reset" );
			check.Equal( null, rig.Wire( up, "Out", count, "Increment" ), label + " wire up" );
			check.Equal( null, rig.Wire( down, "Out", count, "Decrement" ), label + " wire down" );
			Settle();
			if ( !Linked( count, witness, up, down, reset ) || !count.Reset )
			{
				check.True( false, label + " original wiring or Reset" );
				return;
			}
			Press( up );
			Press( down );
			if ( !early ) reset.Value = 0;
			Settle();
			Counts( check, count, witness, 0, 0, label + " source" );
			check.True( up.IsOn && down.IsOn && count.Increment && count.Decrement && count.Reset == early,
				label + " source held" );
			var seeds = new List<GameObject> { witness.GameObject, count.GameObject, reset.GameObject, up.GameObject, down.GameObject };
			var session = BlueprintCallers.For( rig.Caller );
			var old = session.Clip;
			// The witness must already be listening before either clock activates.
			var text = rig.Copy( witness.GameObject );
			var fresh = !string.IsNullOrEmpty( text ) && rig.LastReason is null && rig.LastCount == 5 &&
				session.CopyJob is null && session.Clip != old && session.Clip?.Data?.Text == text;
			check.True( fresh, label + " connected copy " + rig.LastReason );
			if ( !fresh ) return;
			GameObject token = null;
			var result = BlueprintHost.Hooks().Paste( new BlueprintPasteRequest
			{
				Caller = rig.Caller, Player = rig.Player, Point = rig.Base + Vector3.Up * 480f,
				Frozen = true, KeepConstraints = true,
				OnUndo = ( GameObject go ) => { token = go; rig.Track( new[] { go } ); return true; }
			} );
			var job = session.Job;
			check.True( !result.Refused && job != null, label + " paste " + result.Reason );
			if ( result.Refused || job is null ) return;
			rig.FinishPaste( job );
			var roots = job.Roots.ToList();
			var bundle = token.IsValid() ? BlueprintUndoBundle.Find( token ) : null;
			var scoped = job.IsDone && !job.IsCancelled && job.Spawned == 5 && roots.Count == 5 &&
				roots.Distinct().Count() == 5 && roots.All( x => x.IsValid() && !seeds.Contains( x ) ) &&
				bundle.IsValid() && bundle == job.Bundle && bundle.OwnerId == rig.Caller.Id && bundle.Holder == token &&
				!bundle.IsRemoved && bundle.Members.Count == 5 && roots.All( x => bundle.Members.Contains( x ) );
			check.True( scoped, label + " isolated bundle " + job.Refusal );
			if ( !scoped ) return;
			var edges = BuildkitRig.CircuitOn( roots, "bp_edges" ) as CircuitCounterGate;
			var sum = BuildkitRig.CircuitOn( roots, "bp_sum" ) as CircuitCounterGate;
			var clear = BuildkitRig.CircuitOn( roots, "bp_clear" ) as CircuitConstant;
			var inc = BuildkitRig.CircuitOn( roots, "bp_up" ) as CircuitButton;
			var dec = BuildkitRig.CircuitOn( roots, "bp_down" ) as CircuitButton;
			var valid = edges.IsValid() && sum.IsValid() && clear.IsValid() && inc.IsValid() && dec.IsValid() &&
				Linked( sum, edges, inc, dec, clear );
			check.True( valid, label + " four remapped wires" );
			if ( valid )
			{
				var order = string.Join( ",", roots.Select( x => x.Name ) );
				var first = Math.Min( roots.IndexOf( inc.GameObject ), roots.IndexOf( dec.GameObject ) );
				Log.Info( $"memoryBP {label} order={order}" );
				check.True( roots.IndexOf( edges.GameObject ) < roots.IndexOf( sum.GameObject ) && roots.IndexOf( sum.GameObject ) < first, label + " witness before clocks " + order );
				if ( early ) check.True( roots.IndexOf( clear.GameObject ) < first, label + " Reset before clocks " + order );
				Counts( check, sum, edges, 0, 0, label + " immediately after paste" );
				Settle();
				check.True( inc.Toggle && dec.Toggle && inc.IsOn && dec.IsOn && sum.Increment && sum.Decrement &&
					sum.Reset == early && sum.Step == 3.5f && edges.Step == 1f, label + " held inputs and step" );
				Counts( check, sum, edges, 0, 0, label + " settled" );
				if ( early ) clear.Value = 0;
				Settle();
				check.True( !sum.Reset && sum.Increment && sum.Decrement, label + " both high without Reset" );
				Counts( check, sum, edges, 0, 0, label + " no replay" );
				// Only one clock falls. Its sibling stays high throughout the new edge.
				var clock = early ? dec : inc;
				Press( clock );
				check.True( sum.Increment == early && sum.Decrement != early, label + " rearmed one clock" );
				Counts( check, sum, edges, 0, 0, label + " falling edge" );
				Press( clock );
				check.True( sum.Increment && sum.Decrement, label + " both high again" );
				Counts( check, sum, edges, early ? -3.5 : 3.5, 1, label + " fresh edge" );
				CircuitSystem.MarkDirty( sum );
				Settle();
				Counts( check, sum, edges, early ? -3.5 : 3.5, 1, label + " no repeat" );
			}
			check.Equal( 1, BlueprintUndoBundle.Undone( new UndoEvent { Objects = new List<GameObject> { token } } ),
				label + " targeted undo" );
			// Undo removes within a time budget; what is left goes in the next steps.
			BlueprintRemoval.Flush();
			check.True( BuildkitRig.AllGone( roots ), label + " copied roots removed" );
			Settle();
			var alive = seeds.All( x => x.IsValid() && !x.IsDestroyed );
			check.True( alive && Linked( count, witness, up, down, reset ) && up.IsOn && down.IsOn &&
				count.Increment && count.Decrement && count.Reset == early, label + " original assembly unchanged" );
			if ( alive ) Counts( check, count, witness, 0, 0, label + " original after undo" );
		}
		finally { rig.Clean(); }
	}
}
