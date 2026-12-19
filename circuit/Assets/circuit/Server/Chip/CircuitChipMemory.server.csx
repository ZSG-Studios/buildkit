//
// Host only. Part of the Chip runtime.
//

/// <summary>
/// Measures how much a chip's program keeps alive between runs, in cells: every array entry and
/// table entry is one cell, and every string one cell plus one per 16 characters (table keys
/// too). Everything reachable from the chip's globals, $X snapshots and changed() values counts;
/// an array or table reached twice counts once, a string stored twice counts twice (scripts can't
/// tell string objects apart: <c>==</c> on objects compares text, and ReferenceEqualityComparer and
/// RuntimeHelpers are unavailable; counting equal text once would let a chip keep many real copies). A chip over
/// the policy's MaxChipMemoryCells halts.
///
/// Measuring walks the values, so it isn't done after every run: only once the ops spent since
/// the last measure could have built as many cells as the last measure found (every op that
/// copies or builds data is charged at least one op per 16 cells). That keeps the walk's cost
/// in proportion to the work the chip paid for, while a chip can't get far past the budget
/// before it is caught.
/// </summary>
public static class CircuitChipMemory
{
	/// <summary>
	/// How many cells one op may build at most (clone, add and keys charge one op per 16 entries).
	/// </summary>
	public const int CellsPerOp = 16;

	/// <summary>
	/// The fewest ops between two measures.
	/// </summary>
	public const int MinOpsBetween = 64;

	/// <summary>
	/// The cells one string takes.
	/// </summary>
	public static int Cells( string text ) => 1 + text.Length / 16;

	/// <summary>
	/// Whether <paramref name="runtime"/> has spent enough ops since its last measure to measure again.
	/// </summary>
	public static bool Due( CircuitChipRuntime runtime )
	{
		var need = Math.Max( MinOpsBetween, runtime.Memory / CellsPerOp );
		return runtime.OpsSinceMeasure >= need;
	}

	/// <summary>
	/// The cells reachable from <paramref name="runtime"/>'s kept values, counting no further than
	/// just past <paramref name="limit"/>.
	/// </summary>
	public static int Measure( CircuitChipRuntime runtime, int limit )
	{
		var seen = new HashSet<object>();
		var pending = new List<object>();
		var total = 0;

		Push( runtime.Globals, pending );
		Push( runtime.Previous, pending );
		Push( runtime.Sites, pending );

		while ( pending.Count > 0 && total <= limit )
		{
			var value = pending[pending.Count - 1];
			pending.RemoveAt( pending.Count - 1 );

			if ( value is string text )
			{
				total += Cells( text );
				continue;
			}

			if ( value is CircuitChipArray array )
			{
				if ( !seen.Add( array ) ) continue;

				total += 1 + array.Count;
				foreach ( var item in array.Items )
				{
					if ( item is string || item is CircuitChipArray || item is CircuitChipTable ) pending.Add( item );
				}

				continue;
			}

			if ( value is CircuitChipTable table )
			{
				if ( !seen.Add( table ) ) continue;

				total += 1;
				foreach ( var key in table.Keys )
				{
					total += Cells( key );
					if ( table.Fields.TryGetValue( key, out var item ) && (item is string || item is CircuitChipArray || item is CircuitChipTable) ) pending.Add( item );
				}
			}
		}

		return total;
	}

	/// <summary>
	/// Measures <paramref name="runtime"/> if it is due. Returns why the chip must stop (it keeps
	/// more than MaxChipMemoryCells), or null.
	/// </summary>
	public static string Check( CircuitChipRuntime runtime )
	{
		var limit = runtime.Policy.MaxChipMemoryCells;
		if ( limit <= 0 || !Due( runtime ) ) return null;

		runtime.OpsSinceMeasure = 0;
		runtime.Memory = Measure( runtime, limit );
		return runtime.Memory > limit ? $"Memory quota exceeded (more than {limit} cells kept)" : null;
	}

	static void Push( object[] values, List<object> pending )
	{
		if ( values is null ) return;

		foreach ( var value in values )
		{
			if ( value is string || value is CircuitChipArray || value is CircuitChipTable ) pending.Add( value );
		}
	}
}
