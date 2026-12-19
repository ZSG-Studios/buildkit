/// <summary>
/// One file a chip's source includes with #include, stored on the chip so saves and dupes run
/// the same program without the author's files.
/// </summary>
public sealed class CircuitChipInclude
{
	/// <summary>
	/// The include path as written in #include ("lib/maths").
	/// </summary>
	[Property]
	public string Path { get; set; }

	/// <summary>
	/// The included file's source.
	/// </summary>
	[Property]
	public string Source { get; set; }
}
