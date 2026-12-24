using System;
using System.Collections.Generic;
using System.Linq;
using Sandbox;

namespace Buildkit.Extender;

/// <summary>A player Sandbox's prop protection refused, and what they were trying to do.</summary>
public sealed class ObjectAccessRequest
{
	internal ObjectAccessRequest( GameObject target, Connection player, Connection owner, string right )
	{
		Target = target;
		Player = player;
		Owner = owner;
		Right = right;
	}

	/// <summary>The object that carries the ownership, the prop's root.</summary>
	public GameObject Target { get; }
	public Connection Player { get; }
	public Connection Owner { get; }

	/// <summary>"delete", "break", "ignite", "axis" (axis locks) or "collisions" for those actions, "edit" for the rest.</summary>
	public string Right { get; }
}

/// <summary>
/// Let players use objects they do not own, such as a friend's or a team's. Grants are only asked on the host, and
/// only after Sandbox's ownership rule refused: they add access and never take it away. To take it away, use
/// <see cref="Rules"/> with "sandbox." and the right, such as "sandbox.delete".
/// An "edit" grant does not cover the other rights; grant those themselves.
/// </summary>
public static class ObjectAccess
{
	public const int MaxGrants = 256;

	internal static readonly AccessBook Book = new();

	/// <summary>
	/// Add a grant: return true to allow the request. A grant that throws allows nothing. Adding the same id again
	/// replaces it, so a hotloaded script never counts twice. With an <paramref name="owner"/>, it is dropped once
	/// the owner is destroyed.
	/// </summary>
	public static IDisposable Grant( string id, Func<ObjectAccessRequest, bool> grants, IValid owner = null ) =>
		Book.Add( id, grants, owner );

	/// <summary>Remove every grant an addon added.</summary>
	public static void Off( string addon ) => Book.Off( addon );
}

internal sealed class AccessBook
{
	internal AccessBook() { }

	private sealed class Entry : IDisposable
	{
		public List<Entry> List;
		public string Id;
		public Func<ObjectAccessRequest, bool> Grants;
		public IValid Owner;
		public bool Failed;

		public void Dispose() => List.Remove( this );
	}

	private readonly List<Entry> _grants = new();
	private readonly List<Entry> _game = new();
	private string _right = "edit";
	private bool _asking;

	/// <summary>Replaced by the offline tests.</summary>
	internal Func<bool> Hosting = () => Networking.IsHost;

	internal IDisposable Add( string id, Func<ObjectAccessRequest, bool> grants, IValid owner )
	{
		ExtenderIds.RequireId( id );
		if ( grants is null ) throw new ArgumentNullException( nameof( grants ) );

		_grants.RemoveAll( x => x.Id == id || (x.Owner is not null && !x.Owner.IsValid) );
		if ( _grants.Count >= ObjectAccess.MaxGrants ) throw new InvalidOperationException( $"Too many grants ({ObjectAccess.MaxGrants})." );

		var added = new Entry { List = _grants, Id = id, Grants = grants, Owner = owner };
		_grants.Add( added );
		return added;
	}

	/// <summary>The host game's own grants, through <see cref="HostGame"/>.</summary>
	internal IDisposable AddGame( string id, Func<ObjectAccessRequest, bool> grants, IValid owner )
	{
		ExtenderIds.RequireId( id );
		if ( grants is null ) throw new ArgumentNullException( nameof( grants ) );

		_game.RemoveAll( x => x.Id == id );
		var added = new Entry { List = _game, Id = id, Grants = grants, Owner = owner };
		_game.Add( added );
		return added;
	}

	internal void Off( string addon )
	{
		ExtenderIds.RequireAddon( addon );
		_grants.RemoveAll( x => x.Id.StartsWith( addon + ".", StringComparison.Ordinal ) );
	}

	/// <summary>Called by the patched Ownable after its own rule refused.</summary>
	internal bool Granted( GameObject target, Connection player, Connection owner )
	{
		// A grant that itself asks for access gets Sandbox's answer, not another round of grants.
		if ( (_grants.Count == 0 && _game.Count == 0) || _asking || !Hosting() ) return false;

		var request = new ObjectAccessRequest( target, player, owner, _right );
		_asking = true;
		try
		{
			var addons = _grants.Count > 0 && HostOptions.AddonGrants && Rules.Check( "sandbox.grant", player, request ) is null;

			foreach ( var x in addons ? _game.Concat( _grants ).ToArray() : _game.ToArray() )
			{
				if ( x.Owner is not null && !x.Owner.IsValid )
				{
					x.Dispose();
					continue;
				}

				try
				{
					if ( x.Grants( request ) ) return true;
				}
				catch ( Exception e )
				{
					if ( !x.Failed ) ExtenderLog.Warn( $"Grant '{x.Id}' failed: {e.Message}" );
					x.Failed = true;
				}
			}
		}
		finally { _asking = false; }

		return false;
	}

	/// <summary>
	/// Called by the patched remover and inspector. <paramref name="access"/> is Sandbox's own check, asked for this
	/// right; a "sandbox." rule of the same name can still refuse.
	/// </summary>
	internal bool Allows( string right, GameObject target, Connection player, Func<Connection, bool> access )
	{
		var was = _right;
		_right = right;
		try
		{
			if ( !access( player ) ) return false;
		}
		finally { _right = was; }

		return Rules.Check( "sandbox." + right, player, target ) is null;
	}

	internal void Reset()
	{
		_grants.Clear();
		_game.Clear();
	}
}
