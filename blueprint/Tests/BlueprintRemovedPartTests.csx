using System.Text.Json.Nodes;

/// <summary>A save holding a Circuit part that no longer exists reads without it, its wires or a lone cable view.</summary>
public static class BlueprintRemovedPartTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		const string gone = "11111111-1111-1111-1111-111111111111";
		var wire = "{\"Format\":1,\"Source\":{\"_type\":\"component\",\"component_id\":\"" + gone + "\",\"go\":\"" + gone + "\"}}";
		var text = "{\"Objects\":[" +
			"{\"Components\":[{\"__type\":\"ModelRenderer\"},{\"__type\":\"CircuitMicrophone\",\"__guid\":\"" + gone +
				"\",\"CircuitFormat\":2},{\"__type\":\"CircuitCableView\",\"Paths\":[]}]}," +
			"{\"Components\":[{\"__type\":\"CircuitLamp\",\"CatalogId\":\"display.lamp\",\"CircuitFormat\":2,\"Wires\":[" + wire + "]}]}]}";

		var data = BlueprintData.Read( text );
		check.True( data is not null, "the save reads" );
		if ( data is null ) return check.Result();

		check.Equal( 2, data.Count, "both objects stay" );
		check.Equal( text, data.Text, "the saved text is unchanged" );
		check.Equal( 1, data.Objects[0]["Components"].AsArray().Count, "the removed part and its lone cable view go" );
		check.Equal( 0, data.Objects[1]["Components"].AsArray()[0]["Wires"].AsArray().Count, "the wire from it goes" );
		check.True( !BlueprintClusters.Find( data.Objects ).UnsupportedCircuit, "what is left is a supported build" );
		return check.Result();
	}
}
