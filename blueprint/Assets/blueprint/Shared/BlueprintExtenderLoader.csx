/// The Sandbox Extender part ships as text: a script naming a type nothing supplies disables its whole
/// Workshop addon. No .csx of this addon may name an Extender type.
public sealed class BlueprintExtenderLoader
{
	/// <summary>
	/// Loads the host part when this machine is the host and the Extender is running; otherwise does nothing.
	/// Safe to call often.
	/// </summary>
	public static void Load()
	{
		if ( !Game.IsPlaying || !Networking.IsHost || Game.TypeLibrary.GetType( "Buildkit.Extender.Addons" ) is null ) return;

		const string name = "blueprint_extender/Host.server.csx";
		// The part declares this class, so its presence says the part is loaded.
		if ( Game.TypeLibrary.GetType( "BlueprintExtenderHost" ) is not null ) return;
		if ( Game.Scripting.Globals.Get<bool>( "failed:" + name, false ) ) return;

		var reason = "";
		try
		{
			// A plain loop: the load may have replaced this script, and the engine then refuses a lambda.
			foreach ( var x in Game.Scripting.LoadFile( name, FileSystem.Mounted.ReadAllText( "blueprint/extender/host.txt" ) ).Diagnostics )
				if ( reason == "" && x.FilePath == name ) reason = x.ToString();
			if ( reason == "" && Game.TypeLibrary.GetType( "BlueprintExtenderHost" ) is not null ) return;

			if ( reason == "" ) reason = "No error names it.";
			// RemoveFile is refused while a script runs. An empty file takes the part's classes and errors out too.
			Game.Scripting.LoadFile( name, "// This part did not load." );
		}
		catch ( System.Exception e )
		{
			if ( reason == "" ) reason = e.Message;
		}

		Game.Scripting.Globals.Set( "failed:" + name, true );
		Log.Warning( $"Blueprint: Extender part {name} did not load. {reason}" );
	}
}
