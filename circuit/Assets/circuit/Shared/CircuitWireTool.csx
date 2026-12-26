using Sandbox.UI;

/// <summary>
/// Wires Circuit components together the way Wiremod players expect: click an output, click an
/// input, done — either end first. Middle mouse opens the part under the crosshair: it shows every
/// port as a labelled marker in its kind's signal colour (<see cref="CircuitPortPick"/> lays the
/// cards out, <c>CircuitPortMarkers</c> draws them); ports that would take the other end of
/// the wire being made glow green, the rest dim. Aiming at a wired port lists where its wires go
/// (in the status line and the settings pane); right-click disconnects an idle port;
/// reload cancels a wire being made or opens settings on an idle device. The host still validates every wire as before.
/// </summary>
[Title( "#circuit.tool.wire.name" )]
[Icon( "cable" )]
[ClassName( "circuit_wire" )]
[HiddenToolMode]
public sealed class CircuitWireTool : ToolMode, ICustomSettingsSheet
{
	protected override IEnumerable<ToolHint> ExtraHints => CircuitHelpKey.Hints();

	readonly CircuitActionCaptions actionCaptions = new();

	// The world panel has no physics collider. Resolve its rectangle before the
	// body under it, including title rows, padding and empty cells.
	bool overCards;
	CircuitComponent overlapFront;

	public override string MenuAction => !Focused.IsValid() ? null :
		actionCaptions.For( this, Auto || OnOpened ? "#circuit.hint.wire_cycle" : Looked.IsValid() ? "#circuit.hint.wire_open" : null );

	/// <summary>Panels open on the part aimed at, instead of with middle mouse. Kept on the player's own machine.</summary>
	[Property, Hide, Title( "#circuit.setting.auto_open" )]
	public bool AutoOpen
	{
		get => autoOpen;
		set
		{
			autoOpen = value;
			if ( !value ) Locked = false;
		}
	}
	bool autoOpen;

	// A wire on its way and Match inputs pick a part by aiming, whatever the player chose.
	bool Auto => AutoOpen || Connecting || Matching || stockSource.IsValid();

	// The part the player opened. Any other panel closes as soon as aiming no longer opens panels.
	CircuitComponent opened;
	CircuitComponent looked;
	Ray aimRay;

	/// <summary>The part under the crosshair, whether or not its panel is open. Null when there is none.</summary>
	public CircuitComponent Looked => Available( looked ) ? looked : null;

	/// <summary>The part with the open panel, else the one under the crosshair.</summary>
	public CircuitComponent Focused => Aimed ?? Looked;

	// The crosshair is on the open part, or on one in front of it that the player stepped past.
	bool OnOpened => markerPart.IsValid() && Looked.IsValid() && (looked == markerPart || looked == overlapFront);

	/// <summary>A left click opens the part under the crosshair instead of picking a port.</summary>
	public bool OpensOnClick => !Auto && !overCards && !PanelHeld && Looked.IsValid() && !OnOpened;

	/// <summary>Opens the panel of <paramref name="part"/>. It stays there until another part is opened, it is closed or the player leaves.</summary>
	public bool Open( CircuitComponent part, Ray ray )
	{
		if ( !Available( part ) ) return false;
		dismissed = null;
		overlapFront = null;
		SetAimed( part );
		opened = part;
		looked = part;
		AimAtPorts( part, ray );
		return true;
	}

	/// <summary>Middle mouse: opens the part under the crosshair, or the one behind it when it is open already.</summary>
	public void OpenNext( Player player, Ray ray )
	{
		if ( Auto ) { AimStack( player, ray, true ); return; }
		Under( player, ray );
		if ( under.Count == 0 ) return;
		var first = under[0];
		var at = markerPart.IsValid() ? under.IndexOf( markerPart ) : -1;
		var choice = at >= 0 && at + 1 < under.Count ? under[at + 1] : first;
		Open( choice, ray );
		if ( choice != first ) overlapFront = first;
	}

	/// <summary>Panels open with middle mouse: an open one stays, and the part under the crosshair is only noted.</summary>
	public void AimOpened( Player player, Ray ray, bool cursor = false )
	{
		aimRay = ray;
		var held = PanelHeld;
		var hit = held ? null : LookAt( player, ray );
		// The cursor crosses empty world on its way to the sheet: keep what the sheet shows.
		var seen = held || cursor && !hit.IsValid() ? looked : hit;
		if ( !Available( markerPart ) || !held && markerPart != opened ||
			player.EyeTransform.Position.Distance( anchor.Spot( CircuitWireDrawer.Center( markerPart.GameObject ) ) ) > 1024f ) Aim( default );
		looked = seen;
		if ( !markerPart.IsValid() ) return;
		if ( seen != overlapFront ) overlapFront = null;
		else if ( overlapFront.IsValid() ) hit = markerPart;
		// A gate can gain an input while its panel is open.
		SetAimed( markerPart );
		AimAtPorts( hit == markerPart ? hit : null, ray, true );
		if ( held ) pickedMarker = null;
	}

	CircuitComponent LookAt( Player player, Ray ray )
	{
		var eye = player.EyeTransform.Position;
		var trace = CircuitAim.Run( Scene.Trace.Ray( ray.Position, ray.Project( 1024f ) ).IgnoreGameObjectHierarchy( player.GameObject ) );
		var part = PartOf( trace );
		if ( !Available( part ) || eye.Distance( trace.EndPosition ) > 1024f ) return null;
		// An inspect cursor can see past a corner that the player's eyes cannot.
		if ( ray.Position != eye )
		{
			var sight = CircuitAim.Run( Scene.Trace.Ray( eye, trace.EndPosition ).IgnoreGameObjectHierarchy( player.GameObject ) );
			if ( sight.Hit && PartOf( sight ) != part ) return null;
		}
		return Front( player, part, ray );
	}

	HighlightOutline outline;
	CircuitComponent outlined;

	// Outlines the part a click would open. Only on this player's screen.
	void ShowLook( CircuitComponent part )
	{
		if ( part == outlined && (part is null || outline.IsValid()) ) return;
		outlined = part;
		if ( part is null )
		{
			ObjectHighlight.Hide( outline );
			return;
		}
		if ( !outline.IsValid() )
		{
			var host = new GameObject( true, "circuit_wire_look" );
			host.NetworkMode = NetworkMode.Never;
			host.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
			outline = ObjectHighlight.Create( host );
		}
		ObjectHighlight.Show( outline, part.GameObject, HighlightStyle.Hovered );
	}

	// Cards draw over the world, so a port card belongs to the open panel whatever device sits behind or in
	// front of it. They are placed clear of other devices, and one that is covered all the same wins by a
	// click beside a card or by a rest. A wall between the eyes and the device still ends it.
	bool KeepCards( Player player, CircuitComponent hit, Ray ray )
	{
		if ( !Available( markerPart ) || hit == markerPart || !hit.IsValid() ) return false;
		if ( layout.Reach( ray ) <= 0f || grip.Yields( hit.GameObject.Id, ray, layout.Pick( markers, ray ) is not null,
			layout.CardDepth( ray ) > 0f, InFront( hit, player.EyeTransform.Position ), clicked, RealTime.NowDouble ) || !InSight( player ) ) return false;
		AimAtPorts( null, ray );
		return markerPart.IsValid();
	}

	// The left button went down this frame.
	bool clicked;
	bool Clicks => Active && !IsProxy && Input.Pressed( "attack1" );

	// A trace names the object that holds the physics body. For a button parented to a door that is the door, so
	// ask the collider first.
	static CircuitComponent PartOf( SceneTraceResult trace )
	{
		if ( !trace.Hit ) return null;
		var part = trace.Collider.IsValid() ? trace.Collider.GameObject.GetComponentInParent<CircuitComponent>() : null;
		if ( part.IsValid() ) return part;
		return trace.GameObject.IsValid() ? trace.GameObject.GetComponentInParent<CircuitComponent>() : null;
	}

	protected override SceneTraceResult RunSelectionTrace( SceneTrace trace )
	{
		var result = CircuitAim.Run( trace );
		if ( !result.Hit || !result.GameObject.IsValid() ) return result;
		var part = PartOf( result );
		if ( part.IsValid() && part != result.GameObject.GetComponentInParent<CircuitComponent>() ) result.GameObject = part.GameObject;
		return result;
	}

	// Half the diagonal of what the player sees of a part.
	static float Radius( CircuitComponent part )
	{
		var renderer = part.GameObject.GetComponent<ModelRenderer>();
		if ( renderer.IsValid() && renderer.Model is not null && !renderer.Model.IsError )
			return (renderer.Model.Bounds.Size * renderer.WorldScale).Length * 0.5f;
		var box = part.GameObject.GetComponent<BoxCollider>();
		return box.IsValid() ? (box.Scale * box.WorldScale).Length * 0.5f : 5f;
	}

	// How far along a ray the visible model starts, or no hit.
	static bool Seen( CircuitComponent part, Ray ray, float grow, out float distance )
	{
		distance = 0f;
		var renderer = part.GameObject.GetComponent<ModelRenderer>();
		return renderer.IsValid() && renderer.Model is not null && !renderer.Model.IsError &&
			CircuitPanelAnchor.Crosses( renderer.Model.Bounds, renderer.WorldTransform, ray, grow, out distance );
	}

	// Whether a device is mounted on the panel's part or stands beside it, unlike the door or wall it sits on
	// and unlike something far behind.
	bool InFront( CircuitComponent part, Vector3 eye )
	{
		var size = Radius( part );
		var own = Radius( markerPart );
		if ( size > own * 2f ) return false;
		var at = CircuitWireDrawer.Center( part.GameObject );
		var distance = eye.Distance( at );
		if ( distance < eye.Distance( CircuitWireDrawer.Center( markerPart.GameObject ) ) + own + size + 8f ) return true;
		return distance > 0.1f && Seen( markerPart, new Ray( eye, (at - eye) / distance ), 8f, out float surface ) && distance < surface + size + 8f;
	}

	readonly List<CircuitComponent> under = new();

	// Every device under the ray, front to back, up to the first wall, prop or player.
	void Under( Player player, Ray ray )
	{
		under.Clear();
		foreach ( var trace in Scene.Trace.Ray( ray.Position, ray.Project( 1024f ) )
			.IgnoreGameObjectHierarchy( player.GameObject ).RunAll().OrderBy( x => x.Distance ) )
		{
			var body = trace.GameObject;
			if ( !body.IsValid() || body.Root.Tags.Has( "player" ) || body.GetComponentInParent<Player>().IsValid() ) break;
			if ( CircuitAim.Empty( trace ) ) continue;
			var part = PartOf( trace );
			if ( !Available( part ) || player.EyeTransform.Position.Distance( trace.EndPosition ) > 1024f ) break;
			if ( !under.Contains( part ) ) under.Add( part );
		}
		if ( under.Count < 2 || !Seen( under[0], ray, 0f, out float nearest ) ) return;
		// A small part let into a large one can be hit second though its body stands out in front.
		var size = Radius( under[0] );
		var front = 0;
		for ( var i = 1; i < under.Count; i++ )
		{
			if ( Radius( under[i] ) > size * 0.5f || !Seen( under[i], ray, 0f, out float distance ) || distance > nearest - 0.05f ) continue;
			nearest = distance;
			front = i;
		}
		if ( front == 0 ) return;
		var seen = under[front];
		under.RemoveAt( front );
		under.Insert( 0, seen );
	}

	// The device the player sees where the trace met this one. Only a large part can hide the hit on a small one.
	CircuitComponent Front( Player player, CircuitComponent hit, Ray ray )
	{
		if ( !Available( hit ) || Radius( hit ) < 16f ) return hit;
		Under( player, ray );
		return under.Count > 0 ? under[0] : hit;
	}

	// Where devices the cards should keep off are in the view. Asked once for each new spot, not each frame.
	void Neighbours( CameraComponent view, List<CircuitCardArea> into )
	{
		var eye = view.WorldPosition;
		var camera = view.WorldRotation;
		var range = eye.Distance( CircuitWireDrawer.Center( markerPart.GameObject ) ) + Radius( markerPart ) + 64f;
		var state = CircuitWireRegistry.State();
		for ( var i = 0; i < state.Ids.Count && into.Count < 32; i++ )
		{
			if ( !state.Single.TryGetValue( state.Ids[i], out var part ) || part == markerPart || !Available( part ) ) continue;
			var way = part.WorldPosition - eye;
			if ( way.Length > range || Vector3.Dot( way, camera.Forward ) < 1f || !InFront( part, eye ) ) continue;
			if ( Outline( part, eye, camera ) is { } area ) into.Add( area );
		}
	}

	static CircuitCardArea Outline( CircuitComponent part, Vector3 eye, Rotation camera )
	{
		var renderer = part.GameObject.GetComponent<ModelRenderer>();
		var known = renderer.IsValid() && renderer.Model is not null && !renderer.Model.IsError;
		var bounds = known ? renderer.Model.Bounds : BBox.FromPositionAndSize( Vector3.Zero, Radius( part ) * 1.2f );
		var model = known ? renderer.WorldTransform : new Transform( CircuitWireDrawer.Center( part.GameObject ) );
		var left = float.MaxValue;
		var right = float.MinValue;
		var bottom = float.MaxValue;
		var top = float.MinValue;
		for ( var i = 0; i < 8; i++ )
		{
			var corner = new Vector3( (i & 1) == 0 ? bounds.Mins.x : bounds.Maxs.x,
				(i & 2) == 0 ? bounds.Mins.y : bounds.Maxs.y, (i & 4) == 0 ? bounds.Mins.z : bounds.Maxs.z );
			var offset = model.PointToWorld( corner ) - eye;
			var depth = Vector3.Dot( offset, camera.Forward );
			if ( depth < 1f ) return null;
			var x = Vector3.Dot( offset, camera.Right ) / depth;
			var y = Vector3.Dot( offset, camera.Up ) / depth;
			left = Math.Min( left, x );
			right = Math.Max( right, x );
			bottom = Math.Min( bottom, y );
			top = Math.Max( top, y );
		}
		return new CircuitCardArea( left, right, bottom, top );
	}

