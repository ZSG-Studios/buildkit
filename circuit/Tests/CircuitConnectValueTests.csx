/// <summary>
/// Every kind into every kind: the free rule, the strict rule and the converted value.
/// </summary>
public static class CircuitConnectValueTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var thing = CircuitConnectRules.Thing( rig );
			var failures = new List<string>();
			foreach ( var from in CircuitConnectRules.Kinds )
			{
				foreach ( var to in CircuitConnectRules.Kinds )
				{
					var refused = CircuitConnectRules.Refused( from, to );
					if ( CircuitTypes.Compatible( from, to ) != (refused is null) )
						failures.Add( $"{from}>{to} should be {(refused is null ? "allowed" : "refused: " + refused)}" );

					var strict = from == to || CircuitTypes.IsNative( from ) && CircuitTypes.IsNative( to );
					if ( CircuitTypes.Exact( from, to ) != strict ) failures.Add( $"{from}>{to} strict rule" );

					var actual = CircuitConnectRules.Sample( from, thing ).To( to );
					if ( refused is null )
					{
						var wrong = CircuitConnectRules.Wrong( from, to, actual, thing );
						if ( wrong is not null ) failures.Add( $"{from}>{to} {wrong}" );
					}
					else if ( !actual.Same( CircuitValue.Default( to ) ) ) failures.Add( $"{from}>{to} refused but not empty" );
				}
			}

			CircuitConnectRules.Report( check, failures, CircuitConnectRules.Kinds.Length * CircuitConnectRules.Kinds.Length, "kind pairs" );

			check.Equal( 0.0, CircuitValue.Of( "lamp" ).To( CircuitType.Number ).Number, "text that is no number reads 0" );
			check.Equal( 0, CircuitValue.Of( (GameObject)null ).To( CircuitType.Array ).Items.Count, "no object makes an empty list" );
			check.Equal( 0.0, CircuitValue.ArrayOf( null ).To( CircuitType.Number ).Number, "an empty list reads 0" );
			check.True( !CircuitValue.ArrayOf( null ).To( CircuitType.Entity ).Entity.IsValid(), "an empty list names no object" );
			check.Equal( 2.0, CircuitValue.ArrayOf( new[] { CircuitValue.Of( 2.0 ), CircuitValue.Of( 9.0 ) } ).To( CircuitType.Number ).Number, "a list gives its first entry" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}
