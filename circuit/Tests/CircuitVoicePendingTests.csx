using System.Text.Json.Nodes;

/// <summary>Without an adapter Voice is offered nowhere, saved parts still load and the host refuses it.</summary>
public static class CircuitVoicePendingTests
{
	public static string Run()
	{
		var caller = Connection.Local;
		if ( !Networking.IsHost || caller is null || Connection.All.Count() != 1 )
			return "Voice pending tests require a disposable solo host.";

		var check = new CircuitCheck();
		var installed = CircuitVoice.Available();
		var rig = new CircuitTestRig();
		try
		{
			// An adapter brings every voice part back.
			Game.Scripting.Globals.Set<bool>( CircuitVoice.Installed, true );
			CheckOffered( check, true );
			Game.Scripting.Globals.Set<bool>( CircuitVoice.Installed, false );
			CheckOffered( check, false );
			var surface = new Transform( new Vector3( 1400, 1700, 3000 ), Rotation.Identity );
			foreach ( var id in new[] { "input.microphone", "output.voice_speaker", "gate.voice_command" } )
			{
				check.True( CircuitVoice.Disabled( id ) && CircuitCatalog.Find( id ) is not null,
					id + " is disabled but still in the catalog" );
				var request = new CircuitSpawnRequest { Caller = caller, Entry = id, Surface = surface };
				CheckRefusal( check, rig, CircuitSpawner.Spawn( request ), id + " direct host placement" );
				CheckRefusal( check, rig, CircuitLimits.Spawn( request ), id + " tool host placement" );
			}

			const string sound = "display.sound_emitter";
			check.True( !CircuitVoice.Disabled( sound ) && CircuitMenu.Visible( sound ), "ordinary Sound remains selectable" );
			var ordinary = CircuitSpawner.Spawn( new CircuitSpawnRequest { Caller = caller, Entry = sound, Surface = surface } );
			if ( ordinary.Object.IsValid() ) rig.Keep( ordinary.Object );
			var emitter = ordinary.Object.IsValid() ? ordinary.Object.GetComponent<CircuitSoundEmitter>( true ) : null;
			check.True( ordinary.Ok && emitter.IsValid() && !emitter.Audible,
				"ordinary Sound still places through the host without starting playback" );
			if ( emitter.IsValid() )
			{
				Ownable.Set( ordinary.Object, caller );
				ordinary.Object.Enabled = true;
				CheckEdit( check, caller, emitter, "output.voice_speaker" );
			}
			CheckSavedDevices( check, rig, caller );
		}
		finally { rig.Dispose(); Game.Scripting.Globals.Set<bool>( CircuitVoice.Installed, installed ); }
		return check.Result();
	}

	static void CheckOffered( CircuitCheck check, bool offered )
	{
		var state = offered ? " with an adapter" : " without an adapter";
		var help = CircuitHelpData.Items();
		foreach ( var id in new[] { "input.microphone", "output.voice_speaker", "gate.voice_command" } )
			check.True( help.Any( x => x.Id == id ) == offered, id + " in Help" + state );
		foreach ( var id in new[] { "input.microphone", "gate.voice_command" } )
			check.True( CircuitMenu.Visible( id ) == offered, id + " in menus" + state );
		check.True( CircuitCatalog.Find( "display.sound_emitter" ).Matches( "voice speaker" ) == offered, "Voice speaker search" + state );
		check.True( CircuitChipSamples.Disabled( "Voice Controls" ) != offered, "Voice Controls sample" + state );
		check.True( CircuitChipSuggestions.Matches( "voice", CircuitChipLexer.Lex( "" ) ).Count == (offered ? 2 : 0), "voice completions" + state );
	}

	static void CheckRefusal( CircuitCheck check, CircuitTestRig rig, CircuitHostResult result, string label )
	{
		if ( result.Object.IsValid() ) rig.Keep( result.Object );
		check.True( !result.Ok && !result.Object.IsValid() && result.Reason == "circuit.voice.pending",
			label + " returns the pending refusal without an object" );
	}

