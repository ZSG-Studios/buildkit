/// <summary>
/// Writes <see cref="SurfaceSettings"/> to a material by the parameter names of the engine's complex
/// shader. The list in Docs/Architecture.md says which of these were seen to work on screen.
/// </summary>
public static class SurfaceShader
{
	/// <summary>
	/// The phrase that says what <paramref name="shader"/> can't show of <paramref name="settings"/>, or null
	/// when it shows all of them. Blend and generic materials have no values for the rest, so writing them does nothing.
	/// </summary>
	public static string Ignored( string shader, SurfaceSettings settings )
	{
		var finish = settings.Gloss != 1f || settings.UseMetalness || settings.NormalStrength != 1f;
		if ( shader?.EndsWith( "blendable.shader" ) == true )
			return finish || settings.Glow > 0f || settings.Opacity < 1f || settings.Offset != Vector2.Zero || settings.Scroll != Vector2.Zero
				|| settings.Tint != Color.White || settings.Brightness != 1f ? "#surface.unsupported.blend" : null;
		if ( shader?.EndsWith( "generic.shader" ) == true )
			return finish || settings.Scale != Vector2.One || settings.Offset != Vector2.Zero || settings.Scroll != Vector2.Zero
				? "#surface.unsupported.generic" : null;
		return null;
	}

	public static void Apply( Material material, SurfaceSettings settings )
	{
		if ( settings.Tint != Color.White || settings.Brightness != 1f )
		{
			var tint = settings.Tint * settings.Brightness;
			var value = new Vector4( tint.r, tint.g, tint.b, 1f );
			material.Set( "g_vColorTint", value );
			// Blend materials tint per layer, and only where the layer has a tint mask.
			foreach ( var layer in "ABCD" ) material.Set( "g_flTintColor" + layer, value );
		}

		if ( settings.Scale != Vector2.One )
		{
			material.Set( "g_vTexCoordScale", settings.Scale );
			// Blend materials scale per layer, under their own names.
			foreach ( var name in new[] { "g_vTexCoordScaleA", "g_vTexCoordScale2", "g_vTexCoordScale3", "g_vTexCoordScale4" } )
				material.Set( name, settings.Scale );
		}
		if ( settings.Offset != Vector2.Zero ) material.Set( "g_vTexCoordOffset", settings.Offset );
		if ( settings.Scroll != Vector2.Zero ) material.Set( "g_vTexCoordScrollSpeed", settings.Scroll );
		if ( settings.Gloss != 1f ) material.Set( "g_flRoughnessScaleFactor", settings.Gloss );

		if ( settings.UseMetalness )
		{
			material.SetFeature( "F_METALNESS_TEXTURE", 0 );
			material.Set( "g_flMetalness", settings.Metalness );
		}

		// The shader rules forbid scaled normals on a translucent material.
		if ( settings.NormalStrength != 1f && settings.Opacity >= 1f )
		{
			material.SetFeature( "F_SCALE_NORMAL_MAP", 1 );
			material.Set( "g_flNormalMapScaleFactor", settings.NormalStrength );
		}

		if ( settings.Glow > 0f )
		{
			// A material with a detail texture doesn't glow while that stays on.
			material.SetFeature( "F_DETAIL_TEXTURE", 0 );
			material.SetFeature( "F_SELF_ILLUM", 1 );
			material.Set( "g_tSelfIllumMask", Texture.White );
			material.Set( "g_vSelfIllumTint", new Vector4( settings.GlowColor.r, settings.GlowColor.g, settings.GlowColor.b, 1f ) );
			material.Set( "g_flSelfIllumBrightness", settings.Glow );
			material.Set( "g_flSelfIllumAlbedoFactor", 0f );
		}

		if ( settings.Opacity < 1f )
		{
			material.SetFeature( "F_TRANSLUCENT", 1 );
			material.Set( "g_flOpacityScale", settings.Opacity );
		}
	}
}
