/// <summary>Host session counts only. No scene, component or listener references.</summary>
public sealed class CircuitSoundLoopBudget
{
	readonly Dictionary<Guid, int> counts = new();
	int total;

	// Use one second's allowance as the number of concurrent looping emitters.
	// As in the start windows, nonpositive owner and total limits are unlimited.
	public bool Fits( Guid owner, CircuitComponentLimits limits, bool existing )
	{
		counts.TryGetValue( owner, out var count );
		var extra = existing ? 0 : 1;
		return (!existing || count > 0) && limits.SoundsPerSecond > 0 &&
			(limits.SoundsPerPlayerPerSecond <= 0 || count + extra <= limits.SoundsPerPlayerPerSecond) &&
			(limits.SoundsPerSecondTotal <= 0 || total + extra <= limits.SoundsPerSecondTotal);
	}

	public void Take( Guid owner )
	{
		counts.TryGetValue( owner, out var count );
		counts[owner] = count + 1;
		total++;
	}

	public void Release( Guid owner )
	{
		if ( !counts.TryGetValue( owner, out var count ) ) return;
		if ( count == 1 ) counts.Remove( owner );
		else counts[owner] = count - 1;
		total--;
	}
}
