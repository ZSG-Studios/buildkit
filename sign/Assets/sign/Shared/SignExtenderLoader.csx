/// <summary>
/// Extender parts ship as text: a script naming a type nothing supplies disables its whole Workshop addon.
/// No .csx of this addon may name an Extender type (extender/Docs/AddonLoader.md). The tool and placed
/// screens call <see cref="Load"/> when they start.
/// </summary>
public sealed class SignExtenderLoader
{
	// Host only: clients receive the shared part from the host. Safe to call often.
	public static void Load()
	{
		if ( !Game.IsPlaying || !Networking.IsHost || Game.TypeLibrary.GetType( "Buildkit.Extender.Addons" ) is null ) return;
		Add( "SignExtender", "sign_extender/Shared.csx", "sign/extender/shared.txt" );
		Add( "SignExtenderHost", "sign_extender/Host.server.csx", "sign/extender/host.txt" );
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
		Log.Warning( $"Sign: Extender part {name} did not load. {reason}" );
	}
}
