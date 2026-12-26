new CircuitFilterService().Publish();

/// <summary>Player Filters as a host service, for an addon that may not name Circuit's types.</summary>
public sealed class CircuitFilterService
{
	public void Publish()
	{
		System.Func<GameObject, GameObject, bool> passes = ( filter, candidate ) => CircuitFilters.Passes( filter, candidate );
		Game.Scripting.Globals.Set( "buildkit.circuit.v1.filter", passes );
	}
}
