/// <summary>One local pendulum per hanging piece. The two pivots never move on the ring.</summary>
public sealed class AccessFob
{
	public bool Spare { get; set; }
	GameObject rig;
	GameObject fob;
	ModelRenderer renderer;
	ModelRenderer body;
	Rotation rest;
	double last;
	Vector3 pivot;
	Vector3 speed;
	Vector3 direction;
	Vector3 angular;

	public void Reset()
	{
		if ( fob.IsValid() ) fob.LocalRotation = rest;
		rig = null;
		fob = null;
		renderer = null;
		body = null;
		last = 0;
	}

	public void Update( GameObject model ) => Step( model, Time.NowDouble );

	internal void Step( GameObject model, double now )
	{
		if ( model != rig )
		{
			Reset();
			if ( !model.IsValid() ) return;
			rig = model;
			foreach ( var child in model.GetAllObjects( true ) )
			{
				if ( child.Name != (Spare ? "access_keys_spare" : "access_keys_fob") || !child.Parent.IsValid() ) continue;
				fob = child;
				rest = fob.LocalRotation;
				renderer = fob.GetComponent<ModelRenderer>( true );
				body = fob.Parent.GetComponent<ModelRenderer>( true );
				break;
			}
		}
		if ( !fob.IsValid() || !renderer.IsValid() || !body.IsValid() ) return;
		if ( renderer.Enabled != body.Enabled ) renderer.Enabled = body.Enabled;
		if ( !body.Active ) { last = 0; return; }
		var basis = fob.Parent.WorldRotation * rest;
		var axis = basis * Vector3.Down;
		var position = fob.WorldPosition;
		var dt = (float)(now - last);
		if ( last == 0 || dt < 0 || dt > 0.1f || pivot.DistanceSquared( position ) > 32f * 32f )
		{
			direction = axis;
			angular = Vector3.Zero;
			speed = Vector3.Zero;
			fob.LocalRotation = rest;
		}
		else
		{
			if ( dt <= 0.0001f ) return;
			var velocity = (position - pivot) / dt;
			// Apply the pivot's change of momentum once, even during a slow frame.
			var impulse = (speed - velocity) / (Spare ? 1.85f : 1.25f);
			speed = velocity;
			angular += impulse.Length > 12f ? impulse.Normal * 12f : impulse;
			var steps = Math.Clamp( (int)MathF.Ceiling( dt * 120f ), 1, 12 );
			var h = dt / steps;
			for ( var i = 0; i < steps; i++ ) Advance( axis, Spare ? -basis.Forward : basis.Forward, h );
			fob.WorldRotation = Rotation.FromToRotation( axis, direction ) * basis;
		}
		last = now;
		pivot = position;
	}

	void Advance( Vector3 axis, Vector3 towardGrip, float h )
	{
		// Gravity, hinge friction and a soft centering force from the leather loop.
		angular += (Vector3.Down * (Spare ? 432f : 640f) + axis * 180f - angular * (Spare ? 4.5f : 7f)) * h;
		angular -= direction * Vector3.Dot( angular, direction );
		direction = (direction + angular * h).Normal;
		// Opposing stops keep the spare and leather tag on separate arcs of the ring.
		var inward = Vector3.Dot( direction, towardGrip );
		if ( inward > 0.05f )
		{
			direction = (direction - towardGrip * inward).Normal * 0.998749f + towardGrip * 0.05f;
			angular -= towardGrip * Math.Max( 0f, Vector3.Dot( angular, towardGrip ) );
		}
		var dot = Vector3.Dot( direction, axis );
		// The ring stop keeps the tag in its clear cone outside the fingers.
		if ( dot >= 0.927184f ) return;
		var side = (direction - axis * dot).Normal;
		if ( side.Length < 0.5f ) { direction = axis; angular = Vector3.Zero; return; }
		direction = axis * 0.927184f + side * 0.374607f;
		var outward = side * 0.927184f - axis * 0.374607f;
		angular -= outward * Math.Max( 0f, Vector3.Dot( angular, outward ) ) * 1.15f;
	}
}
