/// <summary>
/// CircuitTypes: which kinds wire together, which are native Sandbox signals, and their names.
/// </summary>
public static class CircuitTypesTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var all = new[] { CircuitType.Number, CircuitType.Bool, CircuitType.String, CircuitType.Vector, CircuitType.Angle, CircuitType.Entity, CircuitType.Array, CircuitType.Table };

		// The whole list of refusals. Everything else connects.
		var refused = new[] {
			"Number>Entity", "Bool>Entity", "String>Entity", "Vector>Entity", "Angle>Entity",
			"String>Vector", "String>Angle",
			"Number>Table", "Bool>Table", "String>Table", "Vector>Table", "Angle>Table", "Entity>Table", "Array>Table",
			"Table>Number", "Table>Vector", "Table>Angle", "Table>Entity", "Table>Array" };
		foreach ( var output in all )
		{
			foreach ( var input in all )
			{
				var strict = output == input || (CircuitTypes.IsNative( output ) && CircuitTypes.IsNative( input ));
				check.Equal( strict, CircuitTypes.Exact( output, input ), $"{output} into {input}, strict" );
				check.Equal( !refused.Contains( $"{output}>{input}" ), CircuitTypes.Compatible( output, input ), $"{output} into {input}" );
			}

			check.True( CircuitTypes.Phrase( output ).StartsWith( "#circuit.type." ), $"{output} has a phrase" );
		}

		check.True( CircuitTypes.Compatible( CircuitType.Number, CircuitType.Bool ), "Number feeds Bool" );
		check.True( CircuitTypes.Compatible( CircuitType.Bool, CircuitType.Number ), "Bool feeds Number" );
		check.True( CircuitTypes.Compatible( CircuitType.String, CircuitType.Number ) && !CircuitTypes.Exact( CircuitType.String, CircuitType.Number ),
			"String feeds Number, but never by itself" );
		check.True( CircuitTypes.IsNative( CircuitType.Number ) && CircuitTypes.IsNative( CircuitType.Bool ), "Number and Bool are native" );
		check.True( !CircuitTypes.IsNative( CircuitType.Vector ), "Vector isn't native" );
		check.Equal( all.Length, all.Select( ( CircuitType x ) => CircuitTypes.Phrase( x ) ).Distinct().Count(), "every kind has its own phrase" );

		return check.Result();
	}

}
