/// <summary>What the player sees and points at this frame, for <see cref="CircuitPanelAnchor"/>.</summary>
public sealed class CircuitPanelView
{
	public bool HasModel { get; set; }
	public BBox Bounds { get; set; }
	public Transform Model { get; set; }

	/// <summary>The part's middle and half its height, in the world.</summary>
	public Vector3 Centre { get; set; }
	public float Height { get; set; }

	/// <summary>Where the panel is seen from.</summary>
	public Vector3 Eye { get; set; }
	public Rotation Camera { get; set; }
	public Ray Aim { get; set; }
	public CircuitCardArea Area { get; set; }

	/// <summary>The aim is on the part's own body.</summary>
	public bool OnBody { get; set; }

	/// <summary>Something hides the anchored spot from the player.</summary>
	public bool Covered { get; set; }
	public double Now { get; set; }

	/// <summary>Where other devices are in the view. Read when <see cref="CircuitPanelAnchor.Asking"/>.</summary>
	public List<CircuitCardArea> Avoid { get; set; } = new();
}

/// <summary>
/// Keeps the port cards in one spot for as long as a part has the focus. The spot is chosen once:
/// above a part that fits the view, beside the aimed point of one that does not. Turning the view
/// never moves the cards. While the player walks they turn on the spot to face them and keep a
/// readable size, both without steps. A new spot is chosen only for a player who stands still and
/// cannot see the old one, and the cards then glide there once. Pure maths, so it is tested without a scene.
/// </summary>
public sealed class CircuitPanelAnchor
{
	/// <summary>A part whose half diagonal is more than this much of its distance is large.</summary>
	public const float LargeSlope = 0.35f;
	public const double GlideSeconds = 0.35;
	const double SteadySeconds = 0.4;
	// The cards keep their size in the world between these shares of the first distance, and their
	// size on the screen beyond them.
	const float NearShare = 0.75f;
	const float FarShare = 1.35f;
	// Closer to straight above or below the cards than this, their heading is kept. Past it they
	// swing round at this speed at most, in degrees a second, so walking under them never flips them.
	const float Pole = 8f;
	const float SwingSpeed = 540f;
	const double PatienceSeconds = 0.6;
	// Nobody walks this far in one frame: the player or the part was teleported.
	const float Jump = 48f;
	const float JumpSpeed = 1500f;

	readonly CircuitPortCardLayout from = new();
	readonly CircuitPortCardLayout to = new();
	bool placed;
	bool gliding;
	// Relative to the part's middle, so everything rides along with a moving part.
	Vector3 contact;
	Vector3 eyeThere;
	// The way from the eyes to the cards, level: when the spot was chosen and now.
	float headingThere;
	float heading;
	Vector3 lastEye;
	Vector3 stillEye;
	Vector3 stillLook;
	CircuitCardArea area;
	double lastSeen;
	double stillSince;
	double badSince;
	double movedAt;

	public bool Large { get; private set; }

	bool asking;

	/// <summary>The next update chooses a spot, so it wants to know about the devices around.</summary>
	public bool Asking => !placed || asking;

	/// <summary>How often a spot was chosen for this part.</summary>
	public int Moves { get; private set; }

	/// <summary>The point that has to stay in sight: the aimed point of a large part, else its middle.</summary>
	public Vector3 Spot( Vector3 centre ) => placed && Large ? centre + contact : centre;

	public void Reset()
	{
		placed = false;
		asking = false;
		gliding = false;
		Large = false;
		Moves = 0;
	}

	/// <summary>The same part has other ports now: keep the size and the lower edge.</summary>
	public void Reshape( IReadOnlyList<CircuitPortMarker> markers )
	{
		if ( !placed ) return;
		from.Reshape( markers );
		to.Reshape( markers );
	}

	public void Update( CircuitPanelView view, IReadOnlyList<CircuitPortMarker> markers, CircuitPortCardLayout shown )
	{
		var eye = view.Eye - view.Centre;
		if ( !placed || to.Rows == 0 || eye.Distance( lastEye ) > Jump + JumpSpeed * (float)(view.Now - lastSeen) )
		{
			Choose( view, eye, markers, null );
			stillEye = eye;
			stillLook = view.Camera.Forward;
			stillSince = view.Now;
		}
		else if ( asking ) Choose( view, eye, markers, shown );
		else asking = view.Now - movedAt >= PatienceSeconds && Fails( view, eye, shown );
		var passed = (float)Math.Max( view.Now - lastSeen, 0 );
		lastEye = eye;
		lastSeen = view.Now;

		var part = gliding ? (float)Math.Clamp( (view.Now - movedAt) / GlideSeconds, 0, 1 ) : 1f;
		if ( part >= 1f ) gliding = false;
		shown.Blend( from, to, part * part * (3f - 2f * part), view.Centre, markers );
		if ( placed ) Follow( view, eye, passed, shown, markers );
	}

