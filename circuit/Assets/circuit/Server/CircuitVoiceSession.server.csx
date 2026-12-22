/// <summary>One outstanding consent request or active action per connected owner.</summary>
public sealed class CircuitVoiceSession
{
	public Connection Caller;
	public Guid OwnerId;
	public CircuitMicrophone Source;
	public CircuitComponent Device;
	public string Commands;
	public string Mode;
	public Guid Ticket;
	public Guid ClipTicket;
	public bool Accepted;
	public double Until;
	public double NextCheck;
	public double NextPrompt;
	public double ClipUntil;
	public int Cursor;
	public int Bytes;
	public readonly List<byte[]> Clip = new();
	public double Window;
	public int Packets;
	public int Traffic;

	public bool Bound()
	{
		if ( Caller is null || OwnerId == Guid.Empty || Caller.Id != OwnerId || Connection.Find( OwnerId ) != Caller ||
			!Owned( Source ) || Source.Commands != Commands || !Owned( Device ) ) return false;
		return Device == Source || (Device is CircuitVoiceSpeaker speaker && speaker.Source == Source);
	}

	bool Owned( CircuitComponent part )
	{
		return part.IsValid() && part.Active && !part.GameObject.IsDestroyed && part.Scene == Game.ActiveScene &&
			part.Owner == Caller && CircuitSystem.State().Live.Contains( part ) && !CircuitLimits.IsPendingTarget( part );
	}

	public bool Allowed()
	{
		return Bound() && CircuitServerAdapter.CanBuild( Caller, Source.GameObject ) &&
			(Device == Source || (Bound() && CircuitServerAdapter.CanBuild( Caller, Device.GameObject ))) && Bound();
	}

	public void Erase()
	{
		foreach ( var chunk in Clip )
			for ( int i = 0; i < chunk.Length; i++ ) chunk[i] = 0;
		Clip.Clear();
		ClipUntil = 0;
		ClipTicket = Guid.Empty;
		Bytes = 0;
	}
}
