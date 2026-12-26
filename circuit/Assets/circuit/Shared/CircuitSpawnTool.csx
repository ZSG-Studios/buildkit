using Sandbox.UI;

/// <summary>
/// Places non-gate Circuit components on a surface: welded to the prop it's
/// placed on, or frozen on the world. Secondary fire copies an existing component's kind and
/// settings, so the next one placed matches it. The component list is a searchable sheet.
/// <para>
/// The Circuit tab equips this mode by class name. It shares <see cref="CircuitPlacer"/> with Gates.
/// </para>
/// </summary>
[Title( "#circuit.tool.spawn.name" )]
[Icon( "widgets" )]
[ClassName( "circuit_spawn" )]
[HiddenToolMode]
public sealed class CircuitSpawnTool : ToolMode, ICustomSettingsSheet
{
	protected override IEnumerable<ToolHint> ExtraHints => CircuitHelpKey.Hints();

	protected override SceneTraceResult RunSelectionTrace( SceneTrace trace ) => CircuitAim.Run( trace );

	readonly CircuitActionCaptions actionCaptions = new();

	readonly CircuitPlacer place = new CircuitPlacer( false );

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

	/// <summary>Uniform size multiplier for the TV, edited in the component catalogue.</summary>
	[Property, Hide, Range( 0.5f, 2f )]
	public float TvScale { get => place.TvScale; set => place.TvScale = value; }

	/// <summary>
	/// Settings copied from a placed component with secondary fire, as JSON. Only the component's
	/// player-editable settings are applied, on the host.
	/// </summary>
	[Property, Hide]
	public string Settings { get => place.Settings; set => place.Settings = value; }

	/// <summary>
	/// The description of the equipped tool.
	/// </summary>
	public override string Description =>
		actionCaptions?.For( this, "#circuit.tool.spawn.description" ) ?? "#circuit.tool.spawn.description";

	/// <summary>
	/// Whether this tool only offers gates (it doesn't).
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

	protected override void OnEnabled()
	{
		base.OnEnabled();
		NormalizeRestoredChoice( place );
	}

	/// <summary>Maps a saved pre-split gate selection to Button without carrying over its gate settings.</summary>
	public static void NormalizeRestoredChoice( CircuitPlacer place )
	{
		if ( CircuitCatalog.Find( place.Entry )?.IsGate == true ) place.Choose( "input.button" );
		else if ( CircuitExtensions.Find( place.Entry ) is not null ) place.District = 0;
	}

	readonly CircuitCameraView cameraView = new();
	Guid requestCamera;
	Guid pendingRoot;
	double waitUntil;
	bool primaryReleased;
	CircuitFeedCamera granted;
	Guid grant;
	Connection recipient;

	public bool AimingCamera => cameraView.Active;
	public CircuitFeedCamera AimCamera { get; private set; }
	public override bool AbsorbMouseInput => AimingCamera;

	protected override void OnDestroy()
	{
		ClearCamera();
		base.OnDestroy();
	}

	void ClearCamera()
	{
		grant = Guid.Empty;
		recipient = null;
		granted = null;
		CloseView();
	}

	void CloseView()
	{
		requestCamera = Guid.Empty;
		pendingRoot = Guid.Empty;
		primaryReleased = false;
		AimCamera = null;
		cameraView.End();
	}

	// Only a completed camera placement can issue a grant. Never accept a
	// client-selected target on commit, even if the player owns another feed.
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void PlaceCamera( SelectionPoint point, string settings, int district, Guid nonce, string label = null )
	{
		var caller = Rpc.Caller;
		if ( !Active || caller is null || nonce == Guid.Empty ) return;
		grant = Guid.Empty;
		granted = null;
		recipient = null;
		var feed = place.Spawn( point, "display.camera", settings, Wiring(), 1f, district, label ) as CircuitFeedCamera;
		if ( Active && feed.IsValid() && feed.Active && !feed.GameObject.IsDestroyed && feed.Owner == caller )
		{
			granted = feed;
			recipient = caller;
			grant = nonce;
			CameraPlaced( nonce, feed.GameObject.Id );
		}
		else CameraPlaced( nonce, Guid.Empty );
	}

