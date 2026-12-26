//
// Host only. Drives Circuit's tick.
//

/// <summary>
/// Runs <see cref="CircuitSystem.TickIfDue"/> once per fixed update from one hidden, unsaved,
/// unnetworked object, instead of every Circuit component asking each fixed update. Also hears
/// chat once for every chip (<see cref="CircuitSystemState.Chips"/>), so a chat line costs one
/// call per listening chip rather than one per chip, and hears Sandbox's undos once for every
/// wire-undo token in the scene (<see cref="CircuitWireUndo"/>), so an undo costs one lookup per
/// removed object instead of work inside each token. Created on demand by <see cref="Ensure"/>.
/// </summary>
public sealed class CircuitTickRunner : Component, IChatEvent, Global.IUndoEvents
{
	/// <summary>
	/// The name of the runner's object.
	/// </summary>
	public const string ObjectName = "circuit_tick";

	// Pawn references belong to this scene only. Chip lookups share them for one tick.
	public readonly Dictionary<Guid, GameObject> Players = new();
	public long PlayersAt = -1;

	protected override void OnDestroy()
	{
		var host = CircuitSystem.State();
		if ( host.Runner == this ) host.Runner = null;
		// A load can clear the scene and keep its systems: the next one gets a runner again.
		if ( Scene.IsValid() && !Scene.IsDestroyed ) Scene.GetSystem<CircuitStartup>()?.Arm();
		Players.Clear();
		base.OnDestroy();
	}

	public readonly CircuitFixedPressure Pressure = new();
	double publishReachAt;
	double publishServicesAt;

	protected override void OnEnabled()
	{
		base.OnEnabled();
		Pressure.Attach( Scene );
	}

	protected override void OnDisabled()
	{
		Pressure.Detach();
		base.OnDisabled();
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;

		PublishIfDue( Time.NowDouble );

		// The meter times Circuit's whole step and spots catch-up steps (the engine running a second
		// step in the same frame), on which the removal lane skips work.
		var catchUp = CircuitTickMeter.BeginTick( Time.Delta * 1000 );
		var defer = Pressure.Busy() || catchUp;
		try
		{
			CircuitSystem.TickIfDue( defer, Pressure );
			if ( !defer && Time.NowDouble >= publishReachAt )
			{
				publishReachAt = Time.NowDouble + 0.25;
				CircuitRangeSync.Publish();
			}
		}
		finally
		{
			CircuitTickMeter.EndTick();
		}
	}

	/// <summary>
	/// A script reload leaves the callbacks published before it dead, so those other addons ask are published
	/// again each second. Until then asking one throws, which lets nobody through.
	/// </summary>
	public void PublishIfDue( double now )
	{
		if ( now < publishServicesAt ) return;

		publishServicesAt = now + 1;
		new CircuitDoorKeys().Publish();
		new CircuitDoorService().Publish();
		new CircuitFilterService().Publish();
	}

	/// <summary>
	/// Hands a chat line to the chips. Hides it when a chip asked to.
	/// </summary>
	public void OnChatMessage( ChatMessageEvent e )
	{
		if ( !Networking.IsHost || e is null ) return;

		var chips = CircuitSystem.State().Chips;
		if ( chips is not null && chips.ChatAll( e.Sender, e.Message ) ) e.Suppress = true;
	}

	/// <summary>
	/// An undo has run: the wire-undo tokens it removed take their wires off their targets (the
	/// only place wire data is removed by an undo; a token's own OnDestroy does no wire work).
	/// </summary>
	public void OnUndone( UndoEvent e )
	{
		if ( !Networking.IsHost || e is null ) return;

		CircuitDoorUndoToken.Undone( e );
		CircuitHardwareUndo.Undone( e );
		CircuitSystem.State().UndoTokens.Undone( e );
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
