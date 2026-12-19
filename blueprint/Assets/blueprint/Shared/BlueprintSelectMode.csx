/// <summary>
/// How a copy chooses its objects. Stored in tool presets, so the names never change.
/// </summary>
public enum BlueprintSelectMode
{
	/// <summary>
	/// The aimed object and everything joined, linked or wired to it.
	/// </summary>
	[Title( "#blueprint.select.connected" )]
	Connected,

	/// <summary>
	/// Every object whose origin is inside a box around the aim point.
	/// </summary>
	[Title( "#blueprint.select.area" )]
	Area
}
