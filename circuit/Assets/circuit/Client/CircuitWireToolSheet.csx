using Sandbox.UI;

/// <summary>
/// The Wire tool's settings pane: the three steps of wiring in short words with the current one
/// marked, and the part under the crosshair — its name and every port with its kind, whether it
/// already has wires and where those wires go. Rebuilt only when that changes (a different part,
/// its synced wire ends, or the step), never every frame.
/// </summary>
public sealed class CircuitWireToolSheet : Panel
{
	readonly CircuitWireTool tool;
	readonly List<CircuitWireEnd> ends = new();
	string shownKey;

	/// <summary>
	/// Makes the pane for <paramref name="tool"/>.
	/// </summary>
	public CircuitWireToolSheet( CircuitWireTool tool )
	{
		this.tool = tool;
		AddClass( "circuit-sheet-help" );
		StyleSheet.Load( "/circuit/Client/CircuitToolSheets.scss" );
		Rebuild();
	}

	/// <summary>
	/// Rebuilds the rows when the aimed part, its wire ends or the step changed.
	/// </summary>
	public override void Tick()
	{
		base.Tick();

		var key = Key();
		if ( key != shownKey ) Rebuild();
	}

	string Key()
	{
		var part = tool.Aimed;
		return $"{part?.GameObject.Id}:{part?.WireEnds}:{part?.WiredInputs}:{tool.Connecting}:{tool.PendingPort?.Id}:{tool.UnwireReady}";
	}

	void Rebuild()
	{
		shownKey = Key();
		DeleteChildren( true );

		Steps();
		AimedPart();
	}

	void Steps()
	{
		AddChild<Label>( "circuit-section" ).Text = "#circuit.sheet.wiring";
		AddStep( 1, "#circuit.sheet.step_pick", !tool.Connecting );
		AddStep( 2, "#circuit.sheet.step_other", tool.Connecting );
		AddStep( 3, "#circuit.sheet.step_unwire", tool.UnwireReady );
	}

	void AddStep( int number, string phrase, bool on )
	{
		var row = AddChild<Panel>( "circuit-step" );
		row.SetClass( "on", on );
		row.AddChild<Label>( "circuit-step-num" ).Text = $"{number}.";
		row.AddChild<Label>( "circuit-step-text" ).Text = phrase;
	}

	void AimedPart()
	{
		var part = tool.Aimed;
		AddChild<Label>( "circuit-section" ).Text = part.IsValid() ? PartTitle( part ) : "#circuit.sheet.no_part";
		if ( !part.IsValid() ) return;

		Ports( part, part.Ports.Inputs, true );
		Ports( part, part.Ports.Outputs, false );
	}

	void Ports( CircuitComponent part, IReadOnlyList<CircuitPort> ports, bool inputs )
	{
		foreach ( var port in ports )
		{
			var row = AddChild<Panel>( "circuit-port-row" );
			row.SetClass( "wire", CircuitWireEnds.Wired( part.WireEnds, port.Id ) );
			row.SetClass( "pending", tool.PendingPort == port && tool.Aimed == tool.PendingPart );

			row.AddChild<Label>( "circuit-port-name" ).Text = port.Id;
			row.AddChild<Label>( "circuit-port-kind" ).Text = CircuitTypes.Phrase( port.Type );
			WhereItGoes( row, part, port, inputs );
		}
	}

	// One label per end: the other part's name phrase and a plain "/port" after it, so the
	// phrase still resolves while the port id reads as text.
	void WhereItGoes( Panel row, CircuitComponent part, CircuitPort port, bool inputs )
	{
		CircuitWireEnds.Parse( part.WireEnds ?? "", inputs, ends );
		if ( ends.Count == 0 )
		{
			row.AddChild<Label>( "circuit-port-ends" ).Text = "#circuit.sheet.unwired";
			return;
		}

		for ( var i = 0; i < ends.Count; i++ )
		{
			var end = ends[i];
			row.AddChild<Label>( "circuit-port-arrow" ).Text = inputs ? "←" : "→";
			row.AddChild<Label>( "circuit-end-part" ).Text = EndPartTitle( end.OtherId );
			row.AddChild<Label>( "circuit-end-port" ).Text = "/" + end.OtherPort;
		}
	}

	string PartTitle( CircuitComponent part )
	{
		var entry = CircuitCatalog.Find( part.CatalogId );
		return entry is not null ? entry.Title : part.GameObject.Name;
	}

	string EndPartTitle( string objectId )
	{
		if ( !Guid.TryParse( objectId, out var id ) ) return "?";

		var go = CircuitWireRegistry.Find( id );
		if ( go is null || go.IsDestroyed ) return "?";

		var component = go.Components.Get<CircuitComponent>( FindMode.EverythingInSelf );
		return component.IsValid() ? PartTitle( component ) : go.Name;
	}
}
