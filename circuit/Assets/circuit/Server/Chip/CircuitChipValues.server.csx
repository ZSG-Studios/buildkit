//
// Host only. Part of the Chip runtime.
//

/// <summary>
/// How Chip values live at run time: numbers are doubles, strings strings, vectors Vector3,
/// angles Angles, entities GameObject (null for none), arrays <see cref="CircuitChipArray"/> and
/// tables <see cref="CircuitChipTable"/>. Defaults, truth, equality, text and conversion to and
/// from Circuit port values.
/// </summary>
public static class CircuitChipValues
{
	/// <summary>
	/// The most nesting <see cref="ToCircuit"/> and <see cref="FromCircuit"/> follow (tables in tables).
	/// </summary>
	public const int MaxDepth = 8;

	/// <summary>
	/// The value a fresh variable of <paramref name="type"/> holds: 0, "", a zero vector or angle,
	/// no entity, or a new empty array or table.
	/// </summary>
	public static object Default( CircuitChipType type )
	{
		switch ( type )
		{
			case CircuitChipType.Number: return 0.0;
			case CircuitChipType.String: return "";
			case CircuitChipType.Vector: return Vector3.Zero;
			case CircuitChipType.Angle: return Angles.Zero;
			case CircuitChipType.Entity: return null;
			case CircuitChipType.Array: return new CircuitChipArray();
			case CircuitChipType.Table: return new CircuitChipTable();
			default: return null;
		}
	}

	/// <summary>
	/// The type of a run-time value. Null counts as an entity (no entity).
	/// </summary>
	public static CircuitChipType TypeOf( object value )
	{
		if ( value is double ) return CircuitChipType.Number;
		if ( value is string ) return CircuitChipType.String;
		if ( value is Vector3 ) return CircuitChipType.Vector;
		if ( value is Angles ) return CircuitChipType.Angle;
		if ( value is CircuitChipArray ) return CircuitChipType.Array;
		if ( value is CircuitChipTable ) return CircuitChipType.Table;
		return CircuitChipType.Entity;
	}

	/// <summary>
	/// A number as a boxed double, with NaN and infinities turned into 0.
	/// </summary>
	public static object Number( double value ) => double.IsFinite( value ) ? value : 0.0;

	/// <summary>
	/// A truth value as 1 or 0.
	/// </summary>
	public static object Bool( bool value ) => value ? 1.0 : 0.0;

	/// <summary>
	/// Whether a value counts as true: non-zero, non-empty, a valid entity.
	/// </summary>
	public static bool IsTrue( object value )
	{
		switch ( value )
		{
			case double number: return number != 0;
			case string text: return text.Length > 0;
			case Vector3 vector: return vector != Vector3.Zero;
			case Angles angle: return angle != Angles.Zero;
			case CircuitChipArray array: return array.Count > 0;
			case CircuitChipTable table: return table.Count > 0;
			case GameObject entity: return entity.IsValid();
			default: return false;
		}
	}

	/// <summary>
	/// Whether two values are equal: by value for numbers, strings, vectors, angles and
	/// entities; by reference for arrays and tables.
	/// </summary>
	public static bool Same( object a, object b )
	{
		if ( a is double x && b is double y ) return x == y;
		if ( a is string s && b is string t ) return string.Equals( s, t, StringComparison.Ordinal );
		if ( a is Vector3 v && b is Vector3 w ) return v == w;
		if ( a is Angles p && b is Angles q ) return p == q;
		if ( a is GameObject || b is GameObject || a is null || b is null )
		{
			var left = a as GameObject;
			var right = b as GameObject;
			if ( !left.IsValid() ) left = null;
			if ( !right.IsValid() ) right = null;
			return left == right;
		}

		return a == b;
	}

	/// <summary>
	/// A value as text, the way print and toString show it.
	/// </summary>
	public static string Text( object value )
	{
		switch ( value )
		{
			case double number: return FormatNumber( number );
			case string text: return text;
			case Vector3 vector: return $"vec({FormatNumber( vector.x )},{FormatNumber( vector.y )},{FormatNumber( vector.z )})";
			case Angles angle: return $"ang({FormatNumber( angle.pitch )},{FormatNumber( angle.yaw )},{FormatNumber( angle.roll )})";
			case CircuitChipArray array: return $"array({array.Count})";
			case CircuitChipTable table: return $"table({table.Count})";
			case GameObject entity: return entity.IsValid() ? $"entity({entity.Name})" : "entity(none)";
			default: return "entity(none)";
		}
	}

