// Exercise the stored JSON and both preflight walks only. No scene or caller is created.
var scene = Game.ActiveScene;
if ( !Networking.IsHost || Connection.All.Count() != 1 || !scene.IsValid() || scene.Name != "testing_scene" )
	return "FAIL requires solo testing_scene";
var revision = BlueprintGameItems.Revision();
var callers = BlueprintCallers.Count();
var rows = new List<string>();
var outcome = "FAIL incomplete";
var label = "setup";
try
{
	var source = "{\"_type\":\"component\",\"go\":\"a1111111-1111-1111-1111-111111111111\",\"component_id\":\"b2222222-2222-2222-2222-222222222222\"}";
	var wire = "{\"Format\":1,\"Input\":\"A\",\"Output\":\"Out\",\"Combine\":3,\"Source\":" + source + "}";
	var other = wire.Replace( "b2222222", "c3333333" );
	var single = wire.Replace( "\"Combine\":3,", "" );
	var gate = "{\"__type\":\"CircuitAddGate\",\"CatalogId\":\"gate.add\",\"CircuitFormat\":2";
	var view = "{\"__type\":\"CircuitCableView\"";
	var accepted = 0;
	var refused = 0;
	var isolated = 0;

	// Port type and existence are Circuit's responsibility. These cases isolate row identity.
	rows.Add( wire + "," + other );
	rows.Add( wire + "," + wire.Replace( "\"Out\"", "\"Other\"" ) );
	rows.Add( wire + "," + single.Replace( "\"A\"", "\"B\"" ) );
	rows.Add( single );
	rows.Add( wire );
	var validCount = rows.Count;
	rows.Add( wire + "," + wire );
	rows.Add( wire + "," + wire.Replace( "\"A\"", "\"a\"" ).Replace( "\"Out\"", "\"OUT\"" ).Replace( "b2222222", "B2222222" ) );
	rows.Add( wire + "," + wire.Replace( "a1111111", "d4444444" ) );
	rows.Add( wire + "," + other.Replace( "\"Combine\":3", "\"Combine\":4" ) );
	rows.Add( wire + "," + other.Replace( "\"Combine\":3,", "" ) );
	rows.Add( single + "," + other );
	rows.Add( other.Replace( source.Replace( "b2222222", "c3333333" ), "null" ) );
	rows.Add( wire.Replace( source, "\"Out\"" ) );
	rows.Add( wire.Replace( "component\"", "gameobject\"" ) );
	rows.Add( wire.Replace( "component_id", "missing" ) );
	rows.Add( wire.Replace( "b2222222-2222-2222-2222-222222222222", Guid.Empty.ToString() ) );
	rows.Add( wire.Replace( "a1111111", "invalid!" ) );
	rows.Add( wire.Replace( "\"Output\":\"Out\",", "" ) );
	rows.Add( wire.Replace( "\"Out\"", "\"  \"" ) );
	rows.Add( wire.Replace( "\"Out\"", "7" ) );
	rows.Add( wire.Replace( "\"A\"", "null" ) );
	rows.Add( wire.Replace( "\"Combine\":3", "\"Combine\":null" ) );
	rows.Add( wire.Replace( "\"Combine\":3", "\"Combine\":-1" ) );
	rows.Add( wire.Replace( "\"Combine\":3", "\"Combine\":6" ) );

	foreach ( var field in new[] { "Wires", "Paths" } )
	{
		for ( var i = 0; i < rows.Count; i++ )
		{
			label = field + " case " + i;
			var list = "[" + rows[i] + "]";
			var parts = field == "Wires" ? gate + ",\"Wires\":" + list + "}" :
				gate + "}," + view + ",\"Paths\":" + list + "}";
			// Only the nested final component can veto the file. Ordinary settings are opaque.
			var text = "{\"Objects\":[{\"Components\":[{\"__type\":\"Prop\",\"Wires\":[{}]}]},{\"Children\":[{\"Components\":[" + parts + "]}]}]}";
			var data = BlueprintData.Read( text );
			if ( data is null ) throw new Exception( "bad fixture JSON" );
			var before = data.Objects.ToJsonString();
			var graph = new BlueprintClusters();
			if ( graph.Step( data.Objects, null, 1 ) || graph.Walked != 1 || graph.HasCircuit || graph.UnsupportedCircuit )
				throw new Exception( "ordinary settings classified as Circuit" );
			isolated++;
			var reject = i >= validCount;
			if ( !graph.Step( data.Objects, null, 1 ) || graph.UnsupportedCircuit != reject ||
				!graph.Matches( data.Objects ) || (!reject && !graph.HasCircuit) )
				throw new Exception( "sliced verdict expected rejection=" + reject );
			var cold = BlueprintClusters.Find( data.Objects );
			if ( cold.UnsupportedCircuit != reject || !cold.IsComplete || (!reject && !cold.HasCircuit) ||
				data.Objects.ToJsonString() != before || data.Text != text )
				throw new Exception( "cold verdict or payload changed" );
			if ( reject ) refused++;
			else accepted++;
		}
	}
	outcome = "PASS accepted=" + accepted + " rejected=" + refused + " isolated=" + isolated + " cold+sliced Wires+Paths unchanged";
}
catch ( Exception error ) { outcome = "FAIL " + label + " " + error.Message; }
finally
{
	rows.Clear();
	if ( Game.ActiveScene != scene || BlueprintGameItems.Revision() != revision || BlueprintCallers.Count() != callers )
		outcome = "FAIL unexpected scene, policy or caller change";
}
return outcome;