	// The device's anchored spot is in range with no wall in front. Players who walk past do not count.
	bool InSight( Player player )
	{
		var eye = player.EyeTransform.Position;
		var spot = anchor.Spot( CircuitWireDrawer.Center( markerPart.GameObject ) );
		if ( eye.Distance( spot ) > 1024f ) return false;
		var sight = Game.ActiveScene.Trace.Ray( eye, spot ).IgnoreGameObjectHierarchy( player.GameObject ).WithoutTags( "player" ).Run();
		var now = RealTime.NowDouble;
		if ( !sighted ) { sighted = true; sightEye = eye; }
		else if ( eye.Distance( sightEye ) > 1f ) { sightEye = eye; walkedAt = now; }
		if ( !sight.Hit || sight.GameObject.IsValid() && sight.GameObject.GetComponentInParent<CircuitComponent>().IsValid() )
		{
			sightLost = 0;
			return true;
		}
		// A post or a door frame passes in front of a walking player: the panel would close and open elsewhere.
		if ( now - walkedAt > 0.15 ) return false;
		if ( sightLost == 0 ) sightLost = now;
		return now - sightLost < CircuitPanelGrip.SlipSeconds;
	}

	bool sighted;
	Vector3 sightEye;
	double walkedAt = -1;
	double sightLost;

	// The crosshair is on another device, or on nothing: keep the open panel through a slip, and go
	// to the other device at once when the player clearly aims there or presses a button.
	void Follow( Player player, CircuitComponent hit, Ray ray )
	{
		if ( !Available( markerPart ) || hit == markerPart )
		{
			covered = anchor.Large && Available( markerPart ) && !InSight( player );
			AimAtPorts( hit, ray );
			return;
		}
		var pressed = clicked || Active && (Input.Pressed( "attack1" ) || Input.Pressed( "attack2" ) || Input.Pressed( "reload" ));
		if ( hit.IsValid() && grip.Moves( hit.GameObject.Id, ray, pressed, RealTime.NowDouble ) ) AimAtPorts( hit, ray );
		else if ( InSight( player ) ) AimAtPorts( null, ray );
		else if ( hit.IsValid() ) AimAtPorts( hit, ray );
		else Aim( default );
	}

	/// <summary>The panel stays on its device wherever the player looks, until a panel key says otherwise.</summary>
	public bool Locked { get; private set; }

	CircuitComponent dismissed;
	double holdUntil;
	double typingUntil;

	/// <summary>The sheet calls this while the player points at it or types in it.</summary>
	public void HoldPanel( bool typing = false )
	{
		holdUntil = RealTime.NowDouble + 0.15;
		if ( typing ) typingUntil = holdUntil;
	}

	public bool PanelHeld => RealTime.NowDouble < holdUntil;

	/// <summary>One of the <see cref="CircuitWireKeys"/> actions, aimed along <paramref name="ray"/>.</summary>
	public void PanelKey( string action, Player player, Ray ray )
	{
		if ( action == CircuitWireKeys.Close )
		{
			Locked = false;
			var closing = markerPart;
			Aim( default );
			dismissed = Auto ? closing : null;
			return;
		}
		if ( action == CircuitWireKeys.Keep )
		{
			// A panel opened with middle mouse stays anyway.
			if ( !AutoOpen ) return;
			if ( dismissed.IsValid() ) { dismissed = null; AimVisibleBody( player, ray ); }
			else Locked = !Locked && markerPart.IsValid();
			return;
		}
		if ( action != CircuitWireKeys.Next ) return;
		dismissed = null;
		// Over nothing the panel stays: there is no next device.
		Under( player, ray );
		if ( under.Count > 0 ) OpenNext( player, ray );
	}

	void PanelKeys( Player player, Ray ray )
	{
		if ( RealTime.NowDouble < typingUntil ) return;
		foreach ( var action in CircuitWireKeys.All )
			if ( CircuitWireKeys.Current( action ).Length > 0 && Input.Keyboard.Pressed( CircuitWireKeys.Current( action ) ) ) PanelKey( action, player, ray );
	}

	/// <summary>
	/// While the panel is kept (locked, or the player is using the sheet) only the port under the
	/// ray changes. A wire in progress releases the lock so it can reach the other device.
	/// </summary>
	public bool KeepPanel( Player player, Ray ray, bool click = false )
	{
		clicked = click || Clicks;
		if ( !(PanelHeld || Locked && !Connecting) ) return false;
		if ( !Available( markerPart ) || player.EyeTransform.Position.Distance( anchor.Spot( CircuitWireDrawer.Center( markerPart.GameObject ) ) ) > 1024f )
		{
			Locked = false;
			Aim( default );
			return PanelHeld;
		}
		// Pressing on another part, anywhere but on one of this one's port cards, picks that one instead.
		if ( !PanelHeld && clicked && layout.Pick( markers, ray ) is null )
		{
			Under( player, ray );
			if ( under.Count > 0 && under[0] != markerPart &&
				(layout.CardDepth( ray ) <= 0f || InFront( under[0], player.EyeTransform.Position )) )
			{
				Locked = false;
				return false;
			}
		}
		AimAtPorts( null, ray, true );
		if ( PanelHeld ) pickedMarker = null;
		return true;
	}

	// Middle mouse deliberately moves through the stack. Do not skip walls,
	// players or unrelated props. Recheck a deeper choice while looking through
	// its front object, and forget it as soon as the two no longer overlap.
	public void AimStack( Player player, Ray ray, bool cycle )
	{
		var previous = Aimed;
		Under( player, ray );
		var first = under.Count > 0 ? under[0] : null;
		var at = previous is null ? -1 : under.IndexOf( previous );
		CircuitComponent choice = null;
		if ( cycle ) choice = at >= 0 && at + 1 < under.Count ? under[at + 1] : first;
		else if ( first == overlapFront )
		{
			if ( at >= 0 ) choice = previous;
			// On the way to the chosen device's cards the ray leaves its body but not the one in front.
			else if ( KeepCards( player, first, ray ) ) return;
		}
		if ( choice is null ) choice = first;
		overlapFront = null;
		if ( !Available( choice ) ) { Aim( default ); return; }
		SetAimed( choice );
		AimAtPorts( choice, ray );
		if ( choice != first ) overlapFront = first;
	}

	readonly List<CircuitPortMarker> markers = new();
	readonly CircuitPortCardLayout layout = new();
	readonly CircuitPanelAnchor anchor = new();
	readonly CircuitPanelGrip grip = new();
	readonly CircuitPanelView panelView = new();
	bool covered;
	readonly CircuitPortMarkers readout = new();
	readonly CircuitCardWindow window = new();
	int lastSlots;
	string lastEnds;
	readonly List<CircuitWireEnd> listingScratch = new();
	readonly CircuitWatcher watcher = new();
	CircuitComponent markerPart;
	CircuitComponent pendingPart;
	CircuitPort pendingPort;
	CircuitPortMarker pickedMarker;
	bool directPort;
	// A new tool (after a respawn) must not count into the groups an earlier one left behind.
	int undoGroup = Game.Random.Int( 1, 1000000000 );
	public bool Matching { get; set; }
	public readonly CircuitBatch Batch = new();

	public bool ManualInput( string id ) => ManualInputFor( Batch, id );

	public bool ManualInputFor( CircuitBatch row, string id )
	{
		if ( !Matching || Editing || row is null || !Batch.Rows().Contains( row ) || !row.Current() ||
			row.Source != Batch.Source ) return false;
		var to = row.Target;
		var input = to.Ports.FindInput( id );
		if ( input is null || !row.Source.Ports.Outputs.Any( output => CircuitPort.Compatible( output, input ) ) ) return false;
		CancelWire();
		Matching = false;
		PressPort( to, input );
		return true;
	}

