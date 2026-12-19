using Sandbox.UI;

/// <summary>
/// The chip tool's settings sheet: a file row (name, new, save, delete, check), the player's
/// saved programs and the samples, the program text, the host's errors for the last check or
/// upload (click one to jump to it), and a coloured read-only view of the program. Files live
/// on this machine under <c>circuit/chips/</c>; nothing here changes the world.
/// </summary>
public sealed class CircuitChipEditor : Panel
{
	readonly CircuitChipTool tool;
	readonly CircuitChipFiles files = new();
	readonly TextEntry nameEntry;
	readonly TextEntry source;
	readonly Label status;
	readonly Panel fileList;
	readonly Panel problems;
	readonly Panel preview;
	int shownAnswers = -1;
	string shownSource;
	string shownName;
	string previewSource;
	RealTimeSince sinceEdit;

	/// <summary>
	/// Makes the editor for <paramref name="tool"/>.
	/// </summary>
	public CircuitChipEditor( CircuitChipTool tool )
	{
		this.tool = tool;
		AddClass( "circuit-chip-editor" );
		StyleSheet.Load( "/circuit/Client/Chip/CircuitChipEditor.scss" );

		var fileRow = AddChild<Panel>( "row" );
		nameEntry = fileRow.AddChild<TextEntry>( "name" );
		nameEntry.Placeholder = "#circuit.chip.editor.name";
		nameEntry.Text = tool.FileName ?? "";
		AddButton( fileRow, "note_add", "circuit.chip.editor.new", New );
		AddButton( fileRow, "save", "circuit.chip.editor.save", Save );
		AddButton( fileRow, "delete", "circuit.chip.editor.delete", Delete );
		AddButton( fileRow, "fact_check", "circuit.chip.editor.check", Check );

		status = AddChild<Label>( "status" );

		AddChild<Label>( "heading" ).Text = "#circuit.chip.editor.files";
		fileList = AddChild<Panel>( "list" );

		AddChild<Label>( "heading" ).Text = "#circuit.chip.editor.program";
		source = AddChild<TextEntry>( "source" );
		source.Multiline = true;
		source.Text = tool.Source ?? "";
		shownSource = source.Text;

		AddChild<Label>( "heading" ).Text = "#circuit.chip.editor.problems";
		problems = AddChild<Panel>( "problems" );

		AddChild<Label>( "heading" ).Text = "#circuit.chip.editor.preview";
		preview = AddChild<Panel>( "preview" );

		RefreshFiles();
		RefreshPreview();
	}

	static void AddButton( Panel row, string icon, string phrase, System.Action action )
	{
		var button = row.AddChild<UIButton>();
		button.Text = "#" + phrase;
		button.Icon = icon;
		button.AddEventListener( "onclick", ( PanelEvent e ) =>
		{
			action();
			e.StopPropagation();
		} );
	}

	public override void Tick()
	{
		base.Tick();

		if ( source.Text != shownSource )
		{
			shownSource = source.Text;
			tool.Source = shownSource;
			sinceEdit = 0;
		}
		else if ( tool.Source != shownSource )
		{
			// The program changed from outside (copied from a chip).
			source.Text = tool.Source ?? "";
			shownSource = source.Text;
			sinceEdit = 0;
		}

		// The file name changed from outside (a preset or a chip copy applied while the editor is
		// open), whether or not the program text changed with it. Only what the editor put there
		// is overwritten, so a name the player is typing (not saved yet) stays.
		var name = tool.FileName ?? "";
		if ( shownName != name )
		{
			shownName = name;
			nameEntry.Text = name;
		}

		if ( previewSource != shownSource && sinceEdit > 0.4f ) RefreshPreview();

		if ( tool.Answers != shownAnswers )
		{
			shownAnswers = tool.Answers;
			RefreshProblems();
		}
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

		tool.FileName = "";
		tool.CopiedIncludes = new Dictionary<string, string>();
		nameEntry.Text = "";
		source.Text = "@name \n@inputs \n@outputs \n\n";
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
		status.Text = "";
		RefreshFiles();
	}

	void Delete()
	{
		if ( !Confirm( "delete:" + nameEntry.Text, true ) ) return;

		var refusal = files.Delete( nameEntry.Text );
		if ( refusal is not null )
		{
			CircuitNotice.Show( refusal );
			return;
		}

		tool.FileName = "";
		status.Text = "";
		RefreshFiles();
	}

	void Check()
	{
		tool.Source = source.Text;
		tool.CheckProgram();
		status.Text = "#circuit.chip.editor.checking";
	}

	void Open( string path, string text )
	{
		if ( text is null ) return;
		if ( text != source.Text && !Confirm( "open:" + path + ":" + text.Length, false ) ) return;

		tool.FileName = path;
		tool.CopiedIncludes = new Dictionary<string, string>();
		nameEntry.Text = path;
		source.Text = text;
		tool.SavedSource = text;
		status.Text = "";
		RefreshFiles();
	}

	void RefreshFiles()
	{
		fileList.DeleteChildren( true );

		foreach ( var name in CircuitChipSamples.Names )
		{
			var sample = name;
			AddEntry( "auto_awesome", sample, false, () => Open( "", CircuitChipSamples.Find( sample ) ) );
		}

		foreach ( var path in files.List() )
		{
			var file = path;
			AddEntry( "description", file, file == tool.FileName, () => Open( file, files.Load( file ) ) );
		}
	}

	void AddEntry( string icon, string text, bool isSelected, System.Action action )
	{
		var entry = fileList.AddChild<Panel>( "entry" );
		entry.SetClass( "selected", isSelected );
		entry.AddChild<IconPanel>( "icon" ).Text = icon;
		entry.AddChild<Label>( "text" ).Text = text;
		entry.AddChild<IconPanel>( "check" ).Text = "check";
		entry.AddEventListener( "onclick", ( PanelEvent e ) =>
		{
			action();
			e.StopPropagation();
		} );
	}

	void RefreshProblems()
	{
		problems.DeleteChildren( true );

		if ( tool.Refusal is not null && tool.Refusal != "circuit.chip.refuse.errors" ) status.Text = "#" + tool.Refusal;
		else if ( shownAnswers > 0 ) status.Text = "";

		var list = CircuitChipDiagnostic.Unpack( tool.Diagnostics );
		if ( list.Count == 0 )
		{
			problems.AddChild<Label>( "none" ).Text = "#circuit.chip.editor.no_problems";
			return;
		}

		foreach ( var diagnostic in list )
		{
			var found = diagnostic;
			var row = problems.AddChild<Panel>( "problem" );
			row.AddChild<IconPanel>( "icon" ).Text = "error";
			row.AddChild<Label>( "text" ).Text = found.ToString();
			row.AddEventListener( "onclick", ( PanelEvent e ) =>
			{
				JumpTo( found );
				e.StopPropagation();
			} );
		}
	}

	void JumpTo( CircuitChipDiagnostic diagnostic )
	{
		if ( diagnostic.File.Length > 0 || diagnostic.Line <= 0 ) return;

		source.Focus();
		source.CaretPosition = CircuitChipEditorText.Offset( source.Text, diagnostic.Line, diagnostic.Column );
	}

	void RefreshPreview()
	{
		previewSource = shownSource;
		CircuitChipEditorText.Colour( preview, previewSource ?? "" );
	}
}
