using System.Text.Json.Nodes;

/// <summary>
/// An old blueprint with the three removed Circuit parts and wires from them pastes with every part, on a model that
/// loads, and copies and pastes again. Needs Circuit; without it the blueprint is refused like any Circuit build.
/// </summary>
public static class BlueprintRemovedPartTests
{
	// A class, since scripts refuse an array of tuples.
	sealed class Gone
	{
		public string Type, Id, Output, OldModel;
		public Gone( string type, string id, string output, string oldModel ) { Type = type; Id = id; Output = output; OldModel = oldModel; }
	}

	static readonly Gone[] parts =
	{
		new( "CircuitMicrophone", "input.microphone", "Ready", "models/circuit/microphone.vmdl" ),
		new( "CircuitVoiceCommandGate", "gate.voice_command", "Matched", "models/circuit/gate_voice_command_commercial.vmdl" ),
		new( "CircuitVoiceSpeaker", "output.voice_speaker", "Ready", "models/circuit/voice_speaker_underground.vmdl" )
	};

	public static string Run()
	{
		var check = new BlueprintCheck();
		if ( Game.TypeLibrary.GetType<Component>( "CircuitMicrophone" ) is null ) return check.Result();

		var world = new BlueprintTestWorld( -9 );
		try
		{
			// Three props for the removed parts, each followed by the lamp it is wired to.
			var props = new GameObject[parts.Length * 2];
			for ( var i = 0; i < props.Length; i++ )
				props[i] = world.Prop( new Vector3( i * 60f, 0f, 0f ), "blueprint_old_" + i );

			check.Equal( null, world.CopyArea( new Vector3( 150f, 0f, 0f ), 500f, false ), "the props copy" );
			check.Equal( null, world.Upload( Old( world.LastText ), BlueprintPolicy.Current().ChunkChars ), "the old blueprint uploads" );
			var pasted = world.PasteNow( new Vector3( 0f, 0f, 300f ) );
			Verify( check, pasted, "pasted" );
			if ( pasted.Count != props.Length ) return check.Result();

			var at = Vector3.Zero;
			foreach ( var root in pasted ) at += (root.WorldPosition - world.Base) / pasted.Count;
			foreach ( var prop in props ) prop.Destroy();
			check.Equal( null, world.CopyArea( at, 500f, false ), "the pasted build copies" );
			check.Equal( null, world.Upload( world.LastText, BlueprintPolicy.Current().ChunkChars ), "and uploads" );
			Verify( check, world.PasteNow( new Vector3( 0f, 400f, 300f ) ), "pasted again" );
		}
		finally { world.Clean(); }

		return check.Result();
	}

	// Writes the parts and wires into the copy, as a save from before they were removed holds them.
	static string Old( string text )
	{
		var root = JsonNode.Parse( text ).AsObject();
		var objects = root["Objects"].AsArray().Select( x => x.AsObject() )
			.OrderBy( x => x["Name"].ToString()[^1] ).ToList();
		for ( var i = 0; i < parts.Length; i++ )
		{
			var gone = parts[i];
			var part = Guid.NewGuid().ToString();
			var device = objects[i * 2];
			foreach ( var component in device["Components"].AsArray() )
				if ( component["__type"].ToString().EndsWith( "ModelRenderer" ) ) component["Model"] = gone.OldModel;
			device["Components"].AsArray().Add( (JsonNode)new JsonObject
			{
				["__type"] = gone.Type, ["__guid"] = part, ["CatalogId"] = gone.Id, ["CircuitFormat"] = 2
			} );
			var wire = new JsonObject
			{
				["Format"] = 1,
				["Input"] = "On",
				["Output"] = gone.Output,
				["Source"] = new JsonObject
				{
					["_type"] = "component", ["component_id"] = part, ["go"] = device["__guid"].ToString(), ["component_type"] = gone.Type
				}
			};
			objects[i * 2 + 1]["Components"].AsArray().Add( (JsonNode)new JsonObject
			{
				["__type"] = "CircuitLamp", ["__guid"] = Guid.NewGuid().ToString(), ["CatalogId"] = "display.lamp",
				["CircuitFormat"] = 2, ["Wires"] = new JsonArray( wire )
			} );
		}
		return root.ToJsonString();
	}

	static void Verify( BlueprintCheck check, List<GameObject> roots, string when )
	{
		check.Equal( parts.Length * 2, roots.Count, when + ": every object comes in" );
		var all = roots.SelectMany( x => x.GetComponents<Component>( true ) ).ToList();
		foreach ( var gone in parts )
		{
			var type = gone.Type;
			var output = gone.Output;
			var part = all.FirstOrDefault( x => x.Serialize()?["__type"]?.ToString() == type );
			check.True( part.IsValid(), when + ": " + type + " is there" );
			if ( !part.IsValid() ) continue;

			var model = part.GameObject.GetComponent<ModelRenderer>( true )?.Model;
			check.True( model is not null && !model.IsError, when + ": " + type + " has a model" );

			var id = part.Id.ToString();
			check.True( all.Where( x => x.Serialize()?["__type"]?.ToString() == "CircuitLamp" ).Any( x => x.Serialize()["Wires"] is JsonArray wires &&
				wires.Any( w => w["Output"]?.ToString() == output && w["Source"]?["component_id"]?.ToString() == id ) ),
				when + ": the wire from " + type + " holds" );
		}
	}
}
