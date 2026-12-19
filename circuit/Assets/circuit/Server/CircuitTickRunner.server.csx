//
// Host only. Drives Circuit's tick.
//

/// <summary>
/// Runs <see cref="CircuitSystem.TickIfDue"/> once per fixed update from one hidden, unsaved,
/// unnetworked object, instead of every Circuit component asking each fixed update. Also hears
/// chat once for every chip (<see cref="CircuitSystemState.Chat"/>), so a chat line costs one
/// call per listening chip rather than one per chip. Created on demand by <see cref="Ensure"/>.
/// </summary>
public sealed class CircuitTickRunner : Component, IChatEvent
{
	/// <summary>
	/// The name of the runner's object.
	/// </summary>
	public const string ObjectName = "circuit_tick";

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;

		CircuitSystem.TickIfDue();
	}

	/// <summary>
	/// Hands a chat line to the chips. Hides it when a chip asked to.
	/// </summary>
	public void OnChatMessage( ChatMessageEvent e )
	{
		if ( !Networking.IsHost || e is null ) return;

		var chat = CircuitSystem.State().Chat;
		if ( chat is not null && chat( e.Sender, e.Message ) ) e.Suppress = true;
	}

	/// <summary>
	/// The scene's runner, created if there isn't one.
	/// </summary>
	public static CircuitTickRunner Ensure( Scene scene )
	{
		if ( scene is null ) return null;

		var existing = scene.GetAll<CircuitTickRunner>().FirstOrDefault();
		if ( existing.IsValid() ) return existing;

		var go = new GameObject( true, ObjectName );
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
		go.NetworkMode = NetworkMode.Never;
		return go.AddComponent<CircuitTickRunner>();
	}
}
