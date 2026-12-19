/// <summary>
/// Where the copies of a stack go, relative to the prop they copy. Read by
/// <see cref="StackPlacement"/>, which turns it into one transform per copy.
/// </summary>
public sealed class StackLayout
{
	/// <summary>
	/// Which way the stack grows.
	/// </summary>
	public StackDirection Direction { get; set; } = StackDirection.Up;

	/// <summary>
	/// Whether <see cref="Direction"/> and <see cref="Offset"/> use the prop's axes or the world's.
	/// </summary>
	public StackSpace Space { get; set; } = StackSpace.Prop;

	/// <summary>
	/// Extra distance added between neighbouring copies, in <see cref="Space"/>'s axes (x forward, y left, z up).
	/// </summary>
	public Vector3 Offset { get; set; }

	/// <summary>
	/// The rotation each copy gets, about its own bounds centre.
	/// </summary>
	public Angles Rotation { get; set; }

	/// <summary>
	/// When true the rotation builds up from copy to copy (copy n is turned n times), and in prop
	/// space the stack follows the turn, so a yaw makes an arc. When false every copy gets the same
	/// rotation and the stack runs straight.
	/// </summary>
	public bool RotatePerItem { get; set; }
}
