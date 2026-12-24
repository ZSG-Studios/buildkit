namespace Buildkit.Extender;

/// <summary>
/// The loading screen behind the Extender's own loads shows the picture of the Sandbox installed with s&amp;box.
/// s&amp;box sets the picture of the game's page each time a load starts, so this puts Sandbox's back once the new scene
/// is there. Everything before the game's code runs, and the menu, is s&amp;box's and shows the page's own pictures.
/// </summary>
internal sealed class SandboxLoadingArt : GameObjectSystem<SandboxLoadingArt>, ISceneLoadingEvents
{
	static string _art;

	public SandboxLoadingArt( Scene scene ) : base( scene )
	{
		// A joining player's scene is made while the loading screen is already up.
		if ( !scene.IsEditor ) _ = ShowAsync();
	}

	Task ISceneLoadingEvents.OnLoad( Scene scene, SceneLoadOptions options, LoadingContext context )
	{
		// Never waited for: a load must not take longer for its picture.
		if ( !scene.IsEditor && !options.IsAdditive ) _ = ShowAsync();
		return Task.CompletedTask;
	}

	static async Task ShowAsync()
	{
		if ( Application.IsHeadless || !LoadingScreen.IsVisible ) return;

		try
		{
			_art ??= Find( await Package.FetchAsync( "facepunch.sandbox", false ) );
		}
		catch ( Exception e )
		{
			Log.Warning( $"Sandbox's loading picture was not found: {e.Message}" );
		}

		if ( _art is not null && LoadingScreen.IsVisible ) LoadingScreen.Media = _art;
	}

	static string Find( Package sandbox )
		=> sandbox?.Screenshots?.FirstOrDefault( x => !x.IsVideo )?.Url ?? sandbox?.ThumbWide;
}
