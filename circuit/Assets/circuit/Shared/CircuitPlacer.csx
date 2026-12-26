using Sandbox.UI;
using System.Text.Json.Nodes;

/// <summary>
/// What the Component and Gate tools share, written once: places a Circuit catalogue entry on a
/// surface, welded to the prop it's placed on or frozen on the world, and secondary fire copies a
/// placed component's kind and settings. Each tool owns one instance of this plain helper and
/// bridges the ToolMode members only a tool can reach through <see cref="CircuitPlaceHooks"/>, so
/// the shared behaviour can't drift apart between the two tools.
/// <para>
/// Component and Gate are independent because Sandbox skips a tool type when its gun
/// already holds a subclass. Both register by class name for the dedicated Circuit tab.
/// </para>
/// </summary>
public sealed class CircuitPlacer
{
	readonly bool gatesOnly;
	bool linking;
	public bool Linking
	{
		get => linking;
		set { if ( linking != value ) Preview.Clear(); linking = value; }
	}
	public readonly CircuitEditPreview Preview = new();
	public bool ExtensionMismatch { get; private set; }
	bool editing;
	public bool Editing
	{
		get => editing;
		set
		{
			editing = value;
			ExtensionMismatch = false;
			if ( !value ) Preview.Clear();
		}
	}

	public void CancelConfirmation()
	{
		confirmPart = null;
		confirmNonce = Guid.Empty;
		confirmSettings = null;
		confirmEnds = null;
	}

	public bool DrawEdit( ToolMode tool, ToolMode.SelectionPoint select, bool valid )
	{
		var part = valid && select.IsValid() && !select.IsPlayer
			? select.GameObject.GetComponentInParent<CircuitComponent>() : null;
		ExtensionMismatch = part.IsValid() && DifferentExtension( part.CatalogId, Entry );
		if ( ExtensionMismatch ) { Preview.Clear(); return false; }
		if ( !Preview.Update( part, Entry, Settings, TvScale ) ) return false;
		var current = CircuitLooks.Find( part.CatalogId, CircuitDistrict.Read( part.GameObject ) );
		var next = CircuitLooks.Find( Entry, CircuitDistrict.Read( part.GameObject ) );
		if ( current is null || next is null || !AttachmentsReady( Entry ) )
		{
			ModelMissing = true;
			Preview.Clear();
			return false;
		}
		var pose = CircuitEditPreview.Pose( part, next, TvScale );
		if ( !CircuitPlacement.IsFinite( pose.Position ) || !CircuitPlacement.IsFinite( pose.Scale ) ) { Preview.Clear(); return false; }
		// The host applies settings in place. Only replacement and resize need a new footprint.
		var resize = !Preview.Removes && CircuitTvSize.Screen( Entry ) &&
			Math.Abs( CircuitTvSize.Read( part ) - TvScale ) > 0.001f;
		var clear = !(Preview.Removes || resize) || CircuitEditPreview.Clear( part, next, pose );
		DrawBody( tool, next, pose, clear );
		// A blocked frame invalidates even an in-flight loss receipt. Require a fresh preview.
		if ( !clear )
		{
			Preview.Clear();
			DrawBlockedFace( tool, next, pose );
		}
		return clear;
	}

	static void DrawBlockedFace( ToolMode tool, CircuitLookEntry look, Transform pose )
	{
		// Use the same mounting rotation as placement, with the casting bounds excluding conduits.
		var mount = CircuitLooks.Place( new Transform( Vector3.Zero, Rotation.Identity ), look ).Rotation;
		var facing = pose.Rotation * mount.Inverse;
		var half = CircuitField.ColliderSize( look ) * pose.Scale * 0.5f;
		var center = pose.PointToWorld( CircuitField.ColliderCenter( look ) );
		if ( !CircuitPlacement.IsFinite( center ) || !CircuitPlacement.IsFinite( half ) ||
			!CircuitPlacement.IsFinite( facing ) ) return;
		var front = center + facing.Forward * ((half * mount.Forward).Length + 0.06f);
		var right = facing.Right * (half * mount.Right).Length;
		var up = facing.Up * (half * mount.Up).Length;
		tool.DebugOverlay.Line( front - right - up, front + right - up, Color.Red );
		tool.DebugOverlay.Line( front + right - up, front + right + up, Color.Red );
		tool.DebugOverlay.Line( front + right + up, front - right + up, Color.Red );
		tool.DebugOverlay.Line( front - right + up, front - right - up, Color.Red );
	}

