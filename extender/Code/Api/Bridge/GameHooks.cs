using System;
using System.Collections.Generic;
using System.Linq;
using Sandbox;
using Sandbox.Network;

namespace Buildkit.Extender;

// Hooks the copied Sandbox asks before it does something. The files in Patches/ add the calls.
//
// Wiring and duplicator copies are deny rules like any other (see Rules): "sandbox.wire" and "sandbox.unwire" with a
// WireRequest as the target, and "sandbox.copy" with a CopyRequest. A rule that throws refuses.

/// <summary>The target of "sandbox.wire" and "sandbox.unwire": the two ends of a signal wire.</summary>
public sealed class WireRequest
{
	internal WireRequest( Component source, Component target )
	{
		Source = source;
		Target = target;
	}

	/// <summary>The component whose output carries the wire.</summary>
	public Component Source { get; }

	/// <summary>The component whose input receives it.</summary>
	public Component Target { get; }
}

/// <summary>The target of "sandbox.copy": what a player asks the duplicator to take from the world.</summary>
public sealed class CopyRequest
{
	internal CopyRequest( GameObject target, IReadOnlyList<GameObject> objects )
	{
		Target = target;
		Objects = objects;
	}

	/// <summary>The object the player pointed at.</summary>
	public GameObject Target { get; }

	/// <summary>Everything the copy would take: that and all connected to it, players left out.</summary>
	public IReadOnlyList<GameObject> Objects { get; }
}

/// <summary>What a <see cref="HostLobby"/> change sees and may change.</summary>
public sealed class LobbyChoice
{
	internal LobbyChoice( LobbyPrivacy privacy, int maxPlayers, string name, bool destroyWhenHostLeaves, bool hidden )
	{
		Privacy = privacy;
		MaxPlayers = maxPlayers;
		Name = name;
		DestroyWhenHostLeaves = destroyWhenHostLeaves;
		Hidden = hidden;
	}

	/// <summary>A more open value than it already has is ignored.</summary>
	public LobbyPrivacy Privacy { get; set; }

	/// <summary>
	/// Up to the host's limit: what they picked, otherwise what a game compiling the Extender in set, otherwise the
	/// project's Max Players. A number another change lowered is not raised again.
	/// </summary>
	public int MaxPlayers { get; set; }

	public string Name { get; set; }
	public bool DestroyWhenHostLeaves { get; set; }

	/// <summary>Keep the lobby out of the server list. Only true is taken.</summary>
	public bool Hidden { get; set; }

	public bool Cancelled { get; private set; }

	/// <summary>Make no lobby: the host stays offline, or another system makes one.</summary>
	public void Cancel() => Cancelled = true;
}

/// <summary>
/// For a game that compiles the Extender in: replace the lobby Sandbox is about to open, or cancel it, to make any
/// lobby the game likes. Implement on a component or system. Internal, so addon scripts cannot: theirs is
/// <see cref="HostLobby"/>, which only closes further, and is asked after this.
/// </summary>
internal interface IHostLobbyReplace : ISceneEvent<IHostLobbyReplace>
{
	void OnCreatingLobby( HostLobbyEvent e );
}

/// <summary>The lobby about to be made, for <see cref="IHostLobbyReplace"/>.</summary>
internal sealed class HostLobbyEvent
{
	/// <summary>Starts as Sandbox's default. It is a struct: change a copy and set it back.</summary>
	public LobbyConfig Config { get; set; }

	public bool Cancelled { get; private set; }

	/// <summary>Make no lobby here: the host stays offline, or the listener made its own.</summary>
	public void Cancel() => Cancelled = true;
}

/// <summary>
/// Change the lobby Sandbox opens when the host has none yet. A change can close it further, never make it more open
/// than the player who hosts chose. The one number it may raise is Max Players, up to the host's limit
/// (<see cref="LobbyChoice.MaxPlayers"/>). If a change throws, no lobby is made. Register from a Server script; the lobby is made once, as hosting starts.
/// A change registered after that does nothing and says so in the log.
/// </summary>
public static class HostLobby
{
	public const int MaxChanges = 16;

	private static readonly LobbyChanges _changes = new();

	/// <summary>A taken id is refused. Without an owner, <see cref="Addons.Release"/> removes it.</summary>
	public static IDisposable Configure( string id, Action<LobbyChoice> change, IValid owner = null )
	{
		ExtenderIds.RequireId( id );
		if ( change is null ) throw new ArgumentNullException( nameof( change ) );

		var handle = _changes.Add( id, change, owner );

		// Said, not thrown: a script reloaded during play registers again and must get past this line.
		if ( Networking.IsActive ) ExtenderLog.Warn( $"Lobby change '{id}' is too late to apply: the lobby is already open." );

		return handle;
	}

	/// <summary>Remove the changes an addon registered without an owner.</summary>
	public static void Off( string addon )
	{
		ExtenderIds.RequireAddon( addon );
		_changes.Off( addon );
	}