	// Turn and size the cards for where the player is now. Only the place of the eyes counts, never
	// the way they look.
	void Follow( CircuitPanelView view, Vector3 eye, float passed, CircuitPortCardLayout shown, IReadOnlyList<CircuitPortMarker> markers )
	{
		var there = to.Centre - eyeThere;
		var here = to.Centre - eye;
		if ( there.Length < 0.1f || here.Length < 0.1f ) return;
		if ( here.WithZ( 0 ).Length > Pole )
		{
			var miss = Yaw( here ) - heading;
			miss -= 360f * MathF.Round( miss / 360f );
			heading += Math.Clamp( miss, -SwingSpeed * passed, SwingSpeed * passed );
		}
		// Turned level and tilted apart, so cards beside the middle of the view never lean over.
		var pitch = Pitch( shown.View.Forward );
		var yaw = Facing( shown.View );
		var tilted = Math.Clamp( pitch + Pitch( here ) - Pitch( there ), -89.9f, 89.9f );
		var turned = Rotation.From( tilted, yaw + heading - headingThere, 0f ) * Rotation.From( pitch, yaw, 0f ).Inverse * shown.View;
		var share = Math.Max( here.Length / there.Length, 0.05f );
		var size = share > FarShare ? share / FarShare : share < NearShare ? share / NearShare : 1f;
		shown.Face( turned, size, markers );
		// The way from the part to its cards runs elsewhere once the player has walked.
		if ( eye.Distance( eyeThere ) > 1f ) shown.Toward( Spot( view.Centre ), view.Eye );
	}

	// A view's heading, also straight up or down where its forward has none.
	static float Facing( Rotation view ) => Yaw( view.Right ) + 90f;

	static float Yaw( Vector3 way ) => MathF.Atan2( way.y, way.x ) * 180f / MathF.PI;
	static float Pitch( Vector3 way ) => -MathF.Atan2( way.z, way.WithZ( 0 ).Length ) * 180f / MathF.PI;

	// Whether the cards have to move now. Never while the player walks or looks around: they wait
	// until the player holds still, so the cards move once and not all the way along.
	bool Fails( CircuitPanelView view, Vector3 eye, CircuitPortCardLayout shown )
	{
		var look = view.Camera.Forward;
		if ( eye.Distance( stillEye ) > 3f || Vector3.Dot( look, stillLook ) < 0.9996f )
		{
			stillEye = eye;
			stillLook = look;
			stillSince = view.Now;
		}
		var steady = view.Now - stillSince >= SteadySeconds;

		// The new spot must be one the player is looking at.
		var spot = (Large ? contact : Vector3.Zero) - eye;
		if ( !view.OnBody && Vector3.Dot( spot.Normal, look ) < 0.5f ) { badSince = 0; return false; }

		var here = eye - to.Centre;
		var reading = shown.CardDepth( view.Aim ) > 0f;
		if ( steady && Large && view.OnBody && view.Covered ) return true;

		var free = view.Area;
		var hidden = false;
		if ( free is null ) hidden = view.OnBody && !reading && Vector3.Dot( look, -here.Normal ) < 0.7f;
		else if ( !free.Crosshair ) hidden = !shown.Inside( free, view.Eye, view.Camera, 0.03f );
		else
		{
			hidden = view.OnBody && !reading && !shown.CentreInside( free, view.Eye, view.Camera );
			// A longer readout or a smaller window took room away. Turning the view does not.
			if ( !hidden && Shrunk( free ) )
			{
				if ( shown.Inside( free, view.Eye, view.Camera, 0.01f ) ) area = free;
				// Cards the player already walked or turned out of the old room did not lose any.
				else hidden = !reading && shown.Inside( area, view.Eye, view.Camera, 0.02f );
			}
		}
		if ( !hidden ) { badSince = 0; return false; }
		if ( badSince == 0 ) badSince = view.Now;
		return steady && view.Now - badSince >= SteadySeconds;
	}

