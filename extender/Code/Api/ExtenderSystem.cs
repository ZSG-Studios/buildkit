using Sandbox;

namespace Buildkit.Extender;

/// <summary>
/// Hears the engine events that addon scripts cannot, and passes them on. It also runs the job queue and voice
/// listening.
/// </summary>
internal sealed class ExtenderSystem : GameObjectSystem<ExtenderSystem>, ISceneStartup, ISceneLoadingEvents, ISceneCollisionEvents
{
	public ExtenderSystem( Scene scene ) : base( scene )
	{
		Listen( Stage.StartUpdate, 0, TickJobs, "ExtenderJobs" );
	}

	// A script can get this system and call Dispose. It does nothing, so that cannot stop the job queue or drop
	// its jobs; a job ends with the scene it was started in. Without base.Dispose a replaced system keeps its
	// hook, so only the current one ticks.
	public override void Dispose() { }

	private void TickJobs()
	{
		if ( Scene.IsEditor || Scene != Game.ActiveScene || Scene.GetSystem<ExtenderSystem>() != this ) return;

		Jobs.Queue.Tick();
		VoiceToText.Listener.Tick();

		// The player sees whenever an addon has the microphone.
		if ( HostOptions.ListeningText && VoiceToText.Listener.Addon is { } addon && Scene.Camera.IsValid() )
		{
			using var hud = Scene.Camera.BeginHud();
			hud.TextStyle = new TextStyle( "Poppins", 20, Color.White ) { Alignment = TextFlag.Center };
			hud.Text( $"Listening for {addon}", new Rect( 0, 40, Scene.Camera.ScreenRect.Width, 32 ) );
		}
	}

	void ISceneStartup.OnHostInitialize() => Events.Hub.Scenes( new HostStartedEvent() );
	void ISceneStartup.OnClientInitialize() => Events.Hub.Scenes( new ClientStartedEvent() );

	void ISceneLoadingEvents.BeforeLoad( Scene scene, SceneLoadOptions options ) => Events.Hub.Scenes( new SceneLoadingEvent( scene ) );
	void ISceneLoadingEvents.AfterLoad( Scene scene ) => Events.Hub.Scenes( new SceneLoadedEvent( scene ) );

	void ISceneCollisionEvents.OnCollisionStart( Collision collision )
	{
		if ( HostOptions.SceneEvents && Events.Hub.HasListeners<CollisionStartedEvent>() ) Events.Hub.Raise( new CollisionStartedEvent( collision ) );
	}

	void ISceneCollisionEvents.OnCollisionHit( Collision collision )
	{
		if ( HostOptions.SceneEvents && Events.Hub.HasListeners<CollisionHitEvent>() ) Events.Hub.Raise( new CollisionHitEvent( collision ) );
	}

	void ISceneCollisionEvents.OnCollisionStop( CollisionStop collision )
	{
		if ( HostOptions.SceneEvents && Events.Hub.HasListeners<CollisionStoppedEvent>() ) Events.Hub.Raise( new CollisionStoppedEvent( collision ) );
	}
}
