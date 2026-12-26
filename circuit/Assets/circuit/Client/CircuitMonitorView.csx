/// <summary>Shared by the local views. No frame data leaves this client.</summary>
public sealed class CircuitFeedSchedule
{
	public Component Viewer;
	public CircuitMonitorView Primary;
	public CircuitMonitorView Previous;
	public double LastAdmission = -1;
	public double LastSwitch = -1;
	public double LastCapture = -1;
	public double Decision = -1;
	public double Frame = 1.0 / 60.0;
}

/// <summary>One Video Screen's picture on this machine. Screens on the same camera share one feed.</summary>
public sealed class CircuitMonitorFace
{
	public CircuitMonitor Monitor;
	public CircuitFeedCamera Source;
	public GameObject Surface;
	public Sandbox.WorldPanel Panel;
	public Label Notice;
	public Texture Shown;
	public Vector3 BaseScale;
	public Vector3 ModelCenter;
	public Vector3 BodySize;
	/// <summary>How much of the view it fills, for choosing which cameras stay live.</summary>
	public float Score;
	/// <summary>How far it counts as for detail, smaller for the screen looked at; negative when out of range.</summary>
	public float Near = -1;
}

/// <summary>Local render targets only. Screens show their feed to every player near them, the tablet only its owner's.</summary>
public sealed class CircuitMonitorView
{
	const string ScreenTag = "circuit_monitor_surface";
	/// <summary>Cameras showing live pictures on Screens at once.</summary>
	public const int Limit = 8;
	/// <summary>Cameras on one tablet page.</summary>
	public const int ViewerLimit = 2;
	/// <summary>Screens drawn at once, however many share a camera.</summary>
	public const int FaceLimit = 32;
	// A feed nobody looks at captures nothing and is freed after this long, so a glance away keeps the picture.
	public const double Linger = 2.0;
	// A feed that waited this long goes before the looked-at one, every other frame at most.
	public const double Starved = 1.0;
	public const float Distance = 512f;
	/// <summary>Hard cap (user): no screen and no tablet picture ever exceeds 15 a second.</summary>
	public const double Interval = 1.0 / 15.0;
	// Base dimensions also define Fit() and the wire attachment geometry.
	public const int DetailWidth = 768;
	public const int DetailHeight = 432;
	public const double DetailInterval = Interval;
	public const double AdmissionInterval = 0.1;
	public const int FeedWidth = 320;
	public const int FeedHeight = 180;
	// At 1x the whole 16:9 picture is 37.33 by 21 inches, on the glass above the name tag.
	// The WorldPanel uses 20 pixels per inch at unit scale.
	public const float PictureWidth = 112f / 3f;
	public const float PictureUp = CircuitTvSize.GlassUp;
	public const float PanelScale = PictureWidth * 20f / FeedWidth;
	public const float Clearance = 0.06f;
	static readonly List<CircuitMonitorView> active = new();
	static readonly List<CircuitMonitorFace> faces = new();
	// An on/off pulse or many newly visible monitors cannot force unbounded allocations.
	static readonly CircuitFeedSchedule schedule = new();

	CircuitFeedCamera source;
	Guid key;
	GameObject lens;
	CameraComponent camera;
	Texture texture;
	Texture detailTexture;
	bool detailed;
	bool displayedDetail;
	bool hasPicture;
	bool detailUnavailable;
	double last = -1;
	double capturedAt = -1;
	double seenAt = -1;

	public static bool Visible( Vector3 position, Vector3 normal, Vector3 eye, Vector3 forward )
		=> InView( position, normal, eye, forward, false );

	public static bool InView( Vector3 position, Vector3 normal, Vector3 eye, Vector3 forward, bool admitted )
	{
		var to = position - eye;
		var range = admitted ? Distance : Distance - 16f;
		return to.LengthSquared <= range * range && Vector3.Dot( normal, to ) < 0f &&
			Vector3.Dot( forward, to ) > (admitted ? 0.45f : 0.5f) * to.Length;
	}

	// New feeds open at most ten times a second; the picture cap has no say in this.
	public static bool Due( double now, double previous )
		=> previous < 0 || now < previous || now - previous >= AdmissionInterval;

	public static bool DetailRange( float distance, bool current )
		=> distance >= 0 && distance <= (current ? 160f : 128f);

	public static bool CaptureDue( double now, double previous, bool detail )
		=> previous < 0 || now < previous || now - previous + 0.00000001 >= (detail ? DetailInterval : Interval);

