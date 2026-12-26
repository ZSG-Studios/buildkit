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
				check.Equal( CircuitField.RemovedBody, CircuitLooks.Find( id )?.Model()?.Name, id + " has the shared body" );
				check.Equal( "Removed", CircuitLooks.Metadata( id )?.Name, id + " is named Removed" );
			}

			var mic = Restore( rig, "CircuitMicrophone", Ids[0], new JsonObject { ["Commands"] = "open hatch" }, "microphone_commercial", null );
			var speaker = Restore( rig, "CircuitVoiceSpeaker", Ids[1], null, "sound_emitter_commercial", null );
			var gate = Restore( rig, "CircuitVoiceCommandGate", Ids[2], null, "gate_underground", "gate_voice_command" );
			check.True( mic is CircuitRemovedPart && speaker is CircuitRemovedPart && gate is CircuitRemovedPart, "old parts load from saved data" );
			if ( mic is null || speaker is null || gate is null ) return check.Result();
			Wears( check, mic, 2, "the Microphone, whose own model is gone" );
			Wears( check, speaker, 2, "the Voice Speaker" );
			Wears( check, gate, 3, "the Voice Command gate" );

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
			SpokenSpeaker( check, rig );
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

	static void Wears( CircuitCheck check, CircuitComponent part, int district, string name )
	{
		var renderer = part.GameObject.GetComponent<ModelRenderer>( true );
		var box = part.GameObject.GetComponent<BoxCollider>( true );
		check.Equal( CircuitDistrict.Path( CircuitField.RemovedBody, district ), renderer?.Model?.Name, name + " wears the shared body in its own style" );
		check.True( renderer?.Model is { IsError: false }, name + " shows no error model" );
		check.True( string.IsNullOrEmpty( renderer?.MaterialGroup ), name + " keeps no old face" );
		check.True( box.IsValid() && renderer?.Model is not null && box.Scale.AlmostEqual( renderer.Model.Bounds.Size, 0.01f ), name + " has a collider of the same size" );
	}

	// A Speaker saved while it could talk: it loads with its sound settings and its Play, Volume and Pitch wires.
	// The speech settings are ignored, and wires into Say and Text are dropped without an error.
	static void SpokenSpeaker( CircuitCheck check, CircuitTestRig rig )
	{
		var saved = Restore( rig, "CircuitSoundEmitter", "display.sound_emitter",
			new JsonObject { ["Speech"] = "door open", ["Voice"] = 2, ["SpeechRate"] = 1.4, ["Volume"] = 0.5, ["Pitch"] = 1.5 },
			"sound_emitter_commercial", null ) as CircuitSoundEmitter;
		check.True( saved is not null && saved.Volume == 0.5f && saved.Pitch == 1.5f, "an old talking Speaker loads with its Volume and Pitch" );

		var root = rig.Object( "circuit_test_old_speaker" );
		var button = rig.Spawn( "input.button" );
		var number = rig.Spawn( "gate.add" );
		var speaker = rig.Spawn( "display.sound_emitter" );
		foreach ( var part in new[] { button, number, speaker } ) part.GameObject.SetParent( root );
		check.Equal( null, rig.Wire( button, "Out", speaker, "Play" ), "button to Play" );
		check.Equal( null, rig.Wire( number, "Out", speaker, "Volume" ), "number to Volume" );
		check.Equal( null, rig.Wire( number, "Out", speaker, "Pitch" ), "number to Pitch" );
		var play = speaker.WireInto( "Play" );
		if ( play is null ) return;
		foreach ( var input in new[] { "Say", "Text" } )
			speaker.Wires.Add( new CircuitWire { Format = 1, Input = input, Source = play.Source, Output = play.Output } );

		var copy = rig.Keep( root.Clone() );
		CircuitSystem.Step( 0 );
		var loaded = copy.Components.GetAll<CircuitSoundEmitter>( FindMode.EverythingInDescendants ).FirstOrDefault();
		check.True( loaded is not null, "the old build loads" );
		check.Equal( "Pitch|Play|Volume", string.Join( "|", (loaded?.Wires ?? new()).Select( w => w.Input ).OrderBy( x => x ) ),
			"Play, Volume and Pitch wires stay; Say and Text wires are gone" );
	}

	// As a save holds it: the component by its class name, with a setting that no longer exists, on its old body.
	static CircuitComponent Restore( CircuitTestRig rig, string type, string id, JsonObject extra, string body, string face )
	{
		var component = new JsonObject { ["__type"] = type, ["__guid"] = JsonValue.Create( Guid.NewGuid() ), ["__enabled"] = true, ["CatalogId"] = id };
		if ( extra is not null )
			foreach ( var field in extra ) component[field.Key] = field.Value?.DeepClone();
		var look = new JsonObject
		{
			["__type"] = "Sandbox.ModelRenderer", ["__guid"] = JsonValue.Create( Guid.NewGuid() ), ["__enabled"] = true,
			["Model"] = CircuitField.Root + body + ".vmdl", ["MaterialGroup"] = face
		};
		var box = new JsonObject
		{
			["__type"] = "Sandbox.BoxCollider", ["__guid"] = JsonValue.Create( Guid.NewGuid() ), ["__enabled"] = true,
			["Center"] = "0,0,0", ["Scale"] = "3,6,9"
		};
		var saved = new JsonObject
		{
			["__guid"] = JsonValue.Create( Guid.NewGuid() ), ["Name"] = "circuit_test_old_part", ["Enabled"] = true,
			["Components"] = new JsonArray( look, box, component ), ["Children"] = new JsonArray()
		};
		var root = rig.Keep( new GameObject( false, "circuit_test_old_part" ) );
		root.Deserialize( saved );
		root.Enabled = true;
		return root.GetComponent<CircuitComponent>( true );
	}
}
