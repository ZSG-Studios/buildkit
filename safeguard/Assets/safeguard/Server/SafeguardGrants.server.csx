/// <summary>Host session grants, independently timed and bounded for each owner or root.</summary>
public sealed class SafeguardGrants
{
	readonly List<SafeguardRecipient> recipients = new();
	double last;

	public static bool Narrow( SafeguardAction action ) =>
		action == SafeguardAction.AxisLocks || action == SafeguardAction.Collisions || action == SafeguardAction.Keypad;

	public static bool Online( Connection actor ) =>
		actor != null && actor.Id != Guid.Empty && Connection.Find( actor.Id ) == actor;

	public bool Refresh( double now, int limit )
	{
		if ( !double.IsFinite( now ) || now < last || limit < 0 || limit > 64 ) return false;
		last = now;
		for ( var i = recipients.Count - 1; i >= 0; i-- )
		{
			var entry = recipients[i];
			if ( entry.Expired( now ) || !Online( entry.Actor ) ||
				entry.Id != entry.Actor.Id ) recipients.RemoveAt( i );
		}
		if ( recipients.Count > limit ) recipients.RemoveRange( limit, recipients.Count - limit );
		return true;
	}

	public bool Change( Connection actor, SafeguardAction action, bool allow, double now, int seconds, int limit )
	{
		if ( actor == null || !Narrow( action ) ) return false;
		if ( allow && (!Online( actor ) || seconds < 1 || seconds > 86400 ||
			!Refresh( now, limit ) || now + seconds <= now) ) return false;
		var entry = recipients.FirstOrDefault( x => x.Actor == actor );
		if ( entry == null )
		{
			if ( !allow || recipients.Count >= limit ) return false;
			entry = new SafeguardRecipient { Actor = actor, Id = actor.Id };
			recipients.Add( entry );
		}
		var until = allow ? now + seconds : 0;
		if ( action == SafeguardAction.AxisLocks ) entry.Locks = until;
		else if ( action == SafeguardAction.Collisions ) entry.Collisions = until;
		else entry.Keypad = until;
		if ( entry.Expired( last ) ) recipients.Remove( entry );
		return true;
	}

	/// <summary>Snapshot active grants only, rounded up to the next whole second.</summary>
	public void Append( List<string> lines, string scope, double now, int limit )
	{
		if ( !Refresh( now, limit ) ) return;
		foreach ( var entry in recipients )
		{
			var prefix = $"{scope}.{entry.Id:D}.";
			if ( entry.Keypad > now ) lines.Add( prefix + "keypad=" + (int)Math.Ceiling( entry.Keypad - now ) );
			if ( entry.Locks > now ) lines.Add( prefix + "locks=" + (int)Math.Ceiling( entry.Locks - now ) );
			if ( entry.Collisions > now ) lines.Add( prefix + "collisions=" + (int)Math.Ceiling( entry.Collisions - now ) );
		}
	}

	public bool Allows( Connection actor, SafeguardAction action, double now, int limit )
	{
		if ( !Narrow( action ) || !Refresh( now, limit ) ) return false;
		foreach ( var entry in recipients )
		{
			if ( entry.Actor != actor ) continue;
			if ( action == SafeguardAction.Keypad ) return entry.Keypad > now;
			return (action == SafeguardAction.AxisLocks ? entry.Locks : entry.Collisions) > now;
		}
		return false;
	}
}
