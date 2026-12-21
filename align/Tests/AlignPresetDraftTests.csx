using Sandbox.UI;
using System.Text.Json.Nodes;

/// <summary>Native preset capture, isolated editing and application without reading or saving user presets.</summary>
public static class AlignPresetDraftTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var holder = new GameObject( false, "align_test_preset_source" );
		try
		{
			var source = holder.AddComponent<AlignTool>( false );
			source.OffsetPosition = new Vector3( 16, -32, 48 );
			source.OffsetAngles = new Angles( -30, 60, 90 );
			source.GridLock = true;
			source.MoveGrid = 16f;
			source.TurnGrid = 30f;
			source.GridSize = 4f;
			source.GridAngle = 45f;

			var saved = ToolPresetSettings.Capture( source ).ToJsonString();
			var values = JsonNode.Parse( saved ).AsObject();
			foreach ( var key in new[] { "OffsetPosition", "OffsetAngles", "GridLock", "MoveGrid", "TurnGrid", "GridSize", "GridAngle" } )
				check.True( values.ContainsKey( key ), "preset retains " + key );

			var draft = new ToolPresetDraft( source, values );
			Panel body = null;
			try
			{
				body = new Panel();
				var edit = draft.Tool as AlignTool;
				check.True( edit.IsValid() && edit != source && edit.Scene != source.Scene && !edit.Enabled,
					"Sandbox provides a disabled draft in a separate scene" );
				if ( !edit.IsValid() || edit == source || edit.Scene == source.Scene ) return check.Result();
				edit.BuildSettingsSheet( body );
				check.True( body.Children.OfType<AlignConstructSheet>().Any(), "the draft uses this addon's custom sheet" );
				check.True( edit.OffsetPosition.Equals( source.OffsetPosition ) && edit.OffsetAngles.Equals( source.OffsetAngles ) &&
					edit.GridLock && edit.MoveGrid == 16f && edit.TurnGrid == 30f, "parsed preset restores typed axes and grids" );

				check.True( edit.GridSize == 4f && edit.GridAngle == 45f, "Snap settings survive independently" );
				var axes = body.Descendants.OfType<AlignOffsetPanel>().SingleOrDefault();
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
					!x.Text.StartsWith( "#" ) && !x.Text.StartsWith( "align." ) ), "axis and group labels resolve" );
				var actions = axes.Descendants.OfType<UIButton>().Where( x => x.HasClass( "grid-lock" ) || x.HasClass( "zero" ) ).ToList();
				check.True( actions.Count == 2 && actions.All( x => x.Descendants.OfType<Label>().Any( label =>
					label.ElementName != "iconpanel" && !string.IsNullOrWhiteSpace( label.Text ) &&
					!label.Text.StartsWith( "#" ) && !label.Text.StartsWith( "align." ) ) ), "both button captions resolve" );
				check.Equal( "localized", AlignOffsetPanel.Caption( "#align.axis.reset", "localized" ), "keep translated text" );
				check.Equal( "Reset", AlignOffsetPanel.Caption( "#align.axis.reset", "align.axis.reset" ), "bare missing key" );
				check.Equal( "Grid Lock", AlignOffsetPanel.Caption( "#align.setting.grid_lock", "#align.setting.grid_lock" ), "prefixed missing key" );
				var wide = new Vector3( -511.75f, 96.125f, 512f );
				edit.OffsetPosition = wide;
				edit.OffsetAngles = new Angles( 15, -45, 75 );
				edit.GridLock = false;
				edit.MoveGrid = 8f;
				edit.TurnGrid = 15f;
				axes.Tick();
				check.Near( wide, edit.OffsetPosition, 0.001f, "slider refresh preserves typed values outside its range" );
				check.True( !toggle.HasClass( "grid-locked" ) && toggle.Icon == "lock_open" && source.GridLock, "draft shows the unlocked class state and icon while the source stays locked" );
				check.Equal( saved, ToolPresetSettings.Capture( source ).ToJsonString(), "draft edits leave the source alone" );
				check.Equal( saved, values.ToJsonString(), "draft edits leave the loaded preset alone" );

				var updated = JsonNode.Parse( ToolPresetSettings.Capture( edit ).ToJsonString() ).AsObject();
				ToolPresetSettings.Apply( source, updated );
				source.NormalizeOffsets();
				check.Near( wide, source.OffsetPosition, 0.001f, "wide preset survives capture and application" );
				check.True( source.OffsetPosition.Equals( edit.OffsetPosition ) && source.OffsetAngles.Equals( edit.OffsetAngles ) &&
					!source.GridLock && source.MoveGrid == 8f && source.TurnGrid == 15f, "explicit apply transfers edited settings" );
			}
			finally
			{
				body?.Delete( true );
				draft.Dispose();
			}

			// Older saved settings contain only the existing vector keys.
			var legacy = new JsonObject { ["OffsetPosition"] = values["OffsetPosition"].DeepClone(), ["OffsetAngles"] = values["OffsetAngles"].DeepClone() };
			source.GridLock = true;
			source.MoveGrid = 4f;
			source.TurnGrid = 5f;
			ToolPresetSettings.Apply( source, legacy );
			check.True( source.OffsetPosition.Equals( new Vector3( 16, -32, 48 ) ) && source.OffsetAngles.Equals( new Angles( -30, 60, 90 ) ),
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
