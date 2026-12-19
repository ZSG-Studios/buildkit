//
// Host only: this file runs on the host and is never sent to clients.
// Every Align rule and action is decided here.
//

AlignHost.Current = new AlignServerHost();

/// <summary>
/// The host side of Align.
/// </summary>
public sealed class AlignServerHost : IAlignHost
{
	/// <inheritdoc />
	public string Probe( Connection caller, GameObject target )
	{
		if ( caller is null ) return "align.refuse.unavailable";
		if ( !target.IsValid() ) return "align.refuse.no_target";

		return null;
	}
}
