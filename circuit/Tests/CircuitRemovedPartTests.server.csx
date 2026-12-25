using System.Text.Json.Nodes;

/// <summary>
/// Parts and chip functions Circuit no longer has: an old save, dupe or blueprint still loads them with their wires,
/// nothing offers them, and a chip that used a removed function says so.
/// </summary>
public static class CircuitRemovedPartTests
{
	static readonly string[] Ids = { "input.microphone", "output.voice_speaker", "gate.voice_command" };

	public static string Run()
	{
		if ( !Networking.IsHost ) return "Requires the local playing host";
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			foreach ( var id in Ids )
			{
				check.True( CircuitCatalog.Find( id ) is null, id + " is not in the catalogue" );
				check.True( !CircuitSpawner.Spawn( new CircuitSpawnRequest { Caller = Connection.Local, Entry = id } ).Ok, id + " cannot be placed" );
				check.True( CircuitLooks.Find( id )?.Model() is { IsError: false }, id + " keeps its model" );
			}

			var mic = Restore( rig, "CircuitMicrophone", Ids[0], new JsonObject { ["Commands"] = "open hatch" } );
			var speaker = Restore( rig, "CircuitVoiceSpeaker", Ids[1], null );
			var gate = Restore( rig, "CircuitVoiceCommandGate", Ids[2], null );
			check.True( mic is CircuitRemovedPart && speaker is CircuitRemovedPart && gate is CircuitRemovedPart, "old parts load from saved data" );
			if ( mic is null || speaker is null || gate is null ) return check.Result();

			var button = rig.Spawn( "input.constant" );
			var lamp = rig.Spawn( "display.lamp" );
			check.Equal( null, rig.Wire( mic, "Source", speaker, "Source" ), "Microphone to Speaker keeps its ports" );
			check.Equal( null, rig.Wire( mic, "Source", gate, "Mic" ), "Microphone to Voice Command keeps its ports" );
			check.Equal( null, rig.Wire( button, "Text", gate, "Phrase" ), "a wire into an old part holds" );
			check.Equal( null, rig.Wire( gate, "Matched", lamp, "On" ), "a wire out of an old part holds" );
			rig.Feed( mic, "Listen", true );
			rig.Feed( gate, "Enable", true );
			rig.Run( 4, 0.02f );
			check.True( !CircuitTestRig.Bool( mic, "Listening" ) && !CircuitTestRig.Bool( mic, "Ready" ) && !CircuitTestRig.Bool( gate, "Matched" ),
				"and they do nothing" );

			foreach ( var name in new[] { "httpRequest", "httpCanRequest", "httpPending", "httpStatus", "httpBody", "httpError", "voiceCommand", "voiceMatched" } )
				check.True( CircuitChipLibrary.Removed( name )?.StartsWith( name + "() was removed from Circuit" ) == true, name + " has a clear message" );
			check.True( CircuitChipLibrary.Removed( "holoCreate" ) is null, "other names have none" );
			Chips( check );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	static void Chips( CircuitCheck check )
	{
		var rig = new CircuitChipTestRig();
		try
		{
			var web = rig.Chip( "@outputs A\nhttpRequest(\"https://example.com\")\nA = 1" );
			var voice = rig.Chip( "@inputs Mic:entity\n@outputs A\nA = Mic:voiceCommand()" );
			rig.Circuit.Run( 4, 0.02f );
			check.True( web.Error.Contains( "httpRequest() was removed from Circuit" ), "a chip with a web function says it was removed: " + web.Error );
			check.True( voice.Error.Contains( "voiceCommand() was removed from Circuit" ), "a chip with a voice function says it was removed: " + voice.Error );
		}
		finally { rig.Dispose(); }
	}

	// As a save holds it: the component by its class name, with a setting that no longer exists.
	static CircuitComponent Restore( CircuitTestRig rig, string type, string id, JsonObject extra )
	{
		var component = new JsonObject { ["__type"] = type, ["__guid"] = JsonValue.Create( Guid.NewGuid() ), ["__enabled"] = true, ["CatalogId"] = id };
		if ( extra is not null )
			foreach ( var field in extra ) component[field.Key] = field.Value?.DeepClone();
		var saved = new JsonObject
		{
			["__guid"] = JsonValue.Create( Guid.NewGuid() ), ["Name"] = "circuit_test_old_part", ["Enabled"] = true,
			["Components"] = new JsonArray( component ), ["Children"] = new JsonArray()
		};
		var root = rig.Keep( new GameObject( false, "circuit_test_old_part" ) );
		root.Deserialize( saved );
		root.Enabled = true;
		return root.GetComponent<CircuitComponent>( true );
	}
}
