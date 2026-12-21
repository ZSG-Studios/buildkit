/// <summary>Fold only this target's admitted wires in saved list order, never in event order.</summary>
public static class CircuitAggregate
{
	public static bool Apply( CircuitComponent target, string input, int mode )
	{
		var port = target.Ports.FindInput( input );
		if ( !CircuitCombine.Valid( mode, port ) ) return false;
		var found = false;
		double result = 0;
		foreach ( var wire in target.Wires )
		{
			if ( wire is null || !string.Equals( wire.Input, input, StringComparison.OrdinalIgnoreCase ) ||
				!wire.IsLive || wire.Source is not CircuitComponent source ) continue;
			var value = source.Output( wire.Output );
			if ( wire.Combine != mode || value is null ||
				(value.Type != CircuitType.Bool && value.Type != CircuitType.Number) )
			{
				result = 0;
				break;
			}
			var number = port.Type == CircuitType.Bool ? (value.IsOn ? 1.0 : 0.0) : value.Number;
			if ( !found ) result = number;
			else if ( mode == CircuitCombine.Sum ) result += number;
			else if ( mode == CircuitCombine.Min || mode == CircuitCombine.All ) result = Math.Min( result, number );
			else result = Math.Max( result, number );
			found = true;
		}
		if ( !double.IsFinite( result ) ) result = 0;
		if ( port.Value.Number == result ) return false;
		port.Value = port.Type == CircuitType.Bool ? CircuitValue.Of( result != 0 ) : CircuitValue.Of( result );
		return true;
	}

	public static string Modes( CircuitComponent target )
	{
		List<string> rows = null;
		foreach ( var wire in target.Wires )
		{
			if ( wire is null || wire.Combine == CircuitCombine.Single || !wire.IsLive ) continue;
			var port = target.Ports.FindInput( wire.Input );
			if ( !CircuitCombine.Valid( wire.Combine, port ) ) continue;
			rows ??= new List<string>();
			var row = port.Id + "=" + wire.Combine;
			if ( !rows.Contains( row ) ) rows.Add( row );
		}
		return rows is null ? "" : string.Join( " ", rows );
	}
}