	bool Shrunk( CircuitCardArea free ) => area is not null && area.Crosshair == free.Crosshair &&
		(free.Top < area.Top - 0.015f || free.Bottom > area.Bottom + 0.015f ||
		free.Left > area.Left + 0.015f || free.Right < area.Right - 0.015f);

	void Choose( CircuitPanelView view, Vector3 eye, IReadOnlyList<CircuitPortMarker> markers, CircuitPortCardLayout glideFrom )
	{
		if ( glideFrom is not null ) from.Take( glideFrom, view.Centre );
		asking = false;
		to.KeepColumns( glideFrom is not null );
		to.Avoid = view.Avoid;
		var known = glideFrom is not null && Large;
		Large = view.HasModel && IsLarge( view );
		if ( Large )
		{
			if ( view.OnBody || !known ) contact = Contact( view ) - view.Centre;
			to.PlaceContact( markers, view.Centre + contact, view.Eye, view.Camera, view.Area );
		}
		else if ( view.HasModel ) to.PlaceProjected( markers, view.Bounds, view.Model, view.Eye, view.Camera, view.Area );
		else if ( view.Area is not null )
			to.PlaceProjected( markers, BBox.FromPositionAndSize( Vector3.Zero, view.Height * 2f ), new Transform( view.Centre ), view.Eye, view.Camera, view.Area );
		else to.Place( markers, view.Centre, view.Height, view.Eye, view.Camera.Up );
		to.Centre -= view.Centre;
		placed = to.Rows > 0;
		gliding = glideFrom is not null && placed;
		eyeThere = eye;
		var way = to.Centre - eye;
		headingThere = way.WithZ( 0 ).Length > Pole ? Yaw( way ) : Facing( to.View );
		heading = headingThere;
		area = view.Area;
		movedAt = view.Now;
		badSince = 0;
		Moves++;
	}

	static bool IsLarge( CircuitPanelView view )
	{
		var scale = view.Model.Scale;
		var size = view.Bounds.Size;
		var half = new Vector3( size.x * scale.x, size.y * scale.y, size.z * scale.z ).Length * 0.5f;
		return half > LargeSlope * view.Eye.Distance( view.Centre );
	}

	static Vector3 Contact( CircuitPanelView view )
	{
		if ( !Crosses( view.Bounds, view.Model, view.Aim, 0f, out float distance ) )
			distance = Vector3.Dot( view.Centre - view.Aim.Position, view.Aim.Forward );
		return view.Aim.Project( Math.Max( distance, 24f ) );
	}

	/// <summary>Whether a ray meets a model's box, grown by this much, and how far along.</summary>
	public static bool Crosses( BBox bounds, Transform model, Ray ray, float grow, out float distance )
	{
		distance = 0f;
		var start = model.PointToLocal( ray.Position );
		var way = model.PointToLocal( ray.Position + ray.Forward ) - start;
		var scale = model.Scale;
		var near = 0f;
		var far = float.MaxValue;
		var hit = Slab( start.x, way.x, bounds.Mins.x, bounds.Maxs.x, grow, scale.x, ref near, ref far )
			&& Slab( start.y, way.y, bounds.Mins.y, bounds.Maxs.y, grow, scale.y, ref near, ref far )
			&& Slab( start.z, way.z, bounds.Mins.z, bounds.Maxs.z, grow, scale.z, ref near, ref far );
		if ( hit ) distance = near;
		return hit;
	}

	static bool Slab( float start, float way, float low, float high, float grow, float scale, ref float near, ref float far )
	{
		var more = grow / Math.Max( MathF.Abs( scale ), 0.0001f );
		low -= more;
		high += more;
		if ( MathF.Abs( way ) < 0.000001f ) return start >= low && start <= high;
		var a = (low - start) / way;
		var b = (high - start) / way;
		near = Math.Max( near, Math.Min( a, b ) );
		far = Math.Min( far, Math.Max( a, b ) );
		return near <= far;
	}

