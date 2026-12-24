/// <summary>Shared by the two local views. No frame data leaves this client.</summary>
public sealed class CircuitFeedSchedule
{
	public Component Viewer;
	public CircuitMonitorView Primary;
	public CircuitMonitorView Previous;
	public double LastAdmission = -1;
	public double LastSwitch = -1;
	public double LastCapture = -1;
	public double LastDetail = -1;
	public double Decision = -1;
}

/// <summary>Local render targets only. Only the authorized owner receives the host-validated camera pose.</summary>
public sealed class CircuitMonitorView
{
	const string ScreenTag = "circuit_monitor_surface";
	public const int Limit = 2;
	public const float Distance = 512f;
	public const double Interval = 0.1;
	// Base dimensions also define Fit() and the wire attachment geometry.
	public const int DetailWidth = 768;
	public const int DetailHeight = 432;
	public const double DetailInterval = 1.0 / 24.0;
	public const int FeedWidth = 320;
	public const int FeedHeight = 180;
	// At 1x the whole 16:9 picture is 37.33 by 21 inches, on the glass above the name tag.
	// The WorldPanel uses 20 pixels per inch at unit scale.
	public const float PictureWidth = 112f / 3f;
	public const float PictureUp = CircuitTvSize.GlassUp;
	public const float PanelScale = PictureWidth * 20f / FeedWidth;
	public const float Clearance = 0.06f;
	static readonly List<CircuitMonitorView> active = new();
	// An on/off pulse or many newly visible monitors cannot force unbounded allocations.
	static readonly CircuitFeedSchedule schedule = new();

	CircuitMonitor monitor;
	CircuitFeedCamera source;
	GameObject lens;
	GameObject surface;
	CameraComponent camera;
	Sandbox.WorldPanel panel;
	Texture texture;
	Texture detailTexture;
	bool detailed;
	bool displayedDetail;
	bool hasPicture;
	bool detailUnavailable;
	Vector3 baseScale;
	Vector3 modelCenter;
	Vector3 bodySize;
	double last = -1;
	double capturedAt = -1;

	public static bool Visible( Vector3 position, Vector3 normal, Vector3 eye, Vector3 forward )
		=> InView( position, normal, eye, forward, false );

	public static bool InView( Vector3 position, Vector3 normal, Vector3 eye, Vector3 forward, bool admitted )
	{
		var to = position - eye;
		var range = admitted ? Distance : Distance - 16f;
		return to.LengthSquared <= range * range && Vector3.Dot( normal, to ) < 0f &&
			Vector3.Dot( forward, to ) > (admitted ? 0.45f : 0.5f) * to.Length;
	}

	public static bool Due( double now, double previous )
		=> previous < 0 || now < previous || now - previous >= Interval;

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

	bool Ready( double now, bool detail )
		=> CaptureDue( now, last, detail ) && (!detail || CaptureDue( now, schedule.LastDetail, true ));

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

	// Pick once per update, comparing at most two already admitted TVs. Keep
	// the current one through small head movements and distance oscillations.
	static void ChoosePrimary( Vector3 eye, double now )
	{
		if ( schedule.Decision == now ) return;
		schedule.Decision = now;
		var current = schedule.Primary;
		if ( current is not null && now >= schedule.LastSwitch && now - schedule.LastSwitch < 0.5 ) return;
		CircuitMonitorView best = null;
		float nearest = Distance;
		foreach ( var item in active )
		{
			if ( item.detailUnavailable || !item.monitor.IsValid() ) continue;
			var distance = DetailDistance( eye.Distance( item.monitor.WorldPosition ), item.monitor.WorldScale, item.baseScale );
			if ( !DetailRange( distance, item == current ) ) continue;
			var score = item == current ? distance - 16f : distance;
			if ( score >= nearest ) continue;
			nearest = score;
			best = item;
		}
		if ( best == current ) return;
		schedule.Primary = best;
		schedule.LastSwitch = now;
	}

