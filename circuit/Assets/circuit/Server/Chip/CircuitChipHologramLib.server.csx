//
// Host only. Chip library: holograms.
//

/// <summary>
/// Hologram functions, Expression 2 style: holoCreate(Index, Pos, Scale, Ang, Color, Model)
/// with any trailing arguments left out, holoPos, holoAng, holoScale, holoModel ("cube",
/// "sphere", "plane" or a .vmdl path), holoColor (0–255 per channel), holoAlpha, holoParent
/// (to an entity or another hologram), holoUnparent, holoEntity, holoDelete, holoDeleteAll,
/// holoCanCreate, holoRemainingSpawns and holoCount. Caps come from the policy.
/// </summary>
public static class CircuitChipHologramLib
{
	/// <summary>
	/// Adds the hologram functions to <paramref name="t"/>.
	/// </summary>
	public static void Register( CircuitChipFunctions t )
	{
		t.Fn( "holoCreate", "n", "e", ( r, a ) => r.Holograms.Create(
			(double)a[0], r.Chip.WorldPosition, Vector3.One, Angles.Zero, Color.White, "cube" ), 10 );
		t.Fn( "holoCreate", "nv", "e", ( r, a ) => Create( r, a, 2 ), 10 );
		t.Fn( "holoCreate", "nvv", "e", ( r, a ) => Create( r, a, 3 ), 10 );
		t.Fn( "holoCreate", "nvva", "e", ( r, a ) => Create( r, a, 4 ), 10 );
		t.Fn( "holoCreate", "nvvav", "e", ( r, a ) => Create( r, a, 5 ), 10 );
		t.Fn( "holoCreate", "nvvavs", "e", ( r, a ) => Create( r, a, 6 ), 10 );

		t.Fn( "holoPos", "nv", "", ( r, a ) => { r.Holograms.SetPosition( H( r, a ), (Vector3)a[1] ); return null; }, 2 );
		t.Fn( "holoAng", "na", "", ( r, a ) => { r.Holograms.SetAngles( H( r, a ), (Angles)a[1] ); return null; }, 2 );
		t.Fn( "holoScale", "nv", "", ( r, a ) => { r.Holograms.SetScale( H( r, a ), (Vector3)a[1] ); return null; }, 2 );
		t.Fn( "holoScale", "n", "v", ( r, a ) => H( r, a )?.WorldScale ?? Vector3.Zero );
		t.Fn( "holoModel", "ns", "", ( r, a ) => { r.Holograms.SetModel( H( r, a ), (string)a[1] ); return null; }, 5 );
		t.Fn( "holoColor", "nv", "", ( r, a ) => Tint( r, a, (Vector3)a[1], -1 ), 2 );
		t.Fn( "holoColor", "nvn", "", ( r, a ) => Tint( r, a, (Vector3)a[1], (double)a[2] ), 2 );
		t.Fn( "holoAlpha", "nn", "", ( r, a ) => Alpha( r, a, (double)a[1] ), 2 );
		t.Fn( "holoParent", "ne", "", ( r, a ) => Parent( r, H( r, a ), a[1] as GameObject ), 3 );
		t.Fn( "holoParent", "nn", "", ( r, a ) => Parent( r, H( r, a ), r.Holograms.Get( (double)a[1] ) ), 3 );
		t.Fn( "holoUnparent", "n", "", ( r, a ) => Parent( r, H( r, a ), null ), 3 );
		t.Fn( "holoEntity", "n", "e", ( r, a ) => H( r, a ) );
		t.Fn( "holoDelete", "n", "", ( r, a ) => { r.Holograms.Delete( (double)a[0] ); return null; }, 2 );
		t.Fn( "holoDeleteAll", "", "", ( r, a ) => { r.Holograms.Clear(); return null; }, 5 );
		t.Fn( "holoCanCreate", "", "n", ( r, a ) => CircuitChipValues.Bool( r.Holograms.CantCreate() is null ) );
		t.Fn( "holoRemainingSpawns", "", "n", ( r, a ) => (double)r.Holograms.Remaining() );
		t.Fn( "holoCount", "", "n", ( r, a ) => (double)r.Holograms.Count );
	}

	static GameObject H( CircuitChipRuntime runtime, object[] a ) => runtime.Holograms.Get( (double)a[0] );

	static object Create( CircuitChipRuntime runtime, object[] a, int given )
	{
		var position = (Vector3)a[1];
		var scale = given > 2 ? (Vector3)a[2] : Vector3.One;
		var angles = given > 3 ? (Angles)a[3] : Angles.Zero;
		var color = given > 4 ? Colour( (Vector3)a[4], 255 ) : Color.White;
		var model = given > 5 ? (string)a[5] : "cube";

		return runtime.Holograms.Create( (double)a[0], position, scale, angles, color, model );
	}

	static Color Colour( Vector3 rgb, double alpha )
	{
		if ( !CircuitChipEntityLib.IsFinite( rgb ) || !double.IsFinite( alpha ) ) return Color.White;
		return new Color( Math.Clamp( rgb.x, 0, 255 ) / 255f, Math.Clamp( rgb.y, 0, 255 ) / 255f, Math.Clamp( rgb.z, 0, 255 ) / 255f, (float)Math.Clamp( alpha, 0, 255 ) / 255f );
	}

	static object Tint( CircuitChipRuntime runtime, object[] a, Vector3 rgb, double alpha )
	{
		var hologram = H( runtime, a );
		if ( !hologram.IsValid() ) return null;

		var renderer = hologram.GetComponent<ModelRenderer>();
		CircuitChipHolograms.Colour( hologram, Colour( rgb, alpha < 0 ? renderer.Tint.a * 255 : alpha ) );
		return null;
	}

	static object Alpha( CircuitChipRuntime runtime, object[] a, double alpha )
	{
		var hologram = H( runtime, a );
		if ( !hologram.IsValid() || !double.IsFinite( alpha ) ) return null;

		var renderer = hologram.GetComponent<ModelRenderer>();
		CircuitChipHolograms.Colour( hologram, renderer.Tint.WithAlpha( (float)Math.Clamp( alpha, 0, 255 ) / 255f ) );
		return null;
	}

	static object Parent( CircuitChipRuntime runtime, GameObject hologram, GameObject parent )
	{
		if ( !hologram.IsValid() ) return null;
		if ( parent is not null && !parent.IsValid() ) return null;
		if ( parent is not null && !runtime.Holograms.Owns( parent ) && !CircuitChipSystem.MayChange( runtime, parent ) ) return null;
		for ( var up = parent; up.IsValid(); up = up.Parent )
		{
			if ( up == hologram ) return null;
		}

		hologram.SetParent( parent, true );
		return null;
	}
}
