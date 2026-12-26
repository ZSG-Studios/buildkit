/// <summary>
/// Lets players and props through an object without touching its body or shapes: what hangs on it
/// by a weld or rope would fall off a disabled body. The object keeps its place, the joints on it
/// and its hits by aim traces; the "noclip" tag makes movement and contacts ignore it.
/// </summary>
public sealed class CircuitPassage
{
	const string Through = "noclip";
	const string Prefix = "circuit_pass";

	readonly string mark;
	readonly List<GameObject> parts = new();
	GameObject root;
	Rigidbody held;
	Vector3 velocity;
	Vector3 spin;
	float scan;

	/// <param name="name">Who asks: two askers on one object don't undo each other.</param>
	public CircuitPassage( string name ) => mark = Prefix + "_" + name;

	public bool Active => root.IsValid();

	/// <summary>Opens <paramref name="target"/>, and keeps it open: call it again every update.</summary>
	public void Pass( GameObject target )
	{
		if ( root != target ) Block();
		if ( !target.IsValid() ) return;

		root = target;
		Tag( target );
		Hold( target );

		scan -= Time.Delta;
		if ( scan > 0f ) return;
		scan = 0.25f;

		// Our own things welded to it would still fill the doorway.
		var found = Fittings( target );
		foreach ( var part in parts.Where( x => !found.Contains( x ) ) ) Untag( part );
		parts.Clear();
		foreach ( var part in found )
		{
			Tag( part );
			parts.Add( part );
		}
	}

	/// <summary>Makes it all solid again and gives the body its motion back.</summary>
	public void Block()
	{
		foreach ( var part in parts ) Untag( part );
		parts.Clear();
		Untag( root );
		root = null;
		scan = 0f;

		var physics = held.IsValid() ? held.PhysicsBody : null;
		if ( physics is not null && held.MotionEnabled )
		{
			physics.MotionEnabled = true;
			physics.Velocity = velocity;
			physics.AngularVelocity = spin;
		}
		held = null;
	}

	/// <summary>Removes tags a save, copy or late join carried from an opening that is over.</summary>
	public void Clear( GameObject target )
	{
		if ( !target.IsValid() || Active ) return;

		Untag( target );
		foreach ( var part in Fittings( target ) ) Untag( part );
	}

	// Circuit parts, Signs and turrets welded to it, by either end of the weld. Players' own welded
	// props stay solid, or a whole frame welded to the door would open with it.
	static List<GameObject> Fittings( GameObject target )
	{
		var found = new List<GameObject>();
		foreach ( var joint in target.Scene.GetAllComponents<FixedJoint>() )
		{
			if ( !joint.Body.IsValid() ) continue;

			var one = joint.GameObject.Root;
			var two = joint.Body.Root;
			var other = one == target ? two : two == target ? one : null;
			if ( other.IsValid() && other != target && Ours( other ) && !found.Contains( other ) ) found.Add( other );
		}
		return found;
	}

	// By name: Sign and the turret are their own addons and may not be there, and scripts may not read
	// a type's description.
	static bool Ours( GameObject go )
	{
		if ( go.Components.Get<CircuitComponent>( FindMode.EverythingInSelf ).IsValid() ) return true;

		return go.Components.GetAll<Component>( FindMode.EverythingInSelf )
			.Any( x => x.Serialize()?["__type"]?.ToString() is "SignScreen" or "KestrelTurret" );
	}

	// Only the native body: the saved setting stays, so a copy taken now isn't frozen.
	void Hold( GameObject target )
	{
		if ( !Networking.IsHost ) return;

		var body = target.Components.Get<Rigidbody>( FindMode.EverythingInSelf );
		var physics = body.IsValid() && body.Active ? body.PhysicsBody : null;
		if ( physics is null || !physics.MotionEnabled ) return;

		if ( held != body )
		{
			held = body;
			velocity = physics.Velocity;
			spin = physics.AngularVelocity;
		}
		physics.Velocity = Vector3.Zero;
		physics.AngularVelocity = Vector3.Zero;
		physics.MotionEnabled = false;
	}

	void Tag( GameObject go )
	{
		if ( go.Tags.Has( mark ) ) return;

		// Someone else's "noclip" is theirs to remove.
		if ( go.Tags.Has( Through ) && !Marked( go ) ) return;

		go.Tags.Add( mark );
		go.Tags.Add( Through );
	}

	void Untag( GameObject go )
	{
		if ( !go.IsValid() || !go.Tags.Has( mark ) ) return;

		go.Tags.Remove( mark );
		if ( !Marked( go ) ) go.Tags.Remove( Through );
	}

	static bool Marked( GameObject go ) => go.Tags.TryGetAll().Any( x => x.StartsWith( Prefix ) );
}
