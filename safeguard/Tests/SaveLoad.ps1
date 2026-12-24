<#
.SYNOPSIS
Checks that build rights survive the game's own save and load.

.DESCRIPTION
Takes the Play lock, makes one owned and one ownerless object, saves with the game's save system, restarts Play,
loads the save and asks every build guard. The owner must be allowed, anyone else refused, and the ownerless
object open. With one player, "anyone else" is a caller that is not connected. The save file is removed afterwards.
#>

$ErrorActionPreference = 'Stop'
$BuildkitRoot = Split-Path -Parent ( Split-Path -Parent $PSScriptRoot )
. ( Join-Path $BuildkitRoot 'tools/Harness.ps1' )
$temp = Join-Path ( [IO.Path]::GetTempPath() ) 'buildkit-saveload'
New-Item -ItemType Directory -Force $temp | Out-Null

function Invoke-Step( [string] $Name, [string] $Code ) {
	$path = Join-Path $temp "$Name.cs"
	[IO.File]::WriteAllText( $path, $Code )
	$reply = ( Invoke-HarnessTool 'run_csharp' @{ path = $path.Replace( '\', '/' ) } ) | Out-String
	Write-Host "${Name}: $( $reply.Trim() )"
	if ( $reply -notmatch 'PASS' ) { throw "$Name failed" }
}

# The save system is internal to Sandbox, so reach it by reflection.
$find = @'
var type = System.AppDomain.CurrentDomain.GetAssemblies().Reverse()
	.Select( a => a.GetType( "Sandbox.SaveSystem" ) ).First( t => t is not null );
var system = type.GetProperty( "Current", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static |
	System.Reflection.BindingFlags.FlattenHierarchy ).GetValue( null );
'@

$save = @'
var owned = new GameObject( true, "bk_saveload_owned" );
owned.WorldPosition = Vector3.Up * 200f;
owned.AddComponent<BoxCollider>();
Ownable.Set( owned, Connection.Local );
var open = new GameObject( true, "bk_saveload_open" );
open.WorldPosition = Vector3.Up * 300f;
open.AddComponent<BoxCollider>();
'@ + "`n$find`n" + @'
var saved = (bool)type.GetMethod( "Save", new[] { typeof( string ) } ).Invoke( system, new object[] { "bk_saveload_test.sav" } );
return saved ? "PASS saved" : "FAIL the game did not save";
'@

$load = $find + "`n" + @'
var load = (System.Threading.Tasks.Task<bool>)type.GetMethod( "Load", new[] { typeof( string ) } ).Invoke( system, new object[] { "bk_saveload_test.sav" } );
return await load ? "PASS loaded" : "FAIL the game did not load";
'@

$check = @'
var owned = Game.ActiveScene.Directory.FindByName( "bk_saveload_owned" ).FirstOrDefault();
var open = Game.ActiveScene.Directory.FindByName( "bk_saveload_open" ).FirstOrDefault();
if ( owned is null || open is null ) return "FAIL the saved objects did not come back";
var me = Connection.Local;
if ( owned.GetComponent<Ownable>()?.Owner != me ) return "FAIL the game did not restore the owner";
var failed = new System.Collections.Generic.List<string>();
void Expect( Connection who, GameObject go, bool copy, bool expected, string label )
{
	if ( CircuitBuildGuard.Allows( who, go, copy ) != expected || BlueprintBuildGuard.Allows( who, go, copy ) != expected ||
		StackBuildGuard.Allows( who, go, copy ) != expected || AlignBuildGuard.Allows( who, go, copy ) != expected ||
		SignBuildGuard.Allows( who, go, copy ) != expected || SurfaceBuildGuard.Allows( who, go, copy ) != expected )
		failed.Add( label );
}
Expect( me, owned, false, true, "owner edits" );
Expect( me, owned, true, true, "owner duplicates" );
Expect( null, owned, false, false, "a stranger is refused" );
Expect( null, owned, true, false, "a stranger cannot duplicate" );
Expect( me, open, false, true, "no owner is open" );
return failed.Count == 0 ? "PASS rights after load" : "FAIL " + string.Join( "; ", failed );
'@

Enter-Harness 'safeguard:saveload' -AnyEditor
$started = $false
try {
	Confirm-HarnessEditor
	if ( ( Invoke-HarnessTool 'editor_status' | ConvertFrom-Json ).IsPlaying ) { throw 'End manual play before running this in the shared editor.' }
	Open-HarnessTestScene
	Invoke-HarnessTool 'play_start' | Out-Null
	$started = $true
	Wait-HarnessPlay
	Invoke-Step 'save' $save
	Invoke-HarnessTool 'play_stop' | Out-Null
	$started = $false
	Start-Sleep -Seconds 3
	Invoke-HarnessTool 'play_start' | Out-Null
	$started = $true
	Wait-HarnessPlay
	Invoke-Step 'load' $load
	Wait-HarnessPlay
	Invoke-Step 'check' $check
}
finally {
	try {
		if ( $started ) {
			try { Invoke-Step 'cleanup' 'Game.Scripting.Run<string>( "FileSystem.Data.DeleteFile( \"bk_saveload_test.sav\" ); return string.Empty;" ); return "PASS";' }
			finally { Invoke-HarnessTool 'play_stop' | Out-Null }
		}
	}
	finally { Exit-Harness }
}

Write-Host 'Save and load check passed.'
