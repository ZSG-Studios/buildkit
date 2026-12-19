/// <summary>
/// The find and sound libraries: findInSphere/findInBox give the nearest objects first within
/// the capped range and count, skip the chip's own holograms, are limited per second;
/// findPlayers; soundPlay only takes .sound paths and is limited per second.
/// </summary>
public static class CircuitChipFindSoundTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		var policy = CircuitChipPolicy.Current();
		var origin = new Vector3( 2600, -2600, 2400 );
		try
		{
			var near = Box( rig, "circuit_chip_find_near", origin + new Vector3( 60, 0, 0 ) );
			var farther = Box( rig, "circuit_chip_find_far", origin + new Vector3( 150, 0, 0 ) );
			Box( rig, "circuit_chip_find_out", origin + new Vector3( 900, 0, 0 ) );

			var finder = rig.Chip( "@persist Found:array Boxed:array Count\nholoCreate(1, entity():pos() + vec(30, 0, 0))\nFound = findInSphere(entity():pos(), 300)\nBoxed = findInBox(entity():pos() - vec(200), entity():pos() + vec(200))\nCount = Found:count()", origin );
			var found = (CircuitChipArray)CircuitChipTestRig.Get( finder, "Found" );
			check.True( found.Items.Contains( near ) && found.Items.Contains( farther ), "findInSphere finds what's in range" );
			check.True( found.Items.IndexOf( near ) < found.Items.IndexOf( farther ), "nearest first" );
			check.True( !found.Items.Any( x => x is GameObject go && go.Name == "circuit_chip_find_out" ), "nothing out of range" );
			check.True( !found.Items.Any( x => x is GameObject go && CircuitChipTestRig.Runtime( finder ).Holograms.Owns( go ) ), "its own holograms are skipped" );
			var boxed = (CircuitChipArray)CircuitChipTestRig.Get( finder, "Boxed" );
			check.True( boxed.Items.Contains( near ) && boxed.Items.Contains( farther ), "findInBox: " + string.Join( ",", boxed.Items.Select( x => (x as GameObject)?.Name ) ) );

			policy.MaxFindResults = 1;
			var capped = rig.Chip( "@persist Count\nCount = findInSphere(entity():pos(), 300):count()", origin );
			check.Equal( 1.0, CircuitChipTestRig.Number( capped, "Count" ), "results are capped" );
			policy.Reset();

			policy.MaxFindRange = 100;
			var ranged = rig.Chip( "@persist Found:array\nFound = findInSphere(entity():pos(), 1e9)", origin );
			var shortFound = (CircuitChipArray)CircuitChipTestRig.Get( ranged, "Found" );
			check.True( shortFound.Items.Contains( near ) && !shortFound.Items.Contains( farther ), "the range is capped" );
			policy.Reset();

			policy.FindsPerSecond = 2;
			var busy = rig.Chip( "@persist Counts:string Can\nfor (I = 1, 3) { Counts += findInSphere(entity():pos(), 300):count():toString() + \",\" }\nCan = findCanQuery()", origin );
			check.True( CircuitChipTestRig.Text( busy, "Counts" ).EndsWith( ",0," ), "finds are limited per second: " + CircuitChipTestRig.Text( busy, "Counts" ) );
			check.Equal( 0.0, CircuitChipTestRig.Number( busy, "Can" ), "findCanQuery says so" );
			policy.Reset();

			var bad = rig.Chip( "@persist Count\nCount = findInSphere(vec(0 / 0, 0, 0), 100):count() + findInSphere(entity():pos(), -5):count()", origin );
			check.Equal( 0.0, CircuitChipTestRig.Number( bad, "Count" ), "bad centres and radii find nothing" );
			check.True( rig.Num( "findPlayers():count()" ) >= 1, "findPlayers" );

			check.Equal( 1.0, rig.Num( "soundPlay(\"sounds/ui/click.sound\")" ), "soundPlay plays .sound files" );
			check.Equal( 1.0, rig.Num( "soundPlay(\"sounds/ui/click.sound\", 0.5)" ), "with a volume" );
			check.Equal( 0.0, rig.Num( "soundPlay(\"../secret.sound\")" ), "no climbing out of folders" );
			check.Equal( 0.0, rig.Num( "soundPlay(\"music.mp3\")" ), "only .sound files" );
			check.Equal( 0.0, rig.Num( "soundPlay(\"sounds/ui/click.sound\", 0 / 0)" ), "a bad volume plays nothing" );
			policy.SoundsPerSecond = 2;
			check.Equal( 110.0, rig.Num( "soundPlay(\"a.sound\") * 100 + soundPlay(\"a.sound\") * 10 + soundPlay(\"a.sound\")" ), "sounds are limited per second" );
			check.Equal( 0.0, rig.NumOf( "soundPlay(\"a.sound\")\nsoundPlay(\"a.sound\")\nR = soundCanPlay()" ), "soundCanPlay" );
		}
		finally
		{
			policy.Reset();
			rig.Dispose();
		}

		return check.Result();
	}

	static GameObject Box( CircuitChipTestRig rig, string name, Vector3 position )
	{
		var go = rig.Circuit.Object( name, position );
		go.AddComponent<BoxCollider>().Scale = new Vector3( 16 );
		return go;
	}
}
