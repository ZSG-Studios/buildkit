using Sandbox.UI;

/// <summary>
/// Places Circuit gates from a separate list, searchable by name or
/// category (arithmetic, logic, memory, time…). The Circuit tab equips this mode by class name.
/// It shares <see cref="CircuitPlacer"/> with Components.
/// </summary>
[Title( "#circuit.tool.gate.name" )]
[Icon( "developer_board" )]
[ClassName( "circuit_gate" )]
[HiddenToolMode]
public sealed class CircuitGateTool : ToolMode, ICustomSettingsSheet
{
	protected override IEnumerable<ToolHint> ExtraHints => CircuitHelpKey.Hints();

	protected override SceneTraceResult RunSelectionTrace( SceneTrace trace ) => CircuitAim.Run( trace );

	readonly CircuitActionCaptions actionCaptions = new();

	readonly CircuitPlacer place = new CircuitPlacer( true );

	/// <summary>
	/// The shared placing behaviour, for tests and the settings sheet.
	/// </summary>
	public CircuitPlacer Place => place;

	/// <summary>
	/// The catalogue id of what primary fire places.
	/// </summary>
	// Not hidden: the spawn menu builds this sheet only for a mode with a visible property.
	[Property, Title( "#circuit.setting.component" )]
	public string Entry { get => place.Entry; set => place.Entry = value; }

	/// <summary>
	/// Settings copied from a placed component with secondary fire, as JSON. Only the component's
	/// player-editable settings are applied, on the host.
	/// </summary>
	[Property, Hide]
	public string Settings { get => place.Settings; set => place.Settings = value; }

	/// <summary>
	/// The description of the equipped tool.
	/// </summary>
	public override string Description => "#circuit.tool.gate.description";

	/// <summary>
	/// Whether this tool only offers gates (it does).
	/// </summary>
	public bool GatesOnly => place.GatesOnly;

	/// <summary>
	/// The entries this tool offers, in menu order.
	/// </summary>
	public IEnumerable<CircuitCatalogEntry> Choices => place.Choices;

	/// <summary>
	/// The entry primary fire places, or null when <see cref="Entry"/> isn't one this tool offers.
	/// </summary>
	public CircuitCatalogEntry Chosen => place.Chosen;

	/// <summary>
	/// Whether this tool offers the entry <paramref name="id"/>.
	/// </summary>
	public bool Offers( string id ) => place.Offers( id );

	/// <summary>
	/// Chooses what primary fire places, and forgets copied settings that belonged to something else.
	/// </summary>
	public void Choose( string id ) => place.Choose( id );

	/// <summary>
	/// The reload hint: Reset settings while settings copied with secondary fire apply, else none.
	/// </summary>
	public string ResetHint => place.ResetHint;

	/// <summary>
	/// Drops copied settings, so the next placement uses the entry's defaults.
	/// </summary>
	public void ResetSettings() => place.ResetSettings();

	/// <summary>
	/// The searchable component list.
	/// </summary>
	public void BuildSettingsSheet( Panel body ) => place.BuildSettingsSheet( body );

	string ReadPrimaryHint() => place.Editing ? (place.Preview.Waiting ? actionCaptions.For( this, "#circuit.edit.confirm" ) : actionCaptions.For( this, "#circuit.hint.edit" )) : "#circuit.hint.place";
	string ReadSecondaryHint() => "#circuit.hint.copy";
	string ReadReloadHint() => place.Editing ? actionCaptions.For( this, "#circuit.edit.cancel" ) : ResetHint;

	public override ToolStatus? Status
	{
		get
		{
			if ( place.ModelMissing && !place.Linking && !IsProxy && Connection.Local is not null )
				return new ToolStatus( place.MissingCaption );
			return place.Editing && place.Preview.HasTarget
				? new ToolStatus( place.Preview.Summary, place.Preview.Ports ) : null;
		}
	}

