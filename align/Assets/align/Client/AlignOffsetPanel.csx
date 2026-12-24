using Sandbox.UI;

/// <summary>Edits the tool's own preset properties. Grid steps apply to offsets only.</summary>
public sealed class AlignOffsetPanel : Panel
{
	AlignTool tool;
	UIButton toggle;
	Label moveSize;
	Label turnSize;
	readonly TextEntry[] inputs = new TextEntry[6];
	readonly SliderControl[] sliders = new SliderControl[6];
	readonly float[] displayed = new float[6];
	readonly float[] positions = new float[6];
	readonly float[] distances = new float[] { 0.125f, 0.25f, 0.5f, 1, 2, 4, 8, 16, 32 };
	readonly float[] degrees = new float[] { 1, 2, 5, 10, 15, 30, 45, 60, 90 };
	bool locked;
	float moveStep;
	float turnStep;
	const int ToggleLock = 0, Zero = 1, MoveDown = 2, MoveUp = 3, TurnDown = 4, TurnUp = 5;
	readonly Dictionary<Panel, int> buttons = new();

	public void Bind( AlignTool target )
	{
		tool = target;
		AddClass( "align-offsets" );
		// A peer can have the stock theme without our addon stylesheet.
		Style.FlexDirection = FlexDirection.Column;
		Style.Width = Length.Percent( 100 );
		Style.FlexShrink = 0;
		StyleSheet.Parse( @"
			@import ""/UI/Theme.scss"";
			.align-offsets {
				font-size: $ui-settings-font;
				color: $ui-text;
				gap: $hud-radius-sm;
				margin-bottom: $ui-section-gap;
				.offset-bar, .axes, .steps {
					flex-direction: row;
					align-items: center;
					flex-shrink: 0;
					gap: $hud-radius-sm;
				}
				.offset-bar, .axes { width: 100%; }
				.offset-bar { flex-wrap: wrap; }
				.offset-bar > .button { padding: 0 8px; gap: $hud-radius-sm; }
				.grid-lock, .offset-title { flex-grow: 1; min-width: 0; }
				.grid-lock.grid-locked { @include ui-selected( $ui-selected-bg ); }
				.offset-title { @include ui-section-header; }
				.step-value { width: 52px; text-align: center; color: $ui-text-strong; }
				.axis { flex-direction: column; flex-basis: 0; min-width: 0; gap: 2px; }
				.axis-name { width: 100%; text-align: center; color: $ui-text-muted; }
				.axis-value, .axis-slider {
					min-width: 0;
					height: $ui-menu-control-height;
					pointer-events: all;
				}
				.axis-value {
					background-color: $ui-row-alt;
					color: $ui-text-strong;
					padding: 0 $hud-radius-sm;
					border-radius: $ui-menu-radius;
					border: 1px solid transparent;
					align-items: center;
					text-align: center;
					&:focus { border-color: $color-accent; }
				}
			}", true );
		StyleSheet.Load( "/align/Client/AlignOffsetPanel.scss" );
		var bar = AddChild<Panel>( "offset-bar" );
		toggle = Button( bar, "grid-lock", "#align.setting.grid_lock", "lock_open", ToggleLock );
		toggle.Tooltip = "#align.tip.lock";
		var reset = Button( bar, "zero", "#align.axis.reset", "restart_alt", Zero );
		reset.Tooltip = "#align.tip.reset";
		moveSize = Group( "#align.setting.offset_position", "move-grid", false );
		var move = AddChild<Panel>( "axes" );
		Axis( move, 0, "x" );
		Axis( move, 1, "y" );
		Axis( move, 2, "z" );
		turnSize = Group( "#align.setting.offset_angles", "turn-grid", true );
		var turn = AddChild<Panel>( "axes" );
		Axis( turn, 3, "pitch" );
		Axis( turn, 4, "yaw" );
		Axis( turn, 5, "roll" );
		Apply();
	}

	// English cases generated from align.lang. A native translation always wins.
	internal static string Caption( string key, string resolved )
	{
		if ( resolved != key && resolved != key.Substring( 1 ) ) return resolved;
		switch ( key )
		{
			case "#align.setting.grid_lock": return "Grid Lock";
			case "#align.axis.reset": return "Reset";
			case "#align.axis.smaller": return "Smaller grid step";
			case "#align.axis.larger": return "Larger grid step";
			case "#align.axis.x": return "X";
			case "#align.axis.y": return "Y";
			case "#align.axis.z": return "Z";
			case "#align.axis.pitch": return "Pitch";
			case "#align.axis.yaw": return "Yaw";
			case "#align.axis.roll": return "Roll";
			case "#align.setting.offset_position": return "Move by";
			case "#align.setting.offset_angles": return "Turn by";
			default: return resolved;
		}
	}

	static void Phrase( Label label, string key )
	{
		label.Text = key;
		var text = Caption( key, label.Text );
		if ( text != label.Text ) label.Text = text;
	}

	UIButton Button( Panel row, string name, string title, string icon, int does )
	{
		var button = row.AddChild<UIButton>( name );
		button.Text = title;
		var label = button.Descendants.OfType<Label>().FirstOrDefault( x => x.ElementName != "iconpanel" );
		if ( label is not null )
		{
			var text = Caption( title, label.Text );
			if ( text != label.Text ) button.Text = text;
		}
		button.Icon = icon;
		buttons[button] = does;
		return button;
	}

	// Overrides, not listeners: the engine keeps no delegate of ours, so a script reload breaks nothing.
	protected override void OnEvent( PanelEvent e )
	{
		if ( e.Is( "onclick" ) && Click( e.Target ) )
		{
			e.StopPropagation();
			return;
		}

		if ( e.Target is TextEntry entry )
		{
			var i = System.Array.IndexOf( inputs, entry );
			if ( i >= 0 ) Edited( e.Name, i );
		}

		base.OnEvent( e );
	}

	bool Click( Panel target )
	{
		for ( var panel = target; panel is not null && panel != this; panel = panel.Parent )
		{
			if ( !buttons.TryGetValue( panel, out var does ) ) continue;
			if ( does == ToggleLock ) { tool.GridLock = !tool.GridLock; Apply(); }
			else if ( does == Zero ) { tool.OffsetPosition = Vector3.Zero; tool.OffsetAngles = new Angles( 0, 0, 0 ); Apply(); }
			else StepGrid( does >= TurnDown, does == MoveUp || does == TurnUp ? 1 : -1 );
			return true;
		}

		return false;
	}

	void Edited( string name, int i )
	{
		var input = inputs[i];
		if ( name == "onsubmit" ) { Commit( i ); input.Blur(); }
		else if ( name == "onblur" ) Commit( i );
		else if ( name == "onescape" )
		{
			input.Text = Read( i ).ToString();
			input.Blur();
		}
	}

	Label Group( string title, string name, bool angle )
	{
		var row = AddChild<Panel>( "offset-bar" );
		Phrase( row.AddChild<Label>( "offset-title" ), title );
		var steps = row.AddChild<Panel>( name );
		steps.AddClass( "steps" );
		var down = Button( steps, "decrease", "#align.axis.smaller", "remove", angle ? TurnDown : MoveDown );
		down.MakeIconOnly();
		down.Tooltip = Caption( "#align.axis.smaller", down.Tooltip );
		var label = steps.AddChild<Label>( "step-value" );
		var up = Button( steps, "increase", "#align.axis.larger", "add", angle ? TurnUp : MoveUp );
		up.MakeIconOnly();
		up.Tooltip = Caption( "#align.axis.larger", up.Tooltip );
		return label;
	}

	void StepGrid( bool angle, int direction )
	{
		var choices = angle ? degrees : distances;
		var current = angle ? tool.TurnGrid : tool.MoveGrid;
		for ( int i = direction > 0 ? 0 : choices.Length - 1; i >= 0 && i < choices.Length; i += direction )
		{
			if ( (choices[i] - current) * direction <= 0 ) continue;
			if ( angle ) tool.TurnGrid = choices[i];
			else tool.MoveGrid = choices[i];
			break;
		}
		Apply();
	}

	void Axis( Panel row, int i, string name )
	{
		var cell = row.AddChild<Panel>( "axis-" + name );
		cell.AddClass( "axis" );
		cell.Style.FlexDirection = FlexDirection.Column;
		cell.Style.FlexGrow = 1;
		Phrase( cell.AddChild<Label>( "axis-name" ), "#align.axis." + name );
		var input = cell.AddChild<TextEntry>( "axis-value" );
		input.Style.Width = Length.Percent( 100 );
		input.Tooltip = i < 3 ? "#align.tip.move" : "#align.tip.turn";
		inputs[i] = input;
		var slider = cell.AddChild<SliderControl>( "axis-slider" );
		slider.Style.Width = Length.Percent( 100 );
		slider.Tooltip = input.Tooltip;
		sliders[i] = slider;
		slider.ShowTextEntry = false;
		slider.ShowRange = false;
	}

	void Commit( int i )
	{
		var field = inputs[i];
		if ( float.TryParse( field.Text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.CurrentCulture, out var number ) && float.IsFinite( number ) )
			Write( i, number );
		field.Text = Read( i ).ToString();
	}

	float Read( int i )
	{
		var v = tool.OffsetPosition;
		var a = tool.OffsetAngles;
		if ( i == 0 ) return v.x;
		if ( i == 1 ) return v.y;
		if ( i == 2 ) return v.z;
		if ( i == 3 ) return a.pitch;
		if ( i == 4 ) return a.yaw;
		return a.roll;
	}

	void Write( int i, float value )
	{
		if ( i < 3 )
		{
			var v = tool.OffsetPosition;
			tool.OffsetPosition = new Vector3( i == 0 ? value : v.x, i == 1 ? value : v.y, i == 2 ? value : v.z );
		}
		else
		{
			var a = tool.OffsetAngles;
			tool.OffsetAngles = new Angles( i == 3 ? value : a.pitch, i == 4 ? value : a.yaw, i == 5 ? value : a.roll );
		}
		Apply();
	}

	void Apply()
	{
		tool.NormalizeOffsets();
		locked = tool.GridLock;
		moveStep = tool.MoveGrid;
		turnStep = tool.TurnGrid;
		toggle.SetClass( "grid-locked", locked );
		toggle.Icon = locked ? "lock" : "lock_open";
		moveSize.Text = moveStep.ToString();
		turnSize.Text = turnStep.ToString() + "°";
		for ( int i = 0; i < 6; ++i )
		{
			var slider = sliders[i];
			var limit = i < 3 ? AlignOffsetGrid.PositionLimit : 180f;
			var step = i < 3 ? moveStep : turnStep;
			if ( locked && step > 0 ) limit = (float)(Math.Floor( (double)limit / step ) * step);
			slider.Min = -limit;
			slider.Max = limit;
			// Native ticks start at Min. One half-range marks zero exactly.
			slider.TickStep = limit;
			slider.Step = locked ? step : 0.125f;
			displayed[i] = Read( i );
			slider.Value = displayed[i];
			positions[i] = slider.Value;
			if ( !inputs[i].HasFocus ) inputs[i].Text = displayed[i].ToString();
		}
	}

	public override void Tick()
	{
		base.Tick();
		if ( tool is null ) return;
		// A preset, reload or another control may replace the value between frames.
		if ( locked != tool.GridLock || moveStep != tool.MoveGrid || turnStep != tool.TurnGrid )
		{
			Apply();
			return;
		}
		for ( int i = 0; i < 6; ++i )
		{
			if ( Read( i ) != displayed[i] ) { Apply(); return; }
			if ( sliders[i].Value != positions[i] ) { Write( i, sliders[i].Value ); return; }
		}
	}
}
