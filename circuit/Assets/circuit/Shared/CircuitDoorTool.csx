using Sandbox.UI;

/// <summary>Fit hardware to the aimed door. The host owns admission and installation.</summary>
[Title( "#circuit.tool.door.name" )]
[Icon( "meeting_room" )]
[ClassName( "circuit_door" )]
[HiddenToolMode]
public sealed class CircuitDoorTool : ToolMode, ICustomSettingsSheet
{
	readonly CircuitActionCaptions actionCaptions = new();

	protected override void OnDisabled()
	{
		actionCaptions.Release();
		base.OnDisabled();
	}

	public int District { get; set; }
	string hardware = "handle";
	public bool Fading { get; set; }
	public bool EditingFade { get; set; }
	public readonly CircuitPlacer Fade = new CircuitPlacer( false ) { Entry = "control.fading_door" };
	CircuitPlaceHooks hooks;

	bool ForwardFireToolAction( ToolInput input ) => FireToolAction( input );
	bool ForwardCanTarget( ToolMode.SelectionPoint point ) => CanTarget( point );
	void ForwardApply( Component component, string settings ) => ApplyConfiguration( component, settings );
	void ForwardSetOwner( GameObject go ) => SetOwner( go );
	void ForwardTrack( GameObject go ) => Track( go );
	void ForwardUndo( GameObject go, string title ) => AddUndoObject( go, title );
	void ForwardPost( ToolInput input ) => FirePostToolAction( input );
	CircuitPlaceHooks Wiring()
	{
		if ( hooks is not null ) return hooks;

		hooks = new CircuitPlaceHooks();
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
	public void AttachFade( ToolMode.SelectionPoint point, string settings )
	{
		Fade.Spawn( point, "control.fading_door", settings, Wiring() );
	}
	float height;
	float offset;
	int side = 1;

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
	public string Hardware { get => hardware; set => hardware = Offers( value ) ? value : "handle"; }

	[Property, Hide, Range( -512f, 512f )]
	public float Height { get => height; set => height = Limit( value ); }

	[Property, Hide, Range( -512f, 512f )]
	public float Offset { get => offset; set => offset = Limit( value ); }

	[Property, Hide, Title( "#circuit.door.hardware" )]
	public int Side { get => side; set => side = value < 0 ? -1 : 1; }

	public static bool Offers( string id ) => CircuitDoorInstall.Valid( id, 0f, 0f, 1 );
	static float Limit( float value ) => float.IsFinite( value ) ? Math.Clamp( value, -512f, 512f ) : 0f;

	public void BuildSettingsSheet( Panel body ) => body.AddChild( new CircuitDoorSheet( this ) );

	public void Flip()
	{
		if ( !Fading ) { Side = -Side; return; }
		var point = TraceSelect();
		var door = Attached( point );
		if ( !door.IsValid() ) return;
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
		var issue = edit is null ? "circuit.refuse.unavailable" : edit( new CircuitFadeEdit
		{
			Caller = caller, Door = door, Previous = (CircuitDoorActivation)previous, PreviousSeconds = seconds, Settings = settings
		} );
		if ( issue is not null ) CircuitFixedNotice.Send( caller, issue );
		else FirePostToolAction( ToolInput.Primary );
	}
	public void ResetPose()
	{
		if ( Fading ) { Fade.ResetSettings(); return; }
		Height = 0f;
		Offset = 0f;
		Side = 1;
	}

	string InstallHint() => Fading ? (EditingFade ? actionCaptions.For( this, "#circuit.hint.edit" ) : "#circuit.hint.place") : actionCaptions.For( this, "#circuit.door.install" );
	string FlipHint() => Fading ? "#circuit.hint.copy" : actionCaptions.For( this, "#circuit.door.flip" );
	string ResetHint() => Fading ? "#circuit.hint.reset_settings" : actionCaptions.For( this, "#circuit.door.reset" );

	protected override void OnStart()
	{
		base.OnStart();
		RegisterAction( ToolInput.Primary, InstallHint, Place );
		RegisterAction( ToolInput.Secondary, FlipHint, Flip );
		RegisterAction( ToolInput.Reload, ResetHint, ResetPose );
	}

	public override void OnControl()
	{
		var point = TraceSelect();
		var root = point.IsValid() && !point.IsPlayer ? point.GameObject.Root : null;
		IsValidState = Fading ? (EditingFade ? Attached( point ).IsValid() : Fade.Validity( point )) : root.IsValid() && CircuitDoorApi.Supported( root ) && CircuitDoorMount.Available( Hardware, District );
		base.OnControl();
		if ( Fading ) { if ( !IsProxy ) Fade.Ghost( this, point, IsValidState ); return; }
		if ( !IsProxy && IsValidState && root.IsValid() )
			CircuitDoorMount.Preview( root, Hardware, Height, Offset, Side, IsValidState, District );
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
		else if ( Fading ) AttachFade( point, Fade.Settings );
		else if ( !CircuitDoorMount.Available( Hardware, District ) )
		{
			Notices.AddNotice( "block", CircuitLook.Invalid, CircuitSheetPhrase.Resolve( "#circuit.refuse.model_missing" ), 3 );
			return;
		}
		else Install( point, Hardware, Height, Offset, Side, Hardware == "bare" ? 0 : District );
		if ( IsValidState ) ShootEffects( point );
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Install( ToolMode.SelectionPoint point, string id, float up, float across, int face, int district = 0 )
	{
		if ( !FireToolAction( ToolInput.Primary ) ) return;
		var caller = Rpc.Caller;
		if ( caller is null ) return;
		if ( !point.IsValid() || point.IsPlayer || !CircuitDoorInstall.Valid( id, up, across, face ) )
		{
			CircuitFixedNotice.Send( caller, "circuit.refuse.door_fit" );
			return;
		}
		var root = point.GameObject.Root;
		if ( !root.IsValid() || !CircuitDoorApi.Supported( root ) )
		{
			CircuitFixedNotice.Send( caller, "circuit.refuse.door_fit" );
			return;
		}

		if ( !CircuitDoorMount.Available( id, district ) )
		{
			CircuitFixedNotice.Send( caller, "circuit.refuse.model_missing" );
			return;
		}

		// Native doors can authorize use independently of prop ownership.
		var apply = CircuitDoorInstall.Hooks().Apply;
		var result = apply?.Invoke( new CircuitDoorRequest
		{
			Target = root, Caller = caller, Hardware = id, District = district, Height = up, Offset = across, Side = face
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
