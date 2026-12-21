/// <summary>A full carried gate window admits one evaluation and keeps later display work queued.</summary>
public static class CircuitDisplayCarryTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var clock = CircuitClock.State();
		var previous = clock.Override;
		var now = CircuitClock.Now();
		try
		{
			clock.Override = () => now;
			var comparator = rig.Spawn( "gate.greater" );
			var lamp = (CircuitLamp)rig.Spawn( "display.lamp", new Vector3( 64f, 0f, 0f ) );
			var text = (CircuitTextScreen)rig.Spawn( "display.text_screen", new Vector3( 128f, 0f, 0f ) );
			check.Equal( null, rig.Wire( comparator, "Out", lamp, "On" ), "comparator is wired to the lamp" );

			CircuitSystem.Step( 0 );
			var state = CircuitSystem.State();
			var gates = state.Gates;
			check.True( gates.LimitMs > 0, "the gate lane has a finite budget" );
			check.True( !lamp.ShowingLit && text.Showing != "ready", "fixture has its initial display state" );
			check.True( !state.Queued.Contains( comparator ) && !state.Queued.Contains( text ), "setup drained" );
			if ( gates.LimitMs <= 0 ) return check.Result();

			// Accept and enqueue the inputs the way the wire path does, without an outside flush.
			check.True( comparator.Accept( "A", CircuitValue.Of( 2.0 ) ), "comparator receives its number" );
			check.True( text.Accept( "Text", CircuitValue.Of( "ready" ) ), "text screen receives its string" );
			CircuitSystem.MarkDirty( comparator );
			CircuitSystem.MarkDirty( text );
			check.True( state.Queued.Contains( comparator ) && state.Queued.Contains( text ), "both inputs await evaluation" );

			// Model a full window's worth of outside work through the production carry API.
			var limit = gates.LimitMs;
			gates.ChargeOutside( limit );
			CircuitSystem.Step( 0 );
			check.Equal( limit, state.Carried, "the constrained step starts with the lane filled by carry" );
			check.True( CircuitTestRig.Bool( comparator ), "the first evaluation runs even with full carry" );
			check.True( lamp.Input( "On" )?.IsOn == true && !lamp.ShowingLit, "the lamp has the new signal without evaluating it yet" );
			check.Equal( "ready", text.Input( "Text" )?.Text, "the queued text input is already correct" );
			check.True( text.Showing != "ready", "the text screen cannot evaluate in the constrained step" );
			check.True( state.Queued.Contains( lamp ) && state.Queued.Contains( text ), "both display evaluations stay queued" );

			CircuitSystem.Step( 0 );
			check.Equal( 0.0, state.Carried, "the next step has consumed the outside charge" );
			check.True( lamp.ShowingLit, "the queued lamp update reaches the display" );
			check.Equal( "ready", text.Showing, "the queued text update reaches the display" );
			check.True( !state.Queued.Contains( lamp ) && !state.Queued.Contains( text ), "both display evaluations drain" );
		}
		finally
		{
			clock.Override = previous;
			rig.Dispose();
		}
		return check.Result();
	}
}
