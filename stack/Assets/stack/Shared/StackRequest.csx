/// <summary>
/// Everything one stack action asks for. The tool sends the raw values in its host RPC, and the host
/// builds this with <see cref="From"/>, which clamps every value, so a request is always in range.
/// </summary>
public sealed class StackRequest
{
	/// <summary>Game vetoes also apply to presets and jobs already in the queue.</summary>
	public static bool Permitted( StackWeld weld, bool noCollide ) =>
		StackGameItems.Allows( "stack" ) &&
		(weld == StackWeld.None || StackGameItems.Allows( "weld" )) &&
		(!noCollide || StackGameItems.Allows( "nocollide" ));

	/// <summary>
	/// Player tool ceiling. Trusted host jobs retain their independent policy limit.
	/// </summary>
	public const int MaxCount = 10;

	/// <summary>
	/// Per-axis hard limit shared by preset normalization, placement preview and host RPC.
	/// </summary>
	public const float MaxOffset = 512f;
	public const float MaxAngle = 180f;
	public const float MaxMoveGrid = 32f;
	public const float MaxTurnGrid = 90f;

	/// <summary>
	/// How many copies to place, at least 1.
	/// </summary>
	public int Count { get; set; } = 1;

	/// <summary>
	/// Where the copies go.
	/// </summary>
	public StackLayout Layout { get; set; } = new();

	/// <summary>
	/// Freeze every copy in place.
	/// </summary>
	public bool Freeze { get; set; }

	/// <summary>
	/// How copies are welded.
	/// </summary>
	public StackWeld Weld { get; set; } = StackWeld.None;

	/// <summary>
	/// Neighbouring copies (and the first copy and the original) don't collide with each other.
	/// </summary>
	public bool NoCollide { get; set; }

	/// <summary>
	/// Copy the original's material override.
	/// </summary>
	public bool CopyMaterial { get; set; }

	/// <summary>
	/// Copy the original's colour tint.
	/// </summary>
	public bool CopyColour { get; set; }

	/// <summary>
	/// Copy the original's physics surface.
	/// </summary>
	public bool CopyPhysics { get; set; }

	/// <summary>
	/// Builds a request from untrusted values, clamping each one into range. Unknown enum values become
	/// the default, and offsets or angles that aren't finite become zero.
	/// </summary>
	public static StackRequest From( int count, int direction, int space, Vector3 offset, Angles rotation, bool rotatePerItem,
		bool freeze, int weld, bool noCollide, bool copyMaterial, bool copyColour, bool copyPhysics )
	{
		return new StackRequest
		{
			Count = Math.Clamp( count, 1, MaxCount ),
			Layout = new StackLayout
			{
				Direction = direction >= 0 && direction <= (int)StackDirection.Right ? (StackDirection)direction : StackDirection.Up,
				Space = space == (int)StackSpace.World ? StackSpace.World : StackSpace.Prop,
				Offset = StackOffsetGrid.Move( offset, 0f ),
				Rotation = StackOffsetGrid.Rotate( rotation, 0f ),
				RotatePerItem = rotatePerItem
			},
			Freeze = freeze,
			Weld = weld >= 0 && weld <= (int)StackWeld.Original ? (StackWeld)weld : StackWeld.None,
			NoCollide = noCollide,
			CopyMaterial = copyMaterial,
			CopyColour = copyColour,
			CopyPhysics = copyPhysics
		};
	}

	public static int PlayerLimit( int policyLimit ) => policyLimit > 0 ? Math.Min( policyLimit, MaxCount ) : MaxCount;
}
