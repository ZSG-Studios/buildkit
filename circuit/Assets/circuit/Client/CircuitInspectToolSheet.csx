using Sandbox.UI;

/// <summary>
/// The Inspect tool's settings pane: the part the tool shows — its name and every input and
/// output with its live value, the values the tool's status line reads. While "Follow the aimed
/// part" is on that is the part under the crosshair; off, only the pinned one. Rebuilt only when
/// the part, its values or its readout change, never every frame.
/// </summary>
public sealed class CircuitInspectToolSheet : Panel
{
	readonly CircuitInspectTool tool;
	string shownKey;

	/// <summary>
	/// Makes the pane for <paramref name="tool"/>.
	/// </summary>
	public CircuitInspectToolSheet( CircuitInspectTool tool )
	{
		this.tool = tool;
		AddClass( "circuit-sheet-help" );
		StyleSheet.Load( "/circuit/Client/CircuitToolSheets.scss" );
		Rebuild();
	}

	/// <summary>
	/// Rebuilds the rows when the shown part or its values changed.
	/// </summary>
	public override void Tick()
	{
		base.Tick();

		var key = Key();
		if ( key != shownKey ) Rebuild();
	}

	string Key()
	{
		var part = tool.SheetPart;
		return $"{part?.GameObject.Id}:{tool.FollowAim}:{Values( part )}";
	}

	void Rebuild()
	{
		shownKey = Key();
		DeleteChildren( true );

		var part = tool.SheetPart;
		AddChild<Label>( "circuit-section" ).Text = part.IsValid() ? Title( part ) : "#circuit.sheet.no_part";
		if ( !part.IsValid() )
		{
			AddChild<Label>( "inspect-hint" ).Text = "#circuit.sheet.inspect_hint";
			return;
		}

		Rows( part, part.Ports.Inputs, false );
		Rows( part, part.Ports.Outputs, true );
	}

	void Rows( CircuitComponent part, IReadOnlyList<CircuitPort> ports, bool outputs )
	{
		foreach ( var port in ports )
		{
			var row = AddChild<Panel>( "circuit-value-row" );
			row.SetClass( "output", outputs );
			row.AddChild<Label>( "circuit-port-name" ).Text = port.Id;
			row.AddChild<Label>( "circuit-port-kind" ).Text = CircuitTypes.Phrase( port.Type );
			row.AddChild<Label>( "circuit-port-value" ).Text = ValueText( part, port );
		}
	}

	string Title( CircuitComponent part )
	{
		var entry = CircuitCatalog.Find( part.CatalogId );
		return entry is not null ? entry.Title : part.GameObject.Name;
	}

	// The port's live value: what the host's readout says while there is one (a client's port
	// values are only what its own machine last computed), else the port's value on this machine.
	string ValueText( CircuitComponent part, CircuitPort port )
	{
		var read = ValueOf( part.Readout, port.Id );
		return read ?? port.Value?.ToString() ?? "";
	}

	string Values( CircuitComponent part )
	{
		if ( !part.IsValid() ) return "";

		var text = "";
		foreach ( var port in part.Ports.Inputs ) text += ValueText( part, port ) + ";";
		foreach ( var port in part.Ports.Outputs ) text += ValueText( part, port ) + ";";
		return text;
	}

	/// <summary>
	/// The value <paramref name="readout"/> (the host's per-watcher line, "A = 1, B = 2 → Out = 3",
	/// a chip's ops prefix before the "|" cut off) shows for <paramref name="portId"/>, or null
	/// when the readout doesn't name it.
	/// </summary>
	public static string ValueOf( string readout, string portId )
	{
		if ( string.IsNullOrEmpty( readout ) || string.IsNullOrEmpty( portId ) ) return null;

		var bar = readout.IndexOf( '|' );
		if ( bar >= 0 ) readout = readout.Substring( bar + 1 );

		foreach ( var half in readout.Split( '→' ) )
		{
			foreach ( var piece in half.Split( ',' ) )
			{
				var entry = piece.Trim();
				var at = entry.IndexOf( " = ", StringComparison.Ordinal );
				if ( at <= 0 ) continue;
				if ( !string.Equals( entry.Substring( 0, at ).Trim(), portId, StringComparison.OrdinalIgnoreCase ) ) continue;

				return entry.Substring( at + 3 ).Trim();
			}
		}

		return null;
	}
}
