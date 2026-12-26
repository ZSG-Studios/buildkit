/// <summary>Reads where things are for the gates that work with places.</summary>
public static class CircuitPlace
{
	/// <summary>How often a gate looks again at something that moves, in seconds.</summary>
	public const double Interval = 0.05;

	/// <summary>
	/// Whether <paramref name="part"/> may know where the object it got through <paramref name="input"/> is.
	/// A player has to be in view of the part it came from or of this one, unless the server allows hidden
	/// players. Null when no physics query is left this tick: keep what was known.
	/// </summary>
	public static bool? Known( CircuitComponent part, string input, GameObject target )
	{
		if ( !target.IsValid() || target.IsDestroyed ) return false;
		if ( !CircuitSight.IsPlayer( target ) ) return true;

		var wire = part.WireInto( input );
		if ( wire is not null && wire.IsLive && wire.Source is CircuitComponent source )
		{
			var seen = Sees( source, target );
			if ( seen != false ) return seen;
		}
		return Sees( part, target );
	}

	// The Target Finder's rule: a clear line from the part to the middle of the player, whose own position is at the feet.
	static bool? Sees( CircuitComponent from, GameObject player )
	{
		if ( CircuitHost.Limits()?.AllowHiddenPlayers == true ) return true;
		if ( !CircuitHost.Hooks().Query( from ) ) return null;
		var trace = from.Scene.Trace.Ray( from.WorldPosition, player.WorldPosition + Vector3.Up * 36 ).IgnoreGameObjectHierarchy( from.GameObject ).Run();
		return !trace.StartedSolid && (!trace.Hit || trace.GameObject?.Root == player.Root);
	}

	/// <summary>
	/// Whether a position input is wired to an object that is gone or can't be seen, so its position means nothing.
	/// </summary>
	public static bool Lost( CircuitComponent part, string input )
	{
		var wire = part.WireInto( input );
		if ( wire is null ) return false;
		if ( !wire.IsLive || wire.Source is not CircuitComponent source ) return true;
		if ( wire.Combine != CircuitCombine.Single ) return false;

		var value = source.Output( wire.Output );
		if ( value is null ) return true;
		var first = value.First();
		if ( first is null ) return true;
		if ( first.Type != CircuitType.Entity ) return false;
		return !first.Entity.IsValid() || part.Input( input ).Vector == Vector3.Zero;
	}
}
