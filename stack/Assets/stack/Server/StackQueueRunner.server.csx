/// <summary>
/// Drives the host's stack queue: one hidden, unsaved, unnetworked object in the scene whose fixed
/// update steps every queued stack. Created on demand by <see cref="Ensure"/>.
/// </summary>
public sealed class StackQueueRunner : Component
{
	/// <summary>
	/// The name of the runner's object.
	/// </summary>
	public const string ObjectName = "stack_queue";

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;

		StackServerHost.Tick();
	}

	/// <summary>
	/// The scene's runner, created if there isn't one.
	/// </summary>
	public static StackQueueRunner Ensure( Scene scene )
	{
		if ( scene is null ) return null;

		var existing = scene.GetAll<StackQueueRunner>().FirstOrDefault();
		if ( existing.IsValid() ) return existing;

		var go = new GameObject( true, ObjectName );
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
		go.NetworkMode = NetworkMode.Never;
		return go.AddComponent<StackQueueRunner>();
	}

	/// <summary>
	/// Removes the scene's runner, if any.
	/// </summary>
	public static void Remove( Scene scene )
	{
		if ( scene is null ) return;

		foreach ( var runner in scene.GetAll<StackQueueRunner>().ToList() )
			runner.GameObject.Destroy();
	}
}
