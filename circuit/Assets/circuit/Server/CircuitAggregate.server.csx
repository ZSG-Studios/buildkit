/// <summary>Fold only this target's admitted wires in saved list order, never in event order.</summary>
public static class CircuitAggregate
{
	// Restored sources can resolve after attachment. A live but incompatible contributor
	// must invalidate the fold rather than silently dropping a vote from All.
	public static CircuitValue Reading( CircuitComponent target, CircuitWire wire )
	{
		if ( !wire.IsLive || wire.Source is not CircuitComponent source || source.Scene != target.Scene ) return null;
		var output = source.Ports.FindOutput( wire.Output );
		return output?.Value is null || !CircuitPort.Compatible( output, target.Ports.FindInput( wire.Input ) ) ? null : output.Value;
	}

	/// <summary>Whether this input's result can change by something moving, without any source sending.</summary>
	public static bool Moves( CircuitComponent target, string input, int mode )
	{
		var port = target.Ports.FindInput( input );
		if ( port is null || port.Any ) return false;
		var place = port.Type == CircuitType.Vector || port.Type == CircuitType.Angle;
		if ( !place && mode != CircuitCombine.Nearest ) return false;
		foreach ( var wire in target.Wires )
		{
			if ( wire is null || !string.Equals( wire.Input, input, StringComparison.OrdinalIgnoreCase ) ) continue;
			var value = Reading( target, wire );
			if ( place ? CircuitSight.Moves( value, port.Type ) : value?.IsOn == true ) return true;
		}
		return false;
	}

	public static bool Apply( CircuitComponent target, string input, int mode )
	{
		var port = target.Ports.FindInput( input );
		if ( !CircuitCombine.Valid( mode, port ) ) return false;
		if ( mode <= CircuitCombine.Max && CircuitTypes.IsNative( port.Type ) ) return Numbers( target, port, input, mode );

		var wires = new List<CircuitWire>();
		foreach ( var wire in target.Wires )
		{
			if ( wire is null || !string.Equals( wire.Input, input, StringComparison.OrdinalIgnoreCase ) || !wire.IsLive ) continue;
			if ( wire.Combine != mode || Reading( target, wire ) is null ) return Store( port, port.Empty );
			wires.Add( wire );
		}
		var result = Folded( target, port, wires, mode );
		// The physics budget was spent before every place was known. The next look settles it.
		return result is not null && Store( port, result );
	}

	static bool Store( CircuitPort port, CircuitValue value )
	{
		if ( port.Value.Same( value ) ) return false;
		port.Value = value;
		return true;
	}

	static CircuitValue Folded( CircuitComponent target, CircuitPort port, List<CircuitWire> wires, int mode )
	{
		if ( mode == CircuitCombine.Nearest ) return Nearest( target, wires );
		if ( mode == CircuitCombine.First )
		{
			foreach ( var wire in wires )
			{
				var value = Reading( target, wire );
				if ( !value.IsOn ) continue;
				return port.Any || port.Auto ? value : CircuitSight.Convert( (CircuitComponent)wire.Source, target, value, port.Type );
			}
			return port.Empty;
		}
		if ( mode == CircuitCombine.Join )
		{
			var text = new System.Text.StringBuilder();
			foreach ( var wire in wires )
			{
				var part = Reading( target, wire ).Words();
				if ( part.Length == 0 ) continue;
				if ( text.Length > 0 ) text.Append( ' ' );
				text.Append( part );
				if ( text.Length > CircuitValue.MaxTextLength ) break;
			}
			return CircuitValue.Of( text.ToString() );
		}
		if ( mode == CircuitCombine.Append )
		{
			var items = new List<CircuitValue>();
			foreach ( var wire in wires )
			{
				items.AddRange( Reading( target, wire ).To( CircuitType.Array ).Items );
				if ( items.Count >= CircuitValue.MaxItems ) break;
			}
			return CircuitValue.ArrayOf( items );
		}

		var sum = Vector3.Zero;
		foreach ( var wire in wires )
		{
			var place = CircuitSight.Convert( (CircuitComponent)wire.Source, target, Reading( target, wire ), CircuitType.Vector );
			if ( place is null ) return null;
			sum += place.Vector;
		}
		return CircuitValue.Of( sum );
	}

	// A player out of sight still counts, but last: which one is nearer would give their place away.
	static CircuitValue Nearest( CircuitComponent target, List<CircuitWire> wires )
	{
		CircuitValue best = null;
		var nearest = float.MaxValue;
		foreach ( var wire in wires )
		{
			var value = Reading( target, wire ).To( CircuitType.Entity );
			if ( !value.IsOn ) continue;
			var sees = CircuitSight.IsPlayer( value.Entity ) ? CircuitSight.Sees( target, value.Entity ) : 1;
			if ( sees < 0 ) return null;
			var distance = sees == 0 ? float.MaxValue : value.Entity.WorldPosition.Distance( target.WorldPosition );
			if ( best is not null && distance >= nearest ) continue;
			best = value;
			nearest = distance;
		}
		return best ?? CircuitValue.Default( CircuitType.Entity );
	}

	static bool Numbers( CircuitComponent target, CircuitPort port, string input, int mode )
	{
		var found = false;
		double result = 0;
		foreach ( var wire in target.Wires )
		{
			if ( wire is null || !string.Equals( wire.Input, input, StringComparison.OrdinalIgnoreCase ) || !wire.IsLive ) continue;
			var value = Reading( target, wire );
			if ( wire.Combine != mode || value is null )
			{
				result = 0;
				break;
			}
			var number = port.Type == CircuitType.Bool ? (value.IsOn ? 1.0 : 0.0) :
				CircuitTypes.IsNative( value.Type ) ? value.Number : value.To( CircuitType.Number ).Number;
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
