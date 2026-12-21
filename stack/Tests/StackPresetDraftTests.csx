using Sandbox.UI;
using System.Text.Json.Nodes;

/// <summary>Native preset capture, isolated editing and application without reading or saving user presets.</summary>
public static class StackPresetDraftTests
{
	public static string Run()
	{
		var check = new StackCheck();
		var holder = new GameObject( false, "stack_test_preset_source" );
		try
		{
			var source = holder.AddComponent<StackTool>( false );
			source.Offset = new Vector3( 16, -32, 48 );
			source.Turn = new Angles( -30, 60, 90 );
			source.GridLock = true;
			source.MoveGrid = 16f;
			source.TurnGrid = 30f;

			var saved = ToolPresetSettings.Capture( source ).ToJsonString();
			var values = JsonNode.Parse( saved ).AsObject();
			foreach ( var key in new[] { "Offset", "Turn", "GridLock", "MoveGrid", "TurnGrid" } )
				check.True( values.ContainsKey( key ), "preset retains " + key );

			var draft = new ToolPresetDraft( source, values );
			Panel body = null;
			try
			{
				body = new Panel();
				var edit = draft.Tool as StackTool;
				check.True( edit.IsValid() && edit != source && edit.Scene != source.Scene && !edit.Enabled,
					"Sandbox provides a disabled draft in a separate scene" );
				if ( !edit.IsValid() || edit == source || edit.Scene == source.Scene ) return check.Result();
				edit.BuildSettingsSheet( body );
				check.True( body.Children.OfType<StackSettingsSheet>().Any(), "the draft uses this addon's custom sheet" );
				check.True( edit.Offset.Equals( source.Offset ) && edit.Turn.Equals( source.Turn ) &&
					edit.GridLock && edit.MoveGrid == 16f && edit.TurnGrid == 30f, "parsed preset restores typed axes and grids" );

				var axes = body.Descendants.OfType<StackOffsetPanel>().SingleOrDefault();
				var toggle = body.Descendants.OfType<UIButton>().SingleOrDefault( p => p.HasClass( "grid-lock" ) );
				check.True( axes is not null && toggle is not null && toggle.HasClass( "grid-locked" ) && toggle.Icon == "lock", "loaded draft shows the locked class and icon" );
				if ( axes is null || toggle is null ) return check.Result();
				check.True( (axes.Style.FlexDirection ?? FlexDirection.Row) == FlexDirection.Column &&
					(axes.Style.FlexShrink ?? 1) == 0, "offset rows keep their height without addon styles" );
				var cells = axes.Descendants.Where( x => x.HasClass( "axis" ) ).ToList();
				check.True( cells.Count == 6 && cells.All( x => (x.Style.FlexGrow ?? 0) == 1 &&
					(x.Style.FlexDirection ?? FlexDirection.Row) == FlexDirection.Column ), "six flexible axis columns" );
				var controls = axes.Descendants.Where( x => x.HasClass( "axis-slider" ) || x.HasClass( "axis-value" ) ).ToList();
				check.Equal( 12, controls.Count, "six native editors and six sliders" );
				foreach ( var control in controls )
					check.Equal( Length.Percent( 100 ), control.Style.Width ?? Length.Pixels( 0 ), "control fills its column" );
				var captions = axes.Descendants.OfType<Label>().Where( x => x.HasClass( "axis-name" ) ||
					x.HasClass( "offset-title" ) ).ToList();
				check.True( captions.Count == 8 && captions.All( x => !string.IsNullOrWhiteSpace( x.Text ) &&
					!x.Text.StartsWith( "#" ) && !x.Text.StartsWith( "stack." ) ), "axis and group labels resolve" );
				var actions = axes.Descendants.OfType<UIButton>().Where( x => x.HasClass( "grid-lock" ) || x.HasClass( "zero" ) ).ToList();
				check.True( actions.Count == 2 && actions.All( x => x.Descendants.OfType<Label>().Any( label =>
					label.ElementName != "iconpanel" && !string.IsNullOrWhiteSpace( label.Text ) &&
					!label.Text.StartsWith( "#" ) && !label.Text.StartsWith( "stack." ) ) ), "both button captions resolve" );
				check.Equal( "localized", StackOffsetPanel.Caption( "#stack.axis.reset", "localized" ), "keep translated text" );
				check.Equal( "Reset", StackOffsetPanel.Caption( "#stack.axis.reset", "stack.axis.reset" ), "bare missing key" );
				check.Equal( "Grid Lock", StackOffsetPanel.Caption( "#stack.setting.grid_lock", "#stack.setting.grid_lock" ), "prefixed missing key" );
				edit.Offset = new Vector3( -8, 24, 40 );
				edit.Turn = new Angles( 15, -45, 75 );
				edit.GridLock = false;
				edit.MoveGrid = 8f;
				edit.TurnGrid = 15f;
				axes.Tick();
				check.True( !toggle.HasClass( "grid-locked" ) && toggle.Icon == "lock_open" && source.GridLock, "draft shows the unlocked class state and icon while the source stays locked" );
				check.Equal( saved, ToolPresetSettings.Capture( source ).ToJsonString(), "draft edits leave the source alone" );
				check.Equal( saved, values.ToJsonString(), "draft edits leave the loaded preset alone" );

				var updated = JsonNode.Parse( ToolPresetSettings.Capture( edit ).ToJsonString() ).AsObject();
				ToolPresetSettings.Apply( source, updated );
				check.True( source.Offset.Equals( edit.Offset ) && source.Turn.Equals( edit.Turn ) &&
					!source.GridLock && source.MoveGrid == 8f && source.TurnGrid == 15f, "explicit apply transfers edited settings" );
			}
			finally
			{
				body?.Delete( true );
				draft.Dispose();
			}

			// Older saved settings contain only the existing vector keys.
			var legacy = new JsonObject { ["Offset"] = values["Offset"].DeepClone(), ["Turn"] = values["Turn"].DeepClone() };
			source.GridLock = true;
			source.MoveGrid = 4f;
			source.TurnGrid = 5f;
			ToolPresetSettings.Apply( source, legacy );
			check.True( source.Offset.Equals( new Vector3( 16, -32, 48 ) ) && source.Turn.Equals( new Angles( -30, 60, 90 ) ),
				"legacy axis names still load" );
			check.True( source.GridLock && source.MoveGrid == 4f && source.TurnGrid == 5f,
				"legacy preset leaves missing grid settings unchanged" );
		}
		finally
		{
			holder.DestroyImmediate();
		}
		return check.Result();
	}
}
