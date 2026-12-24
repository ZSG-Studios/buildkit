new SafeguardRequests().Bind();

/// <summary>Each live connection can trigger eight policy evaluations per second.</summary>
public sealed class SafeguardRequests : SafeguardMenuApi
{
	readonly Dictionary<Guid, int> counts = new();
	double reset;

	public void Bind()
	{
		SafeguardMenu.Hooks().Host = this;
	}

	public override string Handle( Connection caller, SafeguardRequest request )
	{
		if ( !Networking.IsHost || !SafeguardGrants.Online( caller ) ) return null;
		var now = RealTime.Now;
		if ( now >= reset || reset > now + 1 )
		{
			counts.Clear();
			reset = now + 1;
		}
		counts.TryGetValue( caller.Id, out var count );
		if ( count >= 9 ) return null;
		counts[caller.Id] = count + 1;
		if ( count == 8 ) return SafeguardMenu.Busy;
		return SafeguardUtilities.Handle( caller, request.Op, request.Target, request.Recipient, request.Key, request.Value );
	}
}
