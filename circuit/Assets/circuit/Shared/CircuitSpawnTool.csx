/// <summary>
/// Places any Circuit component (every catalogue entry) on a surface: welded to the prop it's
/// placed on, or frozen on the world. Secondary fire copies an existing component's kind and
/// settings, so the next one placed matches it. The component list is a searchable sheet.
/// </summary>
[Title( "#circuit.tool.spawn.name" )]
[Icon( "widgets" )]
[ClassName( "circuit_spawn" )]
[Group( "#circuit.group" )]
public sealed class CircuitSpawnTool : CircuitPlaceTool
{
	/// <summary>
	/// The description shown in the tool picker.
	/// </summary>
	public override string Description => "#circuit.tool.spawn.description";
}
