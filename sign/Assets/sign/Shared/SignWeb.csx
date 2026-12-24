/// <summary>
/// Fetches the text of an address for <c>{web}</c>. Only the Sandbox Extender part (extender/host.txt)
/// overrides it: scripts alone cannot make web requests.
/// </summary>
public class SignWebSource
{
	/// <summary>The latest text for the screen's address, "" while there is none.</summary>
	public virtual string Read( SignScreen screen, string address ) => "";
}

public sealed class SignWebHooks
{
	/// <summary>Set on the host when the Extender part has loaded.</summary>
	public SignWebSource Source { get; set; }
}

public static class SignWeb
{
	/// <summary>Longest fetched text, and the room a screen keeps for it.</summary>
	public const int Chars = 32;
	/// <summary>Longest address a design carries.</summary>
	public const int MaxAddress = 256;

	static readonly SignWebHooks hooks = new();

	public static SignWebHooks Hooks() => hooks;

	/// <summary>Whether this server runs the Extender part. The same on every machine.</summary>
	public static bool Available() => Game.TypeLibrary.GetType( "SignExtender" ) is not null;

	/// <summary>Fetched text as one line of at most <see cref="Chars"/> characters.</summary>
	public static string Line( string body )
	{
		if ( string.IsNullOrEmpty( body ) ) return "";
		var chars = body.Trim().Select( c => char.IsControl( c ) ? ' ' : c ).Take( Chars ).ToArray();
		return new string( chars ).TrimEnd();
	}
}