	CircuitComponent confirmPart;
	string confirmEntry;
	string confirmFrom;
	bool confirmMultiple;
	string confirmSettings;
	string confirmEnds;
	Guid confirmOwner;
	Guid confirmTargetOwner;
	Guid confirmNonce;
	int confirmRevision;
	double confirmStarted;
	float confirmScale;

	// A repeated preview must not consume or refresh its original signature, even after expiry.
	// A settings-only edit carries no nonce.
	public static bool DuplicateFirst( Guid pending, Guid nonce, bool second ) =>
		!second && nonce != Guid.Empty && nonce == pending;

	public static bool CurrentNonce( Guid pending, double started, Guid nonce, double now ) =>
		nonce != Guid.Empty && nonce == pending && now >= started && now - started < 6;

	public string Edit( ToolMode.SelectionPoint point, string entry, string settings, float scale, CircuitPlaceHooks hooks,
		Guid target, Guid nonce, bool second )
	{
		if ( DuplicateFirst( confirmNonce, nonce, second ) ) return null;
		var now = Time.NowDouble;
		var caller = Rpc.Caller;
		var validNonce = second && CurrentNonce( confirmNonce, confirmStarted, nonce, now );
		// A failed or superseded attempt consumes the previous authorization too.
		confirmNonce = Guid.Empty;
		if ( !hooks.FireToolAction( ToolInput.Primary ) ) return null;
		if ( caller is null || !point.IsValid() || point.IsPlayer || !hooks.CanTarget( point ) || !Offers( entry ) ) return null;
		var part = point.GameObject.GetComponentInParent<CircuitComponent>();
		if ( !part.IsValid() || part.Id != target ) { CircuitRefuse.Send( caller, "circuit.refuse.no_target" ); return null; }
		var multi = part is CircuitMagnet magnet && magnet.Multiple;
		var confirmed = validNonce && part == confirmPart && confirmFrom == part.CatalogId && confirmMultiple == multi &&
			confirmEntry == entry && confirmSettings == settings && confirmOwner == caller.Id && confirmEnds == part.WireEnds &&
			confirmTargetOwner == (part.Owner?.Id ?? Guid.Empty) && confirmRevision == part.WireRevision && confirmScale == scale;
		CancelConfirmation();
		if ( (second && !confirmed) || (settings is not null && settings.Length > 65536) ||
			(nonce != Guid.Empty) != CircuitEditPreview.Changes( part, entry, settings ) )
		{
			CircuitFixedNotice.Send( caller, "circuit.refuse.stale_preview" );
			return null;
		}
		if ( DifferentExtension( part.CatalogId, entry ) )
		{
			CircuitRefuse.Send( caller, "circuit.edit.same_extension" );
			return null;
		}
		var district = CircuitDistrict.Read( part.GameObject );
		if ( !Ready( entry, district ) || !Ready( part.CatalogId, district ) )
		{
			CircuitFixedNotice.Send( caller, "circuit.refuse.model_missing" );
			return null;
		}
		var apply = CircuitHost.Hooks().Edit;
		if ( CircuitHost.Hooks().Host is null ) return null;
		var request = new CircuitEditRequest { Target = part, Entry = entry, Settings = settings,
			Scale = scale, Hooks = hooks, Confirmed = confirmed, Caller = caller };
		var issue = apply( request );
		if ( issue == "circuit.refuse.confirm_change" )
		{
			var receipt = CircuitEditPreview.PackLoss( request.LossRows, request.PairLoss );
			var count = CircuitEditPreview.RowCount( receipt );
			if ( second || nonce == Guid.Empty || count < 0 )
			{
				CircuitFixedNotice.Send( caller, second ? "circuit.refuse.stale_preview" : "circuit.refuse.preview_limit" );
				return null;
			}
			confirmPart = part;
			confirmFrom = part.CatalogId;
			confirmMultiple = multi;
			confirmOwner = caller.Id;
			confirmTargetOwner = part.Owner?.Id ?? Guid.Empty;
			confirmEntry = entry;
			confirmSettings = settings;
			confirmEnds = part.WireEnds;
			confirmRevision = part.WireRevision;
			confirmScale = scale;
			confirmStarted = now;
			confirmNonce = nonce;
			return receipt;
		}
		if ( issue is not null ) CircuitFixedNotice.Send( caller, issue );
		else hooks.Post( ToolInput.Primary );
		return null;
	}

