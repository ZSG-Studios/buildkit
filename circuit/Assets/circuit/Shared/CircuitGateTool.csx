/// <summary>
/// Places Circuit gates: the spawn tool with its list narrowed to gates, searchable by name or
/// category (arithmetic, logic, memory, time…).
/// </summary>
[Title( "#circuit.tool.gate.name" )]
[Icon( "developer_board" )]
[ClassName( "circuit_gate" )]
[Group( "#circuit.group" )]
public sealed class CircuitGateTool : CircuitSpawnTool
{
	/// <summary>
	/// The description shown in the tool picker.
	/// </summary>
	public override string Description => "#circuit.tool.gate.description";

	/// <summary>
	/// Only gates.
	/// </summary>
	public override bool GatesOnly => true;
}