	// Retain fractional frame time instead of accumulating rounding at each
	// refresh. Bound carry after a lost tie and reset after a long stall.
	public static double CaptureStamp( double now, double previous, bool detail )
	{
		var period = detail ? DetailInterval : Interval;
		if ( previous < 0 || now < previous || now - previous >= period * 3 ) return now;
		return Math.Min( now, Math.Max( previous + period, now - period * 0.6 ) );
	}

	// Compare apparent picture sizes, retaining the ordinary close-up range
	// for small sets. Visibility still enforces the physical distance limit.
	public static float DetailDistance( float distance, Vector3 scale, Vector3 reference )
	{
		var factor = Math.Min( CircuitTvSize.ClampExisting( scale.y / reference.y ),
			CircuitTvSize.ClampExisting( scale.z / reference.z ) );
		return distance / Math.Max( 1f, factor );
	}

	public static bool CanCapture( bool alreadyCaptured, bool due, bool wasLast, bool otherDue )
		=> !alreadyCaptured && due && !(wasLast && otherDue);

	public static Transform PicturePose( Transform fit, bool detail )
		=> detail ? new Transform( fit.Position, fit.Rotation, fit.Scale * ((float)FeedWidth / DetailWidth) ) : fit;

	/// <summary>How much a screen matters: bigger, closer and nearer the middle of the view counts more.</summary>
	public static float Score( float distance, float size, float facing )
		=> Math.Max( 0f, size ) * Math.Max( 0f, facing ) / Math.Max( 16f, distance );

	/// <summary>
	/// The cameras that stay live: the best scores, one entry per camera. A camera already live counts a quarter
	/// more, so two nearly equal screens don't take turns.
	/// </summary>
	public static List<Guid> Choose( IReadOnlyList<Guid> cameras, IReadOnlyList<float> scores, ICollection<Guid> live, int limit )
	{
		var best = new Dictionary<Guid, float>();
		for ( var i = 0; i < cameras.Count; i++ )
		{
			var camera = cameras[i];
			var value = live.Contains( camera ) ? scores[i] * 1.25f : scores[i];
			if ( !best.TryGetValue( camera, out var known ) || value > known ) best[camera] = value;
		}
		return best.OrderByDescending( x => x.Value ).ThenBy( x => x.Key ).Take( limit ).Select( x => x.Key ).ToList();
	}

	/// <summary>
	/// Cameras captured in one frame. A second one only when more than four cameras need it to keep the cap
	/// and frames take 20 ms or less: the player's own frame rate comes first.
	/// </summary>
	public static int Captures( int cameras, double frame )
		=> cameras > 4 && frame <= 0.02 && cameras * frame > Interval * 1.05 ? 2 : 1;

	/// <summary>How often the feeds not looked at may update: slower while frames take longer than 20 ms.</summary>
	public static double OtherInterval( double frame )
		=> Interval * Math.Clamp( frame / 0.02, 1.0, 4.0 );

	/// <summary>
	/// The next feed to capture, or -1. The looked-at feed goes first when due; a feed that waited
	/// <see cref="Starved"/> seconds, or never ran, gets every other turn; the rest go longest-waiting first.
	/// </summary>
	public static int Pick( double now, IReadOnlyList<double> last, int looked, double others, bool lookedWasLast )
	{
		var primary = -1;
		var starved = -1;
		var waiting = -1;
		for ( var i = 0; i < last.Count; i++ )
		{
			var before = last[i];
			var never = before < 0 || now < before;
			var due = never || now - before + 0.00000001 >= (i == looked ? DetailInterval : others);
			if ( !due ) continue;
			if ( i == looked ) primary = i;
			else
			{
				if ( waiting < 0 || before < last[waiting] ) waiting = i;
				if ( (never || now - before >= Starved) && (starved < 0 || before < last[starved]) ) starved = i;
			}
		}
		if ( starved >= 0 && (primary < 0 || lookedWasLast) ) return starved;
		return primary >= 0 ? primary : waiting;
	}

	static CircuitMonitorFace Face( CircuitMonitor target )
	{
		foreach ( var item in faces )
			if ( item.Monitor == target ) return item;
		return null;
	}

	static CircuitMonitorView Find( Guid camera )
	{
		foreach ( var item in active )
			if ( item.key == camera ) return item;
		return null;
	}

