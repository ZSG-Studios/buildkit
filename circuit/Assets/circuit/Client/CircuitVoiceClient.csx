CircuitVoiceTransport.Hooks().Client = new CircuitVoiceClient();

/// <summary>A host offer can display a local decision. Only an accepted ticket can consume Begin.</summary>
public sealed class CircuitVoiceClient : CircuitVoiceClientLink
{
	readonly CircuitVoiceAudio audio = new();
	CircuitVoiceConsent panel;
	CircuitMicrophone mic;
	CircuitComponent device;
	Guid ticket, clip;
	string mode, phase, commands;
	double deadline, expiry;
	System.Func<Guid, Guid, string, int> prompt;
	System.Action<Guid> dismiss;
	byte[] buffer;
	int bytes, chunks;

	static bool Owned( CircuitComponent part ) => Connection.Local is not null && part.IsValid() &&
		part.Active && !part.GameObject.IsDestroyed && part.Scene == Game.ActiveScene && part.Owner == Connection.Local;

	bool Bound() => Owned( mic ) && Owned( device ) && Game.ActiveScene.Camera.IsValid() &&
		panel.IsValid() && panel.IsVisible && !Game.IsMainMenuVisible;

	public static string Grammar( byte[] data )
	{
		if ( data is null || data.Length < 1 || data.Length > CircuitVoiceCommands.MaxLength ) return null;
		var text = new System.Text.StringBuilder();
		foreach ( var b in data )
		{
			if ( b == 0 || b > 127 ) return null;
			text.Append( (char)b );
		}
		var value = text.ToString().Replace( "\r\n", "\n" ).Replace( '\r', ',' ).Replace( '\n', ',' );
		return CircuitVoiceCommands.Contains( value, 1 ) ? value : null;
	}

	static void Send( Guid id, string op, int index = 0, byte[] data = null )
	{
		if ( id != Guid.Empty ) CircuitVoiceTransport.Send( new CircuitVoiceMessage { Ticket = id, Op = op, Index = index, Data = data } );
	}

	static void Wipe( byte[] data )
	{
		if ( data is not null ) for ( int i = 0; i < data.Length; i++ ) data[i] = 0;
	}

	public override void Receive( CircuitVoiceMessage m )
	{
		if ( m is null || m.Ticket == Guid.Empty ) return;
		try
		{
			if ( m.Op == "Record" || m.Op == "Listen" || m.Op == "Play" )
			{
				if ( !CircuitVoice.Available() ) Send( m.Ticket, "Stop" );
				else Offer( m );
				return;
			}
			if ( m.Op == "Clear" && m.Ticket == clip ) { End( true ); return; }
			if ( m.Ticket != ticket ) return;
			if ( m.Op == "Clear" || m.Op == "Stop" ) { End( m.Op == "Clear" ); return; }
			if ( !Bound() || m.Device != device || m.Source != mic || RealTime.Now >= deadline ) { Cancel( true ); return; }
			if ( m.Op == "Begin" && phase == "accepted" )
			{
				phase = "active";
				deadline = RealTime.Now + 6;
				if ( mode == "Play" ) { buffer = new byte[CircuitVoiceAudio.MaxBytes]; return; }
				if ( mode == "Record" ) clip = Guid.Empty;
				Display( mode == "Record" ? "#circuit.voice.recording" : "#circuit.voice.listening" );
				if ( !(mode == "Record" ? audio.Record( ticket ) : audio.Listen( ticket, commands )) ) Failed();
				return;
			}
			if ( mode == "Play" && phase == "active" && buffer is not null && m.Index == chunks )
			{
				if ( m.Op == "Chunk" && chunks < 10 && m.Data is not null && m.Data.Length > 0 &&
					m.Data.Length <= 4096 && bytes + m.Data.Length <= buffer.Length )
				{
					foreach ( var b in m.Data ) buffer[bytes++] = b;
					chunks++;
					return;
				}
				if ( m.Op == "Finish" && bytes > 0 )
				{
					var pcm = new byte[bytes];
					for ( int i = 0; i < bytes; i++ ) pcm[i] = buffer[i];
					Wipe( buffer );
					buffer = null;
					try
					{
						if ( !audio.Play( ticket, device.WorldPosition, pcm ) ) { Failed(); return; }
						deadline = RealTime.Now + bytes / 8000.0 + 0.25;
						Display( "#circuit.voice.playing" );
					}
					finally { Wipe( pcm ); }
					return;
				}
			}
			Cancel( false );
		}
		catch { Cancel( true ); }
		finally { if ( m.Op == "Chunk" ) Wipe( m.Data ); }
	}

