//
// Host only: this file runs on the host and is never sent to clients.
// Every Align rule and action is decided here. Startup code below plugs it into AlignHost.
//

AlignHost.Hooks().Probe = ( Connection caller, GameObject target ) => AlignServerHost.Probe( caller, target );

/// <summary>
/// The host side of Align.
/// </summary>
public static class AlignServerHost
{
	/// <summary>
	/// Whether <paramref name="caller"/> may use Align on <paramref name="target"/>: null, or a refusal reason code.
	/// </summary>
	public static string Probe( Connection caller, GameObject target )
	{
		if ( caller is null ) return "align.refuse.unavailable";
		if ( !target.IsValid() ) return "align.refuse.no_target";

		return null;
	}
}
