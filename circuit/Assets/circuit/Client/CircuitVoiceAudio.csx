/// <summary>
/// Local, optional game audio adapter. Only the local consent controller may start a
/// session. No automatic voice chat, microphone settings, transcript or storage here.
/// Each operation uses a fresh request ID. The provider must also bound its lifetime.
/// </summary>
public sealed class CircuitVoiceAudio
{
	const string Prefix = "Buildkit.Voice.v1.";
	Guid current;
	System.Action<Guid> stop;
	System.Func<Guid, byte[]> read;
	System.Func<Guid, int> match;
	System.Action<Guid, Vector3> move;
	int choices;
	// Unsigned mono PCM at 8 kHz, five seconds maximum.
	public const int MaxBytes = 40000;

	bool Reserve( Guid id )
	{
		if ( current != Guid.Empty || id == Guid.Empty || Game.ActiveScene?.Camera is null ) return false;
		stop = Game.Scripting.Globals.Get<System.Action<Guid>>( Prefix + "Stop", null );
		if ( stop is null ) return false;
		current = id;
		return true;
	}

	/// <summary>Record only the consenting player's isolated voice. Never record a mixer.</summary>
	public bool Record( Guid id ) => Begin( id, "", 0 );

	/// <summary>A separate one-shot, closed grammar request. Never pass an empty grammar.</summary>
	public bool Listen( Guid id, string commands )
	{
		if ( string.IsNullOrWhiteSpace( commands ) || !CircuitVoiceCommands.Valid( commands ) ) return false;
		var count = CircuitVoiceCommands.Count( commands );
		if ( count < 1 || count > CircuitVoiceCommands.MaxCommands ) return false;
		return Begin( id, commands.Replace( "\r\n", "\n" ).Replace( '\r', ',' ).Replace( '\n', ',' ), count );
	}

	bool Begin( Guid id, string grammar, int count )
	{
		try
		{
			if ( !Reserve( id ) ) return false;
			choices = count;
			if ( count == 0 ) read = Game.Scripting.Globals.Get<System.Func<Guid, byte[]>>( Prefix + "Read", null );
			else match = Game.Scripting.Globals.Get<System.Func<Guid, int>>( Prefix + "Match", null );
			var begin = Game.Scripting.Globals.Get<System.Func<Guid, string, bool>>( Prefix + "Begin", null );
			if ( begin is not null && (count == 0 ? read is not null : match is not null) &&
				begin( id, grammar ) && current == id ) return true;
		}
		catch ( Exception ) { }
		Stop( id );
		return false;
	}

	/// <summary>Null on failure, empty while pending. Caller owns the returned PCM and its erasure.</summary>
	public byte[] Read( Guid id )
	{
		if ( current != id || read is null ) return null;
		try
		{
			var data = read( id );
			if ( data is not null && data.Length <= MaxBytes && current == id )
			{
				if ( data.Length > 0 ) Stop( id );
				return data;
			}
			if ( data is not null )
				for ( int i = 0; i < data.Length; i++ ) data[i] = 0;
		}
		catch ( Exception ) { }
		Stop( id );
		return null;
	}

	/// <summary>Zero while pending, one-based configured command on success, negative on failure.</summary>
	public int Match( Guid id )
	{
		if ( current != id || match is null ) return -1;
		try
		{
			var result = match( id );
			if ( current != id ) return -1;
			if ( result == 0 ) return 0;
			if ( result > 0 && result <= choices )
			{
				Stop( id );
				return result;
			}
		}
		catch ( Exception ) { }
		Stop( id );
		return -1;
	}

	public bool Play( Guid id, Vector3 position, byte[] pcm )
	{
		if ( pcm is null || pcm.Length == 0 || pcm.Length > MaxBytes || !CircuitPlacement.IsFinite( position ) ) return false;
		try
		{
			if ( !Reserve( id ) ) return false;
			move = Game.Scripting.Globals.Get<System.Action<Guid, Vector3>>( Prefix + "Move", null );
			var play = Game.Scripting.Globals.Get<System.Func<Guid, Vector3, byte[], bool>>( Prefix + "Play", null );
			if ( move is not null && play is not null && play( id, position, pcm ) && current == id ) return true;
		}
		catch ( Exception ) { }
		Stop( id );
		return false;
	}

	public bool Move( Guid id, Vector3 position )
	{
		if ( current != id || move is null ) return false;
		try
		{
			if ( !CircuitPlacement.IsFinite( position ) ) { Stop( id ); return false; }
			move( id, position );
			return current == id;
		}
		catch ( Exception ) { Stop( id ); return false; }
	}

	public void Stop( Guid id )
	{
		if ( id == Guid.Empty || id != current ) return;
		var release = stop;
		current = Guid.Empty;
		stop = null;
		read = null;
		match = null;
		move = null;
		choices = 0;
		try { release?.Invoke( id ); }
		catch ( Exception ) { }
	}
}
