/// <summary>Local envelope. Only the RPC arguments cross the wire. Caller identity never comes from this object.</summary>
public sealed class CircuitVoiceMessage
{
	public CircuitComponent Device;
	public CircuitMicrophone Source;
	public Guid Ticket;
	public string Op;
	public int Index;
	public byte[] Data;
}
