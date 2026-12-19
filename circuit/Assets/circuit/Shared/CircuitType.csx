/// <summary>
/// The kinds of value a Circuit port carries. Saved in wires and blueprints, so the names and
/// order never change; add new kinds at the end.
/// </summary>
public enum CircuitType
{
	/// <summary>
	/// A real number.
	/// </summary>
	Number,

	/// <summary>
	/// On or off. Wires freely to and from Number (on is 1, any non-zero number is on).
	/// </summary>
	Bool,

	/// <summary>
	/// Text.
	/// </summary>
	String,

	/// <summary>
	/// A position or direction.
	/// </summary>
	Vector,

	/// <summary>
	/// Pitch, yaw and roll in degrees.
	/// </summary>
	Angle,

	/// <summary>
	/// An object in the world.
	/// </summary>
	Entity,

	/// <summary>
	/// An ordered list of values.
	/// </summary>
	Array,

	/// <summary>
	/// Values by name.
	/// </summary>
	Table
}
