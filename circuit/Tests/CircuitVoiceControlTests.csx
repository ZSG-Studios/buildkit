using System.Text.Json.Nodes;

/// <summary>Wire may ask for voice actions. This fixture records requests without any audio provider.</summary>
public static class CircuitVoiceControlTests
{
	public static string Run()
	{
		var owner = Connection.Local;
		if ( !Networking.IsHost || owner is null || Connection.All.Count() != 1 )
			return "Requires a disposable solo host for synthetic voice controls.";

		var rig = new CircuitTestRig();
		var check = new CircuitCheck();
		var hooks = CircuitVoice.Hooks();
		var stand = new CircuitVoiceStand { Next = hooks.Host };
		hooks.Host = stand;
		var requests = new List<string>();
		var retired = new HashSet<CircuitComponent>();
		try
		{
			stand.RequestRule = ( part, action ) => requests.Add( part.CatalogId + "/" + action );
			stand.ForgetRule = part => retired.Add( part );
			var mic = (CircuitMicrophone)rig.Spawn( "input.microphone" );
			var speaker = (CircuitVoiceSpeaker)rig.Spawn( "output.voice_speaker", Vector3.Forward * 24 );
			Ownable.Set( mic.GameObject, owner );
			Ownable.Set( speaker.GameObject, owner );
			mic.Commands = "open hatch";

			check.True( mic.Output( "Source" )?.Entity == mic.GameObject,
				"the microphone advertises a device identity, not a clip" );
			check.Equal( null, rig.Wire( mic, "Source", speaker, "Source" ), "source travels through an Entity wire" );
			rig.Run( 2, 0.02f );
			check.True( speaker.Source == mic, "speaker resolves the wired microphone" );

			Pulse( rig, mic, "Record" );
			Pulse( rig, speaker, "Play" );
			check.True( requests.SequenceEqual( new[] { "input.microphone/Record", "output.voice_speaker/Play" } ),
				"held inputs each issue one bounded request with no raw command or clip payload" );
			check.True( !CircuitTestRig.Bool( mic, "Recording" ) && !CircuitTestRig.Bool( mic, "Ready" ) &&
				!CircuitTestRig.Bool( speaker, "Playing" ) && !CircuitTestRig.Bool( speaker, "Ready" ),
				"Wire requests alone cannot start recording or playback or create a ready clip" );

			Pulse( rig, mic, "Stop" );
			Pulse( rig, mic, "Clear" );
			Pulse( rig, mic, "Listen" );
			Pulse( rig, speaker, "Stop" );
			Pulse( rig, speaker, "Clear" );
			check.True( requests.Skip( 2 ).SequenceEqual( new[]
			{
				"input.microphone/Stop", "input.microphone/Clear", "input.microphone/Listen",
				"output.voice_speaker/Stop", "output.voice_speaker/Clear"
			} ), "only the expected control names reach the synthetic host callback" );
			check.True( !CircuitTestRig.Bool( mic, "Listening" ), "Listen over Wire does not start recognition" );

			var micBefore = mic.GameObject.Serialize()?.ToJsonString();
			var speakerBefore = speaker.GameObject.Serialize()?.ToJsonString();
			mic.Report( true, false );
			speaker.Report( true, true );
			rig.Run( 1, 0.02f );
			check.True( CircuitTestRig.Bool( mic, "Recording" ) && !CircuitTestRig.Bool( mic, "Ready" ) &&
				CircuitTestRig.Bool( speaker, "Playing" ) && CircuitTestRig.Bool( speaker, "Ready" ),
				"synthetic host callbacks publish status" );
			check.True( micBefore is not null && speakerBefore is not null &&
				micBefore == mic.GameObject.Serialize()?.ToJsonString() &&
				speakerBefore == speaker.GameObject.Serialize()?.ToJsonString(),
				"live recording, ready and playing state never changes saved data" );
			CheckRestore( check, rig, mic, requests );
			check.True( speaker.Source == mic, "restoring the snapshot preserves the original speaker's source" );

			mic.Enabled = false;
			check.True( speaker.Source is null, "an active speaker cannot resolve a disabled microphone" );
			speaker.Enabled = false;
			check.True( retired.Contains( mic ) && retired.Contains( speaker ), "disabling both devices retires their host sessions" );
			var count = requests.Count;
			rig.Run( 2, 0.02f );
			check.Equal( count, requests.Count, "retired devices do not replay pending requests" );
		}
		finally
		{
			try { rig.Dispose(); }
			finally
			{
				stand.RequestRule = null;
				stand.ForgetRule = null;
				hooks.Host = stand.Next;
			}
		}
		return check.Result();
	}

	static void CheckRestore( CircuitCheck check, CircuitTestRig rig, CircuitMicrophone original, List<string> requests )
	{
		var snapshot = original.GameObject.Serialize()?.AsObject();
		if ( snapshot is null )
		{
			check.True( false, "microphone has a restorable settings snapshot" );
			return;
		}
		RefreshIdentities( snapshot );
		snapshot["Enabled"] = false;
		var root = rig.Keep( new GameObject( false, "circuit_test_voice_restore" ) );
		using ( Game.ActiveScene.BatchGroup() )
			root.Deserialize( snapshot, new GameObject.DeserializeOptions { DisableScripts = true } );
		var copy = root.GetComponent<CircuitMicrophone>( true );
		check.True( copy.IsValid() && copy != original && copy.Commands == "open hatch", "configured phrase survives a fresh identity" );
		if ( !copy.IsValid() ) return;
		var count = requests.Count;
		root.Enabled = true;
		rig.Run( 2, 0.02f );
		check.True( !CircuitTestRig.Bool( copy, "Recording" ) && !CircuitTestRig.Bool( copy, "Listening" ) &&
			!CircuitTestRig.Bool( copy, "Ready" ) && !CircuitTestRig.Bool( copy, "Matched" ),
			"restored microphone starts idle without a clip or command pulse" );
		check.Equal( count, requests.Count, "restoring settings cannot replay a voice request" );
	}

	static void RefreshIdentities( JsonObject node )
	{
		node["__guid"] = JsonValue.Create( Guid.NewGuid() );
		if ( node["Components"] is JsonArray components )
		{
			foreach ( var item in components )
			{
				var component = item.AsObject();
				component["__guid"] = JsonValue.Create( Guid.NewGuid() );
				if ( node["Name"]?.ToString() != "circuit_link" ) continue;
				// This snapshot contains only the microphone side of the grouping pair.
				// The copied ManualLink must never retire or touch the original partner.
				component.Remove( "Body" );
				component.Remove( "SignalSource" );
				component.Remove( "SignalTarget" );
			}
		}
		if ( node["Children"] is JsonArray children )
			foreach ( var child in children )
				RefreshIdentities( child.AsObject() );
	}

	static void Pulse( CircuitTestRig rig, CircuitComponent part, string input )
	{
		rig.Feed( part, input, true );
		rig.Run( 2, 0.02f );
		rig.Feed( part, input, true );
		rig.Run( 2, 0.02f );
		rig.Feed( part, input, false );
		rig.Run( 1, 0.02f );
	}
}