	// Called by the copied GameManager. False: make no lobby. With nobody listening the config is left as it is.
	internal static bool Apply( Scene scene, ref LobbyConfig config )
	{
		// A release opens Sandbox's own scene once its files are read; the lobby is made there.
		if ( Networking.IsActive || InstalledSandbox.Waiting ) return false;

		var e = new HostLobbyEvent { Config = config };
		var failed = false;

		// A listener that fails means no lobby.
		scene.RunEvent<IHostLobbyReplace>( x =>
		{
			try
			{
				x.OnCreatingLobby( e );
			}
			catch ( Exception error )
			{
				ExtenderLog.Warn( $"A lobby listener failed, so no lobby is made: {error.Message}" );
				failed = true;
			}
		} );

		if ( failed || e.Cancelled || Networking.IsActive ) return false;

		// What the player picked, else what the game set over Sandbox's number, else the project's own.
		var ceiling = LaunchArguments.MaxPlayers > 0 ? LaunchArguments.MaxPlayers
			: e.Config.MaxPlayers != config.MaxPlayers ? e.Config.MaxPlayers
			: new LobbyConfig().MaxPlayers;

		config = e.Config;
		return _changes.Apply( ref config, ceiling );
	}

	private sealed class LobbyChanges
	{
		private sealed class Entry : IDisposable
		{
			public List<Entry> List;
			public string Id;
			public Action<LobbyChoice> Change;
			public IValid Owner;

			public void Dispose() => List.Remove( this );
		}

		private readonly List<Entry> _entries = new();

		public IDisposable Add( string id, Action<LobbyChoice> change, IValid owner )
		{
			Prune();
			if ( _entries.Any( x => x.Id == id ) ) throw new InvalidOperationException( $"The lobby change '{id}' is taken." );
			if ( _entries.Count >= MaxChanges ) throw new InvalidOperationException( $"Too many lobby changes ({MaxChanges})." );

			var entry = new Entry { List = _entries, Id = id, Change = change, Owner = owner };
			_entries.Add( entry );
			return entry;
		}

		public void Off( string addon ) =>
			_entries.RemoveAll( x => x.Owner is null && x.Id.StartsWith( addon + ".", StringComparison.Ordinal ) );

		public bool Apply( ref LobbyConfig config, int limit )
		{
			Prune();
			if ( _entries.Count == 0 ) return true;

			var privacy = config.Privacy;
			var players = config.MaxPlayers;
			var name = config.Name;
			var destroy = config.DestroyWhenHostLeaves;
			var hidden = config.Hidden;
			limit = Math.Max( limit, 1 );

			// Each sees what the ones before it left.
			foreach ( var entry in _entries.ToArray() )
			{
				var choice = new LobbyChoice( privacy, players, name, destroy, hidden );

				try
				{
					entry.Change( choice );
				}
				catch ( Exception e )
				{
					ExtenderLog.Warn( $"Lobby change '{entry.Id}' failed, so no lobby is made: {e.Message}" );
					return false;
				}

				if ( choice.Cancelled ) return false;

				if ( Closed( choice.Privacy ) > Closed( privacy ) ) privacy = choice.Privacy;
				if ( choice.MaxPlayers != players )
				{
					var wanted = Math.Clamp( choice.MaxPlayers, 1, limit );
					if ( wanted < players ) limit = wanted;
					players = wanted;
				}
				if ( !string.IsNullOrWhiteSpace( choice.Name ) ) name = choice.Name;
				destroy |= choice.DestroyWhenHostLeaves;
				hidden |= choice.Hidden;
			}

			config.Privacy = privacy;
			config.MaxPlayers = players;
			config.Name = name;
			config.DestroyWhenHostLeaves = destroy;
			config.Hidden = hidden;
			return true;
		}

		private void Prune() => _entries.RemoveAll( x => x.Owner is not null && !x.Owner.IsValid );

		private static readonly Func<LobbyPrivacy, int> Closed = privacy => privacy switch
		{
			LobbyPrivacy.Public => 0,
			LobbyPrivacy.FriendsOnly => 1,
			_ => 2
		};
	}
}

/// <summary>What the patched Sandbox calls.</summary>
internal static class SandboxHooks
{
	/// <summary>True: change nothing.</summary>
	internal static bool RefusesWire( Component source, Component target, bool connecting ) =>
		Networking.IsHost && Refused( connecting ? "sandbox.wire" : "sandbox.unwire", new WireRequest( source, target ) );

	/// <summary>True: copy nothing, and keep what was held.</summary>
	internal static bool RefusesCopy( GameObject target )
	{
		if ( !Networking.IsHost || !target.IsValid() ) return false;

		var scan = new LinkedGameObjectBuilder { RejectPlayers = true };
		scan.AddConnected( target );
		return Refused( "sandbox.copy", new CopyRequest( target.Root, scan.Objects.ToArray() ) );
	}

	private static bool Refused( string action, object target )
	{
		var player = Rpc.Caller;
		var reason = Rules.Check( action, player, target );
		if ( reason is null ) return false;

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
