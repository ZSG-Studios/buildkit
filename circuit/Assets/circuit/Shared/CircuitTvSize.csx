/// <summary>Uniform TV sizing relative to the catalogue's calibrated placement.</summary>
public static class CircuitTvSize
{
	/// <summary>The glass sits above the name tag: its rise over the housing centre and the height the casing keeps.</summary>
	public const float GlassUp = 0.55f;
	public const float GlassTrim = 2.5f;

	// Player settings, placement preview and authoritative spawn requests.
	public static float Clamp( float value ) => float.IsFinite( value ) ? Math.Clamp( value, 0.5f, 2f ) : 1f;

	// Older world and Blueprint transforms may still represent a 3x TV.
	public static float ClampExisting( float value ) => float.IsFinite( value ) ? Math.Clamp( value, 0.5f, 3f ) : 1f;

	public static bool Screen( string id ) => CircuitMenu.Family( id?.ToLowerInvariant() ) == "display.text_screen";
	public static float ForEntry( string id, float value ) =>
		Screen( id ) ? Clamp( value ) : 1f;

	// Scale the entire offset from the contact point, including any model pivot correction.
	public static Transform Place( Transform surface, CircuitLookEntry look, float value )
	{
		var placed = CircuitLooks.Place( surface, look );
		var factor = ForEntry( look.Id, value );
		if ( factor == 1f ) return placed;
		return new Transform( surface.Position + (placed.Position - surface.Position) * factor,
			placed.Rotation, placed.Scale * factor );
	}

	// Copy the physical multiplier from the placed object, including a pasted TV.
	public static float Read( CircuitComponent part )
	{
		if ( !part.IsValid() || !Screen( part.CatalogId ) ) return 1f;
		var look = CircuitLooks.Find( part.CatalogId, CircuitDistrict.Read( part.GameObject ) );
		if ( look is null ) return 1f;
		var normal = CircuitLooks.Place( new Transform( Vector3.Zero, Rotation.Identity ), look );
		return normal.Scale.y > 0f ? ClampExisting( part.GameObject.WorldScale.y / normal.Scale.y ) : 1f;
	}
}