	[Rpc.Owner( NetFlags.HostOnly )]
	public void CameraPlaced( Guid nonce, Guid root )
	{
		if ( nonce == Guid.Empty || requestCamera != nonce || pendingRoot != Guid.Empty ) return;
		if ( root == Guid.Empty ) { CloseView(); return; }
		pendingRoot = root;
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	public void FinishCamera( Guid nonce, bool save, Rotation direction )
	{
		var caller = Rpc.Caller;
		if ( caller is null || caller != recipient || nonce == Guid.Empty || nonce != grant ) return;
		var feed = granted;
		granted = null;
		grant = Guid.Empty;
		recipient = null;
		if ( !save || !Active ) return;
		if ( !feed.IsValid() || !Offers( "display.camera" ) || !feed.SetAim( caller, direction ) )
			CircuitRefuse.Send( caller, "circuit.refuse.no_target" );
	}

	void LeaveCamera( bool save )
	{
		var nonce = requestCamera;
		var direction = cameraView.Direction;
		CloseView();
		FinishCamera( nonce, save, direction );
	}

	void ControlCamera()
	{
		IsValidState = false;
		if ( IsProxy || !Player.IsValid() || !Player.IsLocalPlayer ) { CloseView(); return; }
		if ( Entry != "display.camera" || place.Editing || place.Linking || !Offers( Entry ) ||
			Game.IsMainMenuVisible || InspectCursor.IsOpen || Input.Pressed( "attack2" ) || Input.Pressed( "reload" ) )
		{
			LeaveCamera( false );
			return;
		}
		if ( !Input.Down( "attack1" ) ) primaryReleased = true;
		if ( AimCamera is null )
		{
			// The authenticated receipt can arrive before the networked root or its owner.
			if ( Time.NowDouble >= waitUntil ) { LeaveCamera( false ); return; }
			if ( pendingRoot == Guid.Empty ) return;
			var root = CircuitWireRegistry.Find( pendingRoot );
			if ( !root.IsValid() || root.IsDestroyed ) return;
			var feed = root.GetComponent<CircuitFeedCamera>();
			if ( !feed.IsValid() || !feed.Active || feed.Owner is null ) return;
			if ( !cameraView.Begin( feed ) ) { LeaveCamera( false ); return; }
			AimCamera = feed;
			return;
		}
		if ( !cameraView.Update() ) { LeaveCamera( false ); return; }
		if ( primaryReleased && Input.Pressed( "attack1" ) ) LeaveCamera( true );
	}

	CircuitComponent controller;
	Guid highlighted;
	string ReadPrimaryHint() => AimingCamera ? "#circuit.camera.set" : place.Linking ? (controller.IsValid() ? actionCaptions.For( this, "#circuit.hint.toggle_target" ) : actionCaptions.For( this, "#circuit.hint.select_controller" )) : place.Editing ? (place.Preview.Waiting ? actionCaptions.For( this, "#circuit.edit.confirm" ) : actionCaptions.For( this, "#circuit.hint.edit" )) : "#circuit.hint.place";
	string ReadSecondaryHint() => AimingCamera ? "#circuit.camera.leave" : "#circuit.hint.copy";
	string ReadReloadHint() => AimingCamera ? "#circuit.camera.leave" : place.Editing ? actionCaptions.For( this, "#circuit.edit.cancel" ) : ResetHint;

	string sameExtensionCaption;
	public override ToolStatus? Status
	{
		get
		{
			if ( place.ModelMissing && !place.Linking && !IsProxy && Connection.Local is not null )
				return new ToolStatus( place.MissingCaption );
			if ( place.Editing && !place.Linking && place.ExtensionMismatch && !IsProxy && Connection.Local is not null )
				return new ToolStatus( sameExtensionCaption ??= CircuitSheetPhrase.Resolve( "#circuit.edit.same_extension" ) );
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
		ClearCamera();
		actionCaptions.Release();
		controller = null;
		highlighted = Guid.Empty;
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
	/// placement ghost where primary fire would put the component, tinted valid or invalid.
	/// </summary>
	public override void OnControl()
	{
		if ( requestCamera != Guid.Empty )
		{
			ControlCamera();
			return;
		}
		var select = TraceSelect();
		IsValidState = place.Validity( select );
		if ( place.Editing && !IsProxy ) IsValidState = place.DrawEdit( this, select, IsValidState );
		else place.Preview.Clear();

		// Dispatch uses the last yellow highlight. Only publish the next one after the click.
		base.OnControl();
		RunActions();
		if ( requestCamera != Guid.Empty ) return;
		highlighted = Guid.Empty;

		if ( place.Linking )
		{
			if ( !controller.IsValid() || !controller.Active || controller.CatalogId != Entry ) { controller = null; return; }
			if ( controller is CircuitServo servo )
				foreach ( var hinge in servo.Targets )
					if ( hinge.IsValid() ) Scene.DebugOverlay.Line( controller.WorldPosition, hinge.WorldPosition, Color.Green );
			if ( controller is CircuitHydraulicController hydraulic )
				foreach ( var item in hydraulic.Linked )
					if ( item.IsValid() ) Scene.DebugOverlay.Line( controller.WorldPosition, item.WorldPosition, Color.Green );
			if ( select.IsValid() && !select.IsPlayer )
			{
				var pick = CircuitMechanism.Pick( controller, select.GameObject.Root, select.WorldTransform().Position );
				if ( pick.IsValid() )
				{
					highlighted = pick.Id;
					Scene.DebugOverlay.Line( controller.WorldPosition, pick.WorldPosition, Color.Yellow );
					Scene.DebugOverlay.Box( BBox.FromPositionAndSize( pick.WorldPosition, 4f ), Color.Yellow );
				}
			}
			return;
		}
		controller = null;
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

	static bool BuildEnd( Connection caller, GameObject end )
	{
		var check = CircuitHost.Hooks().CanBuild;
		return end.IsValid() && CircuitHost.Hooks().Host is not null && check( caller, end ) && (end == end.Root || check( caller, end.Root ));
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Link( SelectionPoint point, CircuitComponent device, Guid expected )
	{
		if ( !FireToolAction( ToolInput.Primary ) || !device.IsValid() || device.Scene != Scene || !CircuitCatalog.Allowed( device ) || !point.IsValid() ||
			point.IsPlayer || Rpc.Caller is null || !CanTarget( point ) || !OwnableExtensions.HasAccess( device.GameObject, Rpc.Caller ) ) return;
		var root = point.GameObject.Root;
		var at = point.WorldTransform().Position;
		var item = CircuitMechanism.PickExpected( device, root, at, expected );
		if ( !item.IsValid() || !BuildEnd( Rpc.Caller, device.GameObject ) || !BuildEnd( Rpc.Caller, point.GameObject ) ||
			!BuildEnd( Rpc.Caller, item.GameObject ) ) return;
		Joint joint = item is LengthConstraintEntity length ? length.Joint : item as HingeJoint;
		if ( joint is not null && (!joint.IsValid() || !BuildEnd( Rpc.Caller, joint.GameObject ) ||
			!BuildEnd( Rpc.Caller, joint.Body ) || (joint.AnchorBody is not null && !BuildEnd( Rpc.Caller, joint.AnchorBody )) ||
			(joint.Object1 is not null && !BuildEnd( Rpc.Caller, joint.Object1 )) ||
			(joint.Object2 is not null && !BuildEnd( Rpc.Caller, joint.Object2 ))) ) return;
		var ok = false;
		if ( device is CircuitServo servo && item is HingeJoint hinge ) ok = servo.Toggle( hinge );
		if ( device is CircuitHydraulicController hydraulic && item is LengthConstraintEntity cylinder ) ok = hydraulic.Toggle( cylinder );
		if ( !ok ) { CircuitRefuse.Send( Rpc.Caller, "circuit.refuse.no_target" ); return; }
		if ( device.GameObject.Network.Active ) device.GameObject.Network.Refresh( device );
		FirePostToolAction( ToolInput.Primary );
	}

	void OnPlace()
	{
		var select = place.Placement( this );
		if ( place.Linking )
		{
			if ( !select.IsValid() || select.IsPlayer ) return;
			var candidate = select.GameObject.GetComponentInParent<CircuitComponent>();
			if ( candidate.IsValid() && candidate.CatalogId == Entry ) controller = candidate == controller ? null : candidate;
			else if ( controller.IsValid() && controller.Active && controller.CatalogId == Entry )
			{
				// A changed aim must not select a different sibling, even if the host still sees the old one.
				var pick = CircuitMechanism.PickExpected( controller, select.GameObject.Root, select.WorldTransform().Position, highlighted );
				Link( select, controller, pick.IsValid() ? highlighted : Guid.Empty );
			}
			return;
		}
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

		if ( Entry == "display.camera" )
		{
			requestCamera = Guid.NewGuid();
			waitUntil = Time.NowDouble + 5;
			PlaceCamera( select, Settings, place.District, requestCamera, place.PlacementLabel );
		}
		else if ( CircuitTvSize.Screen( Entry ) ) SpawnScreen( select, Entry, Settings, TvScale, place.District, place.PlacementLabel );
		else Spawn( select, Entry, Settings, place.District, place.PlacementLabel );
		ShootEffects( select );
	}

	/// <summary>Send the preview multiplier with this placement, including on a remote owner.</summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void SpawnScreen( SelectionPoint point, string id, string settings, float scale, int district = 0, string label = null )
	{
		if ( CircuitTvSize.Screen( id ) ) place.Spawn( point, id, settings, Wiring(), scale, district, label );
	}

	/// <summary>
	/// Copies the aimed component's kind and settings when this tool offers it.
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
