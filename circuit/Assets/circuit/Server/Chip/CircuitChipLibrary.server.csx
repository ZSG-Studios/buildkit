//
// Host only. The Chip function table.
//

/// <summary>
/// Every library function chips may call, built once per script generation (one file per area,
/// each with a <c>Register</c> method). This table is the only way player code reaches the
/// engine: there is no reflection, no file access and no scripting access from a chip.
/// </summary>
public static class CircuitChipLibrary
{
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

	/// <summary>What to tell a chip that calls a function Circuit no longer has; null for every other name.</summary>
	public static string Removed( string name )
	{
		if ( name is "httpRequest" or "httpCanRequest" or "httpPending" or "httpStatus" or "httpBody" or "httpError" )
			return $"{name}() was removed from Circuit: a chip can no longer read web pages. Take it out of the program.";
		if ( name is "voiceCommand" or "voiceMatched" )
			return $"{name}() was removed from Circuit, with the Microphone. Take it out of the program.";
		return null;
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
		functions.Library = "drone";
		CircuitDroneLib.Register( functions );

		return functions;
	}
}
