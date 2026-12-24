using Sandbox;

namespace Buildkit.Extender;

/// <summary>
/// The parts of the engine's SceneUtility that scripts cannot name. Both draw on this machine only, for pictures of
/// models and objects in menus. To place a copy use GameObject.Clone, which scripts have.
/// </summary>
public static class SceneHelpers
{
	public const int MaxBitmapSize = 1024;
	public const int RendersPerMinute = 60;

	/// <summary>
	/// Draws the model into the bitmap. False on a dedicated server, for a missing model or a bitmap larger than
	/// MaxBitmapSize, or after too many renders this minute.
	/// </summary>
	public static bool RenderModelBitmap( string addon, Model model, Bitmap bitmap )
	{
		if ( !model.IsValid() || !Allow( addon, bitmap ) ) return false;
		SceneUtility.RenderModelBitmap( model, bitmap );
		return true;
	}

	/// <summary>Draws a copy of the object into the bitmap. False as for RenderModelBitmap.</summary>
	public static bool RenderGameObjectToBitmap( string addon, GameObject objSource, Bitmap bitmap )
	{
		if ( !objSource.IsValid() || !Allow( addon, bitmap ) ) return false;
		SceneUtility.RenderGameObjectToBitmap( objSource, bitmap );
		return true;
	}

	private static bool Allow( string addon, Bitmap bitmap )
	{
		ExtenderIds.RequireAddon( addon );
		if ( Application.IsHeadless || !bitmap.IsValid() || bitmap.Width > MaxBitmapSize || bitmap.Height > MaxBitmapSize ) return false;
		return ServiceGuard.Limits.Take( "render", addon, RendersPerMinute, RendersPerMinute * 2 );
	}
}
