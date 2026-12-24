using Sandbox.UI;

/// <summary>Local editing and completion. Check sends an explicit compile request to the host.</summary>
public sealed class CircuitChipEditor : Panel
{
	readonly CircuitChipTool tool;
	readonly CircuitChipFiles files = new();
	readonly TextEntry nameEntry;
	readonly CircuitChipSource source;
	readonly Label status;
	readonly Panel layoutReview;
	readonly Label layoutWarning;
	readonly Label position;
	readonly Panel fileList;
	readonly Panel problems;
	readonly Panel suggestions;
	readonly Panel ports;
	readonly TextEntry portName;
	readonly List<UIButton> portTypes = new();
	readonly Panel actions;
	readonly Panel types;
	readonly Panel adds;
	string portType = "number";
	CircuitChipLexResult lexed;
	int shownAnswers = -1;
	bool showingProgramAnswer;
	int shownCaret = -1;
	string shownSource;
	string shownName;
	string analysed;
	string prefix;
	bool painted;
	RealTimeSince sinceEdit;

	public CircuitChipEditor( CircuitChipTool tool )
	{
		this.tool = tool;
		AddClass( "circuit-chip-editor" );
		StyleSheet.Load( "/circuit/Client/Chip/CircuitChipEditor.scss" );
		// Override the low-contrast Delete colours on guests with an older sheet.
		StyleSheet.Parse( @"
			@import ""/UI/Theme.scss"";

			@mixin component-theme
			{
				.circuit-chip-editor .row > UIButton.button.delete {
					background-color: $ui-well;
					color: $ui-text-strong;
					IconPanel, .iconpanel { color: $ui-danger; }
				}
			}

			@import ""/UI/Theme/Apply.scss"";
		" );

		layoutReview = AddChild<Panel>( "chip-layout-review" );
		layoutWarning = layoutReview.AddChild<Label>( "layout-warning" );
		var cancel = layoutReview.AddChild<UIButton>();
		cancel.AddClass( "layout-cancel" );
		cancel.Icon = "close";
		cancel.Tooltip = Tip( "cancel" );
		cancel.Text = CircuitSheetPhrase.Resolve( "#circuit.edit.cancel" );
		UpdateReview();

		CircuitPlacementIdentity.Add( this, new CircuitChipName { Tool = tool } );
		CircuitDistrictPicker.Add( this, new CircuitChipDistrict { Tool = tool } );
		nameEntry = AddChild<TextEntry>( "name" );
		nameEntry.Placeholder = "#circuit.chip.editor.name";
		nameEntry.Tooltip = Tip( "name" );
		shownName = tool.FileName ?? "";
		nameEntry.Text = shownName;
		actions = AddChild<Panel>( "row" );
		AddButton( actions, "fact_check", "check" );
		AddButton( actions, "save", "save" );
		AddButton( actions, "note_add", "new" );
		AddButton( actions, "delete", "delete" );

		AddChild<Label>( "ports-heading" ).Text = "#circuit.chip.editor.ports";
		ports = AddChild<Panel>( "ports" );
		AddChild<Label>( "port-hint" ).Text = "#circuit.chip.editor.ports_hint";
		portName = AddChild<TextEntry>( "port-name" );
		portName.Placeholder = "#circuit.chip.editor.port_name";
		types = AddChild<Panel>( "port-types" );
		foreach ( var type in CircuitChipPortScan.TypeNames() )
		{
			var button = types.AddChild<UIButton>();
			button.AddClass( "port-type" );
			button.Text = type;
			button.UserData = type;
			button.SetClass( "selected", type == portType );
			portTypes.Add( button );
		}
		adds = AddChild<Panel>( "port-add" );
		AddPortButton( adds, "login", "add_input" );
		AddPortButton( adds, "logout", "add_output" );

		var heading = AddChild<Panel>( "row" );
		heading.AddChild<Label>( "heading" ).Text = "#circuit.chip.editor.program";
		position = heading.AddChild<Label>( "position" );
		position.Tooltip = Tip( "position" );
		source = new CircuitChipSource();
		AddChild( source );
		source.Text = tool.Source ?? "";
		shownSource = source.Text;
		suggestions = AddChild<Panel>( "suggestions" );
		status = AddChild<Label>( "status" );
		problems = AddChild<Panel>( "problems" );
		AddChild<Label>( "heading" ).Text = "#circuit.chip.editor.files";
		fileList = AddChild<Panel>( "list" );
		RefreshFiles();
	}

	static string Tip( string key ) => CircuitSheetPhrase.Resolve( "#circuit.chip.editor.tip." + key );

	static void AddButton( Panel row, string icon, string action )
	{
		var button = row.AddChild<UIButton>();
		button.AddClass( action );
		button.Text = "#circuit.chip.editor." + action;
		button.Icon = icon;
		button.Tooltip = Tip( action );
	}

	static void AddPortButton( Panel row, string icon, string action )
	{
		var button = row.AddChild<UIButton>();
		button.AddClass( action );
		button.Text = "#circuit.chip.editor." + action;
		button.Icon = icon;
	}

	// Overridden, not subscribed: a script reload drops or kills a stored listener. The list the clicked
	// panel sits in says what it does.
	protected override void OnClick( MousePanelEvent e )
	{
		for ( var p = e.Target; p != null && p != this; p = p.Parent )
		{
			var list = p.Parent;
			if ( list == layoutReview && p.HasClass( "layout-cancel" ) ) { CancelReview(); return; }
			if ( list != actions && list != types && list != adds && list != suggestions && list != fileList &&
				!(list == problems && p.HasClass( "jump" )) ) continue;

			e.StopPropagation();
			if ( list == types ) PickType( p.UserData as string );
			else if ( list == adds ) AddPort( p.HasClass( "add_input" ) );
			else if ( list == suggestions ) Complete( p as Label );
			else if ( list == fileList )
			{
				if ( p.HasClass( "sample" ) ) OpenSample( p.UserData as string );
				else OpenFile( p.UserData as string );
			}
			else if ( list == problems ) JumpTo( p.UserData );
			else if ( p.HasClass( "check" ) ) Check();
			else if ( p.HasClass( "save" ) ) Save();
			else if ( p.HasClass( "new" ) ) New();
			else if ( p.HasClass( "delete" ) ) DeleteProgram();
			return;
		}
	}

	void PickType( string type )
	{
		if ( type is null ) return;
		portType = type;
		foreach ( var button in portTypes ) button.SetClass( "selected", button.UserData as string == type );
	}

	// Writes the port into the program's own directive line, so the text stays the only truth.
	void AddPort( bool input )
	{
		var name = (portName.Text ?? "").Trim();
		if ( name.Length > 0 ) name = char.ToUpperInvariant( name[0] ) + name.Substring( 1 );
		var changed = CircuitChipPortScan.Add( source.Text, input, name, portType );
		if ( changed is null || changed.Length > CircuitChipPolicy.Current().MaxSourceChars )
		{
			CircuitNotice.Show( "circuit.chip.editor.bad_port" );
			return;
		}

		source.Text = changed;
		tool.Source = changed;
		portName.Text = "";
		RefreshPorts( changed );
	}

	void RefreshPorts( string text )
	{
		ports.DeleteChildren( true );
		var problems = new List<string>();
		var declared = CircuitChipPortScan.Ports( text, problems );
		PortList( declared, true );
		PortList( declared, false );
		foreach ( var problem in problems ) PortLine( "port-problem", problem );
	}

	void PortList( List<CircuitChipPort> declared, bool input )
	{
		var title = ports.AddChild<Label>( "port-side" );
		title.Text = input ? "#circuit.chip.editor.inputs" : "#circuit.chip.editor.outputs";
		var native = 0;
		var shown = 0;
		foreach ( var port in declared )
		{
			if ( port.IsInput != input ) continue;
			shown++;
			// The first Number/Bool ports also work with stock Sandbox wiring.
			var signal = port.CanBeNative && native < CircuitChipPortSpec.NativeSlots ? $"  ({(input ? "In" : "Out")}{++native})" : "";
			PortLine( "port-row", $"{port.Name} : {port.Type.ToString().ToLowerInvariant()}{signal}" );
		}

		if ( shown == 0 ) ports.AddChild<Label>( "port-none" ).Text = "#circuit.chip.editor.no_ports";
	}

	void PortLine( string name, string text )
	{
		var line = ports.AddChild<Label>( name );
		line.Tokenize = false;
		line.Text = text;
	}

	public void CancelReview()
	{
		tool.CancelLayoutReview();
		UpdateReview();
	}

	void UpdateReview()
	{
		var reviewing = tool.ReviewingLayout;
		var line = reviewing ? tool.LayoutWarning : "";
		if ( layoutWarning.Text != line ) layoutWarning.Text = line;
		layoutReview.Style.Display = reviewing ? DisplayMode.Flex : DisplayMode.None;
	}

	public override void Tick()
	{
		base.Tick();
		if ( source.Text != shownSource || (tool.Source ?? "") != shownSource )
		{
			if ( source.Text != shownSource ) tool.Source = source.Text;
			else source.Text = tool.Source ?? "";
			shownSource = source.Text;
			sinceEdit = 0;
			analysed = null;
			painted = false;
			shownCaret = -1;
			suggestions.DeleteChildren( true );
			problems.DeleteChildren( true );
			status.Text = "";
		}

		var name = tool.FileName ?? "";
		if ( shownName != name )
		{
			shownName = name;
			nameEntry.Text = name;
		}

		if ( analysed != shownSource && (lexed is null || sinceEdit > 0.12f) )
		{
			analysed = shownSource;
			lexed = CircuitChipLexer.Lex( analysed, "", true );
			RefreshPorts( analysed );
			if ( !tool.HasProgramAnswer && lexed.Diagnostics.Count > 0 ) ShowProblems( lexed.Diagnostics );
		}
		if ( analysed == shownSource && lexed is not null )
		{
			if ( !painted || source.PaletteChanged() ) painted = source.Highlight( lexed );
			if ( shownCaret != source.CaretPosition ) RefreshSuggestions();
		}
		UpdateReview();
		if ( tool.Answers != shownAnswers || showingProgramAnswer != tool.HasProgramAnswer )
		{
			shownAnswers = tool.Answers;
			showingProgramAnswer = tool.HasProgramAnswer;
			if ( showingProgramAnswer ) RefreshProblems();
			else
			{
				status.Text = "";
				if ( analysed == shownSource && lexed is not null ) ShowProblems( lexed.Diagnostics );
				else problems.DeleteChildren( true );
			}
		}
	}

	void RefreshSuggestions()
	{
		shownCaret = Math.Clamp( source.CaretPosition, 0, analysed.Length );
		var line = 1;
		var start = 0;
		for ( var i = 0; i < shownCaret; i++ )
		{
			if ( analysed[i] != '\n' ) continue;
			line++;
			start = i + 1;
		}
		position.Text = $"{line} : {shownCaret - start + 1}";
		suggestions.DeleteChildren( true );
		prefix = CircuitChipSuggestions.Prefix( analysed, shownCaret, lexed );
		string hint = null;
		foreach ( var word in CircuitChipSuggestions.Matches( prefix, lexed ) )
		{
			var option = suggestions.AddChild<Label>( "completion" );
			option.Tokenize = false;
			option.Text = word;
			option.Tooltip = hint ??= Tip( "complete" );
		}
	}

	void Complete( Label item )
	{
		if ( item is null ||
			source.Text != analysed || source.HasRange() ||
			source.CaretPosition != shownCaret || string.IsNullOrEmpty( prefix ) ||
			!item.Text.StartsWith( prefix, StringComparison.Ordinal ) ) return;
		var tail = item.Text.Substring( prefix.Length );
		var call = tail.EndsWith( "()", StringComparison.Ordinal );
		if ( call && shownCaret < analysed.Length && analysed[shownCaret] == '(' )
		{
			tail = tail.Substring( 0, tail.Length - 2 );
			call = false;
		}
		source.Focus();
		source.CaretPosition = shownCaret;
		source.InsertText( tail );
		if ( call ) source.CaretPosition = shownCaret + tail.Length - 1;
		tool.Source = source.Text;
	}

	// Unsaved changes (or any Delete) need a second click within a few seconds.
	bool Confirm( string action, bool always )
	{
		if ( tool.Discard.Allow( action, source.Text, tool.SavedSource, Time.NowDouble, always ) ) return true;

		CircuitNotice.Show( always ? "circuit.chip.editor.confirm_delete" : "circuit.chip.editor.unsaved" );
		return false;
	}

	void New()
	{
		if ( !Confirm( "new", false ) ) return;

		tool.InvalidateProgramAnswer();
		tool.FileName = "";
		tool.CopiedIncludes = new Dictionary<string, string>();
		nameEntry.Text = "";
		source.Text = "@name \n@inputs \n@outputs \n\n";
		tool.Source = source.Text;
		tool.SavedSource = source.Text;
		status.Text = "";
	}

	void Save()
	{
		var path = CircuitChipFiles.CleanPath( nameEntry.Text );
		var refusal = path is null ? "circuit.chip.refuse.bad_name" : files.Save( path, source.Text, CircuitChipPolicy.Current().MaxSourceChars );
		if ( refusal is not null )
		{
			CircuitNotice.Show( refusal );
			return;
		}

		tool.FileName = path;
		tool.SavedSource = source.Text;
		tool.Discard.Clear();
		nameEntry.Text = path;
		status.Text = "#circuit.chip.editor.saved";
		RefreshFiles();
	}

	void DeleteProgram()
	{
		if ( !Confirm( "delete:" + nameEntry.Text, true ) ) return;

		var refusal = files.Delete( nameEntry.Text );
		if ( refusal is not null )
		{
			CircuitNotice.Show( refusal );
			return;
		}

		tool.FileName = "";
		status.Text = "#circuit.chip.editor.deleted";
		RefreshFiles();
	}

	void Check()
	{
		tool.Source = source.Text;
		showingProgramAnswer = false;
		problems.DeleteChildren( true );
		tool.CheckProgram();
		status.Text = "#circuit.chip.editor.checking";
	}

	void Open( string path, string text )
	{
		if ( text is null ) return;
		if ( text != source.Text && !Confirm( "open:" + path + ":" + text, false ) ) return;
		tool.Discard.Clear();

		tool.InvalidateProgramAnswer();
		tool.FileName = path;
		tool.CopiedIncludes = new Dictionary<string, string>();
		nameEntry.Text = path;
		source.Text = text;
		tool.Source = text;
		tool.SavedSource = text;
		status.Text = "";
		RefreshFiles();
	}

	void RefreshFiles()
	{
		fileList.DeleteChildren( true );
		var sampleHint = Tip( "sample" );

		foreach ( var name in CircuitChipSamples.Names )
		{
			if ( !CircuitChipSamples.Disabled( name ) ) AddEntry( "auto_awesome", name, false, "sample", sampleHint );
		}

		var fileHint = Tip( "file" );
		foreach ( var path in files.List() )
		{
			var file = path;
			AddEntry( "description", file, file == tool.FileName, "file", fileHint );
		}
	}

	void OpenSample( string sample )
	{
		if ( sample is not null && !CircuitChipSamples.Disabled( sample ) ) Open( "", CircuitChipSamples.Find( sample ) );
	}

	void OpenFile( string file )
	{
		if ( file is not null ) Open( file, files.Load( file ) );
	}

	void AddEntry( string icon, string text, bool isSelected, string kind, string hint )
	{
		var entry = fileList.AddChild<Panel>( "entry" );
		entry.AddClass( kind );
		entry.SetClass( "selected", isSelected );
		entry.AddChild<IconPanel>( "icon" ).Text = icon;
		entry.AddChild<Label>( "text" ).Text = text;
		entry.AddChild<IconPanel>( "check" ).Text = "check";
		entry.UserData = text;
		entry.Tooltip = hint;
	}

	void RefreshProblems()
	{
		if ( tool.Refusal is not null && tool.Refusal != "circuit.chip.refuse.errors" && tool.Refusal != "circuit.refuse.chip_layout" )
			status.Text = CircuitSheetPhrase.Resolve( "#" + tool.Refusal );
		else if ( shownAnswers > 0 ) status.Text = "";

		var list = CircuitChipDiagnostic.Unpack( tool.Diagnostics );
		if ( list.Count == 0 && tool.Refusal is null ) status.Text = "#circuit.chip.editor.no_problems";
		ShowProblems( list );
	}

	void ShowProblems( IEnumerable<CircuitChipDiagnostic> list )
	{
		problems.DeleteChildren( true );

		foreach ( var diagnostic in list )
		{
			var found = diagnostic;
			var row = problems.AddChild<Panel>( "problem" );
			row.AddChild<IconPanel>( "icon" ).Text = "error";
			row.AddChild<Label>( "text" ).Text = found.ToString();
			row.UserData = found;
			if ( found.File.Length == 0 && found.Line > 0 )
			{
				row.AddClass( "jump" );
				row.Tooltip = Tip( "jump" );
			}
			else if ( found.File.Length > 0 ) row.Tooltip = Tip( "include" );
		}
	}

	void JumpTo( object found )
	{
		if ( source.Text != shownSource || (tool.Source ?? "") != shownSource ) return;
		if ( found is not CircuitChipDiagnostic diagnostic ) return;
		if ( diagnostic.File.Length > 0 || diagnostic.Line <= 0 ) return;

		source.Focus();
		source.CaretPosition = CircuitChipEditorText.Offset( source.Text, diagnostic.Line, diagnostic.Column );
	}
}
