CircuitVoice.Hooks().Host = new CircuitVoiceServer();
CircuitVoiceTransport.Hooks().Host = new CircuitVoiceServerLink();

/// <summary>Single-use owner receipts. Only the requesting owner may hear the clip.</summary>
public sealed class CircuitVoiceHost
{
	static readonly CircuitVoiceHost host = new();
	public static CircuitVoiceHost Current() => host;
	readonly Dictionary<Guid, CircuitVoiceSession> sessions = new();
	double sweepAt;
	bool checking;

	bool CurrentSlot( CircuitVoiceSession s ) => sessions.TryGetValue( s.OwnerId, out var slot ) && slot == s;

	bool Check( CircuitVoiceSession s )
	{
		if ( checking ) return false;
		checking = true;
		try { return s.Allowed() && CurrentSlot( s ); }
		catch ( Exception ) { return false; }
		finally { checking = false; }
	}

	void Send( CircuitVoiceSession s, string op, int index = 0, byte[] data = null )
	{
		CircuitVoiceTransport.Deliver( s.Caller, new CircuitVoiceMessage {
			Device = s.Device, Source = s.Source, Ticket = s.Ticket, Op = op, Index = index, Data = data } );
	}

	void End( CircuitVoiceSession s, bool erase )
	{
		if ( !CurrentSlot( s ) ) return;
		var ticket = erase && s.Ticket == Guid.Empty ? s.ClipTicket : s.Ticket;
		var device = s.Device;
		s.Ticket = Guid.Empty;
		if ( erase || (s.Mode == "Record" && s.Accepted && s.ClipUntil == 0) ) s.Erase();
		s.Accepted = false;
		s.Mode = "";
		s.Until = 0;
		s.Device = s.Source;
		if ( device is CircuitVoiceSpeaker speaker && speaker.IsValid() ) speaker.Report( false, false );
		if ( s.Source.IsValid() ) s.Source.Report( false, s.ClipUntil > RealTime.Now );
		if ( ticket != Guid.Empty )
			CircuitVoiceTransport.Deliver( s.Caller, new CircuitVoiceMessage {
				Device = device, Source = s.Source, Ticket = ticket, Op = erase ? "Clear" : "Stop" } );
	}

	void Drop( CircuitVoiceSession s )
	{
		if ( !CurrentSlot( s ) ) return;
		sessions.Remove( s.OwnerId );
		var ticket = s.Ticket == Guid.Empty ? s.ClipTicket : s.Ticket;
		s.Erase();
		if ( s.Device is CircuitVoiceSpeaker speaker && speaker.IsValid() ) speaker.Report( false, false );
		if ( s.Source.IsValid() ) s.Source.Report( false, false );
		if ( ticket != Guid.Empty )
			CircuitVoiceTransport.Deliver( s.Caller, new CircuitVoiceMessage {
				Device = s.Device, Source = s.Source, Ticket = ticket, Op = "Clear" } );
	}

	public void Reset()
	{
		foreach ( var s in sessions.Values.ToArray() ) Drop( s );
		sweepAt = 0;
	}

	public void Forget( CircuitComponent device )
	{
		if ( device is null || sessions.Count == 0 ) return;
		foreach ( var s in sessions.Values.ToArray() )
			if ( s.Source == device || s.Device == device ) Drop( s );
	}

	public void Request( CircuitComponent device, string op )
	{
		if ( !CircuitVoice.Available() || !Networking.IsHost || checking || !device.IsValid() || !device.Active ) return;
		var caller = device.Owner;
		if ( caller is null || caller.Id == Guid.Empty || Connection.Find( caller.Id ) != caller ) return;
		var mic = device is CircuitVoiceSpeaker speaker ? speaker.Source : device as CircuitMicrophone;
		if ( !mic.IsValid() || mic.Owner != caller ) return;
		var now = RealTime.Now;
		sessions.TryGetValue( caller.Id, out var s );
		if ( op == "Stop" || op == "Clear" )
		{
			if ( s is null || caller != s.Caller || s.Source != mic ) return;
			if ( device != mic && device != s.Device && (op != "Clear" || !CircuitServerAdapter.CanBuild( caller, device.GameObject )) ) return;
			End( s, op == "Clear" );
			return;
		}
		if ( device == mic ? op != "Record" && op != "Listen" : op != "Play" ) return;
		if ( op == "Listen" && CircuitVoiceCommands.Count( mic.Commands ) == 0 ) return;
		if ( s is not null && (s.Ticket != Guid.Empty || now < s.NextPrompt || s.Caller != caller) ) return;
		if ( op == "Play" && (s is null || s.Source != mic || s.ClipUntil <= now) ) return;
		if ( s is null )
		{
			if ( sessions.Count >= 16 ) return;
			s = new CircuitVoiceSession { Caller = caller, OwnerId = caller.Id };
			sessions.Add( caller.Id, s );
		}
		if ( s.Source != mic && s.ClipUntil > 0 ) return;
		s.Source = mic;
		s.Device = device;
		s.Commands = mic.Commands;
		s.NextPrompt = now + 5;
		if ( !Check( s ) ) { Drop( s ); return; }
		s.Ticket = Guid.NewGuid();
		s.Mode = op;
		s.Until = now + 10;
		s.Cursor = 0;
		// The validated command grammar is ASCII. Bind the exact list to this private offer.
		byte[] offer = null;
		if ( op == "Listen" )
		{
			offer = new byte[s.Commands.Length];
			for ( int i = 0; i < offer.Length; i++ ) offer[i] = (byte)s.Commands[i];
		}
		Send( s, op, 0, offer );
	}

