using Sandbox.UI;

/// <summary>
/// Places any Circuit component (every catalogue entry) on a surface: welded to the prop it's
/// placed on, or frozen on the world. Secondary fire copies an existing component's kind and
/// settings, so the next one placed matches it. The component list is a searchable sheet.
/// </summary>
[Title( "#circuit.tool.spawn.name" )]
[Icon( "add_box" )]
[ClassName( "circuit_spawn" )]
[Group( "#circuit.group" )]
public class CircuitSpawnTool : ToolMode, ICustomSettingsSheet
{
	/// <summary>
	/// The catalogue id of what primary fire places.
	/// </summary>
	[Property, Title( "#circuit.setting.component" )]
	public string Entry { get; set; } = "gate.add";

	/// <summary>
	/// Settings copied from a placed component with secondary fire, as JSON. Only the component's
	/// player-editable settings are applied, on the host.
	/// </summary>
	[Property, Hide]
	public string Settings { get; set; }

	/// <summary>
	/// The description shown in the tool picker.
	/// </summary>
	public override string Description => "#circuit.tool.spawn.description";

	/// <summary>
	/// Whether this tool only offers gates.
	/// </summary>
	public virtual bool GatesOnly => false;

	/// <summary>
	/// The entries this tool offers, in menu order.
	/// </summary>
	public IEnumerable<CircuitCatalogEntry> Choices => GatesOnly ? CircuitCatalog.Gates() : CircuitCatalog.All();

	/// <summary>
	/// The entry primary fire places, or null when <see cref="Entry"/> isn't one this tool offers.
	/// </summary>
	public CircuitCatalogEntry Chosen => Offers( Entry ) ? CircuitCatalog.Find( Entry ) : null;

	/// <summary>
	/// The chosen entry's name.
	/// </summary>
	public override ToolStatus? Status => Chosen is { } chosen ? new ToolStatus( chosen.Title, chosen.Category ) : null;

	/// <summary>
	/// Whether this tool offers the entry <paramref name="id"/>.
	/// </summary>
	public bool Offers( string id )
	{
		var entry = CircuitCatalog.Find( id );
		return entry is not null && (!GatesOnly || entry.IsGate);
	}

	/// <summary>
	/// Chooses what primary fire places, and forgets copied settings that belonged to something else.
	/// </summary>
	public void Choose( string id )
	{
		if ( !Offers( id ) || id == Entry ) return;

		Entry = id;
		Settings = null;
	}

	/// <summary>
	/// The searchable component list.
	/// </summary>
	public void BuildSettingsSheet( Panel body )
	{
		body.AddChild( new CircuitCatalogSheet( this ) );
	}

	protected override void OnStart()
	{
		base.OnStart();

		RegisterAction( ToolInput.Primary, () => "#circuit.hint.place", OnPlace );
		RegisterAction( ToolInput.Secondary, () => "#circuit.hint.copy", OnCopy );
	}

	/// <summary>
	/// Valid over any surface while the chosen entry exists.
	/// </summary>
	public override void OnControl()
	{
		var select = TraceSelect();
		IsValidState = select.IsValid() && Chosen is not null;

		base.OnControl();
	}

	void OnPlace()
	{
		var select = TraceSelect();
		if ( !select.IsValid() || Chosen is null ) return;

		Spawn( select, Entry, Settings );
		ShootEffects( select );
	}

	void OnCopy()
	{
		var select = TraceSelect();
		var component = select.IsValid() ? select.GameObject.GetComponentInParent<CircuitComponent>() : null;
		if ( !component.IsValid() || !Offers( component.CatalogId ) ) return;

		Entry = component.CatalogId;
		Settings = component.Serialize().ToJsonString();
		ShootEffects( select );
	}

	/// <summary>
	/// Places <paramref name="entryId"/> at <paramref name="point"/> on the host, with the copied
	/// <paramref name="settings"/> (only the component's player-editable ones are applied).
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	void Spawn( SelectionPoint point, string entryId, string settings )
	{
		if ( !FireToolAction( ToolInput.Primary ) ) return;

		var caller = Rpc.Caller;
		if ( !point.IsValid() )
		{
			CircuitRefuse.Send( caller, "circuit.refuse.no_target" );
			return;
		}

		if ( !CanTarget( point ) )
		{
			CircuitRefuse.Send( caller, "circuit.refuse.not_yours" );
			return;
		}

		if ( !Offers( entryId ) )
		{
			CircuitRefuse.Send( caller, "circuit.refuse.unknown_component" );
			return;
		}

		var spawn = CircuitHost.Hooks().Spawn;
		var result = spawn is null
			? CircuitHostResult.Refuse( "circuit.refuse.unavailable" )
			: spawn( new CircuitSpawnRequest { Caller = caller, Entry = entryId, Surface = point.WorldTransform(), WeldTo = point.GameObject } );
		if ( !result.Ok )
		{
			CircuitRefuse.Send( caller, result.Reason );
			return;
		}

		var go = result.Object;
		ApplyConfiguration( go.GetComponent<CircuitComponent>( true ), settings );

		SetOwner( go );
		go.NetworkSpawn( true, null );
		Track( go );
		AddUndoObject( go, CircuitCatalog.Find( entryId ).Title );

		FirePostToolAction( ToolInput.Primary );
	}
}
