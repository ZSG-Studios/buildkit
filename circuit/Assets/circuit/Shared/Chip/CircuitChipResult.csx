/// <summary>
/// What a chip host hook hands back: a refusal reason or success, the object made, and the
/// compiler's diagnostics (packed, see <see cref="CircuitChipDiagnostic.Pack"/>).
/// </summary>
public sealed class CircuitChipResult
{
	/// <summary>
	/// The refusal reason code (a phrase key), or null when it worked.
	/// </summary>
	public string Reason { get; set; }

	/// <summary>
	/// The chip object placed, if a new one was.
	/// </summary>
	public GameObject Object { get; set; }

	/// <summary>
	/// The compiler's diagnostics, packed. Empty when the program compiled cleanly.
	/// </summary>
	public string Diagnostics { get; set; } = "";

	/// <summary>
	/// Whether it worked.
	/// </summary>
	public bool Ok => Reason is null;

	/// <summary>
	/// A refusal, with any diagnostics that explain it.
	/// </summary>
	public static CircuitChipResult Refuse( string reason, string diagnostics = "" ) => new() { Reason = reason, Diagnostics = diagnostics ?? "" };

	/// <summary>
	/// A success, with the object placed (or null for a change).
	/// </summary>
	public static CircuitChipResult Done( GameObject made, string diagnostics = "" ) => new() { Object = made, Diagnostics = diagnostics ?? "" };
}
