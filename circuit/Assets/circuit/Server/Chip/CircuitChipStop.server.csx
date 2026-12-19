//
// Host only. Part of the Chip runtime.
//

/// <summary>
/// Thrown inside a running chip to stop the current execution: by exit() (no error), or by a
/// quota, error() or a runtime problem (with <see cref="Reason"/>, which halts the chip).
/// </summary>
public sealed class CircuitChipStop : Exception
{
	/// <summary>
	/// Why the chip halts, or null for a quiet exit().
	/// </summary>
	public string Reason { get; set; }
}