	public static bool HousingsReady( Model monitorModel, Model cameraModel ) =>
		monitorModel is not null && !monitorModel.IsError && CircuitDistrict.Matches( monitorModel, CircuitField.Root + "monitor.vmdl" ) &&
		cameraModel is not null && !cameraModel.IsError && CircuitDistrict.Matches( cameraModel, CircuitField.Root + "cctv.vmdl" );

	public static void Update( CircuitMonitor target )
	{
		if ( schedule.Viewer != null )
		{
			if ( schedule.Viewer.IsValid() && schedule.Viewer.Active && schedule.Viewer.Scene == Game.ActiveScene ) return;
			EndViewer( schedule.Viewer );
		}
		var scene = Game.ActiveScene;
		var eye = scene?.Camera;
		var now = Time.NowDouble;
		if ( eye.IsValid() && schedule.Decision != now ) Plan( eye.WorldPosition, now );

		var face = Face( target );
		if ( !eye.IsValid() || target.GameObject.Scene != scene ||
			!InView( target.WorldPosition, target.WorldRotation.Forward, eye.WorldPosition, eye.WorldRotation.Forward, face is not null ) )
		{
			if ( face is not null ) Remove( face );
			return;
		}

		var feed = target.ViewFor( Connection.Local );
		var housing = target.GameObject.GetComponent<ModelRenderer>()?.Model;
		if ( !feed.IsValid() || !feed.HasPose || !HousingsReady( housing, feed.GameObject.GetComponent<ModelRenderer>()?.Model ) )
		{
			if ( face is not null ) Remove( face );
			return;
		}
		if ( face is not null && (!face.Surface.IsValid() || !face.Panel.IsValid()) )
		{
			Remove( face );
			face = null;
		}
		if ( face is null )
		{
			if ( faces.Count >= FaceLimit ) return;
			face = new CircuitMonitorFace { Monitor = target };
			faces.Add( face );
			try
			{
				Open( face, housing );
			}
			catch
			{
				Remove( face );
				throw;
			}
		}

		face.Source = feed;
		var to = target.WorldPosition - eye.WorldPosition;
		var distance = to.Length;
		var facing = distance > 0 ? Vector3.Dot( eye.WorldRotation.Forward, to ) / distance : 1f;
		var detail = DetailDistance( distance, target.WorldScale, face.BaseScale );
		var looked = schedule.Primary is not null && schedule.Primary.key == feed.GameObject.Id;
		face.Score = Score( distance, distance / Math.Max( 1f, detail ), facing );
		face.Near = DetailRange( detail, looked ) ? detail * (2f - facing) : -1f;
		Show( face );
	}

	// Once a frame, before any screen draws: finish last frame's pictures, choose the live cameras and capture.
	static void Plan( Vector3 eye, double now )
	{
		schedule.Decision = now;
		schedule.Frame += (Math.Min( Time.Delta, 0.25f ) - schedule.Frame) * 0.05;
		foreach ( var item in active )
		{
			if ( !item.camera.IsValid() || !item.camera.Enabled ) continue;
			item.camera.Enabled = false;
			// Only expose the new target after its first render. Until then
			// the previous picture keeps its own dimensions and scale.
			item.displayedDetail = item.detailed;
			item.hasPicture = true;
		}

		for ( var i = faces.Count - 1; i >= 0; i-- )
			if ( !faces[i].Monitor.IsValid() || !faces[i].Source.IsValid() ) Remove( faces[i] );
		var cameras = faces.Select( x => x.Source.GameObject.Id ).ToList();
		var chosen = Choose( cameras, faces.Select( x => x.Score ).ToList(), active.Select( x => x.key ).ToList(), Limit );
		for ( var i = active.Count - 1; i >= 0; i-- )
		{
			var item = active[i];
			var seen = item.source.IsValid() && faces.Any( x => x.Source == item.source );
			if ( chosen.Contains( item.key ) && item.lens.IsValid() && item.camera.IsValid() ) item.seenAt = now;
			// A camera that lost to better ones closes now; one nobody looks at waits a moment.
			else if ( seen || !item.lens.IsValid() || !item.camera.IsValid() || !item.source.IsValid() || now - item.seenAt > Linger )
				Close( item );
		}
		foreach ( var id in chosen )
		{
			if ( Find( id ) is not null ) continue;
			if ( !Due( now, schedule.LastAdmission ) ) break;
			// A lingering feed gives its place up first.
			if ( active.Count >= Limit ) Close( active.Where( x => !chosen.Contains( x.key ) ).OrderBy( x => x.seenAt ).First() );
			schedule.LastAdmission = now;
			var item = new CircuitMonitorView { key = id, source = faces.First( x => x.Source.GameObject.Id == id ).Source, seenAt = now };
			active.Add( item );
			try
			{
				item.OpenLens( id.ToString(), new Vector2( FeedWidth, FeedHeight ) );
			}
			catch
			{
				Close( item );
				throw;
			}
		}

		ChoosePrimary( now );
		var live = active.Where( x => chosen.Contains( x.key ) ).ToList();
		var looked = live.FindIndex( x => x == schedule.Primary && !x.detailUnavailable );
		for ( var turn = Captures( live.Count, schedule.Frame ); turn > 0; turn-- )
		{
			// A feed just captured is no longer due, so the second turn goes to another.
			var next = Pick( now, live.Select( x => x.last ).ToList(), looked, OtherInterval( schedule.Frame ), schedule.Previous is not null && schedule.Previous == schedule.Primary );
			if ( next < 0 ) break;
			live[next].Capture( now, next == looked );
		}
	}