	static bool DifferentExtension( string current, string next ) => current != next &&
		(CircuitExtensions.Find( current ) is not null || CircuitExtensions.Find( next ) is not null);

	string missingCaption;
	public int District { get; set; }
	string placementLabel = "";
	public string PlacementLabel
	{
		get => placementLabel;
		set => placementLabel = CircuitComponent.CleanLabel( value );
	}
	public bool ModelMissing { get; private set; }
	public string MissingCaption => missingCaption ??= CircuitSheetPhrase.Resolve( "#circuit.refuse.model_missing" );

	// Use the same required preview parts on the client and the host.
	public static bool AttachmentsReady( string id )
	{
		if ( id == "display.camera" ) return CircuitField.Available( "cctv_lens" );
		if ( id == "physics.servo" ) return CircuitField.Available( "servo_rotor" );
		if ( id == "input.keypad" ) return CircuitField.Available( "key_idle" ) &&
			CircuitField.Available( "key" ) && CircuitField.Available( "key_wide" );
		if ( id == "input.button" ) return CircuitField.Available( "button_cap" );
		return !id.StartsWith( "gate.", StringComparison.Ordinal ) || CircuitField.Available( "face" );
	}

	static bool Ready( string id, int district = 0 ) => id == "control.fading_door" ||
		(CircuitLooks.Find( id, district ) is not null && AttachmentsReady( id ));

	Material ghostFace;
	string ghostEntry;
	float tvScale = 1f;

	public float TvScale
	{
		get => tvScale;
		set
		{
			var next = CircuitTvSize.Clamp( value );
			if ( next != tvScale ) Preview.Clear();
			tvScale = next;
		}
	}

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
	public string Entry
	{
		get { RefreshRegistration(); return selected; }
		set
		{
			if ( selected == value ) { RefreshRegistration(); return; }
			PlacementLabel = "";
			Preview.Clear();
			heldAppearance = null;
			selected = value;
			selectedRegistration = CircuitExtensions.Find( value );
			registrationRevision = CircuitExtensions.Revision();
			if ( selectedRegistration is not null ) District = 0;
			ExtensionMismatch = false;
			ModelMissing = false;
		}
	}
	string selected;
	CircuitCatalogEntry selectedRegistration;
	int registrationRevision;

	// The tab can rebuild without choosing again. A new factory behind the same
	// ID must start with its own defaults, even if no one observed the retirement.
	void RefreshRegistration()
	{
		var revision = CircuitExtensions.Revision();
		if ( registrationRevision == revision ) return;
		registrationRevision = revision;
		var current = CircuitExtensions.Find( selected );
		if ( current == selectedRegistration && !CircuitCatalog.IsExcluded( selected ) ) return;
		selectedRegistration = current;
		Preview.Clear();
		CancelConfirmation();
		ExtensionMismatch = false;
		ModelMissing = false;
		Linking = false;
		if ( current is null || CircuitCatalog.IsExcluded( selected ) ) return;
		District = 0;
		ResetSettings();
	}

	/// <summary>
	/// Settings copied from a placed component with secondary fire, as JSON. Only the component's
	/// player-editable settings are applied, on the host.
	/// </summary>
	public string Settings
	{
		get { RefreshRegistration(); return copied; }
		set { RefreshRegistration(); if ( copied != value ) Preview.Clear(); copied = value; }
	}
	string copied;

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

	// Pixels and Video can hold the draft between mode changes, but must
	// never receive text settings in their placement or edit payload.
	string heldAppearance;

	static bool TextMode( string id )
	{
		switch ( id?.ToLowerInvariant() )
		{
			case "display.text_screen":
			case "display.console_screen":
			case "display.gauge":
			case "display.graph":
			case "display.progress": return true;
			default: return false;
		}
	}

	static string Appearance( string data )
	{
		if ( string.IsNullOrEmpty( data ) || data.Length > 65536 ) return null;
		try
		{
			if ( JsonNode.Parse( data ) is not JsonObject source ) return null;
			var result = new JsonObject();
			var size = source["TextSize"];
			if ( size is not null && size.GetValueKind() == System.Text.Json.JsonValueKind.Number )
			{
				var value = Json.FromNode<float>( size );
				if ( float.IsFinite( value ) && value >= 4 && value <= 64 ) result["TextSize"] = Json.ToNode( value );
			}
			var tint = source["Colour"];
			if ( tint is not null && tint.GetValueKind() == System.Text.Json.JsonValueKind.String &&
				Color.TryParse( Json.FromNode<string>( tint ), out var colour ) &&
				float.IsFinite( colour.r ) && float.IsFinite( colour.g ) && float.IsFinite( colour.b ) && float.IsFinite( colour.a ) )
				result["Colour"] = Json.ToNode( colour );
			return result.Count == 0 ? null : result.ToJsonString();
		}
		catch { return null; }
	}

