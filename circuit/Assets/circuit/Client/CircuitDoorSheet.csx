using Sandbox.UI;

public sealed class CircuitDoorSheet : Panel
{
	readonly CircuitDoorTool tool;
	readonly Dictionary<string, Panel> rows = new();
	readonly Panel hardware;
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
					gap: $hud-radius-sm;
					font-size: $ui-settings-font;
					color: $ui-text;
					pointer-events: all;
					.door-hardware, .door-fade { gap: $hud-radius-sm; flex-shrink: 0; }
					.door-line, .door-model {
						width: 100%;
						flex-shrink: 0;
						align-items: center;
						gap: $hud-radius-sm;
					}
					.door-model, .door-button {
						background-color: $ui-well;
						border-radius: $ui-menu-radius;
						border: 1px solid transparent;
						padding: $hud-radius-sm;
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

					.door-check { color: $ui-sidebar-heading-text; opacity: 0; }
					.selected .door-check { opacity: 1; color: $ui-selected-text; }
					.door-hint { white-space: normal; color: $ui-text-label; flex-shrink: 0; }
					.door-title, .door-button { flex-grow: 1; white-space: normal; }
					.door-line .door-button { width: 50%; }
					.door-button {
						min-height: $ui-menu-control-height;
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
		normal.AddEventListener( "onclick", () => tool.Fading = false );
		fading = modes.AddChild<Label>( "door-button" );
		CircuitSheetPhrase.Set( fading, "#circuit.component.fading_door" );
		fading.AddEventListener( "onclick", () => tool.Fading = true );
		fade = AddChild<Panel>( "door-fade" );
		fade.Style.FlexDirection = FlexDirection.Column;
		edit = fade.AddChild<Label>( "door-button" );
		CircuitSheetPhrase.Set( edit, "#circuit.hint.edit" );
		edit.AddEventListener( "onclick", () => tool.EditingFade = !tool.EditingFade );
		fade.AddChild( new CircuitCatalogSheet( tool.Fade, true ) );
		hardware = AddChild<Panel>( "door-hardware" );
		hardware.Style.FlexDirection = FlexDirection.Column;
		CircuitSheetPhrase.Set( hardware.AddChild<Label>( "door-hint" ), "#circuit.door.snap_hint" );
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
		row.AddChild<IconPanel>( "door-check" ).Text = "check";
		row.AddEventListener( "onclick", () => tool.Hardware = id );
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
		CircuitDistrictPicker.Add( models, () => tool.District, value => tool.District = value,
			style => CircuitDoorMount.ModelFor( tool.Hardware, style )?.Name );
		foreach ( var pair in rows ) pair.Value.SetClass( "selected", pair.Key == shown );
	}
}
