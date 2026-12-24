/// <summary>
/// Never equipped. Sandbox gives every tool gun one, and the example builder places through it, so
/// a build raises the tool events a server or Safeguard can refuse and records, and lands on the
/// player's undo history like anything else they place.
/// </summary>
[Title( "#circuit.tool.spawn.name" )]
[Icon( "widgets" )]
[ClassName( "circuit_example" )]
[HiddenToolMode]
public sealed class CircuitExampleTool : ToolMode
{
	// Never drawn while the tool stays hidden; kept so every Circuit tool lists the guide key.
	protected override IEnumerable<ToolHint> ExtraHints => CircuitHelpKey.Hints();

	int group;

	/// <summary>Raises the tool action. False when something refused it.</summary>
	public bool Admit() => FireToolAction( ToolInput.Primary );

	/// <summary>Puts a finished build on one undo entry and reports its objects.</summary>
	public void Publish( List<GameObject> made, string title )
	{
		group++;
		foreach ( var go in made )
		{
			Track( go );
			AddUndoObject( go, title, group );
		}
		FirePostToolAction( ToolInput.Primary );
	}
}