	/// <summary>
	/// Chooses what primary fire places, and forgets copied settings that belonged to something else.
	/// </summary>
	public void Choose( string id )
	{
		RefreshRegistration();
		if ( !Offers( id ) || id == selected ) return;

		var keep = CircuitTvSize.Screen( Entry ) && CircuitTvSize.Screen( id );
		var appearance = keep && TextMode( Entry ) ? Appearance( Settings ) : heldAppearance;
		var scale = TvScale;
		Linking = false;
		Entry = id;
		ResetSettings();
		if ( !keep ) return;
		TvScale = scale;
		if ( TextMode( id ) ) Settings = appearance;
		else heldAppearance = appearance;
	}

	/// <summary>
	/// Reload clears copied settings and the next placement's optional name.
	/// </summary>
	public string ResetHint => Settings is null && heldAppearance is null && PlacementLabel.Length == 0 ? null : "#circuit.hint.reset_settings";

	/// <summary>
	/// Drops copied settings, so the next placement uses the entry's defaults.
	/// </summary>
	public void ResetSettings()
	{
		PlacementLabel = "";
		heldAppearance = null;
		Settings = null;
		TvScale = 1f;
	}

	/// <summary>
	/// The searchable component list, for the tool's settings sheet.
	/// </summary>
	public void BuildSettingsSheet( Panel body )
	{
		CircuitHelpPanel.AddButton( body, this );
		body.AddChild( new CircuitCatalogSheet( this ) );
	}

	int PlacementDistrict( ToolMode.SelectionPoint select )
	{
		if ( !Editing || !select.IsValid() || select.IsPlayer ) return District;
		var part = select.GameObject.GetComponentInParent<CircuitComponent>();
		return part.IsValid() ? CircuitDistrict.Read( part.GameObject ) : District;
	}

	/// <summary>
	/// Whether placing would work over <paramref name="select"/>: a surface, an entry this tool
	/// offers chosen, and a surface the player may build on.
	/// </summary>
	public bool Validity( ToolMode.SelectionPoint select )
	{
		var entry = Chosen;
		ModelMissing = !Linking && entry is not null && !Ready( entry.Id, PlacementDistrict( select ) );
		if ( ModelMissing || !select.IsValid() || entry is null ) return false;
		if ( Entry == "control.fading_door" ) return CircuitDoorTarget.Find( select.GameObject, Connection.Local ).IsValid();
		return OwnableExtensions.HasAccess( select.GameObject, Connection.Local );
	}

	/// <summary>
	/// The surface point primary fire would place at, or default when there is nothing to place on
	/// or the chosen entry isn't one this tool offers.
	/// </summary>
	public ToolMode.SelectionPoint Placement( ToolMode tool )
	{
		var select = tool.TraceSelect();
		if ( !select.IsValid() || Chosen is null || (!Linking && !Ready( Entry, PlacementDistrict( select ) )) ) return default;
		if ( Linking || Editing || Entry == "control.fading_door" ) return select;
		return CircuitPlacement.Face( select, tool.Player.EyeTransform.Rotation );
	}

