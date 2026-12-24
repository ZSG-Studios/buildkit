// Runs outside the editor (Run.ps1), compiled together with Code/Api against the engine's DLLs.
using System;
using System.Collections.Generic;
using Buildkit.Extender;

public static class ApiTests
{
	private static readonly List<string> _failures = new();
	private static readonly List<string> _warnings = new();
	private static Func<double> _realElapsed;
	private static string _case;

	private sealed class Ping { }

	public static int Main()
	{
		ExtenderLog.Warn = _warnings.Add;
		_realElapsed = Jobs.Queue.Elapsed;

		Case( "events run in order and replace by id", () =>
		{
			var seen = "";
			Events.On<Ping>( "a.late", _ => seen += "late ", 5 );
			Events.On<Ping>( "a.early", _ => seen += "old " );
			Events.On<Ping>( "a.early", _ => seen += "early ", -5 );
			Check( Events.Publish( new Ping() ) == 2, "expected 2 handlers" );
			Check( seen == "early late ", $"ran '{seen}'" );
		} );

		Case( "a broken handler warns once and others still run", () =>
		{
			var ran = 0;
			Events.On<Ping>( "a.bad", _ => throw new Exception( "boom" ) );
			Events.On<Ping>( "b.good", _ => ran++ );
			Events.Publish( new Ping() );
			Events.Publish( new Ping() );
			Check( ran == 2, "good handler was skipped" );
			Check( _warnings.Count == 1, $"{_warnings.Count} warnings" );
		} );

		Case( "Off and Dispose remove handlers, also during delivery", () =>
		{
			var ran = 0;
			IDisposable second = null;
			Events.On<Ping>( "a.first", _ => second.Dispose() );
			second = Events.On<Ping>( "a.second", _ => ran++ );
			Events.On<Ping>( "b.other", _ => ran += 10 );
			Events.Publish( new Ping() );
			Check( ran == 10, $"ran {ran}" );
			Events.Off( "b" );
			Events.Publish( new Ping() );
			Check( ran == 10, "Off left the handler" );
		} );

		Case( "addons cannot publish Extender events", () =>
		{
			var ran = 0;
			Events.On<HostStartedEvent>( "a.host", _ => ran++ );
			Throws<InvalidOperationException>( () => Events.Publish( new HostStartedEvent() ) );
			Check( ran == 0, "a faked event was delivered" );
			Events.Hub.Raise( new HostStartedEvent() );
			Check( ran == 1, "the real event was not delivered" );
		} );

		Case( "bad ids are refused", () =>
		{
			Throws<ArgumentException>( () => Events.On<Ping>( "noaddon", _ => { } ) );
			Throws<ArgumentException>( () => Events.Off( "a.b" ) );
			Throws<ArgumentException>( () => Jobs.Run( "", 1, ( x, _ ) => x, null ) );
		} );

		Case( "a stored dupe asked by identifier has an id, so a paste can be told from it", () =>
		{
			Check( SpawnFilter.Split( "dupe.workshop:1" ) == ("dupe", "1"), "workshop" );
			Check( SpawnFilter.Split( "dupe.local:2" ) == ("dupe", "2"), "local" );
			Check( SpawnFilter.Split( "dupe:3" ) == ("dupe", "3"), "no source" );
			using var rule = SpawnFilter.Deny( "t.dupes", r => r.Kind == "dupe" && r.Id is not null ? "pastes of the host's own only" : null );
			Check( SpawnFilter.Check( "dupe", "1" ) is not null, "a stored dupe is refused" );
			Check( SpawnFilter.Check( "dupe", "unknown" ) is not null, "a tool's paste is refused" );
			Check( SpawnFilter.Check( "dupe", null ) is null, "a paste by host code is not" );

			using var one = SpawnFilter.Deny( "t.dupe", r => r.Id == "123" ? "not this one" : null );
			rule.Dispose();
			foreach ( var spelling in new[] { "123", "00123", "+123", " 123 " } )
				Check( SpawnFilter.Check( "dupe", spelling ) is not null, $"refused however the id is written: '{spelling}'" );
		} );

		Case( "rules refuse with a reason and fail closed", () =>
		{
			Check( Rules.Check( "door.open" ) is null, "no rules must allow" );
			var locked = Rules.Deny( "a.locked", "door.open", _ => "Locked" );
			Rules.Deny( "b.allow", "door.open", _ => null, -1 );
			Rules.Deny( "a.locked", "door.open", _ => null );
			Check( Rules.Check( "door.open" ) == "Locked", "the same id replaced a rule" );
			Check( Rules.Check( "door.open" ) == "Locked", "an allow rule overrode a refusal" );
			Check( Rules.Check( "door.close" ) is null, "rule leaked to another action" );
			Addons.Release( "a" );
			Check( Rules.Check( "door.open" ) == "Locked", "Release removed a rule" );
			locked.Dispose();
			Check( Rules.Check( "door.open" ) is null, "the handle did not remove its rule" );
			var owner = new FakeObject();
			Rules.Deny( "a.owned", "door.open", _ => "Owned", 0, owner );
			owner.IsValid = false;
			Check( Rules.Check( "door.open" ) is null, "a dead owner's rule stayed" );
			Rules.Deny( "a.bad", "door.open", _ => throw new Exception( "boom" ) );
			Check( Rules.Check( "door.open" ) == Rules.FailedReason, "a throwing rule allowed" );
		} );

		Case( "a job runs and applies only when ticked", () =>
		{
			var worked = 0;
			var result = 0;
			var job = Jobs.Run( "a", 20, ( x, _ ) => { worked++; return x + 1; }, x => result = x );
			Check( job.State == JobState.Running && worked == 0 && result == 0, $"{job.State} before the tick" );
			Jobs.Queue.Tick();
			Check( worked == 1 && result == 21 && job.State == JobState.Done, $"result {result}, {job.State}" );
		} );

		Case( "each addon is limited and the queue refuses", () =>
		{
			Job last = null;
			for ( var i = 0; i < Jobs.MaxRunningPerAddon + Jobs.MaxQueuedPerAddon; i++ )
				last = Jobs.Run( "a", i, ( x, _ ) => x, null );
			Check( last.State == JobState.Queued, $"{last.State}" );
			Check( Jobs.Run( "a", 0, ( x, _ ) => x, null ).State == JobState.Refused, "queue was not limited" );
			Check( Jobs.Run( "b", 0, ( x, _ ) => x, null ).State == JobState.Running, "one addon starved another" );
		} );

		Case( "cancel stops waiting work and never applies", () =>
		{
			var worked = 0;
			var applied = 0;
			for ( var i = 0; i < 4; i++ ) Jobs.Run( "a", i, ( x, _ ) => ++worked, _ => applied++ );
			Jobs.Cancel( "a" );
			Jobs.Queue.Tick();
			Check( worked == 0 && applied == 0, $"worked {worked}, applied {applied}" );
			Check( Jobs.Pending( "a" ) == 0, $"{Jobs.Pending( "a" )} pending" );
		} );

		Case( "a failing job reports and does not apply", () =>
		{
			var applied = false;
			var job = Jobs.Run<int, int>( "a", 0, ( _, _ ) => throw new Exception( "boom" ), _ => applied = true );
			var other = Jobs.Run( "a", 1, ( x, _ ) => x, null );
			Jobs.Queue.Tick();
			Check( job.State == JobState.Failed && job.Error == "boom" && !applied, $"{job.State} {job.Error}" );
			Check( other.State == JobState.Done, "one failure stopped the rest" );
		} );

		Case( "one script cannot queue without bound", () =>
		{
			for ( var a = 0; a < 20; a++ )
				for ( var i = 0; i < 20; i++ ) Jobs.Run( "a" + a, i, ( x, _ ) => x, null );
			Check( Jobs.Run( "z", 0, ( x, _ ) => x, null ).State == JobState.Refused, "no total limit" );
		} );

		Case( "a receiving machine limits what it accepts", () =>
		{
			var now = 0.0;
			var window = new RateWindow( 2 ) { Now = () => now };
			Check( window.Take() && window.Take() && !window.Take(), "no limit" );
			now = 61;
			Check( window.Take(), "the window did not move" );
		} );

		Case( "a long job is spread over frames", () =>
		{
			Jobs.Queue.Elapsed = () => Jobs.FrameBudgetMs;
			int[] result = null;
			var items = new[] { 1, 2, 3 };
			var job = Jobs.Map( "a", items, x => x * 2, x => result = x );
			items[0] = 100;
			Jobs.Queue.Tick();
			Jobs.Queue.Tick();
			Check( result is null && job.State == JobState.Running, "one frame ran more than its time" );
			Jobs.Queue.Tick();
			Check( result is not null && string.Join( ",", result ) == "2,4,6", $"{job.State} {job.Error}" );
		} );

		Case( "jobs share a frame and steps stop on cancel", () =>
		{
			Jobs.Queue.Elapsed = () => Jobs.FrameBudgetMs;
			var first = 0;
			var second = 0;
			var done = 0;
			var endless = Jobs.Steps( "a", _ => ++first > 0, () => done++ );
			Jobs.Steps( "b", _ => ++second < 2, () => done++ );
			for ( var i = 0; i < 4; i++ ) Jobs.Queue.Tick();
			Check( first == 2 && second == 2 && done == 1, $"{first} {second} {done}" );
			endless.Cancel();
			Jobs.Queue.Tick();
			Check( first == 2 && done == 1 && endless.State == JobState.Cancelled, $"{first} {done} {endless.State}" );
		} );

		Case( "the real frame timer ends an endless job's turn", () =>
		{
			Jobs.Queue.Elapsed = _realElapsed;
			var steps = 0;
			var job = Jobs.Steps( "a", _ => ++steps < 200_000_000, null );
			Jobs.Queue.Tick();
			Check( steps > 0 && job.State == JobState.Running, $"{steps} {job.State}" );
		} );

		Case( "a job ends with the scene it started in", () =>
		{
			var scene = new FakeObject();
			Jobs.Queue.CurrentScene = () => scene;
			var ran = 0;
			var old = Jobs.Run( "a", 0, ( x, _ ) => ++ran, null );
			scene.IsValid = false;
			scene = new FakeObject();
			var next = Jobs.Run( "b", 0, ( x, _ ) => x, null );
			Jobs.Queue.Tick();
			Check( ran == 0 && old.State == JobState.Cancelled && next.State == JobState.Done, $"{ran} {old.State} {next.State}" );
		} );

		Case( "generated audio refuses bad input before the engine sees it", () =>
		{
			Throws<ArgumentException>( () => GeneratedAudio.FromPcm( "a.x", new byte[2], 7000 ) );
			Throws<ArgumentException>( () => GeneratedAudio.FromPcm( "a.x", new byte[2], 44100, 3 ) );
			Throws<ArgumentException>( () => GeneratedAudio.FromPcm( "a.x", new byte[2], 44100, 1, 24 ) );
			Throws<ArgumentException>( () => GeneratedAudio.FromPcm( "a.x", Array.Empty<byte>(), 44100 ) );
			Throws<ArgumentException>( () => GeneratedAudio.FromWav( "a.x", new byte[GeneratedAudio.MaxBytes + 1] ) );
			Throws<ArgumentException>( () => GeneratedAudio.FromOgg( "../x", new byte[2] ) );
			Throws<ArgumentException>( () => GeneratedAudio.CreateFeed( "a.x", 100 ) );
		} );

		Case( "score names are kept apart by addon", () =>
		{
			Check( Scores.Name( "a.kills", 1 ) == "a-kills", Scores.Name( "a.kills", 1 ) );
			Throws<ArgumentException>( () => Scores.Increment( "kills" ) );
			Throws<ArgumentException>( () => Scores.Set( "a.kills", double.NaN ) );
			Throws<ArgumentException>( () => Scores.Name( "a.b-c", 1 ) );

			ServiceGuard.Limits.Clear();
			ServiceGuard.Now = () => 0;
			for ( var i = 0; i < Scores.WritesPerMinute; i++ ) Scores.Gate.Allow( "stat", "a.kills", Scores.WritesPerMinute );
			Check( !Scores.Increment( "a.kills" ), "writes are not limited" );
			Check( Scores.Gate.Allow( "stat", "b.kills", Scores.WritesPerMinute ), "one addon used up another's limit" );
		} );

		Case( "a refusal names its rule and raises an event", () =>
		{
			string told = null;
			var times = 0;
			Events.On<RuleDeniedEvent>( "a.told", x =>
			{
				told = x.Denial.Rule;
				if ( ++times < 5 ) Rules.Check( "door.open" );
			} );
			Rules.Deny( "a.no", "door.open", _ => "No" );
			var denial = Rules.Ask( "door.open" );
			Check( denial?.Rule == "a.no" && denial.Reason == "No" && told == "a.no", $"{denial?.Rule} {told}" );
			Check( times == 1, $"told {times} times" );
		} );

		Case( "only the host sends text, within length and rate", () =>
		{
			ServiceGuard.Limits.Clear();
			ServiceGuard.Now = () => 0;
			ServiceGuard.IsHost = () => false;
			Check( HostSend.Gate.Allow( "t", "a", "hi", 10, 2 ) is null, "a client sent" );
			ServiceGuard.IsHost = () => true;
			Check( HostSend.Gate.Allow( "t", "a", "  ", 10, 2 ) is null, "empty text sent" );
			Check( HostSend.Gate.Allow( "t", "a", "abcdef", 3, 2 ) == "abc", "not cut" );
			HostSend.Gate.Allow( "t", "a", "x", 3, 2 );
			Check( HostSend.Gate.Allow( "t", "a", "x", 3, 2 ) is null, "no rate limit" );
		} );

		Case( "chat commands run, hide the message and respect rules", () =>
		{
			ServiceGuard.Limits.Clear();
			ServiceGuard.Now = () => 0;
			var got = "";
			ChatCommands.Add( "a.give", "give", ( _, words ) => got = string.Join( "|", words ) );
			ChatCommands.Add( "a.admin", "admin", ( _, _ ) => got = "admin", true );
			Check( !ChatCommands.Table.Handle( null, false, "p", "hello" ), "plain chat was hidden" );
			Check( !ChatCommands.Table.Handle( null, false, "p", "!nothing" ), "unknown command was hidden" );
			Check( ChatCommands.Table.Handle( null, false, "p", "!GIVE  a b" ) && got == "a|b", $"got {got}" );
			Check( ChatCommands.Table.Handle( null, false, "p", "!admin" ) && got == "a|b", "a client ran a host command" );
			Throws<InvalidOperationException>( () => ChatCommands.Add( "b.give", "give", ( _, _ ) => { } ) );
			Rules.Deny( "b.no", "chat.command", _ => "No" );
			got = "";
			ChatCommands.Table.Handle( null, false, "p", "!give x" );
			Check( got == "", "a refused command ran" );
			Rules.Book.Reset();
			for ( var i = 0; i < ChatCommands.PerPlayerPerMinute; i++ ) ChatCommands.Table.Handle( null, false, "q", "!give y" );
			got = "";
			ChatCommands.Table.Handle( null, false, "q", "!give z" );
			Check( got == "", "no per player limit" );
		} );

		Case( "Release drops everything an addon added", () =>
		{
			var ran = 0;
			Events.On<Ping>( "a.e", _ => ran++ );
			Rules.Deny( "a.r", "door.open", _ => "No" );
			ChatCommands.Add( "a.c", "go", ( _, _ ) => ran++ );
			var job = Jobs.Run( "a", 1, ( x, _ ) => x, _ => ran++ );
			Addons.Release( "a" );
			Events.Publish( new Ping() );
			Jobs.Queue.Tick();
			Check( ran == 0 && Rules.Check( "door.open" ) == "No" && job.State == JobState.Cancelled, $"ran {ran}, {job.State}" );
			Check( !ChatCommands.Table.Handle( null, true, "p", "!go" ), "the command stayed" );
		} );

		Case( "an owned chat command cannot be taken by naming its addon", () =>
		{
			var mine = new FakeObject();
			var ran = "";
			ChatCommands.Add( "a.c", "go", ( _, _ ) => ran = "a", owner: mine );
			ChatCommands.Off( "a" );
			Throws<InvalidOperationException>( () => ChatCommands.Add( "a.c", "go", ( _, _ ) => ran = "thief" ) );
			ChatCommands.Table.Handle( null, true, "p", "!go" );
			Check( ran == "a", $"ran {ran}" );
			mine.IsValid = false;
			Check( !ChatCommands.Table.Handle( null, true, "p", "!go" ), "outlived its owner" );
			ChatCommands.Add( "b.c", "go", ( _, _ ) => { } );
		} );

		Case( "object grants add access per right, and only on the host", () =>
		{
			ObjectAccess.Book.Hosting = () => true;
			bool Ask() => ObjectAccess.Book.Granted( null, null, null );
			Check( !Ask(), "granted with no grant" );
			ObjectAccess.Grant( "a.broken", _ => throw new Exception( "no" ) );
			Check( !Ask(), "a throwing grant allowed" );
			ObjectAccess.Grant( "a.delete", x => x.Right == "delete" );
			Check( !Ask(), "an edit was granted by a delete grant" );
			Check( ObjectAccess.Book.Allows( "delete", null, null, _ => Ask() ), "the delete grant was not asked" );
			Check( !ObjectAccess.Book.Allows( "break", null, null, _ => Ask() ), "delete let them break" );
			Rules.Deny( "b.keep", "sandbox.delete", _ => "No" );
			Check( !ObjectAccess.Book.Allows( "delete", null, null, _ => true ), "the veto was ignored" );
			Rules.Book.Reset();
			ObjectAccess.Book.Hosting = () => false;
			Check( !ObjectAccess.Book.Allows( "delete", null, null, _ => Ask() ), "granted off the host" );
			ObjectAccess.Book.Hosting = () => true;
			Addons.Release( "a" );
			Check( !ObjectAccess.Book.Allows( "delete", null, null, _ => Ask() ), "the grant survived Release" );
		} );

		Case( "the host game is asked first and addons cannot remove it", () =>
		{
			ObjectAccess.Book.Hosting = () => true;
			var said = "";
			HostGame.Api.Deny( "drn.no", "sandbox.spawn", _ => "Game" );
			HostGame.Api.On<Ping>( "drn.e", _ => said += "game " );
			Events.On<Ping>( "drn.e", _ => said += "addon", -100 );
			Rules.Deny( "drn.no", "sandbox.spawn", _ => "Addon" );
			Check( Rules.Check( "sandbox.spawn" ) == "Game", "an addon answered first" );
			Events.Publish( new Ping() );
			Check( said == "game addon", said );
			Addons.Release( "drn" );
			said = "";
			Events.Publish( new Ping() );
			Check( said == "game " && Rules.Check( "sandbox.spawn" ) == "Game", "Release removed the game's own" );

			ObjectAccess.Grant( "a.all", _ => true );
			Check( ObjectAccess.Book.Granted( null, null, null ), "the addon grant was not asked" );
			HostGame.Api.Deny( "drn.strict", "sandbox.grant", _ => "No" );
			Check( !ObjectAccess.Book.Granted( null, null, null ), "the game could not refuse an addon grant" );
			HostGame.Api.Grant( "drn.staff", _ => true );
			Check( ObjectAccess.Book.Granted( null, null, null ), "the game grant was not asked" );

			Rules.Book.Reset();
			HostOptions.SandboxRules = false;
			Rules.Deny( "a.no", "sandbox.spawn", _ => "Addon" );
			Rules.Deny( "a.own", "door.open", _ => "Addon" );
			Check( Rules.Check( "sandbox.spawn" ) is null && Rules.Check( "door.open" ) == "Addon", "the switch is wrong" );
		} );

		Case( "bad mesh data is refused", () =>
		{
			var triangle = new[] { new Vector3( 0, 0, 0 ), new Vector3( 1, 0, 0 ), new Vector3( 0, 1, 0 ) };
			MeshCheck.Require( triangle, new[] { 0, 1, 2 } );
			Throws<ArgumentException>( () => MeshCheck.Require( triangle, new[] { 0, 1, 3 } ) );
			Throws<ArgumentException>( () => MeshCheck.Require( triangle, new[] { 0, 1 } ) );
			Throws<ArgumentException>( () => MeshCheck.Require( new Vector3[MeshCheck.MaxVertices + 1], new[] { 0, 1, 2 } ) );
			triangle[0] = new Vector3( float.NaN, 0, 0 );
			Throws<ArgumentException>( () => MeshCheck.Require( triangle, new[] { 0, 1, 2 } ) );
		} );

		Case( "voice needs the player's consent and one listener at a time", () =>
		{
			var mic = new FakeMic();
			mic.Allowed = false;
			Check( !VoiceToText.Listen( "a", null, _ => { } ) && mic.Starts == 0, "listened without consent" );
			mic.Allowed = true;
			mic.Busy = true;
			Check( !VoiceToText.Listen( "a", null, _ => { } ) && mic.Starts == 0, "took a busy microphone" );
			mic.Busy = false;
			Check( VoiceToText.Listen( "a", null, _ => { } ), "refused" );
			mic.Busy = false;
			Check( !VoiceToText.Listen( "b", null, _ => { } ), "two at once" );
			Throws<ArgumentException>( () => VoiceToText.Listen( "a", Array.Empty<string>(), _ => { } ) );
			Throws<ArgumentException>( () => VoiceToText.Listen( "a", new[] { "a;b" }, _ => { } ) );
		} );

		Case( "voice results arrive on the tick, once", () =>
		{
			var mic = new FakeMic();
			var heard = new List<VoiceResult>();
			VoiceToText.Listen( "a", new[] { " Lights on ", "off" }, heard.Add );
			Check( string.Join( "|", mic.Choices ) == "Lights on|off", "phrases" );
			mic.Say( "lights on", 0.9f );
			Check( heard.Count == 0, "delivered off the main thread" );
			VoiceToText.Listener.Tick();
			VoiceToText.Listener.Tick();
			Check( heard.Count == 1 && heard[0].Matched && heard[0].Index == 0 && heard[0].Text == "Lights on" && mic.Stops == 0, $"{heard.Count}" );

			VoiceToText.Listen( "a", new[] { "off" }, heard.Add );
			mic.Say( "off", 0.3f );
			VoiceToText.Listener.Tick();
			Check( !heard[1].Matched && heard[1].Text == "", "an unsure command matched" );

			VoiceToText.Listen( "a", null, heard.Add );
			mic.Say( "open the door", 0.3f );
			VoiceToText.Listener.Tick();
			Check( heard[2].Matched && heard[2].Text == "open the door", "dictation" );
		} );

		Case( "a voice result from another thread reaches the addon on the ticking thread", () =>
		{
			var mic = new FakeMic();
			var main = Environment.CurrentManagedThreadId;
			var on = 0;
			VoiceToText.Listen( "a", null, _ => on = Environment.CurrentManagedThreadId );
			var recognizer = new System.Threading.Thread( () => mic.Say( "hello", 1 ) );
			recognizer.Start();
			recognizer.Join();
			Check( on == 0, "called on the recognizer's thread" );
			VoiceToText.Listener.Tick();
			Check( on == main, $"thread {on}, not {main}" );
		} );

		Case( "voice ends on silence, release, a new scene or a withdrawn consent", () =>
		{
			var mic = new FakeMic();
			var heard = new List<VoiceResult>();
			VoiceToText.Listen( "a", null, heard.Add );
			VoiceToText.Listener.Tick();
			mic.Time += VoiceToText.Seconds;
			VoiceToText.Listener.Tick();
			Check( heard.Count == 1 && !heard[0].Matched && mic.Stops == 1, "no time limit" );

			VoiceToText.Listen( "a", null, heard.Add );
			Addons.Release( "a" );
			mic.Say( "late", 1 );
			VoiceToText.Listener.Tick();
			Check( heard.Count == 1 && mic.Stops == 2, "release kept listening" );

			var scene = new FakeObject();
			VoiceToText.Listener.CurrentScene = () => scene;
			VoiceToText.Listen( "a", null, heard.Add );
			scene.IsValid = false;
			VoiceToText.Listener.Tick();
			Check( heard.Count == 1 && mic.Stops == 3, "outlived its scene" );
			scene.IsValid = true;

			VoiceToText.Listen( "a", null, heard.Add );
			mic.Say( "secret", 1 );
			mic.Allowed = false;
			VoiceToText.Listener.Tick();
			Check( heard.Count == 2 && !heard[1].Matched && heard[1].Text == "", "passed on after consent was withdrawn" );
		} );

		foreach ( var failure in _failures ) Console.WriteLine( "FAIL " + failure );
		Console.WriteLine( _failures.Count == 0 ? "PASS all Extender API cases" : $"{_failures.Count} failure(s)" );
		return _failures.Count == 0 ? 0 : 1;
	}

