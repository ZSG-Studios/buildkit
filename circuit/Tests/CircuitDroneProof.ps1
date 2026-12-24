<#
.SYNOPSIS
Flies, hovers and drives the three drones of circuit/Docs/Drone.md in Buildkit Play and checks how they move.

.DESCRIPTION
Each drone is built by CircuitDroneRig through the real spawn, upload and link calls, the local
player sits in its chair, and real input actions are held while physics runs. Restarts Play so the
latest addon code and test helper are loaded, and stops it when done.

-Fault breaks one thing to show the checks can fail: level (the chip corrects the wrong way),
centre (thrusters push at the frame's centre), deaf (the chip ignores Forward).
#>
param(
	[string[]] $Kind = @( 'flight', 'hover', 'rover' ),
	[ValidateSet( '', 'level', 'centre', 'deaf' )] [string] $Fault = '',
	# Folder for screenshots and samples. Nothing is saved without it.
	[string] $Out = ''
)

$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot '..\..\tools\Harness.ps1' )
$env:FACEPUNCH_ENGINE = Get-MasterEngine

$phaseBody = @'
var samples = new List<string>();
float Now() => Game.Scripting.Run<float>( "return Time.Now;" );
var start = Now();
var next = start;
while ( Now() - start < __SECONDS__f )
{
	cancellationToken.ThrowIfCancellationRequested();
	Game.Scripting.Run<string>( "CircuitDroneRig.Hold( \"__KEYS__\" ); return \"\";" );
	await System.Threading.Tasks.Task.Delay( 10, cancellationToken );
	if ( Now() >= next ) { samples.Add( Game.Scripting.Run<string>( "return CircuitDroneRig.Read();" ) ); next += 0.25f; }
}
samples.Add( Game.Scripting.Run<string>( "return CircuitDroneRig.Read();" ) );
return new { samples };
'@

function Invoke-Game( [string] $Code ) {
	$path = Join-Path ( [IO.Path]::GetTempPath() ) ( 'drone-' + [guid]::NewGuid() + '.cs' )
	[IO.File]::WriteAllText( $path, 'return Game.Scripting.Run<string>( @"' + $Code.Replace( '"', '""' ) + ' // ' + [guid]::NewGuid().ToString('N') + "`n" + '" );' )
	try { return ( "$( Invoke-HarnessTool 'run_csharp' @{ path = $path.Replace( '\', '/' ) } )" ).Trim().Trim( '"' ) }
	finally { Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue }
}

