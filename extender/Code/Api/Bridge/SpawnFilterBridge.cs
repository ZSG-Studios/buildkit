using System;
using Sandbox;

namespace Buildkit.Extender;

/// <summary>Holds spawns and tool use to <see cref="SpawnFilter"/> on the host. It only ever cancels.</summary>
internal sealed class SpawnFilterBridge : GameObjectSystem<SpawnFilterBridge>, Global.ISpawnEvents, IToolActionEvents
{
	public SpawnFilterBridge( Scene scene ) : base( scene ) { }

	void Global.ISpawnEvents.OnSpawn( Global.ISpawnEvents.SpawnData e )
	{
		if ( e.Cancelled ) return;

		var (kind, id) = e.Spawner switch
		{
			PropSpawner => ("prop", e.Spawner.Data),
			BuilderSpawner => ("builder", e.Spawner.Data),
			MountSpawner => ("mount", e.Spawner.Data),
			MountPrefabSpawner => ("mountprefab", e.Spawner.Data),
			EntitySpawner => ("entity", e.Spawner.Data),
			DuplicatorSpawner dupe => ("dupe", dupe.SpawnFrom),
			_ => ("other", null)
		};

		e.Cancelled = Refused( kind, id, e.Player );
	}

	void IToolActionEvents.OnToolAction( IToolActionEvents.ActionData e )
	{
		if ( !e.Cancelled && e.Tool is not null ) e.Cancelled = Refused( "tool", e.Tool.GetType().Name, e.Player );
	}

	internal static bool Refused( string ident, Connection player )
	{
		var (kind, id) = SpawnFilter.Split( ident );
		return kind is not null && Refused( kind, id, player );
	}

	internal static bool Refused( string kind, string id, Connection player ) => Told( SpawnFilter.Check( kind, id, player ), player );

	// The Inspector's own actions, asked as rules: "sandbox.breakable". Axis locks and collisions go
	// through ObjectAccess, which asks "sandbox.axis" and "sandbox.collisions".
	// Only the patched Sandbox calls these.
	internal static readonly Func<string, GameObject, Connection, bool> RefusesInspect = ( action, target, player ) =>
		Told( Rules.Check( action, player, target ), player );

	// Before a player starts driving a prop: "sandbox.drive.start", the target is the prop.
	internal static readonly Func<GameObject, Connection, bool> RefusesDrive = ( target, player ) =>
		Told( Rules.Check( "sandbox.drive.start", player, target ), player );

	// Before a tool is chosen: "sandbox.toolswitch", the target is the mode's name.
	internal static readonly Func<string, Connection, bool> RefusesSwitch = ( mode, player ) =>
		Told( Rules.Check( "sandbox.toolswitch", player, mode ), player );

	private static readonly Func<string, Connection, bool> Told = ( reason, player ) =>
	{
		if ( reason is null ) return false;

		if ( player is not null && ServiceGuard.Limits.Take( "refusal", player.Id.ToString( "N" ), 20, 320 ) )
		{
			using ( Rpc.FilterInclude( player ) )
			{
				HostNotices.Show( reason, 4f );
			}
		}

		return true;
	};
}
