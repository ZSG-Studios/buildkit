var keypadServer = new CircuitKeypadServer();
CircuitKeypadHost.Hooks().Host = keypadServer;

/// <summary>One record per configured pad. No PIN on any component, save or network property.</summary>
public sealed class CircuitKeypadServer : CircuitKeypadHostApi
{
	readonly Dictionary<CircuitKeypad, CircuitKeypadSession> sessions = new();

	public override void Forget( CircuitKeypad pad ) => sessions.Remove( pad );

	public override void Submit( CircuitKeypadRequest req ) => Submit( req.Pad, req.Caller, req.Action, req.Entry, req.FromWorld );

	public void Submit( CircuitKeypad pad, Connection caller, int action, int entry, bool fromWorld )
	{
		if ( !Networking.IsHost || caller is null || !pad.IsValid() || !pad.Active ) return;
		var start = CircuitClock.Now();
		try
		{
			var press = CircuitHost.Hooks().Press;
			if ( CircuitHost.Hooks().Host is null || !press( pad, caller ) ) return;
			// The RPC always requires a physical press. Only trusted host calls lack a ray.
			if ( fromWorld )
			{
				var pawn = CircuitChipSystem.PlayerObject( caller );
				if ( !pawn.IsValid() || action < 0 || action > CircuitKeypad.Reset ) return;
				if ( CircuitKeypad.ActionFor( pad.AimedKey( pawn.GetComponent<Player>() ) ) != action ) return;
			}
			var owner = pad.GameObject.Root.GetComponent<Ownable>()?.Owner;
			sessions.TryGetValue( pad, out var session );
			if ( session is not null && (owner is null || session.Owner != owner.Id) )
			{
				Forget( pad );
				pad.Pulse( 0, Guid.Empty );
				session = null;
			}
			if ( owner is null || owner.Id == Guid.Empty ) return;
			var wired = CircuitPinWire.Read( pad );
			if ( session is not null ) session.Wired = wired;
			if ( action == CircuitKeypad.Reset || action == CircuitKeypad.Configure )
			{
				if ( caller.Id != owner.Id ) return;
				if ( wired is not null )
				{
					pad.Reply( caller, CircuitKeypadInput.WiredPin );
					return;
				}
				if ( action == CircuitKeypad.Reset ) Forget( pad );
				else
				{
					if ( !CircuitKeypadSession.Valid( entry ) ) return;
					sessions[pad] = new CircuitKeypadSession( owner.Id, entry );
				}
				pad.Pulse( 0, Guid.Empty );
				pad.Reply( caller, action == CircuitKeypad.Reset ? 3 : 2 );
				return;
			}
			if ( action != CircuitKeypad.Enter ) return;
			if ( !pad.Admit( caller ) )
			{
				pad.Pulse( -1, owner.Id );
				pad.Reply( caller, -1 );
				return;
			}
			if ( wired is not null && session is null )
				sessions[pad] = session = new CircuitKeypadSession( owner.Id, 0 ) { Wired = wired };
			if ( session is null || (wired is null && !session.Usable) ) return;
			var automatic = fromWorld && entry == 0;
			if ( automatic && wired == 0 && caller.Id != owner.Id )
			{
				pad.Pulse( -1, owner.Id );
				pad.Reply( caller, -1 );
				return;
			}
			if ( automatic && (!CircuitKeypadAccess.Allows( caller, pad.GameObject.Root ) ||
				!pad.IsValid() || !pad.Active || pad.GameObject.Root.GetComponent<Ownable>()?.Owner != owner ||
				!sessions.TryGetValue( pad, out var current ) || current != session) ) return;
			var result = !automatic ? session.Attempt( entry, Time.NowDouble ) :
				wired == 0 ? session.AttemptOwner( Time.NowDouble ) : session.AttemptAuthorized( Time.NowDouble );
			if ( result != 0 )
			{
				pad.Pulse( result, owner.Id );
				pad.Reply( caller, result );
			}
		}
		finally
		{
			CircuitSystem.State().Gates.ChargeOutside( Math.Max( 0.0, CircuitClock.Now() - start ) );
		}
	}
}
