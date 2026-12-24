using System;
using Sandbox;

namespace Buildkit.Extender;

/// <summary>Hear when a networked object changes owner, which scripts cannot listen for.</summary>
public static class ObjectEvents
{
	/// <summary>
	/// Call <paramref name="changed"/> with the new and previous owner. It lasts as long as the object, on this
	/// machine only. The same id on the same object replaces the old handler.
	/// </summary>
	public static void OnOwnerChanged( string id, GameObject target, Action<Connection, Connection> changed )
	{
		ExtenderIds.RequireId( id );
		if ( !target.IsValid() ) throw new ArgumentException( "The object no longer exists." );
		if ( changed is null ) throw new ArgumentNullException( nameof( changed ) );

		target.GetOrAddComponent<ExtenderObjectListener>().Handlers[id] = changed;
	}
}

internal sealed class ExtenderObjectListener : Component, IGameObjectNetworkEvents
{
	internal readonly System.Collections.Generic.Dictionary<string, Action<Connection, Connection>> Handlers = new();

	void IGameObjectNetworkEvents.NetworkOwnerChanged( Connection newOwner, Connection previousOwner )
	{
		foreach ( var (id, changed) in new System.Collections.Generic.Dictionary<string, Action<Connection, Connection>>( Handlers ) )
		{
			try { changed( newOwner, previousOwner ); }
			catch ( Exception e ) { ExtenderLog.Warn( $"Owner handler '{id}' failed: {e.Message}" ); }
		}
	}
}
