/// <summary>
/// The one-minute rate window counts recent starts and forgets old ones.
/// </summary>
public static class StackRateTests
{
	public static string Run()
	{
		var check = new StackCheck();
		var times = new List<float>();

		check.True( StackRate.Allows( times, 100f, 2 ), "first start allowed" );
		StackRate.Record( times, 100f );
		check.True( StackRate.Allows( times, 101f, 2 ), "second start allowed" );
		StackRate.Record( times, 101f );
		check.True( !StackRate.Allows( times, 102f, 2 ), "third start in the minute refused" );
		check.True( StackRate.Allows( times, 160.5f, 2 ), "allowed again once the first falls out of the window" );
		check.Equal( 1, times.Count, "old starts are dropped" );

		check.True( StackRate.Allows( times, 161f, 0 ), "0 means no limit" );
		check.True( StackRate.Allows( new List<float> { 1, 2, 3 }, 3f, -1 ), "negative means no limit" );

		var future = new List<float> { 500f };
		check.True( StackRate.Allows( future, 10f, 1 ), "times from a later clock (map change) are dropped" );

		return check.Result();
	}
}
