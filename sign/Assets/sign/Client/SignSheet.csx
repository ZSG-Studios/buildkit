using Sandbox.UI;

/// <summary>
/// The tool panel: pick, add, remove and reorder lines, then edit the picked line and the screen.
/// Named presets are Sandbox's own preset bar, which saves the whole design on this machine.
/// </summary>
public sealed class SignSheet : Panel
{
	SignTool tool;
	Panel lineList;
	UISheet lineFields;
	int selected;
	string shown;

	public void Bind( SignTool target )
	{
		tool = target;
		AddClass( "sign-sheet" );
		StyleSheet.Load( "/sign/Client/SignSheet.scss" );

		AddChild<Label>( "sign-heading" ).Text = "#sign.sheet.lines";
		lineList = AddChild<Panel>( "sign-lines" );

		var buttons = AddChild<Panel>( "sign-buttons" );
		AddButton( buttons, "add", "#sign.sheet.add" );
		AddButton( buttons, "delete", "#sign.sheet.remove" );
		AddButton( buttons, "arrow_upward", "#sign.sheet.up" );
		AddButton( buttons, "arrow_downward", "#sign.sheet.down" );

		lineFields = AddChild<UISheet>( "sign-fields" );

		AddChild<Label>( "sign-heading" ).Text = "#sign.sheet.screen";
		AddChild<UISheet>( "sign-fields" ).Target = Fields( new SignScreenSettings( tool ) );
		// The address does nothing without the Extender, so it is not offered there.
		if ( SignWeb.Available() ) AddChild<UISheet>( "sign-fields" ).Target = Fields( new SignWebSettings( tool ) );

		AddChild<Label>( "sign-help" ).Text = "#sign.sheet.placeholders";
		if ( SignWeb.Available() ) AddChild<Label>( "sign-help" ).Text = "#sign.sheet.web";

		Select( 0 );
	}

	static object Fields( object source )
		=> Game.TypeLibrary.GetSerializedObject( source ).Where( p => UISheet.PropertiesAndButtons( p ) ).ToList();

	void AddButton( Panel row, string icon, string tooltip )
	{
		var button = row.AddChild<SignButton>();
		button.Owner = this;
		button.Icon = icon;
		button.Tooltip = tooltip;
	}

	/// <summary>What a line button does, named by its icon.</summary>
	public void Press( string icon )
	{
		if ( icon == "add" ) AddLine();
		else if ( icon == "delete" ) RemoveLine();
		else MoveLine( icon == "arrow_upward" ? -1 : 1 );
	}

	public override void Tick()
	{
		base.Tick();
		if ( shown != tool.Design ) Refresh();
	}

	public void Select( int index )
	{
		var count = tool.Current().Lines.Count;
		selected = Math.Clamp( index, 0, Math.Max( count - 1, 0 ) );
		lineFields.Target = count == 0 ? null : Fields( new SignLineSettings( tool, selected ) );
		Refresh();
	}

	// The list is rebuilt only when the number of lines changes; otherwise its captions are updated.
	void Refresh()
	{
		shown = tool.Design;
		var lines = tool.Current().Lines;
		if ( selected >= lines.Count && lines.Count > 0 )
		{
			Select( lines.Count - 1 );
			return;
		}

		if ( lineList.ChildrenCount != lines.Count )
		{
			lineList.DeleteChildren( true );
			for ( var i = 0; i < lines.Count; i++ )
			{
				var row = lineList.AddChild<SignLineRow>( "sign-line" );
				row.Owner = this;
				row.Index = i;
				row.AddChild<Label>( "text" ).Tokenize = false;
				row.AddChild<IconPanel>( "check" ).Text = "check";
			}
		}

		var n = 0;
		foreach ( var row in lineList.Children )
		{
			if ( n >= lines.Count ) break;
			var label = row.Children.OfType<Label>().First( x => x.HasClass( "text" ) );
			label.Text = $"{n + 1}. {lines[n].Text}";
			row.SetClass( "active", n == selected );
			n++;
		}
	}

	void AddLine()
	{
		var design = tool.Editable();
		if ( design.Lines.Count >= SignDesign.MaxLines ) return;
		var last = design.Lines.Count > 0 ? design.Lines[design.Lines.Count - 1] : new SignLine();
		design.Lines.Add( new SignLine { Text = "", Size = last.Size, Color = last.Color, Font = last.Font, Align = last.Align } );
		tool.Store( design );
		Select( design.Lines.Count - 1 );
	}

	void RemoveLine()
	{
		var design = tool.Editable();
		if ( selected < 0 || selected >= design.Lines.Count || design.Lines.Count <= 1 ) return;
		design.Lines.RemoveAt( selected );
		tool.Store( design );
		Select( selected );
	}

	void MoveLine( int step )
	{
		var design = tool.Editable();
		var to = selected + step;
		if ( selected < 0 || selected >= design.Lines.Count || to < 0 || to >= design.Lines.Count ) return;
		var line = design.Lines[selected];
		design.Lines[selected] = design.Lines[to];
		design.Lines[to] = line;
		tool.Store( design );
		Select( to );
	}
}
