/// <summary>One rate limit per host scene for vehicle and motion diagnostics.</summary>
public sealed class SafeguardGuardLog
{
	readonly Dictionary<string, double> logged = new();
	public void Report( string key, string message )
	{
		if ( logged.TryGetValue( key, out var until ) && RealTime.Now < until ) return;
		if ( logged.Count >= 512 ) logged.Clear();
		logged[key] = RealTime.Now + 5;
		Log.Info( $"[safeguard.physics] {message}" );
	}
}
