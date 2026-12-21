// Host delivery without entering the live scheduler. The four inactive roots never
// attach. Use the production listener index, then advance each gate explicitly.
var scene = Game.ActiveScene;
var state = CircuitSystem.State();
if ( !Networking.IsHost || Connection.Local == null || Connection.All.Count() != 1 ||
	!scene.IsValid() || scene.Name != "testing_scene" || state.Stepping || state.Flushing ||
	state.Ready.Count != 0 || state.ChipsDirty.Count != 0 || state.Queued.Count != 0 )
	return "FAIL WireDeliveryEdge requires an idle solo testing_scene";
var roots = new List<GameObject>();
var parts = new List<CircuitComponent>();
var listeners = state.Listeners.Count;
var sources = state.Sources.Count;
var entries = state.Entries.Count;
var work = state.Work;
var result = "FAIL incomplete delivery";
try
{
	for ( var i = 0; i < 4; i++ )
	{
		var root = new GameObject( false, "bk_wire_delivery_edge_" + i );
		roots.Add( root );
		root.NetworkMode = NetworkMode.Never;
	}
	var number = roots[0].AddComponent<CircuitConstant>();
	var bit = roots[1].AddComponent<CircuitNotGate>();
	var sum = roots[2].AddComponent<CircuitAddGate>();
	var latch = roots[3].AddComponent<CircuitLatchGate>();
	parts.Add( number );
	parts.Add( bit );
	parts.Add( sum );
	parts.Add( latch );
	foreach ( var part in parts )
		if ( part.Active || state.Entries.ContainsKey( part ) || state.Listeners.ContainsKey( part ) ||
			state.Sources.ContainsKey( part ) ) return "FAIL fixture already registered";

	// Sum receives a numeric reading plus a Boolean. Its source changes must
	// preserve the disabled sibling's last published reading.
	number.Value = -4;
	number.RunEvaluate();
	bit.RunEvaluate();
	number.Enabled = false;
	sum.Wires.Add( new CircuitWire { Format = 1, Source = number, Output = "Out", Input = "A", Combine = CircuitCombine.Sum } );
	sum.Wires.Add( new CircuitWire { Format = 1, Source = bit, Output = "Out", Input = "A", Combine = CircuitCombine.Sum } );
	CircuitSystem.Listen( number, sum );
	CircuitSystem.Listen( bit, sum );
	sum.WireModes = CircuitAggregate.Modes( sum );
	if ( sum.WireModes != "A=3" || !CircuitSystem.RefreshInput( sum, "A" ) || sum.A != -3 )
		return "FAIL mixed initial sum " + sum.A;
	sum.A = 99;
	sum.RunEvaluate();
	if ( sum.Output( "Out" ).Number != -3 ) return "FAIL native setter replaced aggregate";
	bit.A = true;
	bit.RunEvaluate();
	if ( sum.A != -4 || number.Active ) return "FAIL disabled sibling lost on bool change";
	number.Enabled = true;
	number.Value = 7;
	number.RunEvaluate();
	if ( sum.A != 7 ) return "FAIL numeric re-delivery";

	// Feedback is sampled on a rising edge only. A changing Data value must
	// neither reopen Store nor recurse when Out feeds the same Data input.
	latch.Wires.Add( new CircuitWire { Format = 1, Source = number, Output = "Out", Input = "Data", Combine = CircuitCombine.Sum } );
	latch.Wires.Add( new CircuitWire { Format = 1, Source = latch, Output = "Out", Input = "Data", Combine = CircuitCombine.Sum } );
	latch.Wires.Add( new CircuitWire { Format = 1, Source = bit, Output = "Out", Input = "Store", Combine = CircuitCombine.Any } );
	latch.Wires.Add( new CircuitWire { Format = 1, Source = number, Output = "Out", Input = "Store", Combine = CircuitCombine.Any } );
	CircuitSystem.Listen( number, latch );
	CircuitSystem.Listen( bit, latch );
	CircuitSystem.Listen( latch, latch );
	latch.WireModes = CircuitAggregate.Modes( latch );
	CircuitSystem.RefreshInput( latch, "Data" );
	CircuitSystem.RefreshInput( latch, "Store" );
	latch.RunEvaluate();
	if ( !latch.Store || latch.Output( "Out" ).Number != 7 || latch.Data != 14 ) return "FAIL initial feedback";
	bit.A = false;
	bit.RunEvaluate();
	number.Value = 0;
	number.RunEvaluate();
	latch.RunEvaluate();
	if ( !latch.Store || latch.Data != 7 || latch.Output( "Out" ).Number != 7 ) return "FAIL held bool driver";
	bit.A = true;
	bit.RunEvaluate();
	latch.RunEvaluate();
	if ( latch.Store || latch.Output( "Out" ).Number != 7 ) return "FAIL falling edge";
	number.Value = -2;
	number.RunEvaluate();
	if ( !latch.Store || latch.Data != 5 ) return "FAIL negative number to Boolean";
	latch.RunEvaluate();
	latch.RunEvaluate();
	if ( latch.Output( "Out" ).Number != 5 || latch.Data != 3 ) return "FAIL feedback re-entry";

	// Avoid emitting oversized numbers through Sandbox's native float outputs.
	// Only seed these two isolated port values, then invoke the real reduction.
	if ( CircuitValue.Of( double.NaN ).Number != 0 || CircuitValue.Of( double.PositiveInfinity ).Number != 0 ||
		CircuitValue.Of( double.NegativeInfinity ).Number != 0 ) return "FAIL nonfinite normalization";
	number.Ports.FindOutput( "Out" ).Value = CircuitValue.Of( double.MaxValue );
	latch.Ports.FindOutput( "Out" ).Value = CircuitValue.Of( double.MaxValue );
	if ( !CircuitSystem.RefreshInput( latch, "Data" ) || latch.Input( "Data" ).Number != 0 )
		return "FAIL overflowing sum";
	number.Ports.FindOutput( "Out" ).Value = CircuitValue.Of( 9.0 );
	latch.Ports.FindOutput( "Out" ).Value = CircuitValue.Of( -3.0 );
	if ( !CircuitSystem.RefreshInput( latch, "Data" ) || latch.Data != 6 ||
		CircuitSystem.RefreshInput( latch, "Data" ) ) return "FAIL finite recovery or duplicate delivery";
	result = "PASS roots=4 wires=6 mixed=-3 disabled=-4 feedback=7,7,5 heldData=3 nonfinite=3 overflow=0 recovery=6";
}
catch ( Exception error )
{
	result = "FAIL WireDeliveryEdge " + error.Message;
}
finally
{
	foreach ( var part in parts )
	{
		state.Listeners.Remove( part );
		state.Sources.Remove( part );
	}
	foreach ( var root in roots )
		if ( root.IsValid() && !root.IsDestroyed ) root.DestroyImmediate();
}
if ( roots.Any( root => root.IsValid() && !root.IsDestroyed ) || state.Listeners.Count != listeners ||
	state.Sources.Count != sources || state.Entries.Count != entries || state.Work != work ||
	state.Ready.Count != 0 || state.ChipsDirty.Count != 0 || state.Queued.Count != 0 )
	return "FAIL WireDeliveryEdge cleanup";
return result + " clean=4";