	/// <summary>
	/// Draws the placement ghost for a surface point this frame: the chosen entry's own look (its
	/// model, size and colour, from <see cref="CircuitLooks"/>), tinted valid or invalid.
	/// </summary>
	public void Ghost( ToolMode tool, ToolMode.SelectionPoint select, bool valid )
	{
		if ( !select.IsValid() ) return;

		// The existing prop is the door. Never show a catalogue model or box at the hit point.
		if ( Entry == "control.fading_door" )
		{
			var root = select.GameObject.Root;
			var prop = root.IsValid() ? root.GetComponent<Prop>() : null;
			var block = root.IsValid() ? root.GetComponent<BuilderProp>() : null;
			var doorModel = prop.IsValid() ? prop.Model : CircuitDoorTarget.ReadyBlock( block, root ) ? block.Renderer.Model : null;
			if ( doorModel is not null && !doorModel.IsError )
				tool.DebugOverlay.Model( doorModel, color: CircuitLook.Ghost( valid ), transform: root.WorldTransform, castShadows: false );
			return;
		}

		var surface = CircuitPlacement.Face( select, tool.Player.EyeTransform.Rotation ).WorldTransform();
		if ( !CircuitPlacement.IsFinite( surface.Position ) ) return;
		var look = CircuitLooks.Find( Entry, District );
		if ( look is null || !AttachmentsReady( Entry ) ) return;
		if ( CircuitExtensions.BodyOf( Entry ) is not { } make )
			DrawBody( tool, look, CircuitTvSize.Place( surface, look, TvScale ), valid );
		else if ( !DrawPieces( tool, make, CircuitLooks.GhostTint( look, valid ), CircuitExtensions.BodyPose( surface ) ) )
			DrawBody( tool, look, CircuitExtensions.BodyPose( surface ), valid );
	}

	// An extension's own object, drawn model by model from one disabled copy of it.
	bool DrawPieces( ToolMode tool, System.Func<GameObject> make, Color tint, Transform at )
	{
		var revision = CircuitExtensions.Revision();
		if ( piecesEntry != Entry || piecesRevision != revision || (pieces.Count == 0 && Time.NowDouble >= piecesRetry) )
		{
			piecesEntry = Entry;
			piecesRevision = revision;
			piecesRetry = Time.NowDouble + 1;
			pieces = Pieces( make );
		}
		foreach ( var piece in pieces )
			tool.DebugOverlay.Model( piece.Model, color: tint, transform: at.ToWorld( piece.Local ), castShadows: false );
		return pieces.Count > 0;
	}

	/// <summary>Every model a body shows, placed relative to its root. The copy never runs and is removed.</summary>
	public static List<CircuitGhostPiece> Pieces( System.Func<GameObject> make )
	{
		var found = new List<CircuitGhostPiece>();
		GameObject copy = null;
		try
		{
			copy = make();
			if ( !copy.IsValid() || copy.Enabled ) return found;
			foreach ( var renderer in copy.Components.GetAll<ModelRenderer>( FindMode.EverythingInSelfAndDescendants ) )
			{
				var shown = renderer.Enabled && renderer.Model is not null && !renderer.Model.IsError;
				for ( var at = renderer.GameObject; shown && at != copy; at = at.Parent ) shown = at.Enabled;
				if ( shown ) found.Add( new CircuitGhostPiece { Model = renderer.Model,
					Local = copy.WorldTransform.ToLocal( renderer.WorldTransform ) } );
			}
		}
		catch ( Exception e ) { Log.Warning( $"Circuit preview failed: {e.Message}" ); }
		finally { if ( copy.IsValid() && !copy.Enabled ) copy.Destroy(); }
		return found;
	}

	string piecesEntry;
	int piecesRevision;
	double piecesRetry;
	List<CircuitGhostPiece> pieces = new();

	void DrawBody( ToolMode tool, CircuitLookEntry look, Transform transform, bool valid )
	{
		var ghostModel = look?.Model();
		if ( ghostModel is null || ghostModel.IsError ) return;
		if ( ghostEntry != Entry )
		{
			ghostEntry = Entry;
			ghostFace = Entry.StartsWith( "gate." )
				? Material.Load( CircuitField.Root + Entry.Replace( '.', '_' ) + ".vmat" ) : null;
		}

		var tint = CircuitLooks.GhostTint( look, valid );
		tool.DebugOverlay.Model( ghostModel, color: tint, transform: transform, castShadows: false );
		if ( ghostFace is not null )
		{
			var face = new Transform( transform.Position + transform.Rotation.Forward * 0.025f, transform.Rotation, transform.Scale );
			tool.DebugOverlay.Model( CircuitLooks.Model( CircuitField.Root + "face.vmdl" ), tint, 0, face, false, false, ghostFace );
		}
		else if ( Entry == "input.keypad" )
			tool.DebugOverlay.Model( CircuitLooks.Model( CircuitField.Root + "key_idle.vmdl" ), color: tint,
				transform: new Transform( transform.PointToWorld( Vector3.Down * CircuitKeypadLayout.Drop ), transform.Rotation, transform.Scale ), castShadows: false );
		else if ( Entry == "input.button" || Entry == "display.camera" || Entry == "physics.servo" )
		{
			var mesh = Entry == "input.button" ? "button_cap" : Entry == "display.camera" ? "cctv_lens" : "servo_rotor";
			tool.DebugOverlay.Model( CircuitLooks.Model( CircuitField.Root + mesh + ".vmdl" ),
				color: tint, transform: RestPose( Entry, transform ), castShadows: false );
		}
	}

