using System;
using System.Collections.Generic;
using System.Linq;
using Sandbox;

namespace Buildkit.Extender;

/// <summary>
/// An event only the Extender creates. A script can still make the engine signal that prompts one, so treat
/// it as a notice, not as proof.
/// </summary>
public abstract class ExtenderEvent
{
	internal ExtenderEvent() { }
}

public sealed class HostStartedEvent : ExtenderEvent
{
	internal HostStartedEvent() { }
}

public sealed class ClientStartedEvent : ExtenderEvent
{
	internal ClientStartedEvent() { }
}

public sealed class SceneLoadingEvent : ExtenderEvent
{
	internal SceneLoadingEvent( Scene scene ) => Scene = scene;
	public Scene Scene { get; }
}

public sealed class SceneLoadedEvent : ExtenderEvent
{
	internal SceneLoadedEvent( Scene scene ) => Scene = scene;
	public Scene Scene { get; }
}

public sealed class CollisionStartedEvent : ExtenderEvent
{
	internal CollisionStartedEvent( Collision collision ) => Collision = collision;
	public Collision Collision { get; }

	/// <summary>The two bodies' objects, for scripts that cannot name Collision. Either can be null.</summary>
	public GameObject Self => Collision.Self.Body?.GameObject;
	public GameObject Other => Collision.Other.Body?.GameObject;
}

public sealed class CollisionHitEvent : ExtenderEvent
{
	internal CollisionHitEvent( Collision collision ) => Collision = collision;
	public Collision Collision { get; }

	/// <summary>The two bodies' objects, for scripts that cannot name Collision. Either can be null.</summary>
	public GameObject Self => Collision.Self.Body?.GameObject;
	public GameObject Other => Collision.Other.Body?.GameObject;
}

public sealed class CollisionStoppedEvent : ExtenderEvent
{
	internal CollisionStoppedEvent( CollisionStop collision ) => Collision = collision;
	public CollisionStop Collision { get; }

	/// <summary>The two bodies' objects; either can be null.</summary>
	public GameObject Self => Collision.Self.Body?.GameObject;
	public GameObject Other => Collision.Other.Body?.GameObject;
}

/// <summary>
/// Scene-wide events for addon scripts, and a bus for an addon's own event types.
/// Call from the main thread.
/// </summary>
public static class Events
{
	public const int MaxSubscriptions = 512;

	internal static readonly EventHub Hub = new();

	/// <summary>
	/// Listen for events of type <typeparamref name="T"/>. <paramref name="id"/> is "addon.name"; registering the
	/// same id and type again replaces the old handler, so a hotloaded script never runs twice.
	/// Lower order runs first. With an <paramref name="owner"/>, the handler is dropped once the owner is destroyed.
	/// </summary>
	public static IDisposable On<T>( string id, Action<T> handler, int order = 0, IValid owner = null ) where T : class =>
		Hub.On( id, handler, order, owner );

	/// <summary>Remove every handler an addon registered.</summary>
	public static void Off( string addon ) => Hub.Off( addon );

	/// <summary>
	/// Send an addon's own event to its listeners and return how many ran. Extender events are refused.
	/// Delivery is local to this machine.
	/// </summary>
	public static int Publish<T>( T data ) where T : class
	{
		if ( data is ExtenderEvent )
			throw new InvalidOperationException( "Only the Extender raises Extender events." );

		return Hub.Raise( data );
	}
}

internal sealed class EventHub
{
	private sealed class Subscription : IDisposable
	{
		public List<Subscription> List;
		public string Id;
		public Type Type;
		public int Order;
		public Delegate Handler;
		public IValid Owner;
		public bool Removed;
		public bool Failed;
		public bool Game;

		public void Dispose()
		{
			Removed = true;
			List.Remove( this );
		}
	}

	private readonly List<Subscription> _all = new();

	internal EventHub() { }

	/// <summary>With <paramref name="game"/>, the host game's own: ahead of addons, and only the game can replace it.</summary>
	internal IDisposable On<T>( string id, Action<T> handler, int order, IValid owner, bool game = false ) where T : class
	{
		ExtenderIds.RequireId( id );
		if ( handler is null ) throw new ArgumentNullException( nameof( handler ) );

		_all.RemoveAll( x =>
		{
			var same = x.Id == id && x.Type == typeof( T ) && x.Game == game;
			if ( same ) x.Removed = true;
			return same || (x.Owner is not null && !x.Owner.IsValid);
		} );

		if ( !game && _all.Count( x => !x.Game ) >= Events.MaxSubscriptions )
			throw new InvalidOperationException( $"Too many event subscriptions ({Events.MaxSubscriptions})." );

		var added = new Subscription { List = _all, Id = id, Type = typeof( T ), Order = order, Handler = handler, Owner = owner, Game = game };
		var at = _all.FindIndex( x => game ? !x.Game || x.Order > order : !x.Game && x.Order > order );
		if ( at < 0 ) _all.Add( added );
		else _all.Insert( at, added );
		return added;
	}

	internal void Off( string addon )
	{
		ExtenderIds.RequireAddon( addon );
		foreach ( var x in _all.ToArray() )
		{
			if ( !x.Game && x.Id.StartsWith( addon + ".", StringComparison.Ordinal ) ) x.Dispose();
		}
	}

	internal bool HasListeners<T>()
	{
		foreach ( var x in _all )
		{
			if ( x.Type == typeof( T ) ) return true;
		}

		return false;
	}

	internal int Raise<T>( T data ) where T : class
	{
		if ( data is null || !HasListeners<T>() ) return 0;

		var ran = 0;

		// A snapshot, so a handler can subscribe or unsubscribe while we deliver.
		foreach ( var x in _all.ToArray() )
		{
			if ( x.Removed || x.Type != typeof( T ) ) continue;

			if ( x.Owner is not null && !x.Owner.IsValid )
			{
				x.Dispose();
				continue;
			}

			try
			{
				((Action<T>)x.Handler)( data );
				ran++;
			}
			catch ( Exception e )
			{
				// Once per handler: a broken one must not flood the console every physics step.
				if ( !x.Failed ) ExtenderLog.Warn( $"Event handler '{x.Id}' failed: {e.Message}" );
				x.Failed = true;
			}
		}

		return ran;
	}

	/// <summary>Raise an after-event, unless the host game switched them off.</summary>
	internal int After<T>( T data ) where T : class => HostOptions.AfterEvents ? Raise( data ) : 0;

	internal int Scenes<T>( T data ) where T : class => HostOptions.SceneEvents ? Raise( data ) : 0;

	internal void Reset() => _all.Clear();
}
