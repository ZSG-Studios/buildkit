/// <summary>
/// Loads Stack's optional Sandbox Extender part. It ships as text: a script naming a type nothing
/// supplies disables its whole Workshop addon, so no .csx of Stack names a Buildkit.Extender type.
/// Host only. See extender/Docs/AddonLoader.md.
/// </summary>
public static class StackExtenderLoader
{
	private const string Part = "stack_extender/Host.server.csx";

	private static readonly StackExtenderState state = new();

	/// <summary>
	/// Put the server owner's limits, if the Extender part gave any, into <paramref name="policy"/>. Call it
	/// before reading the policy.
	/// </summary>
	public static void Apply( StackPolicy policy )
	{
		Load();
		state.Limits?.Apply( policy );
	}

	/// <summary>The Extender part's choices. An object, not a delegate: a script reload keeps it.</summary>
	public static void Use( StackExtenderLimits limits ) => state.Limits = limits;

	/// <summary>
	/// Look for the Extender once and load the part. The Extender is the running game, so its types are
	/// there from the start or never.
	/// </summary>
	public static void Load()
	{
		if ( state.Looked || !Game.IsPlaying || !Networking.IsHost ) return;
		state.Looked = true;

		if ( Game.TypeLibrary.GetType( "Buildkit.Extender.Addons" ) is null ) return;
		if ( Game.TypeLibrary.GetType( "StackExtenderHost" ) is not null ) return;
		if ( Game.Scripting.Globals.Get<bool>( "failed:" + Part, false ) ) return;

		var reason = "";
		try
		{
			// A plain loop: the load may have replaced this script, and the engine then refuses a lambda.
			foreach ( var x in Game.Scripting.LoadFile( Part, FileSystem.Mounted.ReadAllText( "stack/extender/host.txt" ) ).Diagnostics )
				if ( reason == "" && x.FilePath == Part ) reason = x.ToString();
			if ( reason == "" && Game.TypeLibrary.GetType( "StackExtenderHost" ) is not null ) return;

			if ( reason == "" ) reason = "No error names it.";
			// RemoveFile is refused while a script runs. An empty file takes the part's classes and errors out too.
			Game.Scripting.LoadFile( Part, "// This part did not load." );
		}
		catch ( System.Exception e )
		{
			if ( reason == "" ) reason = e.Message;
		}

		Game.Scripting.Globals.Set( "failed:" + Part, true );
		Log.Warning( $"Stack: Extender part {Part} did not load. {reason}" );
	}
}

/// <summary>Limits a server owner set outside server code.</summary>
public class StackExtenderLimits
{
	public virtual void Apply( StackPolicy policy ) { }
}

/// <summary>Whether this script lifetime has looked for the Extender, and what its part gave.</summary>
public sealed class StackExtenderState
{
	public bool Looked { get; set; }

	public StackExtenderLimits Limits { get; set; }
}