	// The screen looked at up close gets the larger, faster picture. Kept for half a second through head movements.
	static void ChoosePrimary( double now )
	{
		var current = schedule.Primary;
		if ( current is not null && now >= schedule.LastSwitch && now - schedule.LastSwitch < 0.5 ) return;
		CircuitMonitorView best = null;
		var nearest = float.MaxValue;
		foreach ( var face in faces )
		{
			if ( face.Near < 0 ) continue;
			var item = Find( face.Source.GameObject.Id );
			if ( item is null || item.detailUnavailable ) continue;
			var score = item == current ? face.Near - 16f : face.Near;
			if ( score >= nearest ) continue;
			nearest = score;
			best = item;
		}
		if ( best == current ) return;
		schedule.Primary = best;
		schedule.LastSwitch = now;
	}

	static void Show( CircuitMonitorFace face )
	{
		var item = Find( face.Source.GameObject.Id );
		var panel = face.Panel.GetPanel();
		var fit = Fit( face.Monitor.WorldTransform, face.BaseScale, face.BodySize, face.ModelCenter );
		var detail = item is not null && item.displayedDetail;
		face.Surface.WorldTransform = PicturePose( fit, detail );
		face.Panel.PanelSize = detail ? new Vector2( DetailWidth, DetailHeight ) : new Vector2( FeedWidth, FeedHeight );
		var picture = item is null || !item.hasPicture ? null : detail ? item.detailTexture : item.texture;
		// Every camera is taken: say so instead of showing a frozen or empty screen.
		var full = item is null && active.Count >= Limit;
		face.Notice.Style.Display = full ? DisplayMode.Flex : DisplayMode.None;
		panel.Style.BackgroundColor = full ? new Color( 0.02f, 0.03f, 0.04f ) : Color.Transparent;
		if ( face.Shown != picture )
		{
			face.Shown = picture;
			panel.Style.BackgroundImage = picture;
		}
		panel.Style.Opacity = picture is not null || full ? 1f : 0f;
	}

	static void Open( CircuitMonitorFace face, Model housing )
	{
		var bounds = housing.Bounds;
		face.BodySize = new Vector3( bounds.Size.y, bounds.Size.x, bounds.Size.z );
		face.ModelCenter = bounds.Center;
		face.BaseScale = Vector3.One;
		var size = new Vector2( FeedWidth, FeedHeight );
		face.Surface = LocalObject( "circuit_monitor_surface" );
		face.Surface.Tags.Add( ScreenTag );
		face.Panel = face.Surface.AddComponent<Sandbox.WorldPanel>();
		face.Panel.PanelSize = size;
		face.Panel.LookAtCamera = false;
		face.Panel.InteractionRange = 0f;
		face.Surface.Enabled = true;
		var panel = face.Panel.GetPanel();
		panel.Style.Opacity = 0f;
		panel.Style.JustifyContent = Justify.Center;
		panel.Style.AlignItems = Align.Center;
		face.Notice = panel.AddChild<Label>();
		face.Notice.Style.FontSize = 22;
		face.Notice.Style.FontColor = Color.White;
		face.Notice.Style.Display = DisplayMode.None;
		CircuitSheetPhrase.Set( face.Notice, "#circuit.monitor.too_many" );
	}

	static void Remove( CircuitMonitorFace face )
	{
		faces.Remove( face );
		if ( !face.Surface.IsValid() ) return;
		face.Surface.Enabled = false;
		face.Surface.Destroy();
	}