	/// <summary>
	/// Whether the aim is still at the part or its cards, with room for a slip: the edge of the body,
	/// a gap in it, and the way to the cards.
	/// </summary>
	public bool Near( CircuitPanelView view, IReadOnlyList<CircuitPortMarker> markers, CircuitPortCardLayout shown )
	{
		if ( shown.Reach( view.Aim, 0.05f ) > 0f ) return true;
		if ( view.HasModel && Crosses( view.Bounds, view.Model, view.Aim, 2f + 0.04f * view.Aim.Position.Distance( Spot( view.Centre ) ), out _ ) ) return true;
		return !Large && !shown.Lost( markers, view.Centre, view.Height, view.Aim );
	}

	/// <summary>Whether the player turned right away from both the part and its cards.</summary>
	public bool Behind( CircuitPanelView view, CircuitPortCardLayout shown ) =>
		Vector3.Dot( (shown.Centre - view.Aim.Position).Normal, view.Aim.Forward ) < 0.5f &&
		Vector3.Dot( (Spot( view.Centre ) - view.Aim.Position).Normal, view.Aim.Forward ) < 0.5f;
}

/// <summary>
/// When the focus ends and when it goes to another part. Leaving takes longer than arriving, so the
/// panel does not flicker at an edge or between neighbours.
/// </summary>
public sealed class CircuitPanelGrip
{
	/// <summary>How long the aim may be away from the part and its cards.</summary>
	public const double SlipSeconds = 0.35;
	/// <summary>How long the aim rests on a neighbour right at the edge before the focus goes there.</summary>
	public const double EdgeSeconds = 0.12;
	/// <summary>How long the aim rests on a device between the panel's part and its cards before it goes there.</summary>
	public const double PassSeconds = 0.2;
	/// <summary>The same for what lies behind the panel's part, such as the door a button sits on.</summary>
	public const double BackSeconds = 0.5;
	/// <summary>How long the aim holds still on a port card before a device under that card gets the panel.</summary>
	public const double CoverSeconds = 1.2;
	// Clearly past the edge: three quarters of a degree.
	const float Past = 0.99991f;

	double heldAt;
	Vector3 lastOn;
	Guid other;
	double otherSince;
	double otherSeen;
	Vector3 stillAim;
	double stillSince;

	/// <summary>How long the aim has held still, give or take half a degree.</summary>
	public double Still( Ray aim, double now )
	{
		if ( Vector3.Dot( aim.Forward, stillAim ) < 0.99996f )
		{
			stillAim = aim.Forward;
			stillSince = now;
		}
		return now - stillSince;
	}

	/// <summary>
	/// Whether another device under the panel's rectangle gets the panel. A click wins at once except on a port
	/// card, which is what the player sees there, and between the cards, where a near miss must not take the door behind. <paramref name="front"/>: it is mounted on the panel's part or
	/// beside it, not the door or wall behind.
	/// </summary>
	public bool Yields( Guid part, Ray aim, bool onPort, bool onCards, bool front, bool clicked, double now )
	{
		var rested = Rested( part, now );
		var still = Still( aim, now );
		if ( onPort ) return front && Math.Min( rested, still ) > CoverSeconds;
		if ( onCards ) return front && (clicked || rested > SlipSeconds);
		return clicked || rested > (front ? PassSeconds : BackSeconds);
	}

	public void Reset( double now )
	{
		stillAim = default;
		heldAt = now;
		lastOn = default;
		other = default;
	}

	/// <summary>The aim is on the part or its cards. Back on the body, a rest on a neighbour starts over.</summary>
	public void Touch( Ray aim, bool onBody, double now )
	{
		if ( onBody ) other = default;
		heldAt = now;
		lastOn = aim.Forward;
	}

	/// <summary>The aim is on neither. Whether the panel stays all the same.</summary>
	public bool Holds( bool near, bool behind, double now )
	{
		if ( near ) { heldAt = now; return true; }
		return !behind && now - heldAt < SlipSeconds;
	}

	/// <summary>How long the aim has rested on this other part.</summary>
	public double Rested( Guid part, double now )
	{
		if ( part != other || now - otherSeen > 0.1 )
		{
			other = part;
			otherSince = now;
		}
		otherSeen = now;
		return now - otherSince;
	}

	/// <summary>Whether the focus goes to the part under the aim: at once when clearly aimed there.</summary>
	public bool Moves( Guid part, Ray aim, bool pressed, double now )
	{
		var rested = Rested( part, now );
		return pressed || Vector3.Dot( aim.Forward, lastOn ) < Past || rested >= EdgeSeconds;
	}
}
