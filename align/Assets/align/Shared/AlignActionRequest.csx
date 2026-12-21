/// <summary>
/// A primary-fire action, as the tool hands it to the host. Every number came from the client's
/// settings, so the host clamps it with AlignPolicy before use.
/// </summary>
public sealed class AlignActionRequest
{
	public static string Item( AlignActionMode mode ) => mode switch
	{
		AlignActionMode.MoveToPoint => "move",
		AlignActionMode.AlignLines => "lines",
		AlignActionMode.RotateAroundLine => "rotate",
		AlignActionMode.Mirror => "mirror",
		AlignActionMode.SnapToGrid => "snap",
		AlignActionMode.Offset => "offset",
		AlignActionMode.NudgeMove => "nudge_move",
		AlignActionMode.NudgeRotate => "nudge_rotate",
		_ => null
	};

	public static bool Permitted( AlignActionMode mode ) =>
		AlignGameItems.Allows( "align" ) && AlignGameItems.Allows( Item( mode ) );

	/// <summary>
	/// Which action to perform.
	/// </summary>
	public AlignActionMode Mode { get; set; }

	/// <summary>
	/// The object that was clicked. The whole networked object it belongs to is moved.
	/// </summary>
	public GameObject Target { get; set; }

	/// <summary>Set by the host tool from its player, never an RPC argument. Direct host actions have no eye.</summary>
	public Vector3? Eye { get; set; }

	/// <summary>
	/// The player's constructs, which the source and target come from.
	/// </summary>
	public AlignConstructSet Constructs { get; set; }

	/// <summary>
	/// Slot (1-based) of the construct the action starts from, or 0 for the first that fits.
	/// </summary>
	public int SourceSlot { get; set; }

	/// <summary>
	/// Slot (1-based) of the construct the action goes to, or 0 for the next that fits after the source.
	/// </summary>
	public int TargetSlot { get; set; }

	/// <summary>
	/// Align lines: also move the source line onto the target line, not just turn it parallel.
	/// </summary>
	public bool MoveOntoLine { get; set; } = true;

	/// <summary>
	/// Align lines: point the source line the opposite way to the target line.
	/// </summary>
	public bool ReverseLine { get; set; }

	/// <summary>
	/// Rotate around line: degrees to turn.
	/// </summary>
	public float RotateAngle { get; set; }

	/// <summary>
	/// Snap to grid: grid size in units.
	/// </summary>
	public float GridSize { get; set; }

	/// <summary>
	/// Snap to grid: angle step in degrees, or 0 to keep the angles.
	/// </summary>
	public float GridAngle { get; set; }

	/// <summary>
	/// Offset: how far to move.
	/// </summary>
	public Vector3 OffsetPosition { get; set; }

	/// <summary>
	/// Offset: how far to turn.
	/// </summary>
	public Angles OffsetAngles { get; set; }

	/// <summary>
	/// Offset and nudges: the prop's axes or the world's.
	/// </summary>
	public AlignSpace Space { get; set; }

	/// <summary>
	/// Nudges: the axis to move along or turn around.
	/// </summary>
	public AlignNudgeDirection NudgeDirection { get; set; }

	/// <summary>
	/// Nudge move: units per step.
	/// </summary>
	public float NudgeStep { get; set; }

	/// <summary>
	/// Nudge rotate: degrees per step.
	/// </summary>
	public float NudgeAngle { get; set; }
}
