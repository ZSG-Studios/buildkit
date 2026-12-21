/// <summary>One host-validated edit of a live incoming wire. The caller comes from the owner RPC.</summary>
public sealed class CircuitRewireRequest
{
	public Connection Caller { get; set; }
	public CircuitComponent OriginalTarget { get; set; }
	/// <summary>Required together for an exact disconnect or when an input has multiple wires.</summary>
	public CircuitComponent OriginalSource { get; set; }
	public string OriginalOutput { get; set; }
	public string OriginalInput { get; set; }
	public string Snapshot { get; set; }
	public string Shape { get; set; }
	public int OriginalPaint { get; set; }

	public CircuitComponent Source { get; set; }
	public string Output { get; set; }
	public CircuitComponent Target { get; set; }
	public string Input { get; set; }
	/// <summary>Required when picking another component to receive the signal.</summary>
	public string TargetSnapshot { get; set; }
	public CircuitRoute Path { get; set; }
	public int Group { get; set; }
}