	static void CheckEdit( CircuitCheck check, Connection caller, CircuitComponent part, string entry )
	{
		var before = part.CatalogId;
		var applied = false;
		var result = CircuitEdit.Apply( new CircuitEditRequest { Caller = caller, Target = part, Entry = entry, Scale = 1,
			Hooks = new CircuitPlaceHooks { Apply = ( target, settings ) => { applied = true; } } } );
		check.True( result == "circuit.voice.pending" && !applied && part.Active && part.CatalogId == before,
			before + " edit to " + entry + " is refused before changing the device" );
	}

	static void CheckSavedDevices( CircuitCheck check, CircuitTestRig rig, Connection caller )
	{
		var original = (CircuitMicrophone)rig.Spawn( "input.microphone" );
		original.Commands = "open hatch";
		var saved = original.GameObject.Serialize()?.AsObject();
		check.True( saved is not null, "synthetic microphone can be saved" );
		if ( saved is null ) return;
		// The untouched synthetic body has no wire carriers or other children.
		saved["__guid"] = JsonValue.Create( Guid.NewGuid() );
		foreach ( var component in saved["Components"].AsArray() )
			component["__guid"] = JsonValue.Create( Guid.NewGuid() );
		saved["Enabled"] = false;
		var root = rig.Keep( new GameObject( false, "circuit_test_pending_voice_restore" ) );
		using ( Game.ActiveScene.BatchGroup() )
			root.Deserialize( saved, new GameObject.DeserializeOptions { DisableScripts = true } );
		var mic = root.GetComponent<CircuitMicrophone>( true );
		check.True( mic.IsValid() && mic != original && mic.Commands == "open hatch",
			"saved microphone restores its own identity and configured phrase" );
		if ( !mic.IsValid() ) return;
		Ownable.Set( root, caller );
		root.Enabled = true;
		CheckEdit( check, caller, mic, "input.microphone" );
		var speaker = (CircuitVoiceSpeaker)rig.Spawn( "output.voice_speaker", Vector3.Forward * 24 );
		var gate = rig.Spawn( "gate.voice_command", Vector3.Forward * 48 );
		Ownable.Set( speaker.GameObject, caller );
		Ownable.Set( gate.GameObject, caller );
		check.Equal( null, rig.Wire( mic, "Source", speaker, "Source" ), "saved microphone retains its Entity port and routes" );
		rig.Feed( gate, "Enable", true );
		rig.Feed( gate, "Phrase", "open hatch" );
		check.Equal( null, rig.Wire( mic, "Source", gate, "Mic" ), "saved gate retains its microphone input" );
		rig.Run( 2, 0.02f );
		check.True( speaker.Source == mic, "speaker resolves the exact restored device" );

		var transport = CircuitVoiceTransport.Hooks();
		var receiver = transport.Client;
		var receipts = 0;
		var host = CircuitVoiceHost.Current();
		try
		{
			// Observe outbound authorization only. No reply can reach a capture or playback provider.
			transport.Client = new CircuitVoiceClientStand { ReceiveRule = message => receipts++ };
			host.Request( mic, "Record" );
			host.Request( mic, "Listen" );
			host.Request( speaker, "Play" );
			rig.Feed( mic, "Listen", true );
			rig.Feed( speaker, "Play", true );
			rig.Run( 2, 0.02f );
			check.Equal( 0, receipts, "direct and wired requests produced no consent offer" );
			check.True( !mic.Recording && !mic.Listening && !mic.Ready && !mic.Matched &&
				!speaker.Playing && !speaker.Ready && !CircuitTestRig.Bool( gate, "Matched" ),
				"saved Voice components stay idle without audio or command pulses" );
		}
		finally
		{
			try { host.Forget( mic ); }
			finally { transport.Client = receiver; }
		}
	}
}