	public void Submit( Connection caller, CircuitVoiceMessage m )
	{
		if ( !CircuitVoice.Available() || !Networking.IsHost || checking || caller is null || m is null || m.Ticket == Guid.Empty ||
			!sessions.TryGetValue( caller.Id, out var s ) || caller != s.Caller ) return;
		if ( m.Ticket == s.ClipTicket && (m.Op == "Revoke" || m.Op == "Clear") ) { End( s, true ); return; }
		if ( s.Ticket != m.Ticket ) return;
		var now = RealTime.Now;
		if ( m.Op == "Revoke" || m.Op == "Clear" ) { End( s, true ); return; }
		if ( m.Op == "Stop" ) { End( s, false ); return; }
		if ( now >= s.Until || (s.ClipUntil > 0 && now >= s.ClipUntil) ) { Drop( s ); return; }
		var size = m.Data?.Length ?? 0;
		if ( now >= s.Window ) { s.Window = now + 1; s.Packets = 0; s.Traffic = 0; }
		if ( ++s.Packets > 16 || size > 4096 || (s.Traffic += size) > 40000 ||
			(m.Op != "Chunk" && size != 0) || !Check( s ) || s.Ticket != m.Ticket ) { Drop( s ); return; }
		if ( !s.Accepted )
		{
			if ( m.Op != "Accept" || m.Index != 0 ) { Drop( s ); return; }
			s.Accepted = true;
			s.Until = now + 7;
			if ( s.Mode == "Record" ) s.Erase();
			s.Source.Report( s.Mode == "Record", s.ClipUntil > now, s.Mode == "Listen" );
			if ( s.Device is CircuitVoiceSpeaker speaker ) speaker.Report( true, true );
			if ( s.Ticket == m.Ticket && CurrentSlot( s ) ) Send( s, "Begin" );
			return;
		}
		if ( s.Mode == "Listen" && m.Op == "Match" && CircuitVoiceCommands.Contains( s.Commands, m.Index ) )
		{
			s.Mode = "Pulse";
			// Let Think complete the simulated pulse within the original consent deadline.
			if ( !s.Source.Match( m.Index ) ) End( s, false );
			return;
		}
		if ( s.Mode == "Record" && m.Index == s.Clip.Count )
		{
			if ( m.Op == "Chunk" && size > 0 && s.Bytes + size <= 40000 && s.Clip.Count < 10 )
			{
				var copy = new byte[size];
				for ( int i = 0; i < size; i++ ) copy[i] = m.Data[i];
				s.Clip.Add( copy );
				s.Bytes += size;
				return;
			}
			if ( m.Op == "Finish" && s.Bytes > 0 )
			{
				s.ClipTicket = s.Ticket;
				s.ClipUntil = now + 60;
				End( s, false );
				return;
			}
		}
		Drop( s );
	}

	public void Sweep()
	{
		if ( sessions.Count == 0 || checking ) return;
		if ( !CircuitVoice.Available() ) { Reset(); return; }
		if ( RealTime.Now < sweepAt ) return;
		var now = RealTime.Now;
		sweepAt = now + 0.05;
		foreach ( var s in sessions.Values.ToArray() )
		{
			if ( !CurrentSlot( s ) ) continue;
			if ( !s.Bound() || (s.ClipUntil > 0 && now >= s.ClipUntil) ) { Drop( s ); continue; }
			if ( s.Ticket == Guid.Empty && s.ClipUntil == 0 && now >= s.NextPrompt ) { Drop( s ); continue; }
			if ( s.Mode == "Pulse" && !s.Source.Matched ) { End( s, false ); continue; }
			if ( s.Ticket != Guid.Empty && now >= s.Until ) { End( s, false ); continue; }
			var sending = s.Mode == "Play" && s.Accepted && s.Cursor <= s.Clip.Count;
			if ( sending || now >= s.NextCheck )
			{
				s.NextCheck = now + 0.5;
				if ( !Check( s ) ) { Drop( s ); continue; }
			}
			if ( !sending || s.Mode != "Play" || !s.Accepted || !CurrentSlot( s ) ) continue;
			int index = s.Cursor++;
			if ( index == s.Clip.Count ) Send( s, "Finish", index );
			else
			{
				var source = s.Clip[index];
				var data = new byte[source.Length];
				for ( int i = 0; i < source.Length; i++ ) data[i] = source[i];
				Send( s, "Chunk", index, data );
			}
		}
	}
}

public sealed class CircuitVoiceServer : CircuitVoiceApi
{
	public override void Request( CircuitComponent device, string op ) => CircuitVoiceHost.Current().Request( device, op );
	public override void Forget( CircuitComponent device ) => CircuitVoiceHost.Current().Forget( device );
}

public sealed class CircuitVoiceServerLink : CircuitVoiceHostLink
{
	public override void Submit( Connection caller, CircuitVoiceMessage m ) => CircuitVoiceHost.Current().Submit( caller, m );
}