	void Offer( CircuitVoiceMessage m )
	{
		if ( ticket == m.Ticket ) return;
		var grammar = m.Op == "Listen" ? Grammar( m.Data ) : "";
		if ( ticket != Guid.Empty || !Owned( m.Source ) || !Owned( m.Device ) || grammar is null ||
			(clip != Guid.Empty && m.Source != mic) || Game.IsMainMenuVisible ||
			(m.Op == "Play" ? m.Device is not CircuitVoiceSpeaker || clip == Guid.Empty || RealTime.Now >= expiry : m.Device != m.Source) )
		{
			Send( m.Ticket, "Stop" );
			return;
		}
		mic = m.Source;
		device = m.Device;
		ticket = m.Ticket;
		mode = m.Op;
		commands = grammar;
		phase = "offer";
		deadline = RealTime.Now + 9.5;
		if ( !panel.IsValid() ) panel = CircuitVoiceConsent.Open( this );
		if ( mode != "Play" )
		{
			prompt = Game.Scripting.Globals.Get<System.Func<Guid, Guid, string, int>>( "Buildkit.Voice.v1.Prompt", null );
			dismiss = Game.Scripting.Globals.Get<System.Action<Guid>>( "Buildkit.Voice.v1.Stop", null );
			if ( prompt is null || dismiss is null ) { Failed(); return; }
		}
		Display( mode == "Play" ? "#circuit.voice.play" : mode == "Record" ? "#circuit.voice.record" : "#circuit.voice.listen" );
	}

	void Display( string key )
	{
		panel.ShowState( key, mic, device, ticket, clip, mode == "Play" && phase == "offer",
			ticket != Guid.Empty, clip != Guid.Empty || ticket != Guid.Empty );
	}

	// The panel's buttons, each naming the ticket it was shown for so a late press does nothing.
	public void Allow( Guid id )
	{
		if ( id == ticket ) Accept();
	}

	public void Stop( Guid id )
	{
		if ( id != Guid.Empty && ticket == id ) Cancel( false );
	}

	public void Revoke( Guid id, Guid saved )
	{
		if ( ticket == id && saved == clip ) Cancel( true );
	}

	void Accept()
	{
		if ( phase != "offer" || !Bound() || RealTime.Now >= deadline ) return;
		phase = "accepted";
		deadline = RealTime.Now + 2;
		Display( "#circuit.voice.waiting" );
		Send( ticket, "Accept" );
	}

	public void Tick( CircuitVoiceConsent view )
	{
		if ( view != panel ) return;
		try
		{
			if ( !Bound() || (clip != Guid.Empty && RealTime.Now >= expiry) ) { Cancel( true ); return; }
			if ( ticket == Guid.Empty ) return;
			if ( RealTime.Now >= deadline ) { Cancel( false ); return; }
			if ( phase == "offer" && mode != "Play" )
			{
				var id = ticket;
				var result = prompt( id, device.GameObject.Id, commands );
				if ( ticket != id ) return;
				if ( result == 1 ) Accept();
				else if ( result != 0 ) Cancel( false );
				return;
			}
			if ( phase != "active" ) return;
			if ( mode == "Play" )
			{
				if ( buffer is null && !audio.Move( ticket, device.WorldPosition ) ) Cancel( false );
				return;
			}
			if ( mode == "Listen" )
			{
				var index = audio.Match( ticket );
				if ( index == 0 ) return;
				if ( !CircuitVoiceCommands.Contains( commands, index ) ) { Cancel( false ); return; }
				phase = "done";
				Display( "#circuit.voice.waiting" );
				Send( ticket, "Match", index );
				return;
			}
			var data = audio.Read( ticket );
			if ( data is null ) { Failed(); return; }
			if ( data.Length == 0 ) return;
			try { Upload( ticket, data ); }
			finally { Wipe( data ); }
		}
		catch { Cancel( true ); }
	}

	void Upload( Guid id, byte[] data )
	{
		phase = "done";
		int index = 0;
		for ( int start = 0; start < data.Length; start += 4096 )
		{
			if ( ticket != id || !Bound() ) { if ( ticket == id ) Cancel( true ); return; }
			var part = new byte[Math.Min( 4096, data.Length - start )];
			for ( int i = 0; i < part.Length; i++ ) part[i] = data[start + i];
			try { Send( id, "Chunk", index++, part ); }
			finally { Wipe( part ); }
		}
		if ( ticket != id ) return;
		clip = id;
		expiry = RealTime.Now + 60;
		Display( "#circuit.voice.waiting" );
		Send( id, "Finish", index );
	}

	void Failed()
	{
		Cancel( false );
		CircuitNotice.Show( "circuit.voice.unavailable" );
	}

	public void Lost( CircuitVoiceConsent view )
	{
		if ( panel != view ) return;
		panel = null;
		Cancel( true );
	}

	void Cancel( bool erase )
	{
		var id = ticket;
		var prior = clip;
		End( erase );
		Send( id, erase ? "Revoke" : "Stop" );
		if ( erase && prior != id ) Send( prior, "Revoke" );
	}

	void End( bool erase )
	{
		var id = ticket;
		ticket = Guid.Empty;
		audio.Stop( id );
		try { dismiss?.Invoke( id ); } catch { }
		dismiss = null;
		prompt = null;
		Wipe( buffer );
		buffer = null;
		bytes = chunks = 0;
		mode = phase = commands = null;
		if ( !erase && clip != Guid.Empty && Owned( mic ) && panel.IsValid() )
		{
			device = mic;
			Display( "#circuit.voice.saved" );
			return;
		}
		clip = Guid.Empty;
		device = mic = null;
		if ( panel.IsValid() ) panel.CloseVoice();
		panel = null;
	}
}