	/// <summary>
	/// What a camera of ours leaves out, so its picture shows only the world: Screen pictures and port cards, the
	/// local player's first person body and held tool, and every debug drawing. The engine puts "debugoverlay" on
	/// all of those: wire lines, readouts, ranges, ghosts and outlines, from any addon or Sandbox tool. So anything
	/// that belongs to the world must not be drawn through DebugOverlay (see CircuitDigitalScreen).
	/// </summary>
	public static TagSet WorldOnly()
	{
		var excluded = new TagSet();
		excluded.Add( ScreenTag );
		excluded.Add( "firstperson" );
		excluded.Add( "viewmodel" );
		excluded.Add( "debugoverlay" );
		return excluded;
	}

	// A new target stays see-through until its camera has drawn into it, so a screen that has no picture yet looks
	// like any waiting screen. The engine's own default is solid magenta, and a game window that isn't drawing
	// (minimised) never draws the camera.
	static Texture Target( string name, Vector2 size )
	{
		var target = Texture.CreateRenderTarget( name, ImageFormat.RGBA8888, size );
		target?.Update( new Color32( 0, 0, 0, 0 ), new Rect( 0, 0, size.x, size.y ) );
		return target;
	}

	static GameObject LocalObject( string name )
	{
		var go = new GameObject( false, name );
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
		go.NetworkMode = NetworkMode.Never;
		return go;
	}

	void OpenLens( string key, Vector2 size )
	{
		texture = Target( "circuit_feed_" + key, size );
		if ( texture is null ) throw new Exception( "Circuit monitor render target unavailable" );
		lens = LocalObject( "circuit_feed_lens" );
		camera = lens.AddComponent<CameraComponent>( false );
		camera.IsMainCamera = false;
		camera.RenderTarget = texture;
		camera.FieldOfView = 75f;
		camera.ZNear = 1f;
		camera.ZFar = 4096f;
		camera.EnablePostProcessing = false;
		camera.RenderExcludeTags = WorldOnly();
		lens.Enabled = true;
	}

	// X is outward depth, Y is width, Z is height. CircuitLookEntry.Size stores width first.
	// Recover each multiplier independently so a non-uniform base scale never stretches video.
	public static Transform Fit( Transform pose, Vector3 reference, Vector3 size, Vector3 center )
	{
		var depth = CircuitTvSize.ClampExisting( pose.Scale.x / reference.x );
		var width = CircuitTvSize.ClampExisting( pose.Scale.y / reference.y );
		var height = CircuitTvSize.ClampExisting( pose.Scale.z / reference.z );
		var scaled = new Vector3( reference.x * depth, reference.y * width, reference.z * height );
		var offset = center * scaled + new Vector3( (size.y * 0.5f + Clearance) * depth, 0f, PictureUp * height );
		var fit = PanelScale * Math.Min( width, height );
		return new Transform( pose.Position + pose.Rotation * offset, pose.Rotation, Vector3.One * fit );
	}

	// A second target is allocated only on first promotion and reused through
	// subsequent changes. Each slot owns its targets until Release.
	void SetDetail( bool value )
	{
		if ( value == detailed ) return;
		if ( value && detailTexture is null )
		{
			if ( detailUnavailable ) return;
			// Only the optional allocation may fail softly. Keep the working
			// base target bound and do not retry for this slot's lifetime.
			try
			{
				detailTexture = Target( "circuit_detail_" + key.ToString(), new Vector2( DetailWidth, DetailHeight ) );
			}
			catch ( Exception error )
			{
				Log.Warning( $"Circuit CCTV using base resolution: {error.Message}" );
			}
			if ( detailTexture is null )
			{
				detailUnavailable = true;
				if ( schedule.Primary == this ) schedule.Primary = null;
				return;
			}
		}
		detailed = value;
		camera.RenderTarget = value ? detailTexture : texture;
	}

	void Capture( double now, bool detail )
	{
		SetDetail( detail );
		schedule.Previous = this;
		schedule.LastCapture = now;
		capturedAt = now;
		last = CaptureStamp( now, last, detailed );
		// A view a wire put next to its own camera would show only that camera's housing.
		var own = CircuitFeedCamera.OwnTag( source.GameObject.Id );
		if ( !camera.RenderExcludeTags.Has( own ) )
		{
			var excluded = WorldOnly();
			excluded.Add( own );
			camera.RenderExcludeTags = excluded;
		}
		lens.WorldTransform = source.FeedPose;
		camera.FieldOfView = source.Fov > 0 ? source.Fov : 75f;
		camera.Enabled = true;
	}

