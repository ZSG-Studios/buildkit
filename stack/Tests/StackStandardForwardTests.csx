using Sandbox.UI;
using System.Text.Json.Nodes;

/// <summary>Ordinary sheet edits and preset refresh on a single, persistent settings target.</summary>
public static class StackStandardForwardTests
{
	public static string Run()
	{
		var check = new StackCheck();
		var holder = new GameObject( false, "stack_test_standard_forward" );
		try
		{
			var tool = holder.AddComponent<StackTool>( false );
			tool.Count = 13;
			tool.MoveGrid = 16f;
			var settings = new StackStandardSettings( tool );
			var fields = Game.TypeLibrary.GetSerializedObject( settings )
				.Where( p => UISheet.PropertiesAndButtons( p ) ).ToList();
			check.Equal( 10, fields.Count, "all ordinary settings reach the sheet" );
			var preset = JsonNode.Parse( ToolPresetSettings.Capture( tool ).ToJsonString() ).AsObject();
			check.Equal( 10, settings.Count, "reads the capped initial count" );

			settings.Count = 7;
			settings.Direction = StackDirection.Back;
			settings.Space = StackSpace.World;
			settings.RotatePerItem = true;
			settings.Freeze = false;
			settings.Weld = StackWeld.Chain;
			settings.NoCollide = true;
			settings.CopyMaterial = false;
			settings.CopyColour = false;
			settings.CopyPhysics = false;
			check.Equal( 7, tool.Count, "Count writes to the tool" );
			check.Equal( StackDirection.Back, tool.Direction, "Direction writes to the tool" );
			check.Equal( StackSpace.World, tool.Space, "Space writes to the tool" );
			check.Equal( true, tool.RotatePerItem, "RotatePerItem writes to the tool" );
			check.Equal( false, tool.Freeze, "Freeze writes to the tool" );
			check.Equal( StackWeld.Chain, tool.Weld, "Weld writes to the tool" );
			check.Equal( true, tool.NoCollide, "NoCollide writes to the tool" );
			check.Equal( false, tool.CopyMaterial, "CopyMaterial writes to the tool" );
			check.Equal( false, tool.CopyColour, "CopyColour writes to the tool" );
			check.Equal( false, tool.CopyPhysics, "CopyPhysics writes to the tool" );
			check.Equal( 16f, tool.MoveGrid, "ordinary edits leave the custom grid intact" );

			var edited = JsonNode.Parse( ToolPresetSettings.Capture( tool ).ToJsonString() ).AsObject();
			ToolPresetSettings.Apply( tool, preset );
			check.Equal( 10, settings.Count, "the same target reflects the capped preset restoration" );
			ToolPresetSettings.Apply( tool, edited );
			check.Equal( 7, settings.Count, "Count reads the reapplied preset" );
			check.Equal( StackDirection.Back, settings.Direction, "Direction reads the reapplied preset" );
			check.Equal( StackSpace.World, settings.Space, "Space reads the reapplied preset" );
			check.Equal( true, settings.RotatePerItem, "RotatePerItem reads the reapplied preset" );
			check.Equal( false, settings.Freeze, "Freeze reads the reapplied preset" );
			check.Equal( StackWeld.Chain, settings.Weld, "Weld reads the reapplied preset" );
			check.Equal( true, settings.NoCollide, "NoCollide reads the reapplied preset" );
			check.Equal( false, settings.CopyMaterial, "CopyMaterial reads the reapplied preset" );
			check.Equal( false, settings.CopyColour, "CopyColour reads the reapplied preset" );
			check.Equal( false, settings.CopyPhysics, "CopyPhysics reads the reapplied preset" );
		}
		finally
		{
			holder.DestroyImmediate();
		}
		return check.Result();
	}
}