	static CircuitMonitorView Find( CircuitMonitor target )
	{
		foreach ( var item in active )
			if ( item.monitor == target ) return item;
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
		var slot = Find( target );
		if ( slot is null && (active.Count >= Limit || target.FeedId == Guid.Empty) ) return;
		var scene = Game.ActiveScene;
		var eye = scene?.Camera;
		if ( !eye.IsValid() || target.GameObject.Scene != scene ||
			!InView( target.WorldPosition, target.WorldRotation.Forward, eye.WorldPosition, eye.WorldRotation.Forward, slot is not null ) )
		{
			if ( slot is not null ) Release( target );
			return;
		}

		var feed = target.ViewFor( Connection.Local );
		var housing = target.GameObject.GetComponent<ModelRenderer>()?.Model;
		if ( !feed.IsValid() || !feed.HasPose || !HousingsReady( housing, feed.GameObject.GetComponent<ModelRenderer>()?.Model ) )
		{
			if ( slot is not null ) Release( target );
			return;
		}
		if ( slot is null )
		{
			var now = Time.NowDouble;
			if ( !Due( now, schedule.LastAdmission ) ) return;
			schedule.LastAdmission = now;
			slot = new CircuitMonitorView { monitor = target, source = feed };
			active.Add( slot );
		}
		else if ( !slot.lens.IsValid() || !slot.surface.IsValid() || !slot.camera.IsValid() || !slot.panel.IsValid() )
		{
			Release( target );
			return;
		}
		try
		{
			if ( !slot.lens.IsValid() ) slot.Open( housing );
			if ( slot.source != feed )
			{
				slot.source = feed;
				slot.camera.Enabled = false;
				slot.hasPicture = false;
				slot.panel.GetPanel().Style.Opacity = 0f;
			}
			slot.Draw( eye.WorldPosition );
		}
		catch
		{
			Release( target );
			throw;
		}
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
		texture = Texture.CreateRenderTarget( "circuit_feed_" + key, ImageFormat.RGBA8888, size );
		if ( texture is null ) throw new Exception( "Circuit monitor render target unavailable" );
		lens = LocalObject( "circuit_feed_lens" );
		camera = lens.AddComponent<CameraComponent>( false );
		camera.IsMainCamera = false;
		camera.RenderTarget = texture;
		camera.FieldOfView = 75f;
		camera.ZNear = 1f;
		camera.ZFar = 4096f;
		camera.EnablePostProcessing = false;
		var excluded = new TagSet();
		excluded.Add( ScreenTag );
		excluded.Add( "firstperson" );
		camera.RenderExcludeTags = excluded;
		lens.Enabled = true;
	}

