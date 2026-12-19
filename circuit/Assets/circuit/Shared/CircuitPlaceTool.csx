using Sandbox.UI;

/// <summary>
/// What the Component and Gate tools share: places a Circuit catalogue entry on a surface, welded
/// to the prop it's placed on or frozen on the world. Secondary fire copies a placed component's
/// kind and settings. The entry list is a searchable sheet.
/// </summary>
/// <remarks>
/// The two tools derive from this hidden base rather than from each other. Sandbox's toolgun
/// skips a tool when it already holds a component of that type or a subclass, so a Gate tool
/// deriving from the Component tool made the Component tool go missing.
/// </remarks>
[HiddenToolMode]
[ClassName( "circuit_place" )]
public class CircuitPlaceTool : ToolMode, ICustomSettingsSheet
{
	Model ghostModel;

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
		RegisterAction( ToolInput.Reload, () => ResetHint, ResetSettings );
	}

	/// <summary>
	/// The reload hint: Reset settings while settings copied with secondary fire apply, else none.
	/// </summary>
	public string ResetHint => Settings is null ? null : "#circuit.hint.reset_settings";

	/// <summary>
	/// Drops copied settings, so the next placement uses the entry's defaults.
	/// </summary>
	public void ResetSettings() => Settings = null;

	/// <summary>
	/// Valid over any surface the player may build on while the chosen entry exists. Draws the
	/// placement ghost where primary fire would put the component, tinted valid or invalid.
	/// </summary>
	public override void OnControl()
	{
		var select = TraceSelect();
		IsValidState = select.IsValid() && Chosen is not null && OwnableExtensions.HasAccess( select.GameObject, Connection.Local );

		base.OnControl();

		if ( select.IsValid() ) DrawGhost( select.WorldTransform(), IsValidState );
	}

	/// <summary>
	/// Draws the placement ghost for a surface point this frame.
	/// </summary>
	void DrawGhost( Transform surface, bool valid )
	{
		ghostModel ??= CircuitPlacement.BoxModel();
		if ( ghostModel is null || !CircuitPlacement.IsFinite( surface.Position ) ) return;

		DebugOverlay.Model( ghostModel, color: CircuitLook.Ghost( valid ), transform: CircuitPlacement.Place( surface, ghostModel ), castShadows: false );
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
	public void Spawn( SelectionPoint point, string entryId, string settings )
	{
		if ( !FireToolAction( ToolInput.Primary ) ) return;

		var caller = Rpc.Caller;
		if ( !point.IsValid() )
		{
			CircuitRefuse.Send( caller, "circuit.refuse.no_surface" );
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
