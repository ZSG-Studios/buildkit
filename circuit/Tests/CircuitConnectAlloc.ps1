# Item 103, "nothing allocated while nothing changes": CircuitConnectAlloc.ps1 -EditorPid <pid>
# Run it holding the editor's lock, with that editor in Play alone. Builds the 2000-part fixture of
# CircuitConnectSpeedTests, counts the bytes its quiet ticks allocate on the game thread, clears it.
# Addon scripts may not read the memory counter, so the editor does, from outside the sandbox.
param( [Parameter( Mandatory )][int] $EditorPid )
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent ( Split-Path -Parent $PSScriptRoot )
. "$root\tools\Engine.ps1"
$env:FACEPUNCH_ENGINE = Get-MasterEngine
. "$root\tools\Harness.ps1"
$script:HarnessEditorId = $EditorPid

$body = @'
// After a reload the old copies of the type are still listed, and calling one of them throws ObjectDisposedException.
var type = System.AppDomain.CurrentDomain.GetAssemblies().Reverse()
	.Select( a => a.GetType( "CircuitConnectSpeed" ) ).FirstOrDefault( t =>
	{
		if ( t is null ) return false;
		try { t.GetMethod( "Clear" ).Invoke( null, null ); return true; }
		catch ( System.Reflection.TargetInvocationException e ) when ( e.InnerException is System.ObjectDisposedException ) { return false; }
	} );
if ( type is null ) return "FAIL the fixture is not mounted";
object Call( string name, params object[] with ) => type.GetMethod( name ).Invoke( null, with );
try
{
	var refused = (string)Call( "Build" );
	if ( refused.Length > 0 ) return "FAIL refused: " + refused;
	// Called directly: .NET builds a stub on a method's second reflection call, and those bytes would be counted.
	var quiet = (System.Action<int>)type.GetMethod( "Quiet" ).CreateDelegate( typeof( System.Action<int> ) );
	quiet( 200 );
	var system = System.AppDomain.CurrentDomain.GetAssemblies().Reverse().Select( a => a.GetType( "CircuitSystem" ) ).First( t =>
	{
		if ( t is null ) return false;
		try { t.GetMethod( "State" ).Invoke( null, null ); return true; }
		catch ( System.Reflection.TargetInvocationException ) { return false; }
	} );
	var state = system.GetMethod( "State" ).Invoke( null, null );
	var made = state.GetType().GetField( "GroupPairs" );
	// Two objects a pair. Each of the 1000 wires joins two roots of its own.
	int Missing() => 1000 - Game.ActiveScene.GetAllObjects( false ).Count( x => x.IsValid() && x.Name == "circuit_link" ) / 2;
	// The fixture wires 1000 pairs of objects at once. Grouping makes their group pairs (two new objects each) over the
	// next ticks, at most GroupChecksPerTick checks and GroupMsPerTick a tick. That is still building: "nothing
	// changes" begins when the last pair exists.
	// Not explained: a tick that made no pair allocated 152 bytes in two runs of 2026-12-25 (tick 15 of the 400). It is far
	// inside the limit and did not come back in later runs.
	var waited = 0;
	while ( Missing() > 0 && waited < 2000 ) { quiet( 10 ); waited += 10; }
	var missing = Missing();
	if ( missing > 0 ) return $"FAIL not settled: {missing} group pairs are still missing after {200 + waited} ticks";
	var pairs = new int[400];
	var each = new long[400];
	for ( var i = 0; i < each.Length; i++ )
	{
		var before = System.GC.GetAllocatedBytesForCurrentThread();
		quiet( 1 );
		each[i] = System.GC.GetAllocatedBytesForCurrentThread() - before;
		pairs[i] = (int)made.GetValue( state );
	}
	var bytes = each.Sum();
	var which = Enumerable.Range( 0, each.Length ).Where( i => each[i] > 0 ).ToList();
	return ( bytes <= 4096 ? "PASS" : "FAIL" ) + $" 400 quiet ticks of 2000 parts allocated {bytes} bytes, counted from tick {200 + waited} on; {pairs.Sum()} group pairs made while counting"
		+ ( which.Count == 0 ? "" : $". {which.Count} ticks allocate (tick, bytes, pairs made): " + string.Join( ", ", which.Take( 20 ).Select( i => $"{i + 1} {each[i]} {pairs[i]}" ) ) );
}
finally { Call( "Clear" ); }
'@
$file = Join-Path ( [IO.Path]::GetTempPath() ) ( 'buildkit-alloc-' + [guid]::NewGuid().ToString('N') + '.cs' )
[IO.File]::WriteAllText( $file, $body, [Text.UTF8Encoding]::new( $false ) )
try { $answer = ( Invoke-HarnessTool 'run_csharp' @{ path = $file.Replace('\','/') } | Out-String ).Trim() }
finally { Remove-Item -LiteralPath $file -ErrorAction SilentlyContinue }
Write-Host $answer
if ( $answer -notmatch 'PASS' ) { exit 1 }