	void Open( Model housing )
	{
		var bounds = housing.Bounds;
		bodySize = new Vector3( bounds.Size.y, bounds.Size.x, bounds.Size.z );
		modelCenter = bounds.Center;
		baseScale = Vector3.One;
		var size = new Vector2( FeedWidth, FeedHeight );
		OpenLens( monitor.GameObject.Id.ToString(), size );

		surface = LocalObject( "circuit_monitor_surface" );
		surface.Tags.Add( ScreenTag );
		panel = surface.AddComponent<Sandbox.WorldPanel>();
		panel.PanelSize = size;
		panel.LookAtCamera = false;
		panel.InteractionRange = 0f;
		surface.Enabled = true;
		panel.GetPanel().Style.BackgroundImage = texture;
		panel.GetPanel().Style.Opacity = 0f;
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
				detailTexture = Texture.CreateRenderTarget( "circuit_detail_" + monitor.GameObject.Id.ToString(),
					ImageFormat.RGBA8888, new Vector2( DetailWidth, DetailHeight ) );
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

	void Draw( Vector3 eye )
	{
		// One frame per refresh. The camera is never enabled without its own target.
		if ( camera.Enabled )
		{
			camera.Enabled = false;
			// Only expose the new target after its first render. Until then
			// the previous picture keeps its own dimensions and scale.
			if ( displayedDetail != detailed )
			{
				displayedDetail = detailed;
				panel.PanelSize = detailed ? new Vector2( DetailWidth, DetailHeight ) : new Vector2( FeedWidth, FeedHeight );
				panel.GetPanel().Style.BackgroundImage = detailed ? detailTexture : texture;
			}
			if ( !hasPicture )
			{
				panel.GetPanel().Style.Opacity = 1f;
				hasPicture = true;
			}
		}
		var now = Time.NowDouble;
		ChoosePrimary( eye, now );
		var detail = !detailUnavailable && schedule.Primary == this;
		var fit = Fit( monitor.WorldTransform, baseScale, bodySize, modelCenter );
		surface.WorldTransform = PicturePose( fit, displayedDetail );
		Capture( now, detail );
	}

	void Capture( double now, bool detail )
	{
		var due = Ready( now, detail );
		var otherDue = false;
		if ( due && schedule.Previous == this && active.Count == Limit )
		{
			var other = active[0] == this ? active[1] : active[0];
			otherDue = other.Ready( now, schedule.Primary == other );
		}
		if ( !CanCapture( schedule.LastCapture == now, due, schedule.Previous == this, otherDue ) ) return;
		SetDetail( detail );
		// Promotion may have failed at the detail boundary. The base feed
		// must still wait for its own 100 ms interval.
		if ( detail && !detailed && !CaptureDue( now, last, false ) ) return;
		schedule.Previous = this;
		schedule.LastCapture = now;
		capturedAt = now;
		last = CaptureStamp( now, detailed ? Math.Max( last, schedule.LastDetail ) : last, detailed );
		if ( detailed ) schedule.LastDetail = last;
		lens.WorldTransform = source.FeedPose;
		camera.FieldOfView = source.Fov > 0 ? source.Fov : 75f;
		camera.Enabled = true;
	}

	public static void Release( CircuitMonitor target )
	{
		var slot = Find( target );
		if ( slot is null ) return;
		Close( slot );
	}

	// A local viewer borrows the existing two admissions, cadence and capture clock.
	// No third render target or independent camera schedule is opened.
	public static void BeginViewer( Component viewer )
	{
		if ( !viewer.IsValid() || !viewer.Active || viewer.Scene != Game.ActiveScene || schedule.Viewer == viewer ) return;
		while ( active.Count > 0 ) Close( active[0] );
		schedule.Viewer = viewer;
	}

	public static void EndViewer( Component viewer )
	{
		if ( schedule.Viewer != viewer ) return;
		while ( active.Count > 0 ) Close( active[0] );
		schedule.Viewer = null;
	}

	public static bool Live( CircuitFeedCamera feed ) =>
		feed.IsValid() && feed.Active && !feed.GameObject.IsDestroyed && feed.Scene == Game.ActiveScene &&
		Connection.Local != null && Connection.Local.Id != Guid.Empty && feed.Owner == Connection.Local &&
		feed.Broadcasting && feed.HasPose && CircuitField.Uses( feed.GameObject, "cctv" ) &&
		feed.GameObject.GetComponent<ModelRenderer>()?.Model?.IsError == false;

	int tile;
	public static Texture ViewerPicture( Component viewer, int index, CircuitFeedCamera feed )
	{
		if ( schedule.Viewer != viewer || !viewer.IsValid() || !viewer.Active || viewer.Scene != Game.ActiveScene || index < 0 || index >= Limit ) return null;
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
			if ( active.Count >= Limit || !Due( now, schedule.LastAdmission ) ) return null;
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
		slot.Capture( now, false );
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
		if ( slot.surface.IsValid() )
		{
			slot.surface.Enabled = false;
			slot.surface.Destroy();
		}
		slot.texture?.Dispose();
		slot.detailTexture?.Dispose();
	}
}
