using Sandbox.UI;

/// <summary>
/// What the Component and Gate tools share, written once: places a Circuit catalogue entry on a
/// surface, welded to the prop it's placed on or frozen on the world, and secondary fire copies a
/// placed component's kind and settings. Each tool owns one instance of this plain helper and
/// bridges the ToolMode members only a tool can reach through <see cref="CircuitPlaceHooks"/>, so
/// the shared behaviour can't drift apart between the two tools.
/// <para>
/// The tools themselves are unrelated ToolMode subclasses, and neither can share a base class with
/// the other: a tool that derives from another tool is left off the gun (Sandbox's toolgun skips a
/// type when it already holds a subclass of it), and a base class of its own has to carry
/// [HiddenToolMode] to stay out of the gun's count — which its subclasses would inherit, and
/// Sandbox's tool menu (ToolsTab.GetGroups) then hides them all.
/// </para>
/// </summary>
public sealed class CircuitPlacer
{
	readonly bool gatesOnly;
	Model ghostModel;
	string ghostEntry;

	/// <summary>
	/// Makes the shared placing behaviour; <paramref name="gatesOnly"/> selects gates or non-gate components.
	/// </summary>
	public CircuitPlacer( bool gatesOnly )
	{
		this.gatesOnly = gatesOnly;
		Entry = gatesOnly ? "gate.add" : "input.button";
	}

	/// <summary>
	/// The catalogue id of what primary fire places.
	/// </summary>
	public string Entry { get; set; }

	/// <summary>
	/// Settings copied from a placed component with secondary fire, as JSON. Only the component's
	/// player-editable settings are applied, on the host.
	/// </summary>
	public string Settings { get; set; }

	/// <summary>
	/// Whether this tool only offers gates.
	/// </summary>
	public bool GatesOnly => gatesOnly;

	/// <summary>
	/// The entries this tool offers, in menu order.
	/// </summary>
	public IEnumerable<CircuitCatalogEntry> Choices => gatesOnly ? CircuitCatalog.Gates() : CircuitCatalog.All().Where( x => !x.IsGate );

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
		return entry is not null && entry.IsGate == gatesOnly;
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
	/// The reload hint: Reset settings while settings copied with secondary fire apply, else none.
	/// </summary>
	public string ResetHint => Settings is null ? null : "#circuit.hint.reset_settings";

	/// <summary>
	/// Drops copied settings, so the next placement uses the entry's defaults.
	/// </summary>
	public void ResetSettings() => Settings = null;

	/// <summary>
	/// The searchable component list, for the tool's settings sheet.
	/// </summary>
	public void BuildSettingsSheet( Panel body )
	{
		body.AddChild( new CircuitCatalogSheet( this ) );
	}

	/// <summary>
	/// Whether placing would work over <paramref name="select"/>: a surface, an entry this tool
	/// offers chosen, and a surface the player may build on.
	/// </summary>
	public bool Validity( ToolMode.SelectionPoint select )
	{
		return select.IsValid() && Chosen is not null && OwnableExtensions.HasAccess( select.GameObject, Connection.Local );
	}

	/// <summary>
	/// The surface point primary fire would place at, or default when there is nothing to place on
	/// or the chosen entry isn't one this tool offers.
	/// </summary>
	public ToolMode.SelectionPoint Placement( ToolMode tool )
	{
		var select = tool.TraceSelect();
		return select.IsValid() && Chosen is not null ? select : default;
	}

	/// <summary>
	/// Draws the placement ghost for a surface point this frame: the chosen entry's own look (its
	/// model, size and colour, from <see cref="CircuitLooks"/>), tinted valid or invalid.
	/// </summary>
	public void Ghost( ToolMode tool, ToolMode.SelectionPoint select, bool valid )
	{
		if ( !select.IsValid() ) return;

		if ( ghostEntry != Entry )
		{
			ghostEntry = Entry;
			ghostModel = CircuitLooks.Find( Entry )?.Model() ?? CircuitPlacement.BoxModel();
		}

		var surface = select.WorldTransform();
		if ( ghostModel is null || !CircuitPlacement.IsFinite( surface.Position ) ) return;

		var look = CircuitLooks.Find( Entry );
		var transform = look is not null ? CircuitLooks.Place( surface, look ) : CircuitPlacement.Place( surface, ghostModel );
		var tint = look is not null ? CircuitLooks.GhostTint( look, valid ) : CircuitLook.Ghost( valid );
		tool.DebugOverlay.Model( ghostModel, color: tint, transform: transform, castShadows: false );
	}

	/// <summary>
	/// Secondary fire: copies the aimed component's kind and settings when this tool offers it, and
	/// plays the gun's effects. Only this machine's tool changes.
	/// </summary>
	public void Copy( ToolMode tool )
	{
		var select = tool.TraceSelect();
		var component = select.IsValid() ? select.GameObject.GetComponentInParent<CircuitComponent>() : null;
		if ( !component.IsValid() || !Offers( component.CatalogId ) ) return;

		Entry = component.CatalogId;
		Settings = component.Serialize().ToJsonString();
		tool.ShootEffects( select );
	}

	/// <summary>
	/// The host side of primary fire: runs the whole action chain for the caller — the tool action
	/// event (a listener may cancel), the refusals, the host hook that makes the component under
	/// its limits, the copied settings, the owner, the network spawn, the undo entry and the post
	/// action — through <paramref name="hooks"/>, the ToolMode members only the owning tool can
	/// reach.
	/// </summary>
	public void Spawn( ToolMode.SelectionPoint point, string entryId, string settings, CircuitPlaceHooks hooks )
	{
		if ( !hooks.FireToolAction( ToolInput.Primary ) ) return;

		var caller = Rpc.Caller;
		if ( !point.IsValid() )
		{
			CircuitRefuse.Send( caller, "circuit.refuse.no_surface" );
			return;
		}

		if ( !hooks.CanTarget( point ) )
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
		hooks.Apply( go.GetComponent<CircuitComponent>( true ), settings );

		hooks.SetOwner( go );
		go.NetworkSpawn( true, null );
		hooks.Track( go );
		hooks.Undo( go, CircuitCatalog.Find( entryId ).Title );

		hooks.Post( ToolInput.Primary );
	}
}