	/// <summary>
	/// A number as text: whole numbers without decimals, others with up to 10 decimals.
	/// </summary>
	public static string FormatNumber( double number )
	{
		if ( double.IsNaN( number ) ) return "nan";
		if ( double.IsInfinity( number ) ) return number > 0 ? "inf" : "-inf";
		if ( number == Math.Floor( number ) && Math.Abs( number ) < 1e15 ) return ((long)number).ToString( System.Globalization.CultureInfo.InvariantCulture );
		return number.ToString( "0.##########", System.Globalization.CultureInfo.InvariantCulture );
	}

	/// <summary>
	/// A run-time value as a Circuit port value of <paramref name="port"/>'s kind.
	/// </summary>
	public static CircuitValue ToCircuit( object value, CircuitType port ) => ToCircuit( value, 0, new[] { MaxNodes } ).Strict( port );

	/// <summary>
	/// The most values one conversion visits (arrays and tables inside tables add up).
	/// </summary>
	public const int MaxNodes = 8192;

	static CircuitValue ToCircuit( object value, int depth, int[] budget )
	{
		budget[0]--;

		switch ( value )
		{
			case double number: return CircuitValue.Of( number );
			case string text: return CircuitValue.Of( text );
			case Vector3 vector: return CircuitValue.Of( vector );
			case Angles angle: return CircuitValue.Of( angle );
			case CircuitChipArray array:
			{
				var items = new List<CircuitValue>();
				if ( depth < MaxDepth )
				{
					foreach ( var item in array.Items )
					{
						if ( budget[0] <= 0 ) break;
						items.Add( ToCircuit( item, depth + 1, budget ) );
					}
				}

				return CircuitValue.ArrayOf( items );
			}
			case CircuitChipTable table:
			{
				var fields = new List<KeyValuePair<string, CircuitValue>>();
				if ( depth < MaxDepth )
				{
					foreach ( var key in table.Keys )
					{
						if ( budget[0] <= 0 ) break;
						fields.Add( new KeyValuePair<string, CircuitValue>( key, ToCircuit( table.Fields[key], depth + 1, budget ) ) );
					}
				}

				return CircuitValue.TableOf( fields );
			}
			default: return CircuitValue.Of( value as GameObject );
		}
	}

	/// <summary>
	/// A Circuit port value as a run-time value of <paramref name="type"/>. Bool becomes 1 or 0.
	/// </summary>
	public static object FromCircuit( CircuitValue value, CircuitChipType type )
	{
		// A wire has already converted the value; anything else converts by the same rule.
		var converted = FromCircuit( value?.To( CircuitChipTypes.Port( type ) ), 0, new[] { MaxNodes } );
		return TypeOf( converted ) == type ? converted : Default( type );
	}

	static object FromCircuit( CircuitValue value, int depth, int[] budget )
	{
		if ( value is null ) return null;

		budget[0]--;
		switch ( value.Type )
		{
			case CircuitType.Number:
			case CircuitType.Bool: return value.Number;
			case CircuitType.String: return value.Text;
			case CircuitType.Vector: return value.Vector;
			case CircuitType.Angle: return value.Angle;
			case CircuitType.Entity: return value.Entity;
			case CircuitType.Array:
			{
				var array = new CircuitChipArray();
				if ( depth < MaxDepth )
				{
					foreach ( var item in value.Items )
					{
						if ( budget[0] <= 0 ) break;
						var converted = FromCircuit( item, depth + 1, budget );
						if ( converted is not CircuitChipArray && converted is not CircuitChipTable ) array.Items.Add( converted );
					}
				}

				return array;
			}
			default:
			{
				var table = new CircuitChipTable();
				if ( depth < CircuitChipTable.MaxNesting )
				{
					foreach ( var field in value.Fields )
					{
						if ( budget[0] <= 0 ) break;
						table.Set( field.Key, FromCircuit( field.Value, depth + 1, budget ), CircuitValue.MaxItems );
					}
				}

				return table;
			}
		}
	}
}
