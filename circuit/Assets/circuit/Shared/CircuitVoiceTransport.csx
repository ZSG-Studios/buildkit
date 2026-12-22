/// <summary>Private owner channel. The host derives both endpoints from its outstanding ticket.</summary>
public sealed class CircuitVoiceTransport
{
	static readonly CircuitVoiceTransport hooks = new();
	public static CircuitVoiceTransport Hooks() => hooks;
	public System.Action<CircuitVoiceMessage> Receive { get; set; }
	public System.Action<Connection, CircuitVoiceMessage> Submit { get; set; }

	public static void Send( CircuitVoiceMessage message )
	{
		if ( message is null || message.Ticket == Guid.Empty || string.IsNullOrEmpty( message.Op ) ||
			message.Op.Length > 8 || (message.Data is not null && message.Data.Length > 4096) ) return;
		if ( Networking.IsHost ) UploadLocal( Connection.Local, message.Ticket, message.Op, message.Index, message.Data );
		else Upload( message.Ticket, message.Op, message.Index, message.Data );
	}

	[Rpc.Host]
	static void Upload( Guid ticket, string op, int index, byte[] data )
	{
		UploadLocal( Rpc.Caller, ticket, op, index, data );
	}

	static void UploadLocal( Connection caller, Guid ticket, string op, int index, byte[] data )
	{
		if ( !Networking.IsHost || caller is null || ticket == Guid.Empty || string.IsNullOrEmpty( op ) ||
			op.Length > 8 || (data is not null && data.Length > 4096) ) return;
		hooks.Submit?.Invoke( caller, new CircuitVoiceMessage { Ticket = ticket, Op = op, Index = index, Data = data } );
	}

	public static void Deliver( Connection owner, CircuitVoiceMessage message )
	{
		if ( !Networking.IsHost || owner is null || Connection.Find( owner.Id ) != owner ) return;
		if ( owner == Connection.Local ) hooks.Receive?.Invoke( message );
		else if ( !owner.IsHost )
		{
			using ( Rpc.FilterInclude( owner ) )
				Download( message.Device, message.Source, message.Ticket, message.Op, message.Index, message.Data );
		}
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	static void Download( CircuitComponent device, CircuitMicrophone source, Guid ticket, string op, int index, byte[] data )
	{
		if ( Networking.IsHost || Connection.Local is null ) return;
		hooks.Receive?.Invoke( new CircuitVoiceMessage { Device = device, Source = source, Ticket = ticket, Op = op, Index = index, Data = data } );
	}
}