	public static void Release( CircuitMonitor target )
	{
		var face = Face( target );
		if ( face is not null ) Remove( face );
		// With no screen left nothing runs Plan, so no feed may stay behind.
		if ( faces.Count == 0 && schedule.Viewer == null )
			while ( active.Count > 0 ) Close( active[0] );
	}

	static void CloseAll()
	{
		while ( faces.Count > 0 ) Remove( faces[0] );
		while ( active.Count > 0 ) Close( active[0] );
	}

	// A local viewer takes over the feeds, cadence and capture clock: the screens stop while it is open.
	public static void BeginViewer( Component viewer )
	{
		if ( !viewer.IsValid() || !viewer.Active || viewer.Scene != Game.ActiveScene || schedule.Viewer == viewer ) return;
		CloseAll();
		schedule.Viewer = viewer;
	}

	public static void EndViewer( Component viewer )
	{
		if ( schedule.Viewer != viewer ) return;
		CloseAll();
		schedule.Viewer = null;
	}

	/// <summary>For the Camera Tablet: a running camera of the local player's own.</summary>
	public static bool Live( CircuitFeedCamera feed ) =>
		feed.IsValid() && feed.Active && !feed.GameObject.IsDestroyed && feed.Scene == Game.ActiveScene &&
		Connection.Local != null && Connection.Local.Id != Guid.Empty && feed.Owner == Connection.Local &&
		feed.Broadcasting && feed.HasPose && CircuitField.Uses( feed.GameObject, "cctv" ) &&
		feed.GameObject.GetComponent<ModelRenderer>()?.Model?.IsError == false;

	int tile;
	public static Texture ViewerPicture( Component viewer, int index, CircuitFeedCamera feed )
	{
		if ( schedule.Viewer != viewer || !viewer.IsValid() || !viewer.Active || viewer.Scene != Game.ActiveScene || index < 0 || index >= ViewerLimit ) return null;
		CircuitMonitorView slot = null;
		foreach ( var candidate in active )
			if ( candidate.tile == index ) slot = candidate;
		if ( !Live( feed ) )
		{
			if ( slot != null ) Close( slot );
			return null;
		}

		var now = Time.NowDouble;
		if ( slot != null && (!slot.lens.IsValid() || !slot.camera.IsValid()) )
		{
			Close( slot );
			slot = null;
		}
		if ( slot == null )
		{
			if ( active.Count >= ViewerLimit || !Due( now, schedule.LastAdmission ) ) return null;
			schedule.LastAdmission = now;
			slot = new CircuitMonitorView { tile = index, source = feed };
			active.Add( slot );
			try
			{
				slot.OpenLens( "viewer_" + viewer.GameObject.Id.ToString() + "_" + index, new Vector2( FeedWidth, FeedHeight ) );
			}
			catch
			{
				Close( slot );
				throw;
			}
		}
		if ( slot.source != feed )
		{
			slot.camera.Enabled = false;
			slot.hasPicture = false;
			slot.source = feed;
		}
		if ( slot.camera.Enabled && slot.capturedAt != now )
		{
			slot.camera.Enabled = false;
			slot.hasPicture = true;
		}
		var other = active.FirstOrDefault( x => x != slot );
		if ( CanCapture( schedule.LastCapture == now, CaptureDue( now, slot.last, false ), schedule.Previous == slot,
			other is not null && CaptureDue( now, other.last, false ) ) ) slot.Capture( now, false );
		return slot.hasPicture ? slot.texture : null;
	}

	static void Close( CircuitMonitorView slot )
	{
		active.Remove( slot );
		if ( schedule.Primary == slot ) schedule.Primary = null;
		if ( schedule.Previous == slot ) schedule.Previous = null;
		if ( slot.camera.IsValid() )
		{
			slot.camera.Enabled = false;
			slot.camera.RenderTarget = null;
		}
		if ( slot.lens.IsValid() ) slot.lens.Destroy();
		// Take the picture off every screen before its texture goes.
		foreach ( var face in faces )
		{
			if ( face.Shown is null || (face.Shown != slot.texture && face.Shown != slot.detailTexture) ) continue;
			face.Shown = null;
			if ( face.Panel.IsValid() )
			{
				face.Panel.GetPanel().Style.BackgroundImage = null;
				face.Panel.GetPanel().Style.Opacity = 0f;
			}
		}
		slot.texture?.Dispose();
		slot.detailTexture?.Dispose();
	}
}
