//
// Host only. The Chip function table.
//

/// <summary>
/// Every library function chips may call, built once from the library files (one per area,
/// each with a <c>Register</c> method). This table is the only way player code reaches the
/// engine: there is no reflection, no file access and no scripting access from a chip.
/// </summary>
public static class CircuitChipLibrary
{
	static readonly CircuitChipFunctions table = Build();

	/// <summary>
	/// The function table.
	/// </summary>
	public static CircuitChipFunctions Table() => table;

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

		return functions;
	}
}
