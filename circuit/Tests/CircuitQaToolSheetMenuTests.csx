/// <summary>
/// The spawn menu builds a tool's sheet only when <c>ToolsTab.HasSettings</c> finds a visible
/// [Property] or [Button] on it. A Circuit tool without one shows "This tool has no settings..."
/// and its custom sheet is never made, however well the sheet itself works.
/// </summary>
public static class CircuitQaToolSheetMenuTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var holder = new GameObject( false, "circuit_qa_tool_sheets" );
		holder.NetworkMode = NetworkMode.Never;
		holder.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		try
		{
			Shows( check, holder.AddComponent<CircuitWireTool>(), "Wire" );
			Shows( check, holder.AddComponent<CircuitGateTool>(), "Gate" );
			Shows( check, holder.AddComponent<CircuitDoorTool>(), "Door" );
			Shows( check, holder.AddComponent<CircuitChipTool>(), "Chip" );
			Shows( check, holder.AddComponent<CircuitSpawnTool>(), "Spawn" );
		}
		finally
		{
			holder.Destroy();
		}

		return check.Result();
	}

	static void Shows( CircuitCheck check, ToolMode tool, string name ) =>
		check.True( ToolsTab.HasSettings( tool ), $"the spawn menu never builds the {name} tool's sheet" );
}
