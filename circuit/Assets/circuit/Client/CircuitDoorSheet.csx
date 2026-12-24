using Sandbox.UI;

public sealed class CircuitDoorSheet : Panel
{
	readonly CircuitDoorTool tool;
	readonly Dictionary<string, Panel> rows = new();
	readonly Panel hardware;
	readonly Panel identity;
	readonly Panel models;
	readonly Panel timer;
	SliderControl seconds;
	int displayedSeconds;
	readonly Panel fade;
	readonly Label normal;
	readonly Label fading;
	readonly Label edit;
	readonly Dictionary<string, Panel> thumbs = new();
	int shownDistrict = -1;
	string shown;

	public CircuitDoorSheet( CircuitDoorTool tool )
	{
		this.tool = tool;
		AddClass( "circuit-door" );
		// Local guests can receive the sheet script without its addon stylesheet.
		// Keep controls legible using the game's own theme in either case.
		StyleSheet.Parse( @"
			@import ""/UI/Theme.scss"";

			@mixin component-theme
			{
				.circuit-door {
					flex-direction: column;
					width: 100%;
					flex-shrink: 0;
					gap: $hud-radius;
					font-size: $ui-settings-font;
					color: $ui-text;
					pointer-events: all;
					.door-hardware, .door-fade, .door-timer, .door-models {
						width: 100%;
						min-width: 0;
						gap: $hud-radius;
						flex-shrink: 0;
					}
					.door-line { flex-wrap: wrap; }
					.door-line, .door-model {
						width: 100%;
						flex-shrink: 0;
						align-items: center;
						gap: $hud-radius;
					}
					.door-model, .door-button {
						background-color: $ui-well;
						border-radius: $ui-menu-radius;
						border: 1px solid transparent;
						padding: 6px 8px;
						cursor: pointer;
						pointer-events: all;
						&:hover { background-color: $ui-hover-fill; }
						&.selected { border-color: $color-accent; @include ui-selected( $ui-catalog-selected-bg ); }
					}
					.door-thumb {
						position: relative;
						overflow: hidden;
						width: $ui-menu-control-height;
						height: $ui-menu-control-height;
						flex-shrink: 0;
						justify-content: center;
						align-items: center;
						pointer-events: none;
					}
					.door-asset { width: 100%; height: 100%; }

					.door-check { color: $ui-sidebar-heading-text; opacity: 0; flex-shrink: 0; }
					.selected .door-check { opacity: 1; color: $ui-selected-text; }
					.door-hint {
						width: 100%;
						padding: 4px 6px;
						white-space: normal;
						color: $ui-text-label;
						flex-shrink: 0;
					}
					.door-title, .door-button { flex-grow: 1; min-width: 0; white-space: normal; }
					.door-model .door-title { flex-basis: 0; }
					.door-line .door-button { flex-basis: 124px; flex-shrink: 1; }
					.door-timer .door-title, .door-seconds { width: 100%; min-width: 0; flex-shrink: 0; }
					.door-button {
						min-height: 36px;
						text-align: center;
						align-items: center;
						justify-content: center;
					}
				}
			}

			@import ""/UI/Theme/Apply.scss"";
		", true );
		StyleSheet.Load( "/circuit/Client/CircuitDoorSheet.scss" );
		var modes = AddChild<Panel>( "door-line" );
		normal = modes.AddChild<Label>( "door-button" );
		CircuitSheetPhrase.Set( normal, "#circuit.door.hardware" );
		normal.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.door.snap_hint" );
		fading = modes.AddChild<Label>( "door-button" );
		CircuitSheetPhrase.Set( fading, "#circuit.component.fading_door" );
		fading.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.door.tip_fading" );
		fade = AddChild<Panel>( "door-fade" );
		fade.Style.FlexDirection = FlexDirection.Column;
		edit = fade.AddChild<Label>( "door-button" );
		CircuitSheetPhrase.Set( edit, "#circuit.hint.edit" );
		edit.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.door.tip_edit_fading" );
		fade.AddChild( new CircuitCatalogSheet( tool.Fade, true ) );
		identity = CircuitPlacementIdentity.Add( this, new CircuitDoorName { Tool = tool } );
		hardware = AddChild<Panel>( "door-hardware" );
		hardware.Style.FlexDirection = FlexDirection.Column;
		CircuitSheetPhrase.Set( hardware.AddChild<Label>( "door-hint" ), "#circuit.door.snap_hint" );
		Choice( "handle" );
		Choice( "key" );
		Choice( "keypad" );
		Choice( "smart" );
		timer = hardware.AddChild<Panel>( "door-timer" );
		timer.Style.FlexDirection = FlexDirection.Column;
		timer.Style.FlexShrink = 0;
		models = hardware.AddChild<Panel>( "door-models" );
		models.Style.FlexDirection = FlexDirection.Column;
		models.Style.FlexShrink = 0;
		Refresh();
	}

	void RefreshTimer()
	{
		if ( !tool.TimedUnlock )
		{
			if ( seconds is not null ) timer.DeleteChildren( true );
			seconds = null;
			timer.Style.Display = DisplayMode.None;
			return;
		}
		if ( seconds is null )
		{
			timer.Style.Display = DisplayMode.Flex;
			CircuitSheetPhrase.Set( timer.AddChild<Label>( "door-title" ), "#circuit.door.unlock_seconds" );
			seconds = timer.AddChild<SliderControl>( "door-seconds" );
			seconds.ShowTextEntry = true;
			seconds.Min = 1;
			seconds.Max = 60;
			seconds.Step = 1;
			seconds.TickStep = 5;
			seconds.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.door.unlock_hint" );
			CircuitSheetPhrase.Set( timer.AddChild<Label>( "door-hint" ), "#circuit.door.unlock_hint" );
		}
		else if ( displayedSeconds == tool.UnlockSeconds && seconds.Value != displayedSeconds )
			tool.UnlockSeconds = (int)Math.Round( seconds.Value );

		displayedSeconds = tool.UnlockSeconds;
		if ( seconds.Value != displayedSeconds ) seconds.Value = displayedSeconds;
	}

	void Choice( string id )
	{
		var row = hardware.AddChild<Panel>( "door-model" );
		rows[id] = row;
		thumbs[id] = row.AddChild<Panel>( "door-thumb" );
		CircuitSheetPhrase.Set( row.AddChild<Label>( "door-title" ), CircuitDoorMount.Title( id ) );
		row.Tooltip = id switch
		{
			"handle" => CircuitSheetPhrase.Resolve( "#circuit.door.tip_handle" ),
			"key" => CircuitSheetPhrase.Resolve( "#circuit.door.tip_key" ),
			"keypad" => CircuitSheetPhrase.Resolve( "#circuit.door.tip_keypad" ),
			_ => CircuitSheetPhrase.Resolve( "#circuit.door.tip_smart" )
		};
		row.AddChild<IconPanel>( "door-check" ).Text = "check";
		row.UserData = id;
	}

	// Overridden, not subscribed: a script reload drops or kills a stored listener.
	protected override void OnClick( MousePanelEvent e )
	{
		for ( var p = e.Target; p != null && p != this; p = p.Parent )
		{
			if ( p == normal ) tool.Fading = false;
			else if ( p == fading ) tool.Fading = true;
			else if ( p == edit ) tool.EditingFade = !tool.EditingFade;
			else if ( p.Parent == hardware && p.UserData is string id && rows.ContainsKey( id ) ) tool.Hardware = id;
			else continue;
			return;
		}
	}

	public override void Tick()
	{
		base.Tick();
		Refresh();
	}

	void Refresh()
	{
		var allowed = !CircuitCatalog.IsExcluded( "control.fading_door" );
		fading.Style.Display = allowed ? DisplayMode.Flex : DisplayMode.None;
		if ( !allowed && tool.Fading ) tool.Fading = false;
		normal.SetClass( "selected", !tool.Fading );
		fading.SetClass( "selected", tool.Fading );
		edit.SetClass( "selected", tool.EditingFade );
		hardware.Style.Display = tool.Fading ? DisplayMode.None : DisplayMode.Flex;
		identity.Style.Display = tool.Fading ? DisplayMode.None : DisplayMode.Flex;
		fade.Style.Display = tool.Fading ? DisplayMode.Flex : DisplayMode.None;
		if ( !tool.Fading && shownDistrict != tool.District )
		{
			shownDistrict = tool.District;
			foreach ( var pair in thumbs )
			{
				pair.Value.DeleteChildren( true );
				var asset = CircuitDoorMount.ModelFor( pair.Key, shownDistrict );
				if ( asset is not null && !asset.IsError && !string.IsNullOrEmpty( asset.ResourcePath ) )
					pair.Value.AddChild<Image>( "door-asset" ).SetTexture( $"thumb:{asset.ResourcePath}" );
			}
		}
		RefreshTimer();
		if ( shown == tool.Hardware ) return;
		shown = tool.Hardware;
		models.DeleteChildren( true );
		CircuitDistrictPicker.Add( models, new CircuitDoorDistrict { Tool = tool } );
		foreach ( var pair in rows ) pair.Value.SetClass( "selected", pair.Key == shown );
	}
}
