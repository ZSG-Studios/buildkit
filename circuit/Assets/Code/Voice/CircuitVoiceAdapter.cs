using System;
using Sandbox;

namespace Buildkit.Circuit.Voice;

/// <summary>
/// Required client integration for Circuit microphone capture and recognition. Install once on each
/// client after scripting starts. Use a full-screen HUD root or supply a game prompt.
/// Poll returns 0 while waiting, 1 on a fresh local click and -1 to refuse.
/// Games using Listen must reserve the engine's single recognizer exclusively.
/// </summary>
public sealed class CircuitVoiceAdapter : GameObjectSystem<CircuitVoiceAdapter>
{
	const string Prefix = "Buildkit.Voice.v1.";
	VoicePermission permission;
	Guid current;
	double started;
	bool checking;
	VoiceRecording recording;
	VoicePlayback playback;
	VoiceChoice choice;
	ScriptStore store;

	public CircuitVoiceAdapter( Scene scene ) : base( scene ) { }

	public static bool Install( Scene scene, Sandbox.UI.Panel hud )
	{
		if ( !hud.IsValid() ) return false;
		var prompt = new VoicePrompt( hud );
		return Install( scene, prompt.Poll, prompt.Dismiss );
	}

	public static bool Install( Scene scene, Func<Guid, Guid, string, int> poll, Action<Guid> dismiss )
	{
		if ( scene is null || scene != Game.ActiveScene || scene.IsEditor || Application.IsHeadless || poll is null || dismiss is null ) return false;
		var adapter = Get( scene );
		if ( adapter is null || adapter.permission is not null ) return false;
		adapter.Bind( new VoicePermission( poll, dismiss ) );
		return true;
	}

	void Bind( VoicePermission gate )
	{
		store = Game.Scripting.Globals;
		store.Set<Func<Guid, Guid, string, int>>( Prefix + "Prompt", Prompt );
		store.Set<Func<Guid, string, bool>>( Prefix + "Begin", Begin );
		store.Set<Func<Guid, byte[]>>( Prefix + "Read", Read );
		store.Set<Func<Guid, int>>( Prefix + "Match", Match );
		store.Set<Action<Guid>>( Prefix + "Stop", Stop );
		store.Set<Func<Guid, Vector3, byte[], bool>>( Prefix + "Play", Play );
		store.Set<Action<Guid, Vector3>>( Prefix + "Move", Move );
		Listen( Stage.StartUpdate, 0, Tick, "Circuit local voice" );
		permission = gate;
	}

	bool Available => permission is not null && Scene == Game.ActiveScene && Scene.Camera.IsValid() && Connection.Local is not null;

	int Prompt( Guid id, Guid device, string commands )
	{
		if ( checking || !Available || current != Guid.Empty ) return -1;
		checking = true;
		try { return permission.Ask( id, device, commands ); }
		finally { checking = false; }
	}

	bool Begin( Guid id, string commands )
	{
		if ( checking || !Available || id == Guid.Empty || current != Guid.Empty || commands is null ) return false;
		var phrases = commands.Length == 0 ? null : VoiceChoice.Parse( commands );
		if ( commands.Length != 0 && phrases is null ) return false;
		checking = true;
		try
		{
			if ( !permission.Consume( id, commands ) || !Available || current != Guid.Empty ) return false;
			current = id;
			started = RealTime.NowDouble;
			if ( phrases is null )
			{
				recording = new VoiceRecording();
				if ( recording.Start( Scene ) ) return true;
			}
			else
			{
				choice = new VoiceChoice();
				if ( choice.Start( phrases ) ) return true;
			}
		}
		catch ( Exception ) { }
		finally { checking = false; }
		Stop( id );
		return false;
	}

	byte[] Read( Guid id )
	{
		if ( recording is null || current != id || !Available || !recording.Valid ) return null;
		if ( RealTime.NowDouble - started < 4.8 ) return Array.Empty<byte>();
		var data = recording.Finish( true );
		Stop( id );
		return data;
	}

	int Match( Guid id )
	{
		if ( choice is null || current != id || !Available || RealTime.NowDouble - started >= 5 ) return -1;
		var result = choice.Result;
		if ( result != 0 ) Stop( id );
		return result;
	}

	bool Play( Guid id, Vector3 position, byte[] pcm )
	{
		if ( checking || !Available || current != Guid.Empty || id == Guid.Empty || !VoicePlayback.Valid( position )
			|| pcm is null || pcm.Length is 0 or > VoiceTap.Capacity ) return false;
		current = id;
		started = RealTime.NowDouble;
		try
		{
			playback = new VoicePlayback();
			if ( playback.Start( position, pcm ) ) return true;
		}
		catch ( Exception ) { }
		Stop( id );
		return false;
	}

	void Move( Guid id, Vector3 position )
	{
		if ( id != current || playback is null ) return;
		if ( VoicePlayback.Valid( position ) ) playback.Handle.Position = position;
		else Stop( id );
	}

	void Tick()
	{
		permission?.Tick( Available );
		if ( current == Guid.Empty ) return;
		recording?.Update();
		if ( !Available || RealTime.NowDouble - started >= (playback is null ? 5 : 6)
			|| recording is { Valid: false } || (playback is not null && !playback.Pump()) ) Stop( current );
	}

	public void Stop( Guid id )
	{
		permission?.Cancel( id );
		if ( id == Guid.Empty || id != current ) return;
		current = Guid.Empty;
		recording?.Finish( false );
		recording = null;
		playback?.Dispose();
		playback = null;
		choice?.Dispose();
		choice = null;
	}

	public override void Dispose()
	{
		permission?.Tick( false );
		permission = null;
		Stop( current );
		try
		{
			if ( store is not null && store.Get<Func<Guid, string, bool>>( Prefix + "Begin", null ) == Begin )
			{
				store.Set<Func<Guid, Guid, string, int>>( Prefix + "Prompt", null );
				store.Set<Func<Guid, string, bool>>( Prefix + "Begin", null );
				store.Set<Func<Guid, byte[]>>( Prefix + "Read", null );
				store.Set<Func<Guid, int>>( Prefix + "Match", null );
				store.Set<Action<Guid>>( Prefix + "Stop", null );
				store.Set<Func<Guid, Vector3, byte[], bool>>( Prefix + "Play", null );
				store.Set<Action<Guid, Vector3>>( Prefix + "Move", null );
			}
		}
		// ScriptStore access throws InvalidOperationException when the game context has already ended.
		catch ( InvalidOperationException ) { }
		finally { store = null; base.Dispose(); }
	}
}
