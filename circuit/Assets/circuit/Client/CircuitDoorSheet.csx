using Sandbox.UI;

public sealed class CircuitDoorSheet : Panel
{
	readonly CircuitDoorTool tool;
	readonly Dictionary<string, Panel> rows = new();
	readonly Panel front;
	readonly Panel hardware;
	readonly Panel fade;
	readonly Label normal;
	readonly Label fading;
	readonly Label edit;
	readonly Panel back;
	readonly CircuitDoorAxis height;
	readonly CircuitDoorAxis offset;
	string shown;
	int side;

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
					.door-model, .door-button, .door-step {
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

					.door-symbol { color: $ui-text; }
					.door-check { color: $ui-sidebar-heading-text; opacity: 0; }
					.selected .door-check { opacity: 1; color: $ui-selected-text; }
					.selected .door-symbol { color: $ui-selected-text; }
					.door-title, .door-button { flex-grow: 1; white-space: normal; }
					.door-line .door-button { width: 50%; }
					.door-button, .door-step {
						min-height: $ui-menu-control-height;
						text-align: center;
						align-items: center;
						justify-content: center;
					}
					.door-step { width: $ui-menu-control-height; flex-shrink: 0; }
					.door-field {
						@include ui-text-entry;
						width: 38%;
						height: $ui-menu-control-height;
						text-align: center;
						pointer-events: all;
					}
					.door-slider { width: 100%; height: $ui-menu-control-height; flex-shrink: 0; pointer-events: all; }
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
		Choice( "bare" );
		Choice( "handle" );
		Choice( "key" );
		Choice( "keypad" );
		Choice( "smart" );
		districtPicker = hardware.AddChild<Panel>( "door-district" );
		districtPicker.Style.FlexDirection = FlexDirection.Column;
		districtPicker.Style.FlexShrink = 0;
		var sides = hardware.AddChild<Panel>( "door-line" );
		front = SideButton( sides, 1, "#circuit.door.front" );
		back = SideButton( sides, -1, "#circuit.door.back" );
		height = new CircuitDoorAxis( hardware, tool, true );
		offset = new CircuitDoorAxis( hardware, tool, false );
		var reset = hardware.AddChild<Label>( "door-button" );
		CircuitSheetPhrase.Set( reset, "#circuit.door.reset" );
		reset.AddEventListener( "onclick", () => tool.ResetPose() );
		Refresh();
	}

	void Choice( string id )
	{
		var row = hardware.AddChild<Panel>( "door-model" );
		rows[id] = row;
		Thumbnail( row, id );
		CircuitSheetPhrase.Set( row.AddChild<Label>( "door-title" ), CircuitDoorMount.Title( id ) );
		row.AddChild<IconPanel>( "door-check" ).Text = "check";
		row.AddEventListener( "onclick", () => tool.Hardware = id );
	}

	void Thumbnail( Panel row, string id )
	{
		var thumb = row.AddChild<Panel>( "door-thumb" );
		if ( id == "bare" )
		{
			thumb.AddChild<IconPanel>( "door-symbol" ).Text = "meeting_room";
			return;
		}
		thumbs[id] = thumb;
	}

	readonly Dictionary<string, Panel> thumbs = new();
	int shownDistrict = -1;

	void DrawThumb( Panel thumb, string id )
	{
		thumb.DeleteChildren( true );
		var asset = CircuitDoorMount.ModelFor( id, tool.District );
		if ( asset is not null && !asset.IsError && !string.IsNullOrEmpty( asset.ResourcePath ) )
			thumb.AddChild<Image>( "door-asset" ).SetTexture( $"thumb:{asset.ResourcePath}" );
	}

	Panel SideButton( Panel parent, int face, string title )
	{
		var button = parent.AddChild<Label>( "door-button" );
		CircuitSheetPhrase.Set( button, title );
		button.AddEventListener( "onclick", () => tool.Side = face );
		return button;
	}

	readonly Panel districtPicker;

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
		districtPicker.Style.Display = tool.Hardware == "bare" ? DisplayMode.None : DisplayMode.Flex;
		hardware.Style.Display = tool.Fading ? DisplayMode.None : DisplayMode.Flex;
		fade.Style.Display = tool.Fading ? DisplayMode.Flex : DisplayMode.None;
		if ( shown != tool.Hardware )
		{
			shown = tool.Hardware;
			districtPicker.DeleteChildren( true );
			if ( shown != "bare" )
				CircuitDistrictPicker.Add( districtPicker, () => tool.District, value => tool.District = value,
					style => CircuitDoorMount.ModelFor( tool.Hardware, style )?.Name );
			foreach ( var pair in rows ) pair.Value.SetClass( "selected", pair.Key == shown );
		}
		if ( shownDistrict != tool.District )
		{
			shownDistrict = tool.District;
			foreach ( var thumb in thumbs ) DrawThumb( thumb.Value, thumb.Key );
		}
		if ( side != tool.Side )
		{
			side = tool.Side;
			front.SetClass( "selected", side == 1 );
			back.SetClass( "selected", side == -1 );
		}
		height.Refresh();
		offset.Refresh();
	}
}

public sealed class CircuitDoorAxis
{
	readonly CircuitDoorTool tool;
	readonly bool vertical;
	readonly TextEntry field;
	readonly SliderControl slider;
	float shown;
	float thumb;

	public CircuitDoorAxis( Panel parent, CircuitDoorTool tool, bool vertical )
	{
		this.tool = tool;
		this.vertical = vertical;
		var line = parent.AddChild<Panel>( "door-line" );
		CircuitSheetPhrase.Set( line.AddChild<Label>( "door-title" ), vertical ? "#circuit.door.height" : "#circuit.door.offset" );
		Nudge( line, -0.125f );
		field = line.AddChild<TextEntry>( "door-field" );
		field.AddEventListener( "onsubmit", () => { Commit(); field.Blur(); } );
		field.AddEventListener( "onblur", () => Commit() );
		field.AddEventListener( "onescape", () => { field.Text = Value.ToString(); field.Blur(); } );
		Nudge( line, 0.125f );
		slider = parent.AddChild<SliderControl>( "door-slider" );
		slider.ShowTextEntry = false;
		slider.ShowRange = false;
		slider.Min = -512f;
		slider.Max = 512f;
		slider.TickStep = 128f;
		slider.Step = 0.125f;
		Display();
	}

	float Value
	{
		get => vertical ? tool.Height : tool.Offset;
		set
		{
			if ( vertical ) tool.Height = value;
			else tool.Offset = value;
		}
	}

	void Nudge( Panel line, float amount )
	{
		var button = line.AddChild<Label>( "door-step" );
		button.Text = amount < 0 ? "−" : "+";
		button.AddEventListener( "onclick", () => Value += amount );
	}

	void Commit()
	{
		if ( float.TryParse( field.Text, System.Globalization.NumberStyles.Float,
			System.Globalization.CultureInfo.CurrentCulture, out var value ) && float.IsFinite( value ) ) Value = value;
		field.Text = Value.ToString();
		Display();
	}

	void Display()
	{
		shown = Value;
		slider.Value = shown;
		thumb = slider.Value;
		if ( !field.HasFocus ) field.Text = shown.ToString();
	}

	public void Refresh()
	{
		if ( shown != Value ) Display();
		else if ( slider.Value != thumb )
		{
			Value = (float)Math.Round( (double)slider.Value * 8 ) / 8f;
			Display();
		}
	}
}
