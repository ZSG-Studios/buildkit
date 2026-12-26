using Sandbox.UI;

/// <summary>Fit hardware to the aimed door. The host owns admission and installation.</summary>
[Title( "#circuit.tool.door.name" )]
[Icon( "meeting_room" )]
[ClassName( "circuit_door" )]
[HiddenToolMode]
public sealed class CircuitDoorTool : ToolMode, ICustomSettingsSheet
{
	protected override IEnumerable<ToolHint> ExtraHints => CircuitHelpKey.Hints();

	readonly CircuitActionCaptions actionCaptions = new();

	protected override void OnDisabled()
	{
		actionCaptions.Release();
		base.OnDisabled();
	}

	string hardware = "key";
	string placementLabel = "";
	public string PlacementLabel
	{
		get => placementLabel;
		set => placementLabel = CircuitComponent.CleanLabel( value );
	}
	public int District { get; set; }
	int unlockSeconds = 5;
	// A visible property is what makes the spawn menu build this tool's sheet.
	[Property]
	public int UnlockSeconds
	{
		get => unlockSeconds;
		set => unlockSeconds = Math.Clamp( value, 1, 60 );
	}
	public bool TimedUnlock => !Fading && (Hardware == "smart" || Hardware == "keypad");
	public bool Fading { get; set; }
	public bool EditingFade { get => Fade.Editing; set => Fade.Editing = value; }
	public readonly CircuitPlacer Fade = new CircuitPlacer( false ) { Entry = "control.fading_door" };

	bool ForwardFireToolAction( ToolInput input ) => FireToolAction( input );
	bool ForwardCanTarget( ToolMode.SelectionPoint point ) => CanTarget( point );
	void ForwardApply( Component component, string settings ) => ApplyConfiguration( component, settings );
	void ForwardSetOwner( GameObject go ) => SetOwner( go );
	void ForwardTrack( GameObject go ) => Track( go );
	void ForwardUndo( GameObject go, string title ) => AddUndoObject( go, title );
	void ForwardPost( ToolInput input ) => FirePostToolAction( input );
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

	[Rpc.Host( NetFlags.OwnerOnly )]
	public void AttachFade( ToolMode.SelectionPoint point, string settings, string label = null )
	{
		Fade.Spawn( point, "control.fading_door", settings, Wiring(), 1f, 0, label );
	}

	public override string Name
	{
		get
		{
			var native = base.Name;
			if ( native != "circuit.tool.door.name" && native != "#circuit.tool.door.name" ) return native;
			// Never pin a pre-equip lookup. The local caption cache waits for the owner.
			var caption = actionCaptions?.For( this, "#circuit.tool.door.name" );
			return caption is null || caption == "#circuit.tool.door.name" ? native : caption;
		}
	}

	public override string Description =>
		actionCaptions?.For( this, "#circuit.tool.door.description" ) ?? "#circuit.tool.door.description";

	[Property, Hide, Title( "#circuit.door.hardware" )]
	public string Hardware { get => hardware; set => hardware = Offers( value ) ? value : "key"; }

	public static bool Offers( string id ) => CircuitDoorInstall.Valid( id );

	public void BuildSettingsSheet( Panel body )
	{
		CircuitHelpPanel.AddButton( body, this );
		body.AddChild( new CircuitDoorSheet( this ) );
	}

	void CopyFade()
	{
		if ( !Fading ) return;
		var point = TraceSelect();
		var door = Attached( point );
		if ( !door.IsValid() ) return;
		Fade.PlacementLabel = "";
		Fade.Settings = new System.Text.Json.Nodes.JsonObject
		{
			["Activation"] = Json.ToNode( door.Activation ),
			["Seconds"] = Json.ToNode( door.Seconds )
		}.ToJsonString();
		ShootEffects( point );
	}