# Runs one phase and returns its samples as objects.
function Step-Drone( [string] $Name, [string] $Keys, [double] $Seconds ) {
	$path = Join-Path ( [IO.Path]::GetTempPath() ) ( 'drone-' + [guid]::NewGuid() + '.cs' )
	[IO.File]::WriteAllText( $path, $phaseBody.Replace( '__KEYS__', $Keys ).Replace( '__SECONDS__', "$Seconds" ) )
	try { $result = Invoke-HarnessTool 'run_csharp' @{ path = $path.Replace( '\', '/' ) } | ConvertFrom-Json }
	finally { Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue }
	# Let go before the picture, or the build drives on while it is taken.
	Invoke-Game 'CircuitDroneRig.Hold( "" ); return "";' | Out-Null
	$samples = foreach ( $line in $result.samples ) {
		$parts = $line -split '\|'
		$n = @( $parts[0] -split ' ' | ForEach-Object { [double] $_ } )
		[pscustomobject]@{ X = $n[0]; Y = $n[1]; Z = $n[2]; Pitch = $n[3]; Yaw = $n[4]; Roll = $n[5]; Tilt = $n[6]; Speed = $n[7]; Seated = $n[8]; Keys = $parts[1]; Error = $parts[2] }
	}
	$last = $samples[-1]
	Write-Host ( '  {0,-8} [{1,-9}] pos {2},{3},{4} yaw {5} tilt {6} speed {7} seated {8} keys {9} {10}' -f $Name, $Keys, $last.X, $last.Y, $last.Z, $last.Yaw, $last.Tilt, $last.Speed, $last.Seated, $last.Keys, $last.Error )
	if ( $Out ) {
		$samples | Export-Csv -NoTypeInformation -Path ( Join-Path $Out "$kindName-$Name.csv" )
		$camera = Invoke-Game 'return CircuitDroneRig.Look();'
		Start-Sleep -Milliseconds 300
		$shot = Invoke-HarnessTool 'camera_screenshot' @{ camera = $camera }
		Write-Host "  screenshot $name`: $shot"
	}
	return $samples
}

$script:failures = 0
function Assert-Drone( [bool] $Ok, [string] $What ) {
	if ( $Ok ) { Write-Host "  PASS $What" } else { Write-Host "  FAIL $What"; $script:failures++ }
}
function Get-Turn( [double] $From, [double] $To ) { return ( ( $To - $From + 540 ) % 360 ) - 180 }

if ( $Out ) { New-Item -ItemType Directory -Force $Out | Out-Null }
Enter-Harness 'drone' -AnyEditor
try {
	Confirm-HarnessEditor
	Stop-HarnessLeftoverPlay
	if ( ( Invoke-HarnessTool 'editor_status' | ConvertFrom-Json ).IsPlaying ) { throw 'End manual play before running the drone proof.' }
	# The editor does not notice edits behind the Play links, so reload every changed script first.
	foreach ( $problem in Update-HarnessScripts ) {
		if ( $problem -match 'CircuitDrone|circuit/' ) { throw "Compile: $problem" }
		Write-Host "BROKEN elsewhere: $problem"
	}
	Open-HarnessTestScene
	Invoke-HarnessTool 'play_start' | Out-Null
	Wait-HarnessPlay
	$cursor = Get-HarnessConsoleCursor

	foreach ( $kindName in $Kind ) {
		Write-Host "== $kindName $Fault"
		$refused = Invoke-Game "return CircuitDroneRig.Build( `"$kindName`", `"$Fault`" );"
		if ( $refused ) { Assert-Drone $false "built ($refused)"; continue }
		try {
			$rest = ( Step-Drone 'settle' '' 4 )[-1]
			Assert-Drone ( $rest.Seated -eq 1 -and -not $rest.Error ) 'the player sits on it and the chip runs'
			Assert-Drone ( $rest.Tilt -lt 10 -and $rest.Speed -lt 40 ) 'it rests level'
			if ( $kindName -eq 'rover' ) {
				$drive = ( Step-Drone 'forward' 'Forward' 3 )[-1]
				$along = ( $drive.X - $rest.X ) * [Math]::Cos( $rest.Yaw * [Math]::PI / 180 ) + ( $drive.Y - $rest.Y ) * [Math]::Sin( $rest.Yaw * [Math]::PI / 180 )
				Assert-Drone ( $along -gt 200 ) "W drives it forward ($([int]$along))"
				$turn = ( Step-Drone 'right' 'Forward Right' 2 )[-1]
				Assert-Drone ( ( Get-Turn $drive.Yaw $turn.Yaw ) -lt -20 ) "D turns it right ($([int](Get-Turn $drive.Yaw $turn.Yaw)) deg)"
				$stop = ( Step-Drone 'brake' 'Jump' 3 )[-1]
				Assert-Drone ( $stop.Speed -lt 40 ) "Jump brakes ($($stop.Speed))"
			}
			else {
				$up = ( Step-Drone 'climb' 'Jump' 1.5 )[-1]
				$hold = Step-Drone 'hold' '' 4
				$held = $hold[-1]
				Assert-Drone ( $held.Z - $rest.Z -gt 90 ) "Jump climbs ($([int]($held.Z - $rest.Z)))"
				$heights = @( $hold | Select-Object -Skip 8 | ForEach-Object Z )
				Assert-Drone ( ( ( $heights | Measure-Object -Maximum ).Maximum - ( $heights | Measure-Object -Minimum ).Minimum ) -lt 25 -and $held.Tilt -lt 8 ) 'it hovers level'
				$fly = ( Step-Drone 'forward' 'Forward' 2.5 )[-1]
				$along = ( $fly.X - $held.X ) * [Math]::Cos( $held.Yaw * [Math]::PI / 180 ) + ( $fly.Y - $held.Y ) * [Math]::Sin( $held.Yaw * [Math]::PI / 180 )
				Assert-Drone ( $along -gt 150 ) "W flies it forward ($([int]$along))"
				$brake = ( Step-Drone 'stop' '' 3 )[-1]
				Assert-Drone ( $brake.Speed -lt 60 ) "it stops when let go ($($brake.Speed))"
				$left = ( Step-Drone 'left' 'Left' 1.5 )[-1]
				Assert-Drone ( ( Get-Turn $brake.Yaw $left.Yaw ) -gt 30 ) "A turns it left ($([int](Get-Turn $brake.Yaw $left.Yaw)) deg)"
				$end = ( Step-Drone 'rest' '' 3 )[-1]
				Assert-Drone ( $end.Tilt -lt 8 -and [Math]::Abs( $end.Z - $held.Z ) -lt 60 ) 'it ends level at its height'
			}
		}
		finally {
			Write-Host "  chip: $( Invoke-Game 'return CircuitDroneRig.Describe();' )"
			Invoke-Game 'CircuitDroneRig.Cleanup(); return "";' | Out-Null
		}
	}

	foreach ( $problem in Get-HarnessConsoleProblems $cursor ) { Write-Host "FAIL console: $problem"; $script:failures++ }
}
finally {
	try { try { Invoke-HarnessTool 'play_stop' | Out-Null } catch { Write-Host 'play was already stopped' } }
	finally { Exit-Harness }
}

Write-Host "$script:failures failed"
if ( $script:failures -gt 0 ) { exit 1 }
