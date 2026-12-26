/// <summary>
/// Whether a part may know where somebody is. The Target Finder's rule for every wire: without the server's
/// AllowHiddenPlayers, a player's place reaches a part only while a clear line leads to them, within the finder's range.
/// </summary>
public static class CircuitSight
{
	/// <summary>Whether this object is a player's own, or something they carry.</summary>
	public static bool IsPlayer( GameObject target ) =>
		target.IsValid() && (target.Tags.Has( "player" ) || target.GetComponentInParent<Player>( true ).IsValid());

	static GameObject Subject( CircuitValue value )
	{
		if ( value is null || value.Type != CircuitType.Entity && value.Type != CircuitType.Array ) return null;
		var first = value.First();
		return first is not null && first.Type == CircuitType.Entity ? first.Entity : null;
	}

	/// <summary>Whether <paramref name="value"/> as <paramref name="type"/> is where an object is or faces,
	/// so it changes without anybody sending it.</summary>
	public static bool Moves( CircuitValue value, CircuitType type ) =>
		(type == CircuitType.Vector || type == CircuitType.Angle) && Subject( value ).IsValid();

	/// <summary>Host only: 1 when <paramref name="part"/> may know where the player is, 0 when not, and -1 when the
	/// physics budget of this tick is spent, so the caller keeps what it had.</summary>
	public static int Sees( CircuitComponent part, GameObject player )
	{
		var limits = CircuitHost.Limits();
		if ( limits is null || !part.IsValid() || !player.IsValid() ) return 0;
		if ( limits.AllowHiddenPlayers ) return 1;

		var root = player.Root;
		var origin = part.WorldPosition;
		var reach = CircuitPhysics.Range( limits.FinderMaxRange > 0 ? limits.FinderMaxRange : float.MaxValue );
		if ( root.WorldPosition.Distance( origin ) > reach ) return 0;
		if ( !CircuitHost.Hooks().Query( part ) ) return -1;
		var trace = part.Scene.Trace.Ray( origin, root.WorldPosition ).IgnoreGameObjectHierarchy( part.GameObject ).Run();
		return trace.StartedSolid || trace.Hit && trace.GameObject?.Root != root ? 0 : 1;
	}

	/// <summary>
	/// <paramref name="value"/> as a wire from <paramref name="source"/> to <paramref name="target"/> delivers it.
	/// It is enough that one of them sees the player. Null: not known this tick, keep the last value.
	/// </summary>
	public static CircuitValue Convert( CircuitComponent source, CircuitComponent target, CircuitValue value, CircuitType type )
	{
		if ( !Moves( value, type ) ) return value.To( type );

		var subject = Subject( value );
		if ( IsPlayer( subject ) )
		{
			var sees = source.IsValid() ? Sees( source, subject ) : 0;
			if ( sees != 1 && target != source )
			{
				var other = Sees( target, subject );
				sees = other == 1 ? 1 : Math.Min( sees, other );
			}
			if ( sees < 0 ) return null;
			if ( sees == 0 ) return CircuitValue.Default( type );
		}
		return value.First().Placed( type );
	}
}