	public void ApplyBatch()
	{
		if ( Batch.Target is null ) return;
		if ( !Batch.AllCurrent() )
		{
			Batch.Clear();
			Batch.Notice = "#circuit.refuse.stale_preview";
			return;
		}
		var total = Batch.TotalSelected();
		if ( total < 1 || total > 64 ) return;
		var targets = new List<CircuitComponent>();
		var inputs = new List<string>();
		var counts = new List<int>();
		var previews = new List<string>();
		foreach ( var row in Batch.Rows() )
		{
			if ( row.Selected.Count == 0 ) continue;
			targets.Add( row.Target );
			inputs.AddRange( row.Selected );
			counts.Add( row.Selected.Count );
			previews.Add( row.Ends );
		}
		if ( targets.Count < 1 || targets.Count > 4 || inputs.Count != total ) return;
		if ( targets.Count == 1 )
			LinkBatch( Batch.Source, targets[0], inputs.ToArray(), previews[0], ++undoGroup, WirePaint );
		else
		{
			Component third = targets.Count > 2 ? targets[2] : null;
			Component fourth = targets.Count > 3 ? targets[3] : null;
			LinkBatches( Batch.Source, targets[0], targets[1], third, fourth, inputs.ToArray(),
				counts.ToArray(), previews.ToArray(), ++undoGroup, WirePaint );
		}
		Batch.Clear();
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	public void LinkBatch( Component from, Component to, string[] inputs, string ends, int group, int paint )
	{
		if ( Rpc.Caller is null || !FireToolAction( ToolInput.Primary ) ) return;
		if ( !BoundedBatch( inputs, paint ) || string.IsNullOrEmpty( ends ) || ends.Length > 32768 ||
			from is not CircuitComponent source || to is not CircuitComponent target || source == target ||
			!source.IsValid() || !target.IsValid() )
		{
			CircuitFixedNotice.Send( Rpc.Caller, "circuit.refuse.stale_preview" );
			return;
		}
		if ( !BatchAccess( source ) || !BatchAccess( target ) )
		{
			CircuitRefuse.Send( Rpc.Caller, "circuit.refuse.not_yours" );
			return;
		}
		SubmitBatch( new CircuitLinkRequest { Source = source, Target = target,
			Caller = Rpc.Caller, Group = group, WirePaint = paint, Preview = ends, Inputs = inputs } );
	}

	// Keep component references in RPC slots. Only primitive arrays cross the script boundary.
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void LinkBatches( Component from, Component first, Component second, Component third, Component fourth,
		string[] inputs, int[] counts, string[] previews, int group, int paint )
	{
		if ( Rpc.Caller is null || !FireToolAction( ToolInput.Primary ) ) return;
		var stale = "circuit.refuse.stale_preview";
		if ( !BoundedBatch( inputs, paint ) || counts is null || counts.Length < 1 || counts.Length > 4 ||
			previews is null || previews.Length != counts.Length || from is not CircuitComponent source || !source.IsValid() )
		{
			CircuitFixedNotice.Send( Rpc.Caller, stale );
			return;
		}
		var slots = new[] { first, second, third, fourth };
		int total = 0;
		for ( int i = 0; i < counts.Length; i++ )
		{
			if ( counts[i] < 1 || counts[i] > inputs.Length - total ||
				string.IsNullOrEmpty( previews[i] ) || previews[i].Length > 32768 ||
				slots[i] is not CircuitComponent target || !target.IsValid() || target == source )
			{
				CircuitFixedNotice.Send( Rpc.Caller, stale );
				return;
			}
			for ( int j = 0; j < i; j++ )
				if ( slots[j] == target ) { CircuitFixedNotice.Send( Rpc.Caller, stale ); return; }
			total += counts[i];
		}
		for ( int i = counts.Length; i < slots.Length; i++ )
			if ( slots[i] is not null ) { CircuitFixedNotice.Send( Rpc.Caller, stale ); return; }
		if ( total != inputs.Length ) { CircuitFixedNotice.Send( Rpc.Caller, stale ); return; }
		if ( !BatchAccess( source ) ) { CircuitRefuse.Send( Rpc.Caller, "circuit.refuse.not_yours" ); return; }
		var rows = new List<CircuitLinkRequest>();
		int cursor = 0;
		for ( int i = 0; i < counts.Length; i++ )
		{
			var part = (CircuitComponent)slots[i];
			if ( !BatchAccess( part ) ) { CircuitRefuse.Send( Rpc.Caller, "circuit.refuse.not_yours" ); return; }
			var selected = new List<string>();
			for ( int j = 0; j < counts[i]; j++ ) selected.Add( inputs[cursor + j] );
			cursor += counts[i];
			rows.Add( new CircuitLinkRequest { Target = part, Inputs = selected.ToArray(), Preview = previews[i] } );
		}
		SubmitBatch( new CircuitLinkRequest { Caller = Rpc.Caller, Source = source, Group = group,
			WirePaint = paint, Batches = rows.ToArray() } );
	}

	static bool BoundedBatch( string[] inputs, int paint )
	{
		if ( inputs is null || inputs.Length < 1 || inputs.Length > 64 || paint < 0 || paint > 9 ) return false;
		foreach ( var id in inputs )
			if ( string.IsNullOrEmpty( id ) || id.Length > 64 ) return false;
		return true;
	}

	bool BatchAccess( CircuitComponent part ) => part.Active && part.Scene == Scene &&
		!part.GameObject.IsDestroyed && CanTarget( part.GameObject ) && OwnableExtensions.HasAccess( part.GameObject, Rpc.Caller );

	void SubmitBatch( CircuitLinkRequest request )
	{
		var result = CircuitHost.Hooks().Batch( request );
		if ( result is null || !result.Ok )
		{
			CircuitFixedNotice.Send( Rpc.Caller, result?.Reason ?? "circuit.refuse.unavailable" );
			return;
		}
		if ( result.New && result.Object.IsValid() ) AddUndoObject( result.Object, "#circuit.undo.wire", request.Group );
		FirePostToolAction( ToolInput.Primary );
	}
	public bool VisibleCable { get; set; }
	public int Combine { get; set; }
	public bool SnapRoute { get; set; }
	public float CableWidth { get; set; } = 0.2f;
	readonly List<GameObject> anchors = new();
	readonly List<Vector3> bends = new();
	public int Bends => bends.Count;
	public int MovingBend { get; private set; } = -1;
	bool lostMoveDuringDispatch;
	string editEnds;
	string editShape;
	CircuitComponent editSource;
	string originalOutput;
	string targetSnapshot;
	int originalPaint;
	public CircuitComponent EditFrom { get; private set; }
	public CircuitComponent EditTo { get; private set; }
	public string EditOutput { get; private set; }
	public string EditInput { get; private set; }
	public bool PickingEndpoint { get; private set; }
	public bool PickingSource { get; private set; }
	public int DraftPaint
	{
		get => PreviewPaint;
		set
		{
			if ( Editing ) editPaint = Math.Clamp( value, 0, 9 );
			else WirePaint = value;
		}
	}
	int editPaint;
	bool priorVisible;
	float priorWidth;
	public int PreviewPaint => Editing ? editPaint : WirePaint;
	public bool Editing => editShape is not null;

	// Only custom paths are replicated by CableView. A plain painted wire has
	// no geometry. Capture its original paint separately for stale checks.
	public static string Shape( CircuitRoute route )
	{
		if ( route?.Custom != true ) return "";
		var culture = System.Globalization.CultureInfo.InvariantCulture;
		var key = route.Paint + ":" + route.Visible + ":" + route.Width.ToString( "R", culture );
		foreach ( var point in route.Points )
		{
			var p = point.Offset;
			var anchor = point.Fixed ? "world" : point.Anchor.IsValid() ? point.Anchor.Id.ToString() : "lost";
			key += "|" + anchor + ":" + p.x.ToString( "R", culture ) + "," + p.y.ToString( "R", culture ) + "," + p.z.ToString( "R", culture );
		}
		return key;
	}

	// The host emits one paint row per incoming wire in the same order as WireEnds.
	// Validate the entire alignment before using an index, even for repeated sources.
	int IncomingPaint( string paints, CircuitWireEnd selected )
	{
		if ( string.IsNullOrEmpty( paints ) ) return 0;
		if ( listingScratch.Count > CircuitWireEnds.Max || paints.Length != listingScratch.Count * 35 - 1 ) return -1;
		var ink = new CircuitWireInk();
		ink.Read( paints, true );
		if ( ink.Sources.Count != listingScratch.Count ) return -1;
		int result = -1;
		for ( int i = 0; i < listingScratch.Count; i++ )
		{
			var end = listingScratch[i];
			if ( !Guid.TryParse( end.OtherId, out var source ) || source != ink.Sources[i].Source ) return -1;
			if ( end == selected ) result = ink.Sources[i].Paint;
		}
		return result;
	}

	public bool EditRoute( CircuitComponent target, string input, string snapshot )
		=> EditRoute( target, input, snapshot, null, null );

	public bool EditRoute( CircuitComponent target, string input, string snapshot, CircuitComponent source, string output )
	{
		if ( Matching || Connecting || !target.IsValid() || CircuitCableView.Snapshot( target ) != snapshot || !target.IsWired( input ) ) return false;
		var port = target.Ports.FindInput( input );
		CircuitWireEnds.Parse( target.WireEnds, true, listingScratch );
		var exact = source is not null || output is not null;
		if ( exact && (!Available( source ) || string.IsNullOrEmpty( output )) ) return false;
		CircuitWireEnd end = null;
		foreach ( var row in listingScratch )
		{
			if ( row.Port != input ) continue;
			if ( exact && (row.OtherPort != output || !Guid.TryParse( row.OtherId, out var other ) || other != source.GameObject.Id) ) continue;
			if ( end is not null ) return false;
			end = row;
		}
		if ( port is null || end is null || !Guid.TryParse( end.OtherId, out var id ) ) return false;
		if ( !CircuitWireRegistry.State().Single.TryGetValue( id, out var origin ) || !Available( origin ) ||
			(exact && origin != source) || !Available( target ) || origin.Ports.FindOutput( end.OtherPort ) is null ) return false;
		var view = target.GameObject.GetComponent<CircuitCableView>();
		var path = view.IsValid() ? view.Paths?.FirstOrDefault( x => x?.Input == input && x.Source == origin && x.Output == end.OtherPort ) : null;
		if ( path is not null && (path.Route is null || !path.Source.IsValid() || path.Source != origin || path.Output != end.OtherPort) ) return false;
		var route = path?.Route;
		if ( route is not null && (route.Points is null || route.Points.Count > 16 || route.Points.Any( x => x is null )) ) return false;
		var original = IncomingPaint( target.WirePaints, end );
		if ( original < 0 || (route is not null && route.Paint != original) ) return false;
		PressPort( target, port );
		editEnds = snapshot;
		editShape = Shape( route );
		editSource = origin;
		originalOutput = end.OtherPort;
		originalPaint = original;
		editPaint = original;
		EditFrom = origin;
		EditOutput = end.OtherPort;
		EditTo = target;
		EditInput = input;
		targetSnapshot = snapshot;
		priorVisible = VisibleCable;
		priorWidth = CableWidth;
		VisibleCable = route?.Visible ?? false;
		CableWidth = route?.Width ?? 0.2f;
		if ( route is not null )
		{
			for ( int i = route.Points.Count - 1; i >= 0; i-- )
			{
				var point = route.Points[i];
				if ( !point.Fixed && (!point.Anchor.IsValid() || point.Anchor.IsDestroyed) ) continue;
				anchors.Add( point.Fixed ? null : point.Anchor );
				bends.Add( point.Offset );
			}
		}
		return true;
	}

	bool Available( CircuitComponent part ) => part.IsValid() && part.Active && part.Scene == Scene && !part.GameObject.IsDestroyed;

	bool DraftLive() => Available( pendingPart ) && Available( editSource ) && Available( EditFrom ) && Available( EditTo );

	public bool PickEndpoint( bool source )
	{
		if ( !Editing || !DraftLive() ) return false;
		PickingEndpoint = true;
		PickingSource = source;
		return true;
	}

	public bool AcceptsEndpoint( CircuitComponent part, CircuitPort port )
	{
		if ( !PickingEndpoint || port is null || port.IsInput == PickingSource || !Available( part ) || !DraftLive() ) return false;
		if ( PickingSource )
			return part != EditTo && part.Ports.FindOutput( port.Id ) == port &&
				CircuitPort.Compatible( port, EditTo.Ports.FindInput( EditInput ) );
		return part != EditFrom && part.Ports.FindInput( port.Id ) == port &&
			CircuitCombine.Valid( pendingPart.InputMode( pendingPort.Id ), port ) &&
			((part == pendingPart && port.Id == pendingPort.Id) || !part.IsWired( port.Id )) &&
			CircuitPort.Compatible( EditFrom.Ports.FindOutput( EditOutput ), port );
	}

	public bool SetEndpoint( CircuitComponent part, CircuitPort port )
	{
		if ( !AcceptsEndpoint( part, port ) ) return false;
		if ( PickingSource )
		{
			EditFrom = part;
			EditOutput = port.Id;
		}
		else
		{
			EditTo = part;
			EditInput = port.Id;
			targetSnapshot = part == pendingPart ? editEnds : CircuitCableView.Snapshot( part );
		}
		PickingEndpoint = false;
		PickingSource = false;
		return true;
	}

	public void SaveRoute()
	{
		if ( !Editing ) return;
		try
		{
			if ( !DraftLive() || !PendingLive() ) return;
			DropLost();
			bends.Reverse();
			anchors.Reverse();
			Rewire( pendingPart, EditFrom, EditTo,
				new string[] { pendingPort.Id, editEnds, editShape, EditOutput, EditInput, targetSnapshot, editSource.Id.ToString(), originalOutput },
				++undoGroup, originalPaint, editPaint, VisibleCable, CableWidth, anchors.ToArray(), bends.ToArray() );
		}
		finally
		{
			ClearPending();
		}
	}

	// Server scripts install the validator. Only the active tool can apply client-editable fields.
	static readonly CircuitWireSettingsBridge bridge = new();
	public static CircuitWireSettingsBridge SettingsHost() => bridge;

	Guid settingsNonce;
	double settingsStarted;
	string settingsResult;
	public bool Configuring => settingsNonce != Guid.Empty && RealTime.Now - settingsStarted < 5;
	public string ConfigureResult => Configuring ? "#circuit.wire.updating" :
		settingsNonce != Guid.Empty ? "#circuit.wire.stale" : settingsResult;

	public bool Configure( CircuitComponent part, string settings )
	{
		if ( !Active || IsProxy || Configuring || !Available( part ) || part.Owner != Connection.Local ||
			string.IsNullOrEmpty( settings ) || settings.Length > 8192 ) return false;
		settingsStarted = RealTime.Now;
		settingsNonce = Guid.NewGuid();
		ConfigureOnHost( part, part.Id, part.CatalogId, settings, settingsNonce );
		return true;
	}

	bool SettingsTarget( CircuitComponent part, Guid id, string entry, Connection caller )
	{
		if ( !Available( part ) || part.Id != id || part.CatalogId != entry || part.Owner != caller || !LabelOwner( part, caller ) ) return false;
		return CircuitWireRegistry.State().Single.TryGetValue( part.GameObject.Id, out var current ) && current == part;
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	public void ConfigureOnHost( Component component, Guid id, string entry, string settings, Guid nonce )
	{
		var caller = Rpc.Caller;
		if ( caller is null || nonce == Guid.Empty || !Active ) return;
		var part = component as CircuitComponent;
		var result = "circuit.wire.stale";
		if ( !string.IsNullOrEmpty( settings ) && settings.Length <= 8192 && bridge.Host is not null &&
			SettingsTarget( part, id, entry, caller ) && FireToolAction( ToolInput.Primary, true ) &&
			SettingsTarget( part, id, entry, caller ) )
		{
			var applied = false;
			var request = new CircuitEditRequest { Caller = caller, Target = part, Entry = entry, Settings = settings,
				Hooks = new CircuitPlaceHooks { Apply = ( target, data ) =>
				{
					// The optional build veto can synchronously change the active tool or target.
					if ( target != part || !SettingsTarget( part, id, entry, caller ) ) return;
					ApplyConfiguration( target, data );
					applied = true;
				} } };
			var reason = bridge.Apply( request );
			if ( reason is not null ) result = reason;
			else if ( applied )
			{
				FirePostToolAction( ToolInput.Primary );
				result = "circuit.wire.updated";
			}
		}
		if ( caller == Connection.Local ) SettingsReply( nonce, result );
		else using ( Rpc.FilterInclude( caller ) ) ReceiveSettings( nonce, result );
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	public void ReceiveSettings( Guid nonce, string result ) => SettingsReply( nonce, result );

	void SettingsReply( Guid nonce, string result )
	{
		if ( !Configuring || nonce != settingsNonce ) return;
		settingsNonce = Guid.Empty;
		settingsResult = "#" + result;
	}

	/// <summary>Queue an edit for precisely the device and prior label shown by the sheet.</summary>
	public bool Rename( CircuitComponent part, string expected, string value )
	{
		if ( !Active || IsProxy || !Available( part ) || expected == null || expected != part.WireLabel ||
			value == null || value.Length > 256 ) return false;
		var label = CircuitComponent.CleanLabel( value );
		if ( label == expected ) return false;
		RenameDevice( part, part.Id, part.GameObject.Id, expected, label );
		return true;
	}

	bool LabelMatches( CircuitComponent part, Guid componentId, Guid objectId, string expected ) =>
		Available( part ) && part.Id == componentId && part.GameObject.Id == objectId &&
		part.WireLabel == expected && CircuitWireRegistry.State().Single.TryGetValue( objectId, out var current ) &&
		current == part;

	static bool LabelAuthority( CircuitComponent part, Connection caller )
	{
		if ( caller is null ) return false;
		if ( part is CircuitDoorDevice door && door.MapInstaller != Guid.Empty )
			return door.MapInstaller == caller.Id && (!Networking.IsHost ||
				(CircuitNativeDoor.Fitting( door.GameObject ) == door && CircuitNativeDoor.LocalMap( door.GameObject, caller )));
		return part.Owner == caller;
	}

	bool LabelOwner( CircuitComponent part, Connection caller ) =>
		Active && Player.IsValid() && Player.Active && Player.Network.Owner == caller &&
		Connection.Find( caller.Id ) == caller && LabelAuthority( part, caller ) &&
		Player.Health > 0 && !Player.IsDriving && Player.GetComponent<PlayerCarry>()?.IsCarrying != true &&
		Player.GetComponent<PlayerInventory>()?.ActiveWeapon is Toolgun held && held.IsValid() &&
		held.Active && held.Owner == Player && held.GetCurrentMode() == this &&
		Player.EyeTransform.Position.Distance( part.WorldPosition ) <= 1024f && Editable( part.GameObject );

	[Rpc.Host( NetFlags.OwnerOnly )]
	public void RenameDevice( Component target, Guid componentId, Guid objectId, string expected, string value )
	{
		var caller = Rpc.Caller;
		if ( caller == null || !Active ) return;
		var part = target as CircuitComponent;
		if ( expected == null || expected.Length > 48 || value == null || value.Length > 48 ||
			value != CircuitComponent.CleanLabel( value ) || !LabelMatches( part, componentId, objectId, expected ) )
		{
			CircuitFixedNotice.Send( caller, "circuit.refuse.stale_preview" );
			return;
		}
		if ( value == expected ) return;
		if ( !LabelOwner( part, caller ) )
		{
			CircuitRefuse.Send( caller, "circuit.refuse.not_yours" );
			return;
		}
		if ( !FireToolAction( ToolInput.Primary, true ) ) return;
		if ( !LabelMatches( part, componentId, objectId, expected ) )
		{
			CircuitFixedNotice.Send( caller, "circuit.refuse.stale_preview" );
			return;
		}
		if ( !LabelOwner( part, caller ) || CircuitHost.Hooks().CanBuild( caller, part.GameObject ) != true )
		{
			CircuitRefuse.Send( caller, "circuit.refuse.not_yours" );
			return;
		}
		// Both the tool event and the optional build veto can synchronously change the target.
		if ( !LabelMatches( part, componentId, objectId, expected ) || !LabelOwner( part, caller ) )
		{
			CircuitFixedNotice.Send( caller, "circuit.refuse.stale_preview" );
			return;
		}
		part.WireLabel = value;
		FirePostToolAction( ToolInput.Primary );
	}

	bool Editable( GameObject go ) => go.IsValid() && !go.IsDestroyed && go.Scene == Scene && go.Active &&
		!go.GetComponentInParent<Player>().IsValid() && !go.Root.Tags.Has( "player" ) &&
		CanTarget( go ) && OwnableExtensions.HasAccess( go, Rpc.Caller );

	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Rewire( Component original, Component from, Component to, string[] receipt,
		int group, int oldPaint, int newPaint, bool visible, float width, GameObject[] objects, Vector3[] offsets )
	{
		if ( Rpc.Caller is null || !FireToolAction( ToolInput.Primary ) ) return;
		if ( original is not CircuitComponent old || from is not CircuitComponent source || to is not CircuitComponent target ||
			!Available( old ) || !Available( source ) || !Available( target ) || receipt is null || receipt.Length != 8 ||
			!Guid.TryParse( receipt[6], out var originalId ) || string.IsNullOrEmpty( receipt[7] ) ||
			string.IsNullOrEmpty( receipt[0] ) || string.IsNullOrEmpty( receipt[3] ) || string.IsNullOrEmpty( receipt[4] ) ||
			oldPaint < 0 || oldPaint > 9 )
		{
			CircuitFixedNotice.Send( Rpc.Caller, "circuit.refuse.stale_preview" );
			return;
		}
		var wire = old.Wires.FirstOrDefault( x => x is not null && x.Input == receipt[0] &&
			x.Output == receipt[7] && x.Source.IsValid() && x.Source.Id == originalId );
		if ( wire is null || !wire.IsLive || !Available( wire.Source as CircuitComponent ) )
		{
			CircuitFixedNotice.Send( Rpc.Caller, "circuit.refuse.stale_preview" );
			return;
		}
		if ( !Editable( old.GameObject ) || !Editable( wire.Source.GameObject ) ||
			!Editable( source.GameObject ) || !Editable( target.GameObject ) )
		{
			CircuitRefuse.Send( Rpc.Caller, "circuit.refuse.not_yours" );
			return;
		}
		var route = CheckedRoute( objects, offsets, visible, width, newPaint );
		if ( route is null )
		{
			CircuitFixedNotice.Send( Rpc.Caller, "circuit.refuse.stale_preview" );
			return;
		}
		var result = CircuitHost.Hooks().Rewire( new CircuitRewireRequest
		{
			Caller = Rpc.Caller, OriginalTarget = old, OriginalInput = receipt[0],
			OriginalSource = wire.Source as CircuitComponent, OriginalOutput = wire.Output,
			Snapshot = receipt[1], Shape = receipt[2], OriginalPaint = oldPaint,
			Source = source, Output = receipt[3], Target = target, Input = receipt[4],
			TargetSnapshot = receipt[5], Path = route, Group = group
		} );
		if ( result is null || !result.Ok )
		{
			CircuitFixedNotice.Send( Rpc.Caller, result?.Reason ?? "circuit.refuse.unavailable" );
			return;
		}
		if ( result.New && result.Object.IsValid() ) AddUndoObject( result.Object, "#circuit.undo.wire", group );
		FirePostToolAction( ToolInput.Primary );
	}

	public void UndoBend() => RemoveBend( bends.Count - 1 );

	public void MoveBend( int index ) => MovingBend = index >= 0 && index < bends.Count && MovingBend != index ? index : -1;

	public void RemoveBend( int index )
	{
		if ( index < 0 || index >= bends.Count ) return;
		bends.RemoveAt( index );
		anchors.RemoveAt( index );
		MovingBend = -1;
	}

	void DropLost()
	{
		var moving = MovingBend;
		for ( int i = anchors.Count - 1; i >= 0; i-- )
		{
			if ( anchors[i] is null || (anchors[i].IsValid() && !anchors[i].IsDestroyed) ) continue;
			RemoveBend( i );
			if ( i == moving ) moving = -1;
			else if ( i < moving ) moving--;
		}
		MovingBend = moving;
	}

	public Vector3 RoutePoint( int index ) => anchors[index].IsValid()
		? anchors[index].WorldTransform.PointToWorld( bends[index] ) : bends[index];

	void AddBend()
	{
		var point = TraceSelect();
		if ( !Connecting || !point.IsValid() || point.IsPlayer ) return;
		PlaceBend( ToolMode.IsWorldObject( point.GameObject ) ? null : point.GameObject, point.WorldPosition() );
	}

	public bool PlaceBend( GameObject go, Vector3 at )
	{
		if ( !Connecting || !pendingPart.IsValid() || (Editing && !DraftLive()) || !CircuitPlacement.IsFinite( at ) ) return false;
		var replacing = MovingBend >= 0;
		DropLost();
		if ( replacing && MovingBend < 0 ) return false;
		var index = MovingBend < 0 ? bends.Count : MovingBend;
		if ( index >= 16 ) return false;
		if ( SnapRoute )
		{
			var origin = index == 0 ? CircuitWireDrawer.Center( Editing ? EditTo.GameObject : pendingPart.GameObject ) : RoutePoint( index - 1 );
			var delta = at - origin;
			var x = Math.Abs( delta.x );
			var y = Math.Abs( delta.y );
			var z = Math.Abs( delta.z );
			at = origin + (x >= y && x >= z ? new Vector3( delta.x, 0, 0 ) : y >= z ? new Vector3( 0, delta.y, 0 ) : new Vector3( 0, 0, delta.z ));
		}
		var offset = go.IsValid() ? go.WorldTransform.PointToLocal( at ) : at;
		if ( !CircuitPlacement.IsFinite( offset ) || offset.Length > 65536 ) return false;
		if ( MovingBend >= 0 ) { anchors[index] = go; bends[index] = offset; MovingBend = -1; }
		else { anchors.Add( go ); bends.Add( offset ); }
		return true;
	}
	int paint;

	[Property, Hide, Title( "#circuit.setting.wire_paint" ), Range( 0, 9 ), Step( 1 )]
	public int WirePaint { get => paint; set => paint = Math.Clamp( value, 0, 9 ); }

	/// <summary>Show port names alongside the signal colours.</summary>
	// Sandbox's tool menus build a sheet only for a mode with a visible property; ours replaces its rows.
	[Property, Title( "#circuit.setting.port_names" )]
	public bool PortNames { get; set; } = true;

	/// <summary>
	/// The description of the equipped tool.
	/// </summary>
	public override string Description =>
		actionCaptions?.For( this, "#circuit.tool.wire.description" ) ?? "#circuit.tool.wire.description";

	/// <summary>
	/// The part with the open port panel, or null. <see cref="Looked"/> is the one under the crosshair.
	/// </summary>
	public CircuitComponent Aimed => markerPart.IsValid() ? markerPart : null;

	[Property, Hide, Title( "#circuit.setting.follow" )]
	public bool FollowAim { get; set; } = true;
	CircuitComponent pinned;
	public CircuitComponent Pinned => Available( pinned ) ? pinned : null;
	public CircuitComponent Shown => Focused ?? Pinned;
	// What the picked end would do with each port of the part shown, for the cards and the sheet.
	// Rebuilt only when the pick or the part changes; the values are asked of the host twice a second.
	List<CircuitWireFitRow> fits = new();
	Guid fitFrom;
	string fitPort;
	bool fitFromInput;
	Guid fitPart;
	int fitWires;
	int fitMode;
	double nextFitAsk;
	double nextFitAnswer;

	/// <summary>Exact matches first, then converted, then refused; empty unless an end is picked.</summary>
	public IReadOnlyList<CircuitWireFitRow> Fits => fits;

	/// <summary>Changes whenever <see cref="Fits"/> does, so a sheet can compare one number.</summary>
	public int FitRevision { get; private set; }

	// The end that stays put: the first pick, or the other end of the one being moved.
	bool FitPick( out CircuitComponent part, out CircuitPort port )
	{
		part = null;
		port = null;
		if ( Editing )
		{
			if ( !PickingEndpoint ) return false;
			part = PickingSource ? EditTo : EditFrom;
			if ( Available( part ) ) port = PickingSource ? part.Ports.FindInput( EditInput ) : part.Ports.FindOutput( EditOutput );
		}
		else if ( Available( pendingPart ) )
		{
			part = pendingPart;
			port = pendingPort;
		}
		return port is not null;
	}

	/// <summary>Public for tests and the sheet; <see cref="OnControl"/> calls it each frame.</summary>
	public void RefreshFit( CircuitComponent part, double now )
	{
		if ( !FitPick( out var from, out var picked ) || !Available( part ) || part == from )
		{
			if ( fitPart == default ) return;
			fitPart = default;
			fits.Clear();
			FitRevision++;
			return;
		}
		if ( fitPart != part.GameObject.Id || fitFrom != from.GameObject.Id || fitPort != picked.Id || fitFromInput != picked.IsInput ||
			fitWires != part.WireRevision || fitMode != Combine )
		{
			fitPart = part.GameObject.Id;
			fitFrom = from.GameObject.Id;
			fitPort = picked.Id;
			fitFromInput = picked.IsInput;
			fitWires = part.WireRevision;
			fitMode = Combine;
			fits = CircuitWireFit.Rows( picked, part );
			// A kind that fits can still be turned down by the combine mode or a wire already there.
			foreach ( var row in fits )
			{
				var port = picked.IsInput ? part.Ports.FindOutput( row.Input ) : part.Ports.FindInput( row.Input );
				if ( row.Kind == CircuitWireFitKind.Refused || WouldConnect( part, port ) ) continue;
				row.Kind = CircuitWireFitKind.Refused;
				var input = picked.IsInput ? picked : port;
				row.Note = AcceptsMode( picked.IsInput ? from : part, input, Combine ) ? "circuit.refuse.multiple" : "circuit.refuse.combine";
			}
			fits = CircuitWireFit.Ordered( fits );
			FitRevision++;
		}
		else if ( now < nextFitAsk && nextFitAsk - now <= 0.5 ) return;
		nextFitAsk = now + 0.5;
		AskFit( from, picked.Id, picked.IsInput, part );
	}

	/// <summary>Values live on the host, so it works out what the picked end would get.</summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void AskFit( Component from, string id, bool fromInput, Component to )
	{
		if ( Rpc.Caller is null || (Time.NowDouble < nextFitAnswer && nextFitAnswer - Time.NowDouble <= 0.2) ) return;
		if ( string.IsNullOrEmpty( id ) || id.Length > 64 || from is not CircuitComponent picked || to is not CircuitComponent target ||
			!picked.IsValid() || !target.IsValid() || !BatchAccess( picked ) || !BatchAccess( target ) ) return;
		var port = fromInput ? picked.Ports.FindInput( id ) : picked.Ports.FindOutput( id );
		if ( port is null ) return;
		nextFitAnswer = Time.NowDouble + 0.2;

		var ids = new List<string>();
		var holds = new List<string>();
		var becomes = new List<string>();
		foreach ( var other in (fromInput ? target.Ports.Outputs : target.Ports.Inputs).Take( 64 ) )
		{
			var seen = fromInput ? CircuitWireFit.Preview( target, other, picked, port ) : CircuitWireFit.Preview( picked, port, target, other );
			ids.Add( other.Id );
			holds.Add( seen[0] );
			becomes.Add( seen[1] );
		}
		if ( Rpc.Caller == Connection.Local )
		{
			HearFit( picked, id, target, ids.ToArray(), holds.ToArray(), becomes.ToArray() );
			return;
		}
		using ( Rpc.FilterInclude( Rpc.Caller ) )
		{
			TellFit( picked, id, target, ids.ToArray(), holds.ToArray(), becomes.ToArray() );
		}
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void TellFit( Component from, string id, Component to, string[] ids, string[] holds, string[] becomes )
	{
		if ( !Networking.IsHost ) HearFit( from, id, to, ids, holds, becomes );
	}

	// An answer for a pick that has since changed is dropped.
	void HearFit( Component from, string id, Component to, string[] ids, string[] holds, string[] becomes )
	{
		if ( !from.IsValid() || !to.IsValid() || from.GameObject.Id != fitFrom || to.GameObject.Id != fitPart || id != fitPort ||
			ids is null || holds?.Length != ids.Length || becomes?.Length != ids.Length ) return;
		var changed = false;
		foreach ( var row in fits )
		{
			var at = Array.IndexOf( ids, row.Input );
			if ( at < 0 || row.Now == holds[at] && row.Becomes == becomes[at] ) continue;
			row.Now = holds[at];
			row.Becomes = becomes[at];
			changed = true;
		}
		if ( changed ) FitRevision++;
	}

	public CircuitComponent SheetPart => FollowAim ? Shown : Pinned;

	// Reload opens the settings of the part under the crosshair, also while another one's panel is open.
	CircuitComponent SettingsPart => FollowAim && !Auto && !overCards && Looked.IsValid() && !OnOpened ? Looked : SheetPart;

	public static string PinHint( CircuitComponent hovered, CircuitComponent pinned )
	{
		if ( !hovered.IsValid() ) return null;
		return hovered == pinned ? "#circuit.hint.unpin" : "#circuit.hint.pin";
	}

	public void TogglePin() => pinned = Focused == Pinned ? null : Focused;
	public void Unpin() => pinned = null;

	/// <summary>
	/// The port under the crosshair, or null.
	/// </summary>
	public CircuitPort AimedPort => pickedMarker?.Port;

	/// <summary>
	/// The part a wire is being made from (whose port was clicked first), or null.
	/// </summary>
	public CircuitComponent PendingPart => pendingPart.IsValid() ? pendingPart : null;

	/// <summary>
	/// The port a wire is being made from, or null.
	/// </summary>
	public CircuitPort PendingPort => pendingPort;

	/// <summary>
	/// Whether a wire is being made (a port was clicked and waits for the other end).
	/// </summary>
	public bool Connecting => pendingPort is not null;

	/// <summary>Right-click needs one unambiguous end on the aimed side.</summary>
	public bool UnwireReady => DisconnectMarker?.Wired == true && !pickedMarker.Multiple;
	public bool MultipleWires => DisconnectMarker?.Multiple == true;

	CircuitPortMarker DisconnectMarker
	{
		get
		{
			if ( Connecting || !directPort || pickedMarker is null || !markerPart.IsValid() ) return null;
			RefreshMarkerEnds();
			return pickedMarker;
		}
	}

	/// <summary>
	/// The pane: the three steps of wiring with the current one marked, and the aimed part's
	/// ports with their kinds, wires and where those wires go.
	/// </summary>
	public void BuildSettingsSheet( Panel body )
	{
		body.AddChild( new CircuitWireToolSheet( this ) );
	}

	CircuitWireToolSheet inspector;
	CircuitComponent hintPart;
	string hintEntry;
	int hintRevision;
	bool hintAvailable;
	bool waitForRelease;

	bool HasDraft => Connecting || Editing || stockSource.IsValid() || Batch.Source is not null;

	internal bool CanInspect( CircuitComponent part )
	{
		if ( !Active || IsProxy || Matching || HasDraft || !Available( part ) ||
			!LabelAuthority( part, Connection.Local ) || !Player.IsValid() ||
			!Player.IsLocalPlayer || Player.Health < 1 || Player.IsDriving || Game.IsMainMenuVisible ||
			Player.EyeTransform.Position.Distance( part.WorldPosition ) > 1024f ) return false;
		var gun = Player.GetComponent<PlayerInventory>()?.ActiveWeapon as Toolgun;
		return gun.IsValid() && gun.Active && gun.GetCurrentMode() == this;
	}

	string ReloadCaption()
	{
		if ( HasDraft ) return CancelHint( true );
		var part = SettingsPart;
		if ( Configuring || inspector.IsValid() || !CanInspect( part ) ) return null;
		var revision = CircuitExtensions.Revision();
		if ( hintPart != part || hintEntry != part.CatalogId || hintRevision != revision )
		{
			hintPart = part;
			hintEntry = part.CatalogId;
			hintRevision = revision;
			hintAvailable = CircuitCatalogSheet.Configurable( part );
		}
		return hintAvailable ? actionCaptions.For( this, "#circuit.wire.configure" ) : null;
	}

	void ReloadWire()
	{
		if ( HasDraft ) { CancelWire(); return; }
		if ( Configuring || Matching || inspector.IsValid() || waitForRelease || InspectCursor.IsOpen ||
			Input.Down( "attack1" ) || Input.Down( "attack2" ) || !Input.Pressed( "reload" ) ) return;
		var part = SettingsPart;
		if ( !CanInspect( part ) ) return;
		inspector = CircuitWireToolSheet.Inspect( this, part );
		if ( inspector.IsValid() ) waitForRelease = true;
	}

	internal void InspectorClosed( CircuitWireToolSheet view )
	{
		if ( inspector == view ) inspector = null;
	}

	// Overrides, not RegisterAction: the engine keeps no delegate of ours, so a script reload breaks nothing.
	// Set where the actions would be registered, so nothing fires or shows before the tool has started.
	bool actions;

	public override string PrimaryAction => actions ? PrimaryHint() : null;
	public override string SecondaryAction => actions ? SecondaryHint() : null;
	public override string ReloadAction => actions ? ReloadCaption() : null;

	void RunActions()
	{
		if ( !actions ) return;
		if ( Input.Pressed( "attack1" ) ) OnPrimary();
		if ( Input.Pressed( "attack2" ) ) OnUnwire();
		if ( Input.Pressed( "reload" ) ) ReloadWire();
	}

	string PrimaryHint()
	{
		if ( !Editing && !Matching && StockHint() is string stock ) return actionCaptions.For( this, stock );
		if ( Editing ) return PickingEndpoint ? actionCaptions.For( this, PickHint( true ) ) : null;
		if ( OpensOnClick ) return actionCaptions.For( this, "#circuit.hint.wire_open" );
		if ( !Auto && !markerPart.IsValid() ) return null;
		if ( !Matching ) return actionCaptions.For( this, PickHint( Connecting ) );
		if ( !Batch.Source.IsValid() ) return actionCaptions.For( this, "#circuit.batch.source" );
		return actionCaptions.For( this, Batch.Target.IsValid() ? "#circuit.batch.review" : "#circuit.batch.target" );
	}

	string SecondaryHint()
	{
		if ( Matching ) return null;
		if ( MovingBend >= 0 ) return actionCaptions.For( this, "#circuit.route.move" );
		if ( Connecting ) return actionCaptions.For( this, "#circuit.hint.bend" );
		if ( CanForget() ) return actionCaptions.For( this, "#circuit.hint.forget_input" );
		return MultipleWires ? "#circuit.refuse.multiple" : UnwireHint( UnwireReady );
	}

	protected override void OnStart()
	{
		base.OnStart();

		actions = !IsProxy;
	}

	/// <summary>
	/// The primary hint: what to click next, in short words.
	/// </summary>
	public static string PickHint( bool connecting ) => connecting ? "#circuit.hint.wire_other" : "#circuit.hint.wire_pick";

	/// <summary>
	/// The right-click hint, shown while the aimed port has wires to take off.
	/// </summary>
	public static string UnwireHint( bool wiredAimed ) => wiredAimed ? "#circuit.hint.unwire_port" : null;

	/// <summary>
	/// The reload hint, shown while a wire is being made: reload cancels it.
	/// </summary>
	public static string CancelHint( bool connecting ) => connecting ? "#circuit.hint.wire_cancel" : null;

	/// <summary>
	/// Where the aimed port's wires go, one line: "A ← gate.add/Out" for an input, "Out →
	/// lamp/A" for an output, ends joined with commas. Labels include a short device ID.
	/// </summary>
	public static string Listing( string ends, string portId, bool input, List<CircuitWireEnd> scratch )
	{
		CircuitWireEnds.Parse( ends, input, scratch );
		if ( scratch.Count == 0 ) return null;

		var text = "";
		for ( var i = 0; i < scratch.Count; i++ )
		{
			var end = scratch[i];
			if ( !string.Equals( end.Port, portId, StringComparison.OrdinalIgnoreCase ) ) continue;
			var name = PartName( end.OtherId );
			var piece = input ? $"{end.Port} ← {name}/{end.OtherPort}" : $"{end.Port} → {name}/{end.OtherPort}";
			text = text.Length == 0 ? piece : text + ", " + piece;
		}

		return text.Length == 0 ? null : text;
	}

	/// <summary>
	/// Short ID distinguishes equal user names. The sheet exposes the full UUID.
	/// </summary>
	static string DeviceName( CircuitComponent part ) => $"{part.WireLabel} [{part.WireUUID.Substring( 0, 8 )}]";

	/// <summary>
	/// Use a device label when set. Keep the catalogue fallback for unnamed parts.
	/// </summary>
	public static string PartName( string objectId )
	{
		if ( !Guid.TryParse( objectId, out var id ) ) return "?";

		var go = CircuitWireRegistry.Find( id );
		if ( go is null || go.IsDestroyed ) return "?";

		var component = go.Components.Get<CircuitComponent>( FindMode.EverythingInSelf );
		if ( component.IsValid() && !string.IsNullOrEmpty( component.WireLabel ) ) return DeviceName( component );
		if ( component.IsValid() && !string.IsNullOrEmpty( component.CatalogId ) ) return component.CatalogId;

		return CircuitComponent.CleanLabel( CircuitNames.Of( go ) );
	}

	/// <summary>
	/// Tracks the part under the crosshair (its markers are laid out once, then only moved),
	/// picks the marker under the crosshair, paints the markers, draws the wire being made, and
	/// marks the crosshair red unless a primary click would do something sensible.
	/// </summary>
	public override void OnControl()
	{
		var player = Player;
		if ( !player.IsValid() )
		{
			if ( watcher.Watching is not null ) ReleaseWatch();
			Aim( default );
			ShowLook( null );
			readout.Hide();
			IsValidState = false;
			return;
		}

		// Keep modal clicks out of port picking, including the frame that closes the window.
		if ( inspector.IsValid() || waitForRelease )
		{
			readout.Hide();
			ShowLook( null );
			IsValidState = false;
			if ( inspector.IsValid() && Active && !IsProxy && player.IsLocalPlayer )
				CircuitRangeGuide.Draw( inspector.GuideTarget );
			if ( !inspector.IsValid() && !Input.Down( "attack1" ) && !Input.Down( "attack2" ) &&
				!Input.Down( "reload" ) && !Input.Down( "ToolMenu" ) ) waitForRelease = false;
			return;
		}

		// Use the public cursor and eye rays for floating markers. TraceSelect still
		// handles the toolgun's surface selection, including snapped points.
		var ray = !IsProxy && InspectCursor.IsOpen ? InspectCursor.Ray : player.EyeTransform.ForwardRay;
		var select = TraceSelect();
		AimStock( !IsProxy && select.IsValid() && !select.IsPlayer ? select.GameObject : null );
		if ( Connecting && !PendingLive() ) ClearPending();
		if ( Editing && !DraftLive() ) ClearPending();
		if ( pinned is not null && !Available( pinned ) ) Unpin();
		var moving = Connecting && MovingBend >= 0;
		if ( Connecting ) DropLost();
		var lostMove = moving && MovingBend < 0;
		var cycle = Active && !IsProxy && player.IsLocalPlayer && Input.Pressed( "ToolMenu" );
		if ( Active && !IsProxy && player.IsLocalPlayer ) PanelKeys( player, ray );
		if ( cycle ) OpenNext( player, ray );
		else if ( !IsProxy && !Auto ) AimOpened( player, ray, InspectCursor.IsOpen );
		else if ( !IsProxy && KeepPanel( player, ray ) ) { }
		else if ( select.IsValid() )
		{
			if ( select.IsPlayer ) AimVisibleBody( player, ray, InspectCursor.IsOpen );
			else
			{
				var part = select.GameObject.GetComponentInParent<CircuitComponent>();
				if ( !IsProxy ) part = Front( player, part, ray );
				// A selectable prop can be either the backing surface or a nearer blocker.
				if ( !IsProxy && !part.IsValid() && markerPart.IsValid() ) AimVisibleBody( player, ray, InspectCursor.IsOpen );
				else if ( overlapFront.IsValid() && part == overlapFront ) AimStack( player, ray, false );
				else if ( !KeepCards( player, part, ray ) ) Follow( player, part, ray );
			}
		}
		else if ( !IsProxy ) AimVisibleBody( player, ray, InspectCursor.IsOpen );
		else Aim( default );

		if ( IsProxy || Auto ) looked = markerPart;

		var held = Active && !IsProxy && player.IsLocalPlayer && Connection.Local is not null;
		ShowLook( held && OpensOnClick ? Looked : null );
		if ( held )
		{
			CircuitWireRegistry.State().ToolUntil = Time.NowDouble + 0.08;
			// Ranges keep off the port cards, which show on the same terms as below.
			var view = Scene.Camera;
			var cover = !inspector.IsValid() && markerPart.IsValid() && !CircuitCardWindow.Covered() && view.IsValid() && layout.Rows > 0
				? new CircuitDebugCover( view.WorldPosition, view.WorldRotation, layout.Centre, layout.View,
					layout.Columns * CircuitPortCardLayout.CellWidth * layout.Unit, layout.Rows * CircuitPortCardLayout.CellHeight * layout.Unit ) : null;
			CircuitWireDrawer.DrawHeld( Scene, cover );
			CircuitRangeGuide.Draw( Shown, cover );
			if ( Pinned != Shown ) CircuitRangeGuide.Draw( Pinned, cover );
			if ( Pinned.IsValid() ) DebugOverlay.Sphere( new Sphere( Pinned.WorldPosition, 6 ), CircuitLook.Accent );
			if ( Connecting )
			{
				var start = CircuitWireDrawer.Center( Editing ? EditTo.GameObject : pendingPart.GameObject );
				var end = Editing ? CircuitWireDrawer.Center( EditFrom.GameObject ) : pickedMarker is not null && markerPart.IsValid()
					? CircuitWireDrawer.Center( markerPart.GameObject )
					: select.IsValid() ? select.WorldPosition() : ray.Project( 128 );
				for ( int i = 0; i < bends.Count; i++ )
				{
					var next = RoutePoint( i );
					CircuitWireLine.Draw( Scene, start, next, DraftTone() );
					start = next;
				}
				CircuitWireLine.Draw( Scene, start, end, DraftTone() );
			}
		}

		var cancel = markerPart == pendingPart && pickedMarker is not null && pickedMarker.Port == pendingPort;
		IsValidState = OpensOnClick || (Editing ? PickingEndpoint && WouldConnect( AimedPort ) : (Matching ? markerPart.IsValid() : pickedMarker is not null && (pendingPort is null || cancel || WouldConnect( pickedMarker.Port ))));

		if ( held && watcher.Due( SheetPart ?? Shown, Time.NowDouble ) ) Watch( watcher.Watching );
		if ( held ) RefreshFit( SheetPart ?? Shown, Time.NowDouble );

		// Prune before drawing, but don't interpret this move click as a new bend.
		if ( lostMove && !cycle )
		{
			lostMoveDuringDispatch = true;
			try
			{
				base.OnControl();
				RunActions();
			}
			finally { lostMoveDuringDispatch = false; }
		}
		else if ( !cycle )
		{
			base.OnControl();
			RunActions();
		}
		// A disabled tool may be queried by a preview or test. Only an active tool owns cards.
		if ( held && !inspector.IsValid() && markerPart.IsValid() && !CircuitCardWindow.Covered() )
		{
			PaintMarkers();
			readout.Draw( markers, PortNames, pickedMarker?.Port, layout );
		}
		else readout.Hide();
	}

	// Some spawned bodies have a collider but no native selection point. Only the
	// first physical hit counts. Never filter for Circuit objects through blockers.
	public void AimVisibleBody( Player player, Ray ray, bool cursor = false, bool click = false )
	{
		clicked = click || Clicks;
		var eye = player.EyeTransform.Position;
		var trace = CircuitAim.Run( Scene.Trace.Ray( ray.Position, ray.Project( 1024f ) )
			.IgnoreGameObjectHierarchy( player.GameObject ) );
		var body = trace.Hit ? trace.GameObject : null;
		// Another player is never a device, but may walk through the aim.
		if ( body.IsValid() && (body.Root.Tags.Has( "player" ) || body.GetComponentInParent<Player>().IsValid()) ) body = null;

		var solid = body.IsValid() ? PartOf( trace ) : null;
		var hit = Front( player, solid, ray );
		if ( overlapFront.IsValid() && hit == overlapFront ) AimStack( player, ray, false );
		else if ( KeepCards( player, hit, ray ) ) return;
		// The cursor crosses empty world on its way to the sheet: keep what the sheet shows.
		else if ( cursor && !hit.IsValid() && Available( markerPart ) && layout.Reach( ray ) <= 0f && InSight( player ) )
		{
			AimAtPorts( null, ray, true );
			return;
		}
		else Follow( player, hit, ray );
		// Follow has checked the range and the sight line of a panel it kept.
		if ( !markerPart.IsValid() || hit != markerPart ) return;

		var point = trace.EndPosition;
		if ( eye.Distance( point ) > 1024f )
		{
			Aim( default );
			return;
		}

		// An inspect cursor can originate away from the eyes. Require a clear
		// sight line from the player.
		if ( ray.Position == eye ) return;
		var sight = CircuitAim.Run( Scene.Trace.Ray( eye, point ).IgnoreGameObjectHierarchy( player.GameObject ) );
		if ( sight.Hit && PartOf( sight ) != solid )
			Aim( default );
	}

	/// <summary>
	/// Keep the part while the crosshair moves off its body to a floating port, or slips for a moment.
	/// The cards stay where <see cref="CircuitPanelAnchor"/> put them.
	/// The caller resolves foreground cards before passing a direct hit.
	/// </summary>
	public void AimAtPorts( CircuitComponent hit, Ray ray, bool keep = false )
	{
		overCards = false;
		if ( hit.IsValid() || !markerPart.IsValid() ) SetAimed( hit );
		if ( !markerPart.IsValid() )
		{
			pickedMarker = null;
			directPort = false;
			return;
		}
		var view = Game.ActiveScene?.Camera;
		var renderer = markerPart.GameObject.GetComponent<ModelRenderer>();
		// Only the held tool shares the screen with its own title, readout and menu.
		var area = Active && !IsProxy && Player is { IsLocalPlayer: true } ? window.Read( view, markerPart ) : null;
		var now = RealTime.NowDouble;
		panelView.HasModel = view.IsValid() && renderer.IsValid() && renderer.Model is not null && !renderer.Model.IsError;
		if ( panelView.HasModel )
		{
			panelView.Bounds = renderer.Model.Bounds;
			panelView.Model = renderer.WorldTransform;
		}
		panelView.Centre = CircuitWireDrawer.Center( markerPart.GameObject );
		panelView.Height = HalfExtent( markerPart );
		panelView.Eye = panelView.HasModel || area is not null ? view.WorldPosition : ray.Position;
		panelView.Camera = view.IsValid() ? view.WorldRotation : Rotation.LookAt( ray.Forward );
		panelView.Aim = ray;
		panelView.Area = area;
		panelView.OnBody = hit.IsValid();
		panelView.Covered = covered;
		panelView.Now = now;
		covered = false;
		panelView.Avoid.Clear();
		if ( anchor.Asking && area is not null ) Neighbours( view, panelView.Avoid );
		anchor.Update( panelView, markers, layout );
		if ( hit.IsValid() || layout.Reach( ray ) > 0f ) grip.Touch( ray, hit.IsValid(), now );
		else if ( !keep && !grip.Holds( anchor.Near( panelView, markers, layout ), anchor.Behind( panelView, layout ), now ) ) SetAimed( null );

		pickedMarker = layout.Pick( markers, ray );
		overCards = markerPart.IsValid() && layout.CardDepth( ray ) > 0f;
		directPort = pickedMarker is not null;
		if ( !directPort && !overCards && hit.IsValid() ) pickedMarker = BodyPort();
	}

	// A deliberate marker hit always wins. A body click starts at a single output
	// (or a lone input on an input-only device). Never guess between destinations.
	CircuitPortMarker BodyPort()
	{
		if ( !Editing && pendingPort is not null && markerPart == pendingPart )
		{
			for ( var i = 0; i < markers.Count; i++ )
				if ( markers[i].Port == pendingPort ) return markers[i];
			return null;
		}
		CircuitPortMarker choice = null;
		for ( var i = 0; i < markers.Count; i++ )
		{
			var marker = markers[i];
			if ( pendingPort is not null )
			{
				if ( !WouldConnect( marker.Port ) ) continue;
			}
			else if ( marker.Port.IsInput && markers.Count > 1 ) continue;
			if ( choice is not null ) return null;
			choice = marker;
		}
		return choice;
	}

	/// <summary>
	/// Aims the tool at <paramref name="point"/> without a trace — what <see cref="OnControl"/>
	/// does each frame, for tests and the settings pane.
	/// </summary>
	public void Aim( SelectionPoint point )
	{
		overCards = false;
		overlapFront = null;
		directPort = false;
		SetAimed( point.IsValid() ? point.GameObject.GetComponentInParent<CircuitComponent>() : null );
		opened = looked = markerPart;
		pickedMarker = null;
	}

	// A sheet click and a world click share the same draft and the same commit RPC.
	// PressPort retains its narrower return value (true only for a completed wire).
	public bool SelectPort( CircuitComponent part, CircuitPort port )
	{
		if ( Matching || port is null || !Available( part ) ) return false;
		if ( Editing ) return SetEndpoint( part, port );
		if ( (port.IsInput ? part.Ports.FindInput( port.Id ) : part.Ports.FindOutput( port.Id )) != port ) return false;
		if ( Connecting && !PendingLive() ) { ClearPending(); return false; }
		stockSource = null;
		var first = !Connecting;
		var cancel = part == pendingPart && port == pendingPort;
		return PressPort( part, port ) || first || cancel;
	}

	bool PendingLive() => Available( pendingPart ) && pendingPort is not null &&
		(pendingPort.IsInput ? pendingPart.Ports.FindInput( pendingPort.Id ) : pendingPart.Ports.FindOutput( pendingPort.Id )) == pendingPort;

	/// <summary>
	/// A primary click on a port: starts a wire from it, completes the wire into it (output first
	/// or input first, both work), or cancels when it is the port the wire started on. A second
	/// port that wouldn't make a valid connection is refused here, before anything is sent.
	/// Returns whether a wire was made.
	/// </summary>
	public bool PressPort( CircuitComponent part, CircuitPort port )
	{
		if ( Editing ) { SetEndpoint( part, port ); return false; }
		if ( !part.IsValid() || port is null ) return false;

		if ( pendingPort is null )
		{
			pendingPart = part;
			pendingPort = port;
			return false;
		}

		if ( part == pendingPart && port == pendingPort )
		{
			ClearPending();
			return false;
		}

		CircuitComponent source, target;
		string outputId, inputId;
		if ( pendingPort.IsInput && !port.IsInput )
		{
			source = part;
			outputId = port.Id;
			target = pendingPart;
			inputId = pendingPort.Id;
		}
		else if ( !pendingPort.IsInput && port.IsInput )
		{
			source = pendingPart;
			outputId = pendingPort.Id;
			target = part;
			inputId = port.Id;
		}
		else
		{
			// The same direction twice: the crosshair was already red over it.
			return false;
		}

		var output = source.Ports.FindOutput( outputId );
		var input = target.Ports.FindInput( inputId );
		if ( output is null || input is null ) return false;

		if ( !CircuitPort.Compatible( output, input ) )
		{
			CircuitNotice.Show( CircuitTypes.Refusal( output.Type, input.Type ) ?? "circuit.refuse.type_mismatch" );
			return false;
		}

		if ( !AcceptsMode( target, input, Combine ) )
		{
			// Keep both the first port and any bends while the player corrects the mode.
			CircuitNotice.Show( "circuit.refuse.combine" );
			return false;
		}
		if ( Combine != CircuitCombine.Single )
		{
			CircuitWireEnds.Parse( target.WireEnds, true, listingScratch );
			foreach ( var end in listingScratch )
			{
				if ( end.Port != inputId || end.OtherPort != outputId ||
					!Guid.TryParse( end.OtherId, out var id ) || id != source.GameObject.Id ) continue;
				CircuitNotice.Show( "circuit.refuse.duplicate_wire" );
				return false;
			}
		}

		undoGroup++;
		DropLost();
		if ( VisibleCable || bends.Count != 0 )
		{
			if ( pendingPort.IsInput ) { anchors.Reverse(); bends.Reverse(); }
			LinkPath( source, outputId, target, inputId, undoGroup, WirePaint, VisibleCable, CableWidth, anchors.ToArray(), bends.ToArray(), Combine );
		}
		else if ( WirePaint == 0 && Combine == CircuitCombine.Single ) Link( source, outputId, target, inputId, undoGroup );
		else LinkPainted( source, outputId, target, inputId, undoGroup, WirePaint, Combine );
		ClearPending();
		return true;
	}

	/// <summary>
	/// Drops a wire being made. Nothing was sent, so nothing needs undoing.
	/// </summary>
	public void CancelWire() { Locked = false; stockSource = null; Batch.Clear(); ClearPending(); }

	// The pending wire and its markers go together.
	void ClearPending()
	{
		if ( Editing )
		{
			VisibleCable = priorVisible;
			CableWidth = priorWidth;
		}
		pendingPart = null;
		pendingPort = null;
		editShape = null;
		editEnds = null;
		editSource = null;
		originalOutput = null;
		targetSnapshot = null;
		EditFrom = null;
		EditTo = null;
		EditOutput = null;
		EditInput = null;
		PickingEndpoint = false;
		PickingSource = false;
		originalPaint = 0;
		editPaint = 0;
		MovingBend = -1;
		anchors.Clear();
		bends.Clear();
	}

	/// <summary>
	/// Whether <paramref name="port"/> would take the other end of the wire being made: the
	/// opposite direction and a kind the wire's output can feed.
	/// </summary>
	public bool WouldConnect( CircuitPort port ) => WouldConnect( markerPart, port );

	// A pinned settings row can belong to a different device than the aimed marker.
	public bool WouldConnect( CircuitComponent part, CircuitPort port )
	{
		if ( pendingPort is null || port is null ) return false;
		if ( Editing ) return AcceptsEndpoint( part, port );
		if ( port.IsInput == pendingPort.IsInput ) return false;

		var output = pendingPort.IsInput ? port : pendingPort;
		var input = pendingPort.IsInput ? pendingPort : port;
		return CircuitPort.Compatible( output, input ) && AcceptsMode( pendingPort.IsInput ? pendingPart : part, input, Combine );
	}

	public static bool AcceptsMode( CircuitComponent target, CircuitPort input, int mode )
	{
		if ( !CircuitCombine.Valid( mode, input ) ) return false;
		if ( !target.IsValid() || string.IsNullOrEmpty( target.WireModes ) ) return true;
		var current = target.InputMode( input.Id );
		return current == CircuitCombine.Single || current == mode;
	}

	void SetAimed( CircuitComponent component )
	{
		var part = component.IsValid() ? component : null;
		// A closed panel stays closed until the aim leaves that device.
		if ( part != dismissed ) dismissed = null;
		else part = null;
		var slots = part is CircuitMultiGate gate ? gate.Slots : 0;
		if ( part == markerPart && lastSlots == slots ) return;
		lastSlots = slots;
		var same = part == markerPart;
		if ( !same )
		{
			overlapFront = null;
			sightLost = 0;
			opened = null;
			// A wire on its way to another device takes the lock off, or the panel would stick there afterwards.
			if ( Connecting ) Locked = false;
		}
		markerPart = part;
		lastEnds = null;
		CircuitPortPick.BuildCards( part, markers );
		if ( same ) { anchor.Reshape( markers ); return; }
		anchor.Reset();
		grip.Reset( RealTime.NowDouble );
	}

	void RefreshMarkerEnds()
	{
		var ends = markerPart.WireEnds ?? "";
		if ( ends == lastEnds ) return;
		for ( int side = 0; side < 2; side++ )
		{
			var inputs = side == 0;
			CircuitWireEnds.Parse( ends, inputs, listingScratch );
			foreach ( var marker in markers )
				if ( marker.Port.IsInput == inputs ) marker.ReadEnds( listingScratch );
		}
		lastEnds = ends;
	}

	// A wired port shows its wire's colour, an unwired one its kind's. Worked out when the wires change,
	// and twice a second for a repaint, which an output only learns from the other part.
	readonly Dictionary<CircuitPort, Color> portColours = new();
	readonly Dictionary<CircuitPort, Color[]> portInks = new();
	readonly List<Color> wireColours = new();
	string colouredEnds;
	string colouredPaints;
	CircuitComponent colouredPart;
	double nextColours;

	Color PortColour( CircuitPort port )
	{
		var now = Time.NowDouble;
		if ( colouredPart != markerPart || colouredEnds != markerPart.WireEnds || colouredPaints != markerPart.WirePaints || now >= nextColours || nextColours - now > 0.5 )
		{
			colouredPart = markerPart;
			colouredEnds = markerPart.WireEnds;
			colouredPaints = markerPart.WirePaints;
			nextColours = now + 0.5;
			portColours.Clear();
			portInks.Clear();
		}
		if ( portColours.TryGetValue( port, out var colour ) ) return colour;
		CircuitWireColour.Wires( markerPart, port, wireColours );
		colour = wireColours.Count > 0 ? wireColours[0] : CircuitWireColour.Kind( port.Type );
		if ( wireColours.Count > 1 ) portInks[port] = wireColours.ToArray();
		portColours[port] = colour;
		return colour;
	}

	// The tone the wire being made or moved will have. Not known while only an input is picked.
	int DraftTone()
	{
		if ( Editing ) return CircuitWireColour.Tone( PreviewPaint, EditFrom, EditOutput );
		return CircuitWireColour.Tone( PreviewPaint, pendingPart, pendingPort is { IsInput: false } ? pendingPort.Id : null );
	}

	public static readonly Color ConvertedColour = "#ffd166";

	void PaintMarkers()
	{
		if ( !markerPart.IsValid() ) return;
		RefreshMarkerEnds();
		for ( var i = 0; i < markers.Count; i++ )
		{
			var marker = markers[i];
			marker.Inks = null;

			if ( pendingPort is null )
			{
				marker.Colour = PortColour( marker.Port );
				marker.Inks = portInks.GetValueOrDefault( marker.Port );
			}
			else if ( !Editing && markerPart == pendingPart && marker.Port == pendingPort )
			{
				// The colour the new wire will get.
				marker.Colour = CircuitWireColour.Colour( DraftTone() );
			}
			else
			{
				// Exact matches glow; ones the wire would convert stand out in a second colour.
				marker.Colour = !WouldConnect( marker.Port ) ? CircuitPortMarkers.Dimmed
					: !Editing && marker.Port.IsInput && CircuitWireFit.Kind( pendingPort, marker.Port ) == CircuitWireFitKind.Converted ? ConvertedColour : CircuitPortMarkers.Glow;
			}
		}
	}

	// Marker rows sit above the rendered part, including non-box models.
	static float HalfExtent( CircuitComponent part )
	{
		var renderer = part.GameObject.Components.Get<ModelRenderer>();
		var height = renderer?.Model?.Bounds.Size.z ?? 50f;
		var extent = height * MathF.Abs( part.GameObject.WorldTransform.Scale.z ) * 0.5f;
		return float.IsFinite( extent ) && extent > 0 ? extent : 5f;
	}

	// A Sandbox button picked as the source, and which input of an aimed Sandbox part a press takes.
	Component stockSource;
	Component stockAimed;
	int stockInput;

	/// <summary>The Sandbox input a press would wire to, or null when the aim is no Sandbox part.</summary>
	public string StockInput => stockAimed.IsValid() ? CircuitSandboxWire.Inputs( stockAimed ).ElementAtOrDefault( stockInput ) : null;

	/// <summary>A press on a Sandbox part or from one. False when the press isn't about one.</summary>
	bool StockPrimary()
	{
		if ( stockSource.IsValid() && pickedMarker is not null && markerPart.IsValid() && pickedMarker.Port.IsInput )
		{
			LinkFromButton( stockSource, markerPart, pickedMarker.Port.Id );
			stockSource = null;
			return true;
		}
		if ( overCards || !stockAimed.IsValid() ) return false;
		if ( stockAimed is ButtonEntity )
		{
			if ( pendingPort is null ) stockSource = stockAimed;
			else if ( !Editing && pendingPort.IsInput && pendingPart.IsValid() )
			{
				LinkFromButton( stockAimed, pendingPart, pendingPort.Id );
				ClearPending();
			}
			return true;
		}
		if ( pendingPort is null || pendingPort.IsInput || !pendingPart.IsValid() ) return false;
		LinkToStock( pendingPart, pendingPort.Id, stockAimed, StockInput );
		ClearPending();
		return true;
	}

	bool StockCycle()
	{
		if ( !stockAimed.IsValid() || pendingPort is null || CircuitSandboxWire.Inputs( stockAimed ).Length == 0 ) return false;
		stockInput = (stockInput + 1) % CircuitSandboxWire.Inputs( stockAimed ).Length;
		return true;
	}

	GameObject stockLooked;

	// Looked up only when the aim moves to another object.
	void AimStock( GameObject go )
	{
		if ( go == stockLooked ) return;
		stockLooked = go;
		var stock = CircuitSandboxWire.Find( go );
		if ( stock == stockAimed ) return;
		stockAimed = stock;
		stockInput = 0;
	}

	string StockHint()
	{
		if ( overCards || !stockAimed.IsValid() ) return null;
		if ( stockAimed is ButtonEntity ) return pendingPort is null ? "#circuit.hint.wire_pick" : pendingPort.IsInput ? "#circuit.hint.wire_other" : null;
		if ( pendingPort is null || pendingPort.IsInput ) return null;
		return $"#circuit.hint.stock.{StockInput.ToLowerInvariant()}";
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	public void LinkToStock( Component source, string output, Component target, string input )
	{
		if ( source is not CircuitComponent part || !StockAccess( part, target ) || !FireToolAction( ToolInput.Primary ) ) return;
		var reason = CircuitSandboxWire.Connect( part, output, target, input, out var link );
		FinishStock( reason, link );
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	public void LinkFromButton( Component source, Component target, string input )
	{
		if ( source is not ButtonEntity button || target is not CircuitComponent part || !StockAccess( part, button ) ||
			!FireToolAction( ToolInput.Primary ) ) return;
		var reason = CircuitSandboxWire.ConnectButton( button, part, input, out var link );
		FinishStock( reason, link );
	}

	bool StockAccess( CircuitComponent part, Component stock )
	{
		if ( Rpc.Caller is null || !part.IsValid() || !stock.IsValid() || !BatchAccess( part ) || !CanTarget( stock.GameObject ) ) return false;
		if ( OwnableExtensions.HasAccess( stock.GameObject, Rpc.Caller ) && CircuitHost.Hooks().CanBuild( Rpc.Caller, part.GameObject ) == true &&
			CircuitHost.Hooks().CanBuild( Rpc.Caller, stock.GameObject ) == true ) return true;
		CircuitRefuse.Send( Rpc.Caller, "circuit.refuse.not_yours" );
		return false;
	}

	void FinishStock( string reason, GameObject link )
	{
		if ( reason is not null )
		{
			CircuitRefuse.Send( Rpc.Caller, reason );
			return;
		}
		AddUndoObject( link, "#tool.undo.link", ++undoGroup );
		FirePostToolAction( ToolInput.Primary );
	}

	/// <summary>A left click on what is aimed at. Public for tests; <see cref="OnControl"/> calls it.</summary>
	public void OnPrimary()
	{
		if ( !Editing && !Matching && StockPrimary() ) return;
		if ( Editing ) { SelectPort( Aimed, AimedPort ); return; }
		if ( Matching )
		{
			if ( !markerPart.IsValid() ) return;
			if ( !Batch.Source.IsValid() ) { Batch.Clear(); Batch.Source = markerPart; }
			else Batch.AddTarget( markerPart );
			return;
		}
		if ( OpensOnClick ) { Open( Looked, aimRay ); return; }
		if ( pickedMarker is null || !markerPart.IsValid() ) return;
		var finishing = Connecting && pendingPort.IsInput != pickedMarker.Port.IsInput;
		if ( !SelectPort( markerPart, pickedMarker.Port ) ) return;
		if ( !finishing || Connecting ) return;
		var point = TraceSelect();
		if ( point.IsValid() && !point.IsPlayer && point.GameObject.GetComponentInParent<CircuitComponent>() == markerPart )
			ShootEffects( point );
	}

	bool CanForget() => !Connecting && directPort && pickedMarker is not null && markerPart.IsValid()
		&& markerPart is CircuitMultiGate gate && gate.CanForget( pickedMarker.Port.Id );

	[Rpc.Host( NetFlags.OwnerOnly )]
	public void ForgetInput( Component target, string input )
	{
		if ( target is not CircuitMultiGate gate || !gate.IsValid() || !CanTarget( gate.GameObject ) ||
			!FireToolAction( ToolInput.Secondary ) ) return;
		if ( CircuitHost.Hooks().CanBuild( Rpc.Caller, gate.GameObject ) != true )
		{
			CircuitRefuse.Send( Rpc.Caller, "circuit.refuse.not_yours" );
			return;
		}
		if ( gate.Forget( input ) ) FirePostToolAction( ToolInput.Secondary );
	}

	void OnUnwire()
	{
		if ( Matching || lostMoveDuringDispatch ) return;
		if ( StockCycle() ) return;
		if ( Connecting ) { if ( !overCards ) AddBend(); return; }
		if ( !directPort || pickedMarker is null || !markerPart.IsValid() ) return;

		var port = pickedMarker.Port;
		if ( CanForget() ) { ForgetInput( markerPart, port.Id ); return; }
		CircuitWireEnds.Parse( markerPart.WireEnds, port.IsInput, listingScratch );
		CircuitWireEnd selected = null;
		foreach ( var row in listingScratch )
		{
			if ( row.Port != port.Id ) continue;
			if ( selected is not null )
			{
				CircuitNotice.Show( "circuit.refuse.multiple" );
				return;
			}
			selected = row;
		}
		if ( selected is null ) return;
		if ( !Guid.TryParse( selected.OtherId, out var id ) ||
			!CircuitWireRegistry.State().Single.TryGetValue( id, out var other ) || !Available( other ) )
		{
			CircuitNotice.Show( "circuit.refuse.stale_preview" );
			return;
		}
		if ( port.IsInput ) Disconnect( markerPart, port.Id, CircuitCableView.Snapshot( markerPart ), other, selected.OtherPort );
		else Disconnect( other, selected.OtherPort, CircuitCableView.Snapshot( other ), markerPart, port.Id );
	}

	/// <summary>
	/// The part's live values, where the wires of the port under the crosshair go, and the name of a part that a click would open.
	/// </summary>
	public override ToolStatus? Status
	{
		get
		{
			var opens = OpensOnClick;
			var shown = opens ? Looked : SheetPart ?? Shown;
			if ( !shown.IsValid() && pendingPort is null ) return null;

			var listing = shown.IsValid() && shown == markerPart && pickedMarker is not null
				? Listing( markerPart.WireEnds ?? "", pickedMarker.Port.Id, pickedMarker.Port.IsInput, listingScratch )
				: null;
			if ( shown.IsValid() && !string.IsNullOrEmpty( shown.WireLabel ) )
				return new ToolStatus( DeviceName( shown ), listing, Brief( shown.Readout ) );
			if ( opens )
			{
				var entry = CircuitCatalog.Find( shown.CatalogId );
				return new ToolStatus( entry is null ? CircuitNames.Clean( shown.GameObject.Name ) : actionCaptions.For( this, entry.Title ), null, Brief( shown.Readout ) );
			}
			return new ToolStatus( listing, null, shown.IsValid() ? Brief( shown.Readout ) : null );
		}
	}

	// Two lines of the header's readout, and how many readings of a longer one are shown.
	public const int BriefLength = 140;
	public const int BriefReadings = 6;

	/// <summary>
	/// A readout for the header: one space around its commas and arrow, and only the first
	/// readings when all of them would take more than two lines. The cards and the sheet list every port.
	/// </summary>
	public static string Brief( string readout )
	{
		if ( string.IsNullOrEmpty( readout ) ) return readout;
		var text = "";
		var word = "";
		var cut = 0;
		var count = 0;
		var depth = 0;
		var quoted = false;
		foreach ( var letter in readout )
		{
			if ( letter == '"' ) quoted = !quoted;
			else if ( !quoted && letter == '[' ) depth++;
			else if ( !quoted && letter == ']' ) depth--;
			if ( quoted || depth > 0 || letter != ',' && letter != '→' )
			{
				word += letter == '\n' || letter == '\r' ? ' ' : letter;
				continue;
			}
			text += word.Trim();
			word = "";
			count++;
			if ( count <= BriefReadings && text.Length <= BriefLength - 3 ) cut = text.Length;
			text += letter == ',' ? ", " : text.Length == 0 ? "→ " : " → ";
		}
		text += word.Trim();
		if ( text.Length <= BriefLength ) return text;
		return text.Substring( 0, cut > 0 ? cut : BriefLength - 1 ) + (cut > 0 ? ", …" : "…");
	}

	/// <summary>
	/// Wires <c>source.output</c> into <c>target.input</c> on the host. A wire is data: the host
	/// records it on this click group's undo token and makes one only when the group had none, so
	/// one click's wires undo together and no object per wire is spawned.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Link( Component source, string output, Component target, string input, int group )
	{
		CommitLink( source, output, target, input, group, 0 );
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	public void LinkPainted( Component source, string output, Component target, string input, int group, int paint, int combine = 0 )
	{
		CommitLink( source, output, target, input, group, paint, null, combine );
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	public void LinkPath( Component source, string output, Component target, string input, int group, int paint, bool visible, float width, GameObject[] objects, Vector3[] offsets, int combine = 0 )
	{
		var route = CheckedRoute( objects, offsets, visible, width, paint );
		if ( route is null )
		{
			// Most often a bend on a prop that isn't yours. The client already dropped the draft.
			CircuitRefuse.Send( Rpc.Caller, "circuit.refuse.not_yours" );
			return;
		}
		CommitLink( source, output, target, input, group, paint, route, combine );
	}

	CircuitRoute CheckedRoute( GameObject[] objects, Vector3[] offsets, bool visible, float width, int paint )
	{
		if ( Rpc.Caller is null || objects is null || offsets is null || offsets.Length != objects.Length || offsets.Length > 16 ||
			!float.IsFinite( width ) || width < 0.05f || width > 0.8f || paint < 0 || paint > 9 ) return null;
		var route = new CircuitRoute { Paint = paint, Visible = visible, Width = width };
		for ( int i = 0; i < offsets.Length; i++ )
		{
			var anchor = objects[i];
			if ( !CircuitPlacement.IsFinite( offsets[i] ) || offsets[i].Length > 65536 ) return null;
			if ( anchor is not null && (!Editable( anchor ) || !CircuitPlacement.IsFinite( anchor.WorldTransform.PointToWorld( offsets[i] ) )) ) return null;
			route.Points.Add( new CircuitBend { Anchor = anchor, Fixed = anchor is null, Offset = offsets[i] } );
		}
		return route;
	}

	void CommitLink( Component source, string output, Component target, string input, int group, int paint, CircuitRoute route = null, int combine = 0 )
	{
		if ( !FireToolAction( ToolInput.Primary ) ) return;

		var caller = Rpc.Caller;
		if ( source is not CircuitComponent from || target is not CircuitComponent to || !from.IsValid() || !to.IsValid() )
		{
			CircuitRefuse.Send( caller, "circuit.refuse.no_target" );
			return;
		}

		if ( !CanTarget( from.GameObject ) || !CanTarget( to.GameObject ) )
		{
			CircuitRefuse.Send( caller, "circuit.refuse.not_yours" );
			return;
		}

		var link = CircuitHost.Hooks().Link;
		var result = CircuitHost.Hooks().Host is null ? CircuitHostResult.Refuse( "circuit.refuse.unavailable" ) : link( new CircuitLinkRequest { Caller = caller, Source = from, Output = output, Target = to, Input = input, Group = group, WirePaint = paint, Path = route, Combine = combine } );
		if ( !result.Ok )
		{
			CircuitFixedNotice.Send( caller, result.Reason );
			return;
		}

		// One undo entry per click, holding the click's wires through its hidden token. A group
		// that still had a live token records onto it (no entry), so it can't undo twice.
		if ( result.New && result.Object.IsValid() ) AddUndoObject( result.Object, "#circuit.undo.wire", group );

		FirePostToolAction( ToolInput.Primary );
	}

	/// <summary>
	/// Disconnect only the selected pair, even if other wires share either end.
	/// </summary>
	public void Disconnect( CircuitComponent target, string input, string snapshot, CircuitComponent source, string output )
	{
		if ( Matching || Connecting || !Available( target ) || !Available( source ) ) return;
		DisconnectExact( target, input, snapshot, source, output );
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	public void DisconnectExact( Component target, string input, string snapshot, Component source, string output )
	{
		var caller = Rpc.Caller;
		if ( caller is null || !FireToolAction( ToolInput.Secondary ) ) return;
		if ( target is not CircuitComponent to || source is not CircuitComponent from || !Available( to ) || !Available( from ) ||
			string.IsNullOrEmpty( input ) || string.IsNullOrEmpty( output ) || CircuitCableView.Snapshot( to ) != snapshot )
		{
			CircuitFixedNotice.Send( caller, "circuit.refuse.stale_preview" );
			return;
		}
		if ( !Editable( to.GameObject ) || !Editable( from.GameObject ) )
		{
			CircuitRefuse.Send( caller, "circuit.refuse.not_yours" );
			return;
		}
		var unlink = CircuitHost.Hooks().UnlinkExact;
		var reason = CircuitHost.Hooks().Host is null ? "circuit.refuse.unavailable" : unlink( new CircuitRewireRequest
		{
			Caller = caller, OriginalTarget = to, OriginalInput = input, Snapshot = snapshot,
			OriginalSource = from, OriginalOutput = output
		} );
		if ( reason is not null ) { CircuitFixedNotice.Send( caller, reason ); return; }
		FirePostToolAction( ToolInput.Secondary );
	}

	/// <summary>
	/// Removes a wire by input only when the host can resolve a unique connection.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Unlink( Component target, string input )
	{
		if ( !FireToolAction( ToolInput.Secondary ) ) return;

		var caller = Rpc.Caller;
		if ( target is not CircuitComponent to || !to.IsValid() )
		{
			CircuitRefuse.Send( caller, "circuit.refuse.no_target" );
			return;
		}

		if ( !CanTarget( to.GameObject ) )
		{
			CircuitRefuse.Send( caller, "circuit.refuse.not_yours" );
			return;
		}

		var unlink = CircuitHost.Hooks().Unlink;
		var reason = CircuitHost.Hooks().Host is null ? "circuit.refuse.unavailable" : unlink( caller, to, input );
		if ( reason is not null )
		{
			CircuitFixedNotice.Send( caller, reason );
			return;
		}

		FirePostToolAction( ToolInput.Secondary );
	}

	/// <summary>
	/// Requests removal by output. Interactive clicks use the exact endpoint pair.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Unwire( Component source, string output )
	{
		if ( !FireToolAction( ToolInput.Secondary ) ) return;

		var caller = Rpc.Caller;
		if ( source is not CircuitComponent from || !from.IsValid() )
		{
			CircuitRefuse.Send( caller, "circuit.refuse.no_target" );
			return;
		}

		if ( !CanTarget( from.GameObject ) )
		{
			CircuitRefuse.Send( caller, "circuit.refuse.not_yours" );
			return;
		}

		var unwire = CircuitHost.Hooks().Unwire;
		var reason = CircuitHost.Hooks().Host is null ? "circuit.refuse.unavailable" : unwire( caller, from, output );
		if ( reason is not null )
		{
			CircuitFixedNotice.Send( caller, reason );
			return;
		}

		FirePostToolAction( ToolInput.Secondary );
	}

	/// <summary>
	/// Tells the host this player's tool now watches <paramref name="target"/> (null: nothing), so
	/// it sends this player that component's readout. Rate limited on the host.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Watch( Component target )
	{
		CircuitHost.Hooks().Watch( Rpc.Caller, target as CircuitComponent );
	}

	void ReleaseWatch()
	{
		if ( watcher.Watching is not null && !IsProxy ) Watch( null );
		watcher.Forget();
	}

	protected override void OnDisabled()
	{
		if ( inspector.IsValid() ) inspector.Dismiss();
		inspector = null;
		hintPart = null;
		waitForRelease = false;
		settingsNonce = Guid.Empty;
		settingsResult = null;
		actionCaptions.Release();
		ReleaseWatch();
		Unpin();
		Locked = false;
		stockSource = null;
		Batch.Clear();
		readout.Close();
		ClearPending();
		Aim( default );
		outlined = null;
		if ( outline.IsValid() ) outline.GameObject.Destroy();
		outline = null;

		base.OnDisabled();
	}
}

public class CircuitWireSettingsApi
{
	public virtual string Apply( CircuitEditRequest request ) => "circuit.refuse.unavailable";
}

public sealed class CircuitWireSettingsBridge
{
	public CircuitWireSettingsApi Host { get; set; }
	public string Apply( CircuitEditRequest request ) => Host is null ? "circuit.refuse.unavailable" : Host.Apply( request );
}

/// <summary>
/// The Wire tool's panel keys: keep the panel on this device, move to the next device and close
/// the panel. The player rebinds them from the tool's sheet; they are kept on their own machine,
/// like the guide key.
/// </summary>
public sealed class CircuitWireKeys
{
	public const string Keep = "keep";
	public const string Next = "next";
	public const string Close = "close";
	public static readonly string[] All = new[] { Keep, Next, Close };
	public const string File = "circuit/wire_keys.txt";
	// Script statics must be readonly, so the loaded keys and the change count live in one-item holders.
	static readonly List<string[]> loaded = new();
	static readonly int[] changes = new int[1];
	static readonly string[] fallbacks = new[] { "k", "l", "j" };

	/// <summary>Changes on a rebind and on the host game's keys, so open sheets redraw their key names.</summary>
	public static string Version() => $"{changes[0]}:{Current( Keep )}:{Current( Next )}:{Current( Close )}";

	// The player's own changed keys, empty where they have not changed one.
	static string[] Own()
	{
		if ( loaded.Count > 0 ) return loaded[0];
		var keys = new[] { "", "", "" };
		var saved = FileSystem.Data.FileExists( File ) ? FileSystem.Data.ReadAllText( File )?.Split( '\n' ) : null;
		for ( var i = 0; saved is not null && i < keys.Length && i < saved.Length; i++ )
		{
			var key = saved[i].Trim();
			if ( Accepts( key ) && !string.Equals( key, fallbacks[i], StringComparison.OrdinalIgnoreCase ) ) keys[i] = key;
		}
		loaded.Add( keys );
		return keys;
	}

	/// <summary>Reads the saved keys again when they are next asked for.</summary>
	public static void Reload()
	{
		loaded.Clear();
		changes[0]++;
	}

	// Escape closes things and mouse buttons drive the tool: neither can be a panel key.
	public static bool Accepts( string name ) => !string.IsNullOrWhiteSpace( name ) && name.Length <= 16 &&
		!name.StartsWith( "mouse", StringComparison.OrdinalIgnoreCase ) &&
		!name.StartsWith( "mwheel", StringComparison.OrdinalIgnoreCase ) &&
		!string.Equals( name, "escape", StringComparison.OrdinalIgnoreCase );

	/// <summary>The host game's key, or the player's own changed key, or the default. Empty: the game turned it off.</summary>
	public static string Current( string action )
	{
		var at = Array.IndexOf( All, action );
		if ( CircuitGameKeyHooks.State().Get( "wire_" + action ) is { } game ) return game;
		var own = Own()[at];
		return own.Length > 0 ? own : fallbacks[at];
	}

	/// <summary>Whether the host game decides this key, so the player cannot change it here.</summary>
	public static bool FromGame( string action ) => CircuitGameKeyHooks.State().Get( "wire_" + action ) is not null;

	public static string Name( string action ) => Current( action ).Length == 0 ? CircuitSheetPhrase.Resolve( "#circuit.key.off" ) : Current( action ).ToUpperInvariant();

	/// <summary>A key already used by another panel action swaps places with it.</summary>
	public static bool Rebind( string action, string name )
	{
		var at = Array.IndexOf( All, action );
		if ( at < 0 || FromGame( action ) || !Accepts( name ) ) return false;
		// A plain loop: scripts cannot resolve Array.FindIndex.
		var other = -1;
		for ( var i = 0; i < All.Length; i++ )
		{
			if ( i == at || !string.Equals( Current( All[i] ), name, StringComparison.OrdinalIgnoreCase ) ) continue;
			other = i;
			break;
		}
		// The other key is the game's: swapping would overwrite what the player saved for it.
		if ( other >= 0 && FromGame( All[other] ) ) return false;
		if ( other >= 0 ) Own()[other] = Current( action );
		Own()[at] = name;
		changes[0]++;
		FileSystem.Data.CreateDirectory( "circuit" );
		FileSystem.Data.WriteAllText( File, string.Join( "\n", Own() ) );
		return true;
	}
}