	// Neutral positions match the first live update in the casting's local space.
	public static Transform RestPose( string id, Transform body )
	{
		var offset = id == "display.camera" ? new Vector3( 2.40f, 0, 0.4f ) :
			id == "physics.servo" ? new Vector3( 0, 0, 0.65f ) : new Vector3( 0.84f, 0, 0 );
		return new Transform( body.PointToWorld( offset ), body.Rotation, body.Scale );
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

		PlacementLabel = "";
		heldAppearance = null;
		Entry = component.CatalogId;
		District = CircuitExtensions.Find( Entry ) is null ? CircuitDistrict.Read( component.GameObject ) : 0;
		TvScale = CircuitTvSize.Read( component );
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
		Spawn( point, entryId, settings, hooks, 1f );
	}

	public CircuitComponent Spawn( ToolMode.SelectionPoint point, string entryId, string settings, CircuitPlaceHooks hooks, float requestedScale, int district = 0, string label = null )
	{
		if ( label is not null && label.Length > 256 ) return null;
		if ( !hooks.FireToolAction( ToolInput.Primary ) ) return null;

		var caller = Rpc.Caller;
		if ( !point.IsValid() )
		{
			CircuitRefuse.Send( caller, "circuit.refuse.no_surface" );
			return null;
		}

		if ( !hooks.CanTarget( point ) )
		{
			CircuitRefuse.Send( caller, "circuit.refuse.not_yours" );
			return null;
		}

		if ( !Offers( entryId ) )
		{
			CircuitRefuse.Send( caller, "circuit.refuse.unknown_component" );
			return null;
		}

		if ( !CircuitMeterScreen.Accepts( entryId, settings ) )
		{
			CircuitFixedNotice.Send( caller, "circuit.refuse.meter_range" );
			return null;
		}
		var spawn = CircuitHost.Hooks().Spawn;
		var result = CircuitHost.Hooks().Host is null
			? CircuitHostResult.Refuse( "circuit.refuse.unavailable" )
			: spawn( new CircuitSpawnRequest { Caller = caller, Entry = entryId, Label = CircuitComponent.CleanLabel( label ),
				District = district, TvScale = CircuitTvSize.ForEntry( entryId, requestedScale ), Surface = point.WorldTransform(), WeldTo = point.GameObject } );
		if ( !result.Ok )
		{
			CircuitFixedNotice.Send( caller, result.Reason );
			return null;
		}

		var go = result.Object;
		if ( entryId == "control.fading_door" )
		{
			var root = point.GameObject.Root;
			var door = root.GetComponent<CircuitFadingDoor>( true );
			if ( !door.IsValid() || !go.IsValid() || go == root || go == point.GameObject )
			{
				CircuitRefuse.Send( caller, "circuit.refuse.unavailable" );
				return null;
			}
			hooks.Apply( door, settings );
			hooks.Undo( go, CircuitCatalog.Find( entryId ).Title );
			hooks.Post( ToolInput.Primary );
			return null;
		}
		var part = go.GetComponent<CircuitComponent>( true );
		var extension = CircuitExtensions.Find( entryId );
		if ( extension is not null )
		{
			var configured = false;
			try
			{
				hooks.Apply( part, settings );
				configured = go.IsValid() && !go.IsDestroyed && part.IsValid() && part.GameObject == go &&
					part.CatalogId == entryId && CircuitExtensions.Find( entryId ) == extension;
			}
			catch { configured = false; }
			if ( !configured )
			{
				if ( go.IsValid() && !go.IsDestroyed ) go.Destroy();
				CircuitRefuse.Send( caller, "circuit.refuse.unknown_component" );
				return null;
			}
		}
		else hooks.Apply( part, settings );

		hooks.SetOwner( go );
		go.NetworkSpawn( true, null );
		hooks.Track( go );
		hooks.Undo( go, CircuitCatalog.Find( entryId ).Title );

		hooks.Post( ToolInput.Primary );
		return part;
	}
}

/// <summary>One model of an extension body, placed relative to its root.</summary>
public sealed class CircuitGhostPiece
{
	public Model Model;
	public Transform Local;
}
