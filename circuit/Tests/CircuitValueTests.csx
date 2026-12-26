/// <summary>
/// CircuitValue: factories, defaults, conversions, limits, comparison and readouts.
/// </summary>
public static class CircuitValueTests
{
	public static string Run()
	{
		var check = new CircuitCheck();

		check.Equal( CircuitType.Number, CircuitValue.Of( 2.5 ).Type, "Of(double) is a Number" );
		check.Equal( 2.5, CircuitValue.Of( 2.5 ).Number, "number kept" );
		check.Equal( 0.0, CircuitValue.Of( double.NaN ).Number, "NaN becomes 0" );
		check.Equal( 0.0, CircuitValue.Of( double.PositiveInfinity ).Number, "infinity becomes 0" );
		check.True( CircuitValue.Of( new Vector3( float.NaN, 1, float.PositiveInfinity ) ).Vector == new Vector3( 0, 1, 0 ), "NaN and infinite vector axes become 0" );
		check.True( CircuitValue.Of( new Vector3( float.NaN, 0, 0 ) ).Same( CircuitValue.Of( Vector3.Zero ) ), "so a NaN vector is the zero vector, as a NaN number is 0" );
		check.True( CircuitValue.Of( new Angles( float.NaN, 90, float.NegativeInfinity ) ).Angle == new Angles( 0, 90, 0 ), "and angle axes too" );
		check.Equal( CircuitType.Bool, CircuitValue.Of( true ).Type, "Of(bool) is a Bool" );
		check.Equal( 1.0, CircuitValue.Of( true ).Number, "true reads 1" );
		check.Equal( "hi", CircuitValue.Of( "hi" ).Text, "text kept" );
		check.Equal( "", CircuitValue.Of( (string)null ).Text, "null text is empty" );
		check.Equal( CircuitValue.MaxTextLength, CircuitValue.Of( new string( 'x', CircuitValue.MaxTextLength + 10 ) ).Text.Length, "text cut to the limit" );
		check.Equal( new Vector3( 1, 2, 3 ), CircuitValue.Of( new Vector3( 1, 2, 3 ) ).Vector, "vector kept" );
		check.Equal( new Angles( 10, 20, 30 ), CircuitValue.Of( new Angles( 10, 20, 30 ) ).Angle, "angle kept" );
		check.Equal( null, CircuitValue.Of( (GameObject)null ).Entity, "no entity" );

		var many = Enumerable.Range( 0, CircuitValue.MaxItems + 5 ).Select( i => CircuitValue.Of( (double)i ) );
		check.Equal( CircuitValue.MaxItems, CircuitValue.ArrayOf( many ).Items.Count, "array cut to the limit" );
		check.Equal( 2, CircuitValue.ArrayOf( new[] { CircuitValue.Of( 1.0 ), null, CircuitValue.Of( 2.0 ) } ).Items.Count, "null array entries skipped" );
		var table = CircuitValue.TableOf( new Dictionary<string, CircuitValue> { { "a", CircuitValue.Of( 1.0 ) }, { "b", CircuitValue.Of( "x" ) } } );
		check.Equal( 2, table.Fields.Count, "table entries kept" );
		check.Equal( "x", table.Fields["b"].Text, "table value kept" );

		foreach ( var type in new[] { CircuitType.Number, CircuitType.Bool, CircuitType.String, CircuitType.Vector, CircuitType.Angle, CircuitType.Entity, CircuitType.Array, CircuitType.Table } )
		{
			var value = CircuitValue.Default( type );
			check.Equal( type, value.Type, $"default {type} has its kind" );
			check.True( !value.IsOn, $"default {type} is off" );
		}

		check.Equal( CircuitType.Bool, CircuitValue.Of( 3.0 ).To( CircuitType.Bool ).Type, "Number converts to Bool" );
		check.True( CircuitValue.Of( 3.0 ).To( CircuitType.Bool ).IsOn, "non-zero number is on" );
		check.True( !CircuitValue.Of( 0.0 ).To( CircuitType.Bool ).IsOn, "zero is off" );
		check.Equal( 1.0, CircuitValue.Of( true ).To( CircuitType.Number ).Number, "Bool converts to Number" );
		check.Equal( "5", CircuitValue.Of( 5.0 ).To( CircuitType.String ).Text, "a number reads as text" );
		check.Equal( "", CircuitValue.Of( 5.0 ).Strict( CircuitType.String ).Text, "the strict rule keeps unrelated kinds apart" );
		check.Equal( 2.5, CircuitValue.Of( "2.5" ).To( CircuitType.Number ).Number, "text gives its number" );
		check.Equal( 0.0, CircuitValue.Of( "abc" ).To( CircuitType.Number ).Number, "text without a number gives 0" );
		check.Equal( 5.0, CircuitValue.Of( new Vector3( 3, 4, 0 ) ).To( CircuitType.Number ).Number, "a position gives its length" );
		check.Equal( new Vector3( 2, 2, 2 ), CircuitValue.Of( 2.0 ).To( CircuitType.Vector ).Vector, "a number fills all three axes" );
		check.Equal( 90.0, CircuitValue.Of( new Angles( 10, 90, 0 ) ).To( CircuitType.Number ).Number, "an angle gives its yaw" );
		var heading = CircuitValue.Of( new Vector3( 0, 1, 0 ) ).To( CircuitType.Angle );
		check.True( Math.Abs( heading.Angle.yaw - 90 ) < 0.01, "a direction gives its heading" );
		check.True( heading.To( CircuitType.Vector ).Vector.Distance( new Vector3( 0, 1, 0 ) ) < 0.001f, "and back" );
		check.Equal( 7.0, CircuitValue.ArrayOf( new[] { CircuitValue.Of( 7.0 ), CircuitValue.Of( 8.0 ) } ).To( CircuitType.Number ).Number, "a list gives its first entry" );
		check.Equal( 1, CircuitValue.Of( "x" ).To( CircuitType.Array ).Items.Count, "a single value makes a list of one" );
		check.Equal( 0, CircuitValue.Default( CircuitType.Entity ).To( CircuitType.Array ).Items.Count, "no object makes an empty list" );
		check.Equal( "a, 2", CircuitValue.ArrayOf( new[] { CircuitValue.Of( "a" ), CircuitValue.Of( 2.0 ) } ).To( CircuitType.String ).Text, "a list reads as its entries" );
		var same = CircuitValue.Of( "s" );
		check.True( same == same.To( CircuitType.String ), "same kind converts to itself" );

		check.True( CircuitValue.Of( 1.0 ).Same( CircuitValue.Of( 1.0 ) ), "equal numbers are the same" );
		check.True( !CircuitValue.Of( 1.0 ).Same( CircuitValue.Of( 2.0 ) ), "different numbers differ" );
		check.True( !CircuitValue.Of( 1.0 ).Same( CircuitValue.Of( true ) ), "different kinds differ" );
		check.True( !CircuitValue.Of( 1.0 ).Same( null ), "null differs" );
		check.True( CircuitValue.Of( "a" ).Same( CircuitValue.Of( "a" ) ), "equal text is the same" );
		check.True( !CircuitValue.Of( "a" ).Same( CircuitValue.Of( "A" ) ), "text compare is case sensitive" );
		var arrayA = CircuitValue.ArrayOf( new[] { CircuitValue.Of( 1.0 ), CircuitValue.Of( "x" ) } );
		var arrayB = CircuitValue.ArrayOf( new[] { CircuitValue.Of( 1.0 ), CircuitValue.Of( "x" ) } );
		var arrayC = CircuitValue.ArrayOf( new[] { CircuitValue.Of( 1.0 ), CircuitValue.Of( "y" ) } );
		check.True( arrayA.Same( arrayB ), "arrays compare entries" );
		check.True( !arrayA.Same( arrayC ), "arrays with a different entry differ" );
		var tableB = CircuitValue.TableOf( new Dictionary<string, CircuitValue> { { "b", CircuitValue.Of( "x" ) }, { "a", CircuitValue.Of( 1.0 ) } } );
		check.True( table.Same( tableB ), "tables compare by key, not order" );

		check.Equal( "1.5", CircuitValue.Of( 1.5 ).ToString(), "number readout" );
		check.Equal( "true", CircuitValue.Of( true ).ToString(), "bool readout" );
		check.Equal( "\"hi\"", CircuitValue.Of( "hi" ).ToString(), "text readout" );
		check.Equal( "[2]", arrayA.ToString(), "array readout" );

		var go = new GameObject( true, "circuit_value_entity" );
		try
		{
			var entity = CircuitValue.Of( go );
			check.True( entity.IsOn, "a live entity is on" );
			check.True( entity.Same( CircuitValue.Of( go ) ), "same entity is the same" );
		}
		finally
		{
			go.Destroy();
		}

		return check.Result();
	}
}
