/// <summary>
/// Align's limits on the host. Permissive by default; a host game (DarkRP Next) can change the
/// values through <see cref="AlignServerHost.Policy"/>. Ownership isn't here: that comes from
/// FireToolAction and CanTarget, so the host game's own rules apply.
/// </summary>
public sealed class AlignPolicy
{
	/// <summary>
	/// The most constructs one player can hold.
	/// </summary>
	public int MaxConstructs { get; set; } = 32;

	/// <summary>
	/// The list size picks are refused at: <see cref="MaxConstructs"/>, but never more than
	/// <see cref="AlignConstructCodec.MaxItems"/>, the most the owner's copy can show.
	/// </summary>
	public int ConstructCap => Math.Clamp( MaxConstructs, 0, AlignConstructCodec.MaxItems );

	/// <summary>
	/// How far from the player's eyes a pick or action target may be, in units.
	/// </summary>
	public float MaxReach { get; set; } = 1024f;

	/// <summary>Use the tighter host limit and reject non-finite distances.</summary>
	public bool InReach( Vector3 eye, Vector3 point ) => point.Distance( eye ) <= Math.Min( MaxReach, 1024f );

	/// <summary>
	/// How far outside the clicked object's bounds a picked point may be, in units.
	/// </summary>
	public float BoundsSlack { get; set; } = 16f;

	/// <summary>
	/// How far one action may move an object, in units.
	/// </summary>
	public float MaxMoveDistance { get; set; } = 512f;

	/// <summary>
	/// The largest offset or nudge distance, per axis, in units.
	/// </summary>
	public float MaxOffset { get; set; } = AlignOffsetGrid.PositionLimit;

	/// <summary>A tighter host offset cap applies to nudges too.</summary>
	public float OffsetCap => float.IsFinite( MaxOffset ) ? Math.Clamp( MaxOffset, 0f, AlignOffsetGrid.PositionLimit ) : 0f;

	/// <summary>
	/// The smallest and largest grid size, in units.
	/// </summary>
	public float MinGrid { get; set; } = 0.125f;

	/// <inheritdoc cref="MinGrid"/>
	public float MaxGrid { get; set; } = 64f;

	/// <summary>
	/// How many undo markers one player keeps. Matches Sandbox's undo history length, so a marker
	/// whose entry has fallen out of history is cleaned up.
	/// </summary>
	public int MaxUndoMarkers { get; set; } = 128;

	/// <summary>
	/// How many undo markers the whole server keeps (0 = no limit). Past it the oldest marker on the
	/// server goes, whoever made it, so 64 players at their full history (8192) cost at most this many
	/// hidden objects. An action whose marker went can no longer be undone (its entry is skipped).
	/// </summary>
	public int MaxUndoMarkersTotal { get; set; } = 4096;

	/// <summary>
	/// How many picks, averages and actions one player may send per second (0 = no limit). Faster
	/// than anyone clicks the toolgun by hand, so only spam is refused.
	/// </summary>
	public int MaxRequestsPerSecond { get; set; } = 10;

	/// <summary>
	/// How many picks, averages and actions the whole server takes per step, from every player
	/// together (0 = no limit). Requests arrive between fixed steps, so this counts the requests that
	/// share one host time stamp (<c>Time.NowDouble</c>). 64 players at their full
	/// <see cref="MaxRequestsPerSecond"/> could otherwise land 640 requests in one step; past this many
	/// the rest are refused with "server busy" and the player clicks again. With the time cap off,
	/// Align's worst step is this many times its slowest request.
	/// </summary>
	public int MaxRequestsPerTickTotal { get; set; } = 8;

	/// <summary>
	/// How much host time, in milliseconds, all the requests of one step together may spend
	/// (0 = no limit, measure only). Requests arrive between fixed steps, so this bounds the requests
	/// that share one host time stamp (<c>Time.NowDouble</c>) — in practice one frame. The step's
	/// first request always runs, so the worst a step costs is this plus one request. Once the step
	/// has spent it, the rest are refused with "server busy", like
	/// <see cref="MaxRequestsPerTickTotal"/>.
	/// </summary>
	public double RequestsMsPerTick { get; set; } = 2.0;

	/// <summary>
	/// Puts every limit back to its default.
	/// </summary>
	public void Reset()
	{
		MaxConstructs = 32;
		MaxReach = 1024f;
		BoundsSlack = 16f;
		MaxMoveDistance = 512f;
		MaxOffset = AlignOffsetGrid.PositionLimit;
		MinGrid = 0.125f;
		MaxGrid = 64f;
		MaxUndoMarkers = 128;
		MaxUndoMarkersTotal = 4096;
		MaxRequestsPerSecond = 10;
		MaxRequestsPerTickTotal = 8;
		RequestsMsPerTick = 2.0;
	}
}
