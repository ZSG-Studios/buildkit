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
			try { return current(); }
			catch ( Exception ex )
			{
				if ( !ex.Message.StartsWith( "The script closure is no longer current.", StringComparison.Ordinal ) ) throw;
			}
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

		return functions;
	}
}
