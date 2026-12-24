//
// Host only. The Chip function table.
//

/// <summary>A library added from outside this folder's fixed list. An object, so a script reload keeps it.</summary>
public class CircuitChipExtension
{
	public virtual void Register( CircuitChipFunctions t ) { }
}

/// <summary>
/// Every library function chips may call, built once per script generation (one file per area,
/// each with a <c>Register</c> method). This table is the only way player code reaches the
/// engine: there is no reflection, no file access and no scripting access from a chip.
/// </summary>
public static class CircuitChipLibrary
{
	static readonly Dictionary<string, CircuitChipExtension> extensions = new();

	/// <summary>
	/// Adds an optional library, such as the web functions of the Extender part. The same name replaces it.
	/// A chip pasted or loaded as the first Circuit part compiles before the Extender part is there, so failed
	/// chips get another try.
	/// </summary>
	public static void Extend( string library, CircuitChipExtension extension )
	{
		extensions[library] = extension;
		CircuitChipSystem.State().LibraryForGeneration = null;
		CircuitChipSystem.ClearCache();
		CircuitChipSystem.RetryFailed();
	}

	/// <summary>
	/// Check a side-effect-free capture before trusting either set of compiled callbacks.
	/// Never probe or retry player code. Live machines keep their own state.
	/// </summary>
	public static CircuitChipFunctions Table()
	{
		var state = CircuitChipSystem.State();
		var current = state.LibraryForGeneration;
		if ( current is not null )
		{
			// The capture is harmless, so any failure means a reload made it stale. The engine words it several ways.
			try
			{
				var kept = current();
				if ( kept is not null && kept.All.All( x => x.Run is not null ) ) return kept;
			}
			catch ( Exception ) { }
		}

		var table = Build();
		CircuitChipSystem.ClearCache();
		state.LibraryForGeneration = () => table;
		return table;
	}

	static CircuitChipFunctions Build()
	{
		var functions = new CircuitChipFunctions();

		functions.Library = "core";
		CircuitChipCoreLib.Register( functions );
		functions.Library = "number";
		CircuitChipNumberLib.Register( functions );
		functions.Library = "string";
		CircuitChipStringLib.Register( functions );
		functions.Library = "vector";
		CircuitChipVectorLib.Register( functions );
		functions.Library = "angle";
		CircuitChipAngleLib.Register( functions );
		functions.Library = "array";
		CircuitChipArrayLib.Register( functions );
		functions.Library = "table";
		CircuitChipTableLib.Register( functions );
		functions.Library = "timer";
		CircuitChipTimerLib.Register( functions );
		functions.Library = "entity";
		CircuitChipEntityLib.Register( functions );
		functions.Library = "chat";
		CircuitChipChatLib.Register( functions );
		functions.Library = "hologram";
		CircuitChipHologramLib.Register( functions );
		functions.Library = "find";
		CircuitChipFindLib.Register( functions );
		functions.Library = "sound";
		CircuitChipSoundLib.Register( functions );
		functions.Library = "voice";
		CircuitChipVoiceLib.Register( functions );
		functions.Library = "drone";
		CircuitDroneLib.Register( functions );

		foreach ( var extension in extensions )
		{
			functions.Library = extension.Key;
			try { extension.Value.Register( functions ); }
			catch ( Exception e ) { Log.Warning( $"Circuit: chip library {extension.Key} did not load. {e.Message}" ); }
		}

		return functions;
	}
}
