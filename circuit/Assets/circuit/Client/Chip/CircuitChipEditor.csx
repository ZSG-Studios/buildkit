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
		cancel.AddEventListener( "onclick", ( PanelEvent e ) => CancelReview() );
		UpdateReview();

		CircuitPlacementIdentity.Add( this, () => tool.PlacementLabel, value => tool.PlacementLabel = value );
		CircuitDistrictPicker.Add( this, () => tool.District, value => tool.District = value, style => CircuitField.PathFor( "chip", style ) );
		nameEntry = AddChild<TextEntry>( "name" );
		nameEntry.Placeholder = "#circuit.chip.editor.name";
		nameEntry.Tooltip = Tip( "name" );
		shownName = tool.FileName ?? "";
		nameEntry.Text = shownName;
		var actions = AddChild<Panel>( "row" );
		AddButton( actions, "fact_check", "check", Check );
		AddButton( actions, "save", "save", Save );
		AddButton( actions, "note_add", "new", New );
		AddButton( actions, "delete", "delete", Delete );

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

	static void AddButton( Panel row, string icon, string action, System.Action<PanelEvent> click )
	{
		var button = row.AddChild<UIButton>();
		button.AddClass( action );
		button.Text = "#circuit.chip.editor." + action;
		button.Icon = icon;
		button.Tooltip = Tip( action );
		button.AddEventListener( "onclick", click );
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
			if ( CircuitChipSuggestions.Disabled( word ) ) MarkPending( option );
			else
			{
				option.Tooltip = hint ??= Tip( "complete" );
				option.AddEventListener( "onclick", Complete );
			}
		}
	}

	void Complete( PanelEvent e )
	{
		e.StopPropagation();
		if ( e.Target is not Label item || CircuitChipSuggestions.Disabled( item.Text ) ||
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

	void New( PanelEvent e )
	{
		e.StopPropagation();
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

	void Save( PanelEvent e )
	{
		e.StopPropagation();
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

	void Delete( PanelEvent e )
	{
		e.StopPropagation();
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

	void Check( PanelEvent e )
	{
		e.StopPropagation();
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
			AddEntry( "auto_awesome", name, false, OpenSample, sampleHint, CircuitChipSamples.Disabled( name ) );
		}

		var fileHint = Tip( "file" );
		foreach ( var path in files.List() )
		{
			var file = path;
			AddEntry( "description", file, file == tool.FileName, OpenFile, fileHint );
		}
	}

	string EntryName( PanelEvent e )
	{
		e.StopPropagation();
		for ( var p = e.Target; p != null && p != fileList; p = p.Parent )
			if ( p.HasClass( "entry" ) ) return p.UserData as string;
		return null;
	}

	void OpenSample( PanelEvent e )
	{
		var sample = EntryName( e );
		if ( sample is not null && !CircuitChipSamples.Disabled( sample ) ) Open( "", CircuitChipSamples.Find( sample ) );
	}

	void OpenFile( PanelEvent e )
	{
		var file = EntryName( e );
		if ( file is not null ) Open( file, files.Load( file ) );
	}

	static void MarkPending( Panel option )
	{
		option.AddClass( "voice-pending" );
		option.Tooltip = CircuitSheetPhrase.Resolve( "#circuit.voice.pending" );
	}

	void AddEntry( string icon, string text, bool isSelected, System.Action<PanelEvent> action, string hint, bool disabled = false )
	{
		var entry = fileList.AddChild<Panel>( "entry" );
		entry.SetClass( "selected", isSelected );
		entry.AddChild<IconPanel>( "icon" ).Text = icon;
		entry.AddChild<Label>( "text" ).Text = text;
		entry.AddChild<IconPanel>( "check" ).Text = "check";
		entry.UserData = text;
		entry.Tooltip = hint;
		if ( disabled ) MarkPending( entry );
		else entry.AddEventListener( "onclick", action );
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
				row.AddEventListener( "onclick", JumpTo );
			}
			else if ( found.File.Length > 0 ) row.Tooltip = Tip( "include" );
		}
	}

	void JumpTo( PanelEvent e )
	{
		e.StopPropagation();
		if ( source.Text != shownSource || (tool.Source ?? "") != shownSource ) return;
		var row = e.Target;
		while ( row != null && row != problems && !row.HasClass( "problem" ) ) row = row.Parent;
		if ( row?.UserData is not CircuitChipDiagnostic diagnostic ) return;
		if ( diagnostic.File.Length > 0 || diagnostic.Line <= 0 ) return;

		source.Focus();
		source.CaretPosition = CircuitChipEditorText.Offset( source.Text, diagnostic.Line, diagnostic.Column );
	}
}
