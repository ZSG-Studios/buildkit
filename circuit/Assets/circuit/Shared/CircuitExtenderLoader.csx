//
// Loads Circuit's Sandbox Extender parts.
//

/// <summary>
/// The parts that use the Sandbox Extender ship as text in circuit/extender: a script naming a type nothing supplies
/// disables its whole Workshop addon, so no .csx of Circuit may name an Extender type. Without the Extender
/// nothing is loaded. See extender/Docs/AddonLoader.md.
/// </summary>
public static class CircuitExtenderLoader
{
	/// <summary>
	/// Host only: clients receive the shared part from the host. A part that is loaded, or that failed, is left
	/// alone, so this may be called often. Call it last: the rest of the call still runs in the old script
	/// generation, where a chip can't compile.
	/// </summary>
	public static void Load()
	{
		if ( !Networking.IsHost || Game.TypeLibrary.GetType( "Buildkit.Extender.Addons" ) is null ) return;
		Add( "CircuitExtenderShared", "circuit_extender/Shared.csx", "circuit/extender/shared.txt" );
		Add( "CircuitExtenderHost", "circuit_extender/Host.server.csx", "circuit/extender/host.txt" );
		if ( Game.TypeLibrary.GetType( "Buildkit.Extender.GameKeys" ) is not null )
			Add( "CircuitExtenderKeys", "circuit_extender/Keys.csx", "circuit/extender/keys.txt" );
		// Its own file: an Extender without the type loses damage only.
		if ( Game.TypeLibrary.GetType( "Buildkit.Extender.ScriptDamageable" ) is not null )
			Add( "CircuitExtenderHits", "circuit_extender/Damage.server.csx", "circuit/extender/damage.txt" );
	}

	/// <summary>Scripts were reloaded: a part that failed gets another try.</summary>
	public static void Retry()
	{
		foreach ( var name in new[] { "Shared.csx", "Host.server.csx", "Keys.csx", "Damage.server.csx" } )
			Game.Scripting.Globals.Set( "failed:circuit_extender/" + name, false );
	}

	// marker is a class the part declares: it says whether the part is loaded.
	static void Add( string marker, string name, string text )
	{
		if ( Game.TypeLibrary.GetType( marker ) is not null ) return;
		if ( Game.Scripting.Globals.Get<bool>( "failed:" + name, false ) ) return;
		var reason = "";
		try
		{
			// A plain loop: the load may have replaced this script, and the engine then refuses a lambda.
			foreach ( var x in Game.Scripting.LoadFile( name, FileSystem.Mounted.ReadAllText( text ) ).Diagnostics )
				if ( reason == "" && x.FilePath == name ) reason = x.ToString();
			if ( reason == "" && Game.TypeLibrary.GetType( marker ) is not null ) return;

			if ( reason == "" ) reason = "No error names it.";
			// RemoveFile is refused while a script runs. An empty file takes the part's classes and errors out too.
			Game.Scripting.LoadFile( name, "// This part did not load." );
		}
		catch ( System.Exception e )
		{
			if ( reason == "" ) reason = e.Message;
		}

		Game.Scripting.Globals.Set( "failed:" + name, true );
		Log.Warning( $"Circuit: Extender part {name} did not load. {reason}" );
	}
}
