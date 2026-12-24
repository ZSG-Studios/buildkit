using Sandbox;

namespace Buildkit.Extender;

/// <summary>
/// Puts Sandbox's own actions on the deny bus: "sandbox.spawn" (target: the spawner), "sandbox.tool" (target:
/// the tool), "sandbox.join",
/// "sandbox.undo" and "sandbox.cleanup" (player null for the whole map). It only ever cancels, so with no rules Sandbox behaves as it always does.
/// Also raises the after-events and runs chat commands. The patched Sandbox files ask "sandbox.physgun",
/// "sandbox.delete", "sandbox.break" and "sandbox.ignite" (target: the object).
/// </summary>
internal sealed class ExtenderSandboxBridge : GameObjectSystem<ExtenderSandboxBridge>,
	Global.ISpawnEvents, IToolActionEvents, Global.IConnectionEvents, Global.IUndoEvents, ICleanupEvents, IChatEvent
{
	public ExtenderSandboxBridge( Scene scene ) : base( scene ) { }

	void Global.ISpawnEvents.OnSpawn( Global.ISpawnEvents.SpawnData e )
	{
		if ( !e.Cancelled ) e.Cancelled = Refused( "sandbox.spawn", e.Player, e.Spawner );
	}

	void IToolActionEvents.OnToolAction( IToolActionEvents.ActionData e )
	{
		if ( !e.Cancelled ) e.Cancelled = Refused( "sandbox.tool", e.Player, e.Tool );
	}

	void Global.IUndoEvents.OnUndo( UndoEvent e )
	{
		if ( !e.Cancelled ) e.Cancelled = Refused( "sandbox.undo", e.Client, e.Name );
	}

	void ICleanupEvents.OnCleaningUp( CleanupEvent e )
	{
		if ( !e.Cancelled ) e.Cancelled = Refused( "sandbox.cleanup", e.Client, null );
	}

	void Global.IConnectionEvents.OnConnecting( ConnectingEvent e )
	{
		if ( e.Cancelled ) return;

		var reason = Rules.Check( "sandbox.join", e.Client );
		if ( reason is null ) return;

		e.Cancelled = true;
		e.Reason = reason;
	}

	void Global.ISpawnEvents.OnPostSpawn( Global.ISpawnEvents.PostSpawnData e ) =>
		Events.Hub.After( new SpawnedEvent( e.Player, e.Spawner, e.Objects?.AsReadOnly() ) );

	void IToolActionEvents.OnPostToolAction( IToolActionEvents.PostActionData e ) =>
		Events.Hub.After( new ToolUsedEvent( e.Player, e.Tool, e.CreatedObjects?.AsReadOnly() ) );

	void Global.IConnectionEvents.OnPlayerJoined( PlayerData player ) => Events.Hub.After( new PlayerJoinedEvent( player ) );

	void Global.IUndoEvents.OnUndone( UndoEvent e ) => Events.Hub.After( new UndoneEvent( e.Client, e.Name ) );

	void ICleanupEvents.OnCleanup( int removedObjects, int restoredObjects ) =>
		Events.Hub.After( new CleanedUpEvent( removedObjects, restoredObjects ) );

	void IChatEvent.OnChatMessage( ChatMessageEvent e )
	{
		if ( !HostOptions.ChatCommands || e.Suppress || !Networking.IsHost || e.Sender is null ) return;

		if ( ChatCommands.Table.Handle( e.Sender, e.Sender.IsHost, e.Sender.Id.ToString( "N" ), e.Message ) ) e.Suppress = true;
	}

	private bool Refused( string action, Connection player, object target )
	{
		var reason = Rules.Check( action, player, target );
		if ( reason is null ) return false;

		// Tell the player why. Not counted against an addon's notice limit, but not repeated every click either.
		if ( player is not null && ServiceGuard.Limits.Take( "refusal", player.Id.ToString( "N" ), 20, 320 ) )
		{
			using ( Rpc.FilterInclude( player ) )
			{
				HostNotices.Show( reason, 4f );
			}
		}

		return true;
	}
}