	static CircuitFadingDoor Attached( ToolMode.SelectionPoint point )
	{
		if ( !point.IsValid() || point.IsPlayer ) return null;
		var root = point.GameObject.Root;
		if ( !CircuitDoorTarget.OwnedBy( root, Connection.Local?.Id ?? Guid.Empty ) ) return null;
		return root.GetComponent<CircuitFadingDoor>();
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	public void UpdateFade( ToolMode.SelectionPoint point, Component target, int previous, float seconds, string settings )
	{
		if ( !FireToolAction( ToolInput.Primary ) ) return;
		var caller = Rpc.Caller;
		if ( caller is null ) return;
		var door = target as CircuitFadingDoor;
		if ( !point.IsValid() || point.IsPlayer || !door.IsValid() || point.GameObject.Root != door.GameObject || !CanTarget( point ) )
		{
			CircuitRefuse.Send( caller, "circuit.refuse.no_target" );
			return;
		}
		var edit = CircuitDoorInstall.Hooks().EditFade;
		var issue = CircuitDoorInstall.Hooks().Host is null ? "circuit.refuse.unavailable" : edit( new CircuitFadeEdit
		{
			Caller = caller, Door = door, Previous = (CircuitDoorActivation)previous, PreviousSeconds = seconds, Settings = settings
		} );
		if ( issue is not null ) CircuitFixedNotice.Send( caller, issue );
		else FirePostToolAction( ToolInput.Primary );
	}

	void ResetFade()
	{
		if ( Fading ) Fade.ResetSettings();
	}

	string InstallHint() => Fading ? (EditingFade ? actionCaptions.For( this, "#circuit.hint.edit" ) : "#circuit.hint.place") : actionCaptions.For( this, "#circuit.door.install" );
	string CopyHint() => Fading ? "#circuit.hint.copy" : null;
	string ResetHint() => Fading ? "#circuit.hint.reset_settings" : null;

	// Overrides, not RegisterAction: the engine keeps no delegate of ours, so a script reload breaks nothing.
	// Set where the actions would be registered, so nothing fires or shows before the tool has started.
	bool actions;

	public override string PrimaryAction => actions ? InstallHint() : null;
	public override string SecondaryAction => actions ? CopyHint() : null;
	public override string ReloadAction => actions ? ResetHint() : null;

	void RunActions()
	{
		if ( !actions ) return;
		if ( Input.Pressed( "attack1" ) ) Place();
		if ( Input.Pressed( "attack2" ) ) CopyFade();
		if ( Input.Pressed( "reload" ) ) ResetFade();
	}

	protected override void OnStart()
	{
		base.OnStart();
		actions = !IsProxy;
	}

	// Match normal Use on compound map bodies. Keep the first physical hit and let
	// the toolgun perform its normal selection veto on the exact door.
	protected override SceneTraceResult RunSelectionTrace( SceneTrace trace )
	{
		var hit = CircuitAim.Run( trace );
		if ( !Fading && hit.Hit && hit.Collider.IsValid() )
			hit.GameObject = DoorHit( hit.GameObject, hit.Collider.GameObject );
		return hit;
	}

	public static GameObject DoorHit( GameObject body, GameObject collider )
	{
		if ( body == collider || !body.IsValid() || !collider.IsValid() || body.Root != collider.Root ||
			body.Tags.Has( "player" ) || CircuitNativeDoor.Has( body ) ) return body;
		var leaf = CircuitDoorApi.Resolve( collider );
		if ( !CircuitNativeDoor.Has( leaf ) ) return body;
		for ( var node = leaf.Parent; node.IsValid() && node != leaf.Scene; node = node.Parent )
			if ( node == body ) return leaf;
		return body;
	}

	public override void OnControl()
	{
		var point = TraceSelect();
		var root = !Fading && point.IsValid() && !point.IsPlayer ? CircuitDoorApi.Resolve( point.GameObject ) : null;
		var eligible = root.IsValid() && CircuitDoorApi.CanInstall( root ) &&
			(!CircuitNativeDoor.Has( root ) || CircuitDoorApi.Hooks().Supported?.Invoke( root ) == true || CircuitNativeDoor.CanFit( root ));
		IsValidState = Fading ? (EditingFade ? Attached( point ).IsValid() : Fade.Validity( point ))
			: eligible && CircuitDoorMount.Available( Hardware, District );
		base.OnControl();
		RunActions();
		if ( Fading ) { if ( !IsProxy ) Fade.Ghost( this, point, IsValidState ); return; }
		if ( !IsProxy && IsValidState && root.IsValid() )
			CircuitDoorMount.Preview( root, Hardware, IsValidState, District );
	}

	void Place()
	{
		var point = TraceSelect();
		if ( !point.IsValid() || point.IsPlayer ) return;
		if ( Fading && EditingFade )
		{
			var door = Attached( point );
			if ( !door.IsValid() ) return;
			UpdateFade( point, door, (int)door.Activation, door.Seconds, Fade.Settings ?? "{\"Activation\":0,\"Seconds\":3}" );
		}
		else if ( Fading ) AttachFade( point, Fade.Settings, Fade.PlacementLabel );
		else
		{
			if ( !CircuitDoorMount.Available( Hardware, District ) )
			{
				Notices.AddNotice( "block", CircuitLook.Invalid, CircuitSheetPhrase.Resolve( "#circuit.refuse.model_missing" ), 3 );
				return;
			}
			Install( point, Hardware, District, TimedUnlock ? UnlockSeconds : 5, PlacementLabel );
		}
		if ( IsValidState ) ShootEffects( point );
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Install( ToolMode.SelectionPoint point, string id, int district, int unlockSeconds, string label = null )
	{
		if ( !FireToolAction( ToolInput.Primary ) ) return;
		var caller = Rpc.Caller;
		if ( caller is null ) return;
		if ( !point.IsValid() || point.IsPlayer || !CircuitDoorInstall.Valid( id ) || !CircuitDistrict.Valid( district ) ||
			!CircuitDoorInstall.ValidSeconds( unlockSeconds ) || (label is not null && label.Length > 256) )
		{
			CircuitFixedNotice.Send( caller, "circuit.refuse.door_fit" );
			return;
		}
		var root = CircuitDoorApi.Resolve( point.GameObject );
		if ( !root.IsValid() || !CircuitDoorApi.CanInstall( root ) )
		{
			var issue = "circuit.refuse.door_fit";
			if ( CircuitDoorApi.Host().Host is null ) issue = "circuit.refuse.unavailable";
			else if ( root.IsValid() && CircuitNativeDoor.Fitting( root ).IsValid() ) issue = "circuit.refuse.door_same";
			CircuitFixedNotice.Send( caller, issue );
			return;
		}

		if ( !CircuitDoorMount.Available( id, district ) )
		{
			CircuitFixedNotice.Send( caller, "circuit.refuse.model_missing" );
			return;
		}

		// Native doors can authorize use independently of prop ownership.
		var result = CircuitDoorInstall.Hooks().Fit( new CircuitDoorRequest
		{
			Target = root, Caller = caller, Hardware = id, District = district, UnlockSeconds = id == "key" ? 5 : unlockSeconds,
			Label = label
		} );
		if ( result is null || !result.Ok || !result.Object.IsValid() || result.Object == root || result.Object == point.GameObject )
		{
			CircuitFixedNotice.Send( caller, result?.Reason ?? "circuit.refuse.unavailable" );
			return;
		}
		AddUndoObject( result.Object, "#circuit.tool.door.name" );
		FirePostToolAction( ToolInput.Primary );
	}
}