	void OnReload()
	{
		if ( !place.Editing ) { ResetSettings(); return; }
		place.Editing = false;
		CancelEdit();
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	public void CancelEdit() => place.CancelConfirmation();

	protected override void OnDisabled()
	{
		actionCaptions.Release();
		place.Preview.Clear();
		place.CancelConfirmation();
		base.OnDisabled();
	}
	bool ForwardFireToolAction( ToolInput input ) => FireToolAction( input );
	bool ForwardCanTarget( ToolMode.SelectionPoint point ) => CanTarget( point );
	void ForwardApply( Component component, string settings ) => ApplyConfiguration( component, settings );
	void ForwardSetOwner( GameObject go ) => SetOwner( go );
	void ForwardTrack( GameObject go ) => Track( go );
	void ForwardUndo( GameObject go, string title ) => AddUndoObject( go, title );
	void ForwardPost( ToolInput input ) => FirePostToolAction( input );

	// Overrides, not RegisterAction: the engine keeps no delegate of ours, so a script reload breaks nothing.
	// Set where the actions would be registered, so nothing fires or shows before the tool has started.
	bool actions;

	public override string PrimaryAction => actions ? ReadPrimaryHint() : null;
	public override string SecondaryAction => actions ? ReadSecondaryHint() : null;
	public override string ReloadAction => actions ? ReadReloadHint() : null;

	void RunActions()
	{
		if ( !actions ) return;
		if ( Input.Pressed( "attack1" ) ) OnPlace();
		if ( Input.Pressed( "attack2" ) ) OnCopy();
		if ( Input.Pressed( "reload" ) ) OnReload();
	}

	protected override void OnStart()
	{
		base.OnStart();

		actions = !IsProxy;
	}

	/// <summary>
	/// Valid over any surface the player may build on while the chosen entry exists. Draws the
	/// placement ghost where primary fire would put the gate, tinted valid or invalid.
	/// </summary>
	public override void OnControl()
	{
		var select = TraceSelect();
		IsValidState = place.Validity( select );
		if ( place.Editing && !IsProxy ) IsValidState = place.DrawEdit( this, select, IsValidState );
		else place.Preview.Clear();

		base.OnControl();
		RunActions();

		if ( !place.Editing ) place.Ghost( this, select, IsValidState );
	}

	/// <summary>
	/// Places this tool's chosen entry at the surface under the crosshair.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void EditPlaced( SelectionPoint point, string id, string settings, float scale, Guid target, Guid nonce, bool second )
	{
		if ( !Active ) { place.CancelConfirmation(); return; }
		var rows = place.Edit( point, id, settings, scale, Wiring(), target, nonce, second );
		if ( rows is not null ) ReceiveLoss( nonce, rows, CircuitEditWarning.Template( rows ) );
	}

	[Rpc.Owner( NetFlags.HostOnly )]
	public void ReceiveLoss( Guid nonce, string rows, string fallback )
	{
		if ( Active && !IsProxy && place.Editing && !place.Linking ) place.Preview.ReceiveWarned( nonce, rows, fallback );
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	public void RemoveDisconnected( Component target, string input )
	{
		if ( target is not CircuitMultiGate gate || !gate.IsValid() || !gate.Active || gate.Scene != Scene ||
			Rpc.Caller is null || !CanTarget( gate.GameObject ) || !OwnableExtensions.HasAccess( gate.GameObject, Rpc.Caller ) ||
			!gate.CanForget( input ) || !FireToolAction( ToolInput.Secondary ) ) return;
		if ( CircuitHost.Hooks().CanBuild( Rpc.Caller, gate.GameObject ) != true ) return;
		if ( gate.Forget( input ) ) FirePostToolAction( ToolInput.Secondary );
	}

	void OnPlace()
	{
		var select = place.Placement( this );
		if ( place.Editing )
		{
			if ( !IsValidState || !select.IsValid() || select.IsPlayer ) return;
			var part = select.GameObject.GetComponentInParent<CircuitComponent>();
			if ( !place.Preview.Matches( part, Entry, Settings, place.TvScale ) ) { place.Preview.Clear(); return; }
			var second = place.Preview.Waiting;
			var nonce = place.Preview.Press();
			EditPlaced( select, Entry, Settings, place.TvScale, part.Id, nonce, second );
			return;
		}
		if ( !select.IsValid() ) return;

		Spawn( select, Entry, Settings, place.District, place.PlacementLabel );
		ShootEffects( select );
	}

	/// <summary>
	/// Copies the aimed gate's kind and settings when this tool offers it.
	/// </summary>
	void OnCopy() => place.Copy( this );

	/// <summary>
	/// Places <paramref name="entryId"/> at <paramref name="point"/> on the host, with the copied
	/// <paramref name="settings"/> (only the component's player-editable ones are applied).
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Spawn( ToolMode.SelectionPoint point, string entryId, string settings, int district = 0, string label = null )
	{
		place.Spawn( point, entryId, settings, Wiring(), 1f, district, label );
	}

	/// <summary>
	/// The ToolMode members the shared placer can't reach on its own, built once against this tool.
	/// </summary>
	CircuitPlaceHooks Wiring()
	{
		// Made for each call: a script reload would leave cached callbacks dead.

		var hooks = new CircuitPlaceHooks();
		hooks.FireToolAction = ForwardFireToolAction;
		hooks.CanTarget = ForwardCanTarget;
		hooks.Apply = ForwardApply;
		hooks.SetOwner = ForwardSetOwner;
		hooks.Track = ForwardTrack;
		hooks.Undo = ForwardUndo;
		hooks.Post = ForwardPost;
		return hooks;
	}
}
