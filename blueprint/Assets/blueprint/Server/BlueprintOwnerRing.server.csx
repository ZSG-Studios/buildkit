//
// Generated from shared/server/OwnerRing.server.csx.tmpl by tools/Sync-Shared.ps1. Edit the template, not this file.
// Host only: lives in blueprint/Assets/blueprint/Server and is never sent to clients.
//

/// <summary>
/// A fair turn order over owners for Blueprint's host: each step starts with the owner after the
/// last one served, so no owner waits more than one round. An owner joins when it has work and
/// leaves when its queue empties.
/// <para>
/// Serve with <c>At( 0 )</c>: <see cref="Served"/> moves the start past that owner, so the next
/// <c>At( 0 )</c> is the following owner. (Don't combine <c>At( i )</c> with i++ and
/// <see cref="Served"/> in one loop: Served already moves the start, so that would skip owners.)
/// </para>
/// <example><code>
/// for ( var turns = ring.Count; turns &gt; 0 &amp;&amp; ring.Count &gt; 0 &amp;&amp; budget.Has(); turns-- )
/// {
///     var owner = ring.At( 0 );
///     // ...one item (or one owner's share) for owner...
///     ring.Served( owner );
///     if ( QueueOf( owner ).Count == 0 ) ring.Remove( owner );
/// }
/// </code></example>
/// An owner that can't take a turn this step (its own cap is used up) is passed with
/// <see cref="Served"/> too, so it goes to the back.
/// </summary>
public sealed class BlueprintOwnerRing
{
	readonly List<Guid> owners = new();
	readonly HashSet<Guid> set = new();
	int next;

	/// <summary>
	/// Owners in the ring.
	/// </summary>
	public int Count => owners.Count;

	/// <summary>
	/// Whether <paramref name="owner"/> is in the ring.
	/// </summary>
	public bool Contains( Guid owner ) => set.Contains( owner );

	/// <summary>
	/// Adds <paramref name="owner"/> (last in the current round). False when it was already there.
	/// </summary>
	public bool Add( Guid owner )
	{
		if ( !set.Add( owner ) ) return false;
		if ( next == 0 ) owners.Add( owner );
		else
		{
			// The logical tail is immediately before the current head.
			owners.Insert( next, owner );
			next++;
		}
		return true;
	}

	/// <summary>
	/// Removes <paramref name="owner"/>, keeping everyone else's order. False when it wasn't there.
	/// </summary>
	public bool Remove( Guid owner )
	{
		if ( !set.Remove( owner ) ) return false;
		var index = owners.IndexOf( owner );
		owners.RemoveAt( index );
		if ( index < next ) next--;
		if ( next >= owners.Count ) next = 0;
		return true;
	}

	/// <summary>
	/// The owner <paramref name="i"/> places after the start of this round (0 is the next to serve).
	/// Guid.Empty when the ring is empty.
	/// </summary>
	public Guid At( int i )
	{
		if ( owners.Count == 0 ) return Guid.Empty;
		var index = ( next + i ) % owners.Count;
		if ( index < 0 ) index += owners.Count;
		return owners[index];
	}

	/// <summary>
	/// Records that <paramref name="owner"/> was served: the round now starts after it.
	/// </summary>
	public void Served( Guid owner )
	{
		var index = owners.IndexOf( owner );
		if ( index >= 0 ) next = ( index + 1 ) % owners.Count;
	}

	/// <summary>
	/// Empties the ring.
	/// </summary>
	public void Clear()
	{
		owners.Clear();
		set.Clear();
		next = 0;
	}
}