	private sealed class FakeObject : Sandbox.IValid
	{
		public bool IsValid { get; set; } = true;
	}

	private sealed class FakeMic
	{
		public bool Allowed = true, Busy;
		public int Starts, Stops;
		public double Time;
		public string[] Choices;
		private Sandbox.Speech.Recognition.OnSpeechResult _callback;

		public FakeMic()
		{
			var listener = VoiceToText.Listener;
			var scene = new FakeObject();
			listener.Supported = () => true;
			listener.Allowed = () => Allowed;
			listener.Busy = () => Busy;
			listener.Now = () => Time;
			listener.CurrentScene = () => scene;
			listener.Start = ( callback, choices ) => { Starts++; Busy = true; _callback = callback; Choices = choices is null ? null : new List<string>( choices ).ToArray(); };
			listener.Stop = () => { Stops++; Busy = false; };
		}

		public void Say( string text, float confidence )
		{
			Busy = false;
			_callback( new Sandbox.Speech.SpeechRecognitionResult { Success = true, Text = text, Confidence = confidence } );
		}
	}

	private static void Case( string name, Action test )
	{
		_case = name;

		// Finish anything the last case left running, then start clean.
		Jobs.Queue.Reset();
		VoiceToText.Listener.Reset();
		ServiceGuard.Limits.Clear();
		Events.Hub.Reset();
		Rules.Book.Reset();
		ChatCommands.Table.Reset();
		HostOptions.SandboxRules = HostOptions.AddonGrants = true;
		ObjectAccess.Book.Reset();
		_warnings.Clear();
		// Time stands still, so a tick finishes everything.
		Jobs.Queue.Elapsed = () => 0;
		Jobs.Queue.CurrentScene = () => null;

		try { test(); }
		catch ( Exception e ) { _failures.Add( $"{name}: {e.GetType().Name}: {e.Message}" ); }
	}

	private static void Check( bool ok, string detail )
	{
		if ( !ok ) _failures.Add( $"{_case}: {detail}" );
	}

	private static void Throws<T>( Action action ) where T : Exception
	{
		try { action(); }
		catch ( T ) { return; }

		_failures.Add( $"{_case}: expected {typeof( T ).Name}" );
	}
}
