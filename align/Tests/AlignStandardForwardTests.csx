using Sandbox.UI;
using System.Text.Json.Nodes;

/// <summary>Ordinary sheet edits and preset refresh on a single, persistent settings target.</summary>
public static class AlignStandardForwardTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var holder = new GameObject( false, "align_test_standard_forward" );
		try
		{
			var tool = holder.AddComponent<AlignTool>( false );
			tool.Action = AlignActionMode.SnapToGrid;
			tool.MoveGrid = 16f;
			var settings = new AlignStandardSettings( tool );
			var fields = Game.TypeLibrary.GetSerializedObject( settings )
				.Where( p => UISheet.PropertiesAndButtons( p ) ).ToList();
			check.Equal( 13, fields.Count, "all ordinary settings reach the sheet" );
			var preset = JsonNode.Parse( ToolPresetSettings.Capture( tool ).ToJsonString() ).AsObject();
			check.Equal( AlignActionMode.SnapToGrid, settings.Action, "reads the initial tool" );

			settings.PickMode = AlignPickMode.Midpoint;
			settings.Action = AlignActionMode.Offset;
			settings.SourceSlot = 5;
			settings.TargetSlot = 7;
			settings.MoveOntoLine = false;
			settings.ReverseLine = true;
			settings.RotateAngle = 37.5f;
			settings.GridSize = 16f;
			settings.GridAngle = 30f;
			settings.Space = AlignSpace.World;
			settings.NudgeDirection = AlignNudgeDirection.Forward;
			settings.NudgeStep = 2.5f;
			settings.NudgeAngle = 5f;
			check.Equal( AlignPickMode.Midpoint, tool.PickMode, "PickMode writes to the tool" );
			check.Equal( AlignActionMode.Offset, tool.Action, "Action writes to the tool" );
			check.Equal( 5, tool.SourceSlot, "SourceSlot writes to the tool" );
			check.Equal( 7, tool.TargetSlot, "TargetSlot writes to the tool" );
			check.Equal( false, tool.MoveOntoLine, "MoveOntoLine writes to the tool" );
			check.Equal( true, tool.ReverseLine, "ReverseLine writes to the tool" );
			check.Equal( 37.5f, tool.RotateAngle, "RotateAngle writes to the tool" );
			check.Equal( 16f, tool.GridSize, "GridSize writes to the tool" );
			check.Equal( 30f, tool.GridAngle, "GridAngle writes to the tool" );
			check.Equal( AlignSpace.World, tool.Space, "Space writes to the tool" );
			check.Equal( AlignNudgeDirection.Forward, tool.NudgeDirection, "NudgeDirection writes to the tool" );
			check.Equal( 2.5f, tool.NudgeStep, "NudgeStep writes to the tool" );
			check.Equal( 5f, tool.NudgeAngle, "NudgeAngle writes to the tool" );
			check.Equal( 16f, tool.MoveGrid, "ordinary edits leave the custom grid intact" );

			var edited = JsonNode.Parse( ToolPresetSettings.Capture( tool ).ToJsonString() ).AsObject();
			ToolPresetSettings.Apply( tool, preset );
			check.Equal( AlignActionMode.SnapToGrid, settings.Action, "the same target reflects preset restoration" );
			ToolPresetSettings.Apply( tool, edited );
			check.Equal( AlignPickMode.Midpoint, settings.PickMode, "PickMode reads the reapplied preset" );
			check.Equal( AlignActionMode.Offset, settings.Action, "Action reads the reapplied preset" );
			check.Equal( 5, settings.SourceSlot, "SourceSlot reads the reapplied preset" );
			check.Equal( 7, settings.TargetSlot, "TargetSlot reads the reapplied preset" );
			check.Equal( false, settings.MoveOntoLine, "MoveOntoLine reads the reapplied preset" );
			check.Equal( true, settings.ReverseLine, "ReverseLine reads the reapplied preset" );
			check.Equal( 37.5f, settings.RotateAngle, "RotateAngle reads the reapplied preset" );
			check.Equal( 16f, settings.GridSize, "GridSize reads the reapplied preset" );
			check.Equal( 30f, settings.GridAngle, "GridAngle reads the reapplied preset" );
			check.Equal( AlignSpace.World, settings.Space, "Space reads the reapplied preset" );
			check.Equal( AlignNudgeDirection.Forward, settings.NudgeDirection, "NudgeDirection reads the reapplied preset" );
			check.Equal( 2.5f, settings.NudgeStep, "NudgeStep reads the reapplied preset" );
			check.Equal( 5f, settings.NudgeAngle, "NudgeAngle reads the reapplied preset" );
		}
		finally
		{
			holder.DestroyImmediate();
		}
		return check.Result();
	}
}
