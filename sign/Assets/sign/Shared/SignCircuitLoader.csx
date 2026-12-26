/// <summary>
/// The Circuit piece names Circuit's types, and the engine disables a whole addon when one of its scripts
/// names a type nothing supplies. So it ships as text in sign/circuit and is loaded only once Circuit is
/// there. Nothing here may name a Circuit type.
/// </summary>
public sealed class SignCircuitLoader
{
	// A script's static field must be readonly, so the clock sits in a one-slot array.
	static readonly float[] next = new float[1];

	/// <summary>Host only; clients receive the Circuit piece from the host. Every screen asks, a few times a minute at most.</summary>
	public static void Poll()
	{
		if ( !Game.IsPlaying || !Networking.IsHost || (Time.Now < next[0] && next[0] - Time.Now <= 2f) ) return;
		next[0] = Time.Now + 2f;
		Load();
	}

	public static void Load()
	{
		if ( !Game.IsPlaying || !Networking.IsHost ) return;
		if ( Game.TypeLibrary.GetType( "SignCircuitInstallerBridge" ) is null )
		{
			// Circuit may arrive after Sign. A Circuit that did not fit is not tried again in this scene.
			if ( Game.TypeLibrary.GetType( "CircuitExtensions" ) is null ) return;
			if ( Game.Scripting.Globals.Get<Scene>( "sign.circuit.failed.scene", null ) == Game.ActiveScene ) return;
			if ( Add( "sign_circuit/SignCircuit.csx", "sign/circuit/SignCircuit.txt" ) )
				Add( "sign_circuit/SignCircuitInstaller.server.csx", "sign/circuit/SignCircuitInstaller.txt" );
		}
		// Makes the installer's scene object again after a map change. Nothing is stored: a script rebuild
		// gives these classes new types.
		Bridge()?.Start();
	}

	/// <summary>Gives one screen its Circuit ports now. False without Circuit.</summary>
	public static bool Attach( GameObject screen )
	{
		Load();
		return Bridge()?.Attach( screen ) ?? false;
	}

	static SignCircuitBridge Bridge()
		=> Game.TypeLibrary.GetType( "SignCircuitInstallerBridge" ) is null ? null
			: Game.TypeLibrary.Create<SignCircuitBridge>( "SignCircuitInstallerBridge" );

	// A Circuit that no longer fits leaves nothing behind, and Sign carries on without it.
	static bool Add( string name, string source )
	{
		var reason = "";
		try
		{
			// A plain loop: the load may have replaced this script, and the engine then refuses a lambda.
			foreach ( var x in Game.Scripting.LoadFile( name, FileSystem.Mounted.ReadAllText( source ) ).Diagnostics )
				if ( reason == "" && x.FilePath == name ) reason = x.ToString();
			if ( reason == "" ) return true;

			// RemoveFile is refused while a script runs. An empty file takes the piece's classes and errors out too.
			Game.Scripting.LoadFile( name, "// This part did not load." );
		}
		catch ( System.Exception e )
		{
			if ( reason == "" ) reason = e.Message;
		}
		Game.Scripting.Globals.Set<Scene>( "sign.circuit.failed.scene", Game.ActiveScene );
		Log.Warning( $"Sign: Circuit support did not load. {reason}" );
		return false;
	}
}

/// <summary>What Sign calls in the Circuit piece. The loader may not name its types.</summary>
public class SignCircuitBridge
{
	public virtual void Start() { }
	public virtual bool Attach( GameObject screen ) => false;
}
