<#
.SYNOPSIS
Opens a game that joins our editor's private session, to picture the screens an editor cannot show.

.DESCRIPTION
Host first from the editor (network_start_hosting, lobby privacy Private). Client then starts one sbox.exe from the
master engine as network_spawn_instance does, but at any size and without taking focus. No dedicated server, so
nothing is listed in Steam's server browser. Key and Click go through the engine's input router. Shot asks Windows
for the game window's own picture, never the desktop. Stop closes the game this script started.

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Compare-Game.ps1 Client -Port 55334 -ShotsWhileLoading Exports/Compare/extender-loading
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Compare-Game.ps1 Key -Key KEY_ESCAPE
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Compare-Game.ps1 Shot -Out Exports/Compare/extender-pause.png
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Compare-Game.ps1 Stop
#>
param(
	[Parameter( Mandatory, Position = 0 )][ValidateSet( 'Client', 'Run', 'Key', 'Click', 'Shot', 'Stop' )][string] $Action,
	[int] $Port,
	[int] $Width = 1920,
	[int] $Height = 1080,
	[string] $ShotsWhileLoading,
	[int] $Seconds = 60,
	[string] $Code,
	[string] $Key,
	[int] $X,
	[int] $Y,
	[string] $Out
)

$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Harness.ps1' )
. ( Join-Path $PSScriptRoot 'SharedAssets.ps1' )
$engine = Split-Path -Parent ( Split-Path -Parent ( Split-Path -Parent ( Get-SboxCli ) ) )
$env:FACEPUNCH_ENGINE = $engine
$work = Join-Path ( [IO.Path]::GetTempPath() ) 'buildkit-compare'
$stateFile = Join-Path $work 'game.pid'
New-Item -ItemType Directory -Force $work | Out-Null
$game = if ( Test-Path -LiteralPath $stateFile ) { [int]( Get-Content -LiteralPath $stateFile -Raw ) } else { 0 }
function Get-Ours { if ( $game ) { Get-Process -Id $game -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -eq 'sbox' } } }

Add-Type -AssemblyName System.Drawing
Add-Type -Namespace Compare -Name Shot -MemberDefinition @'
[StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
[DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr window, out RECT rect);
[DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr window, IntPtr hdc, uint flags);
[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
'@
$null = [Compare.Shot]::SetProcessDPIAware()

# The game window's own picture; $false while there is no window to picture.
function Save-Window( [string] $Path ) {
	$process = Get-Ours
	if ( -not $process -or $process.MainWindowHandle -eq [IntPtr]::Zero ) { return $false }
	$r = New-Object Compare.Shot+RECT
	if ( -not [Compare.Shot]::GetClientRect( $process.MainWindowHandle, [ref]$r ) -or $r.Right -lt 64 ) { return $false }
	$picture = New-Object Drawing.Bitmap $r.Right, $r.Bottom
	$g = [Drawing.Graphics]::FromImage( $picture )
	$hdc = $g.GetHdc()
	$ok = [Compare.Shot]::PrintWindow( $process.MainWindowHandle, $hdc, 3 )
	$g.ReleaseHdc( $hdc ); $g.Dispose()
	if ( $ok ) {
		$full = [IO.Path]::GetFullPath( [IO.Path]::Combine( $PWD.Path, $Path ) )
		New-Item -ItemType Directory -Force ( Split-Path -Parent $full ) | Out-Null
		$picture.Save( $full )
	}
	$picture.Dispose()
	return $ok
}

function Invoke-Code( [string] $Body ) {
	if ( -not ( Get-Ours ) ) { throw 'No game window of ours is running.' }
	$path = Join-Path $work ( [guid]::NewGuid().ToString( 'N' ) + '.cs' )
	[IO.File]::WriteAllText( $path, $Body, [Text.UTF8Encoding]::new( $false ) )
	$script:HarnessEditorId = $game
	try { ( Invoke-HarnessTool 'run_csharp' @{ path = $path.Replace( '\', '/' ) } ).Trim() }
	finally { [IO.File]::Delete( $path ) }
}
$send = @'
var statics = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
var router = typeof( Sandbox.Input ).Assembly.GetType( "Sandbox.Engine.InputRouter" );
void Send( string method, params object[] values )
{
	var target = router.GetMethods( statics ).First( x => x.Name == method && x.GetParameters().Length == values.Length );
	var types = target.GetParameters();
	target.Invoke( null, values.Select( ( x, i ) => types[i].ParameterType.IsEnum
		? Enum.Parse( types[i].ParameterType, (string)x ) : Convert.ChangeType( x, types[i].ParameterType ) ).ToArray() );
}

'@

switch ( $Action ) {
	'Client' {
		if ( Get-Ours ) { throw 'Our game window is already open. Stop first.' }
		if ( -not $Port ) { throw 'Give -Port: the editor''s net_local_port.' }
		Wait-SharedAssets ( Get-OurHost $Port )
		$game = Start-HarnessWindow ( Join-Path $engine 'sbox.exe' ) "-joinlocal +net_local_port $Port +instanceid 1 -mcp -sw -w $Width -h $Height"
		Set-Content -LiteralPath $stateFile $game
		if ( $ShotsWhileLoading ) {
			$n = 0
			$end = ( Get-Date ).AddSeconds( $Seconds )
			while ( ( Get-Date ) -lt $end ) {
				Start-Sleep -Milliseconds 700
				if ( Save-Window ( '{0}-{1:d3}.png' -f $ShotsWhileLoading, $n ) ) { $n++ }
			}
			"$n pictures at $ShotsWhileLoading-*.png"
		}
		# The joining player must run our code only: nothing mounted from the Workshop.
		$script:HarnessEditorId = $game
		$end = ( Get-Date ).AddSeconds( 300 )
		do { Start-Sleep -Seconds 3; $in = try { ( Invoke-Code 'return Sandbox.Networking.IsClient && !Sandbox.Networking.IsConnecting;' ) -match 'true' } catch { $false } }
		until ( $in -or ( Get-Date ) -gt $end )
		try {
			if ( -not $in ) { throw 'Our game window did not join in 5 minutes.' }
			if ( $Port -eq $script:PlayPort ) { Add-PlayToGuest $game }
			Assert-GuestAddons $game
			Assert-HarnessNoWorkshopAddons
			Assert-GuestDownloads $game
		}
		catch { Get-Ours | Stop-Process; [IO.File]::Delete( $stateFile ); throw }
		"game pid $game"
	}
	'Run' { Invoke-Code $Code }
	'Key' { Invoke-Code ( $send + "Send( `"OnKey`", `"$Key`", `"$Key`", true, false );`nawait Task.Delay( 200 );`nSend( `"OnKey`", `"$Key`", `"$Key`", false, false );`nawait Task.Delay( 600 );`nreturn `"ok`";" ) }
	'Click' { Invoke-Code ( $send + "Send( `"OnMousePositionChange`", ${X}f, ${Y}f, 1f, 1f );`nawait Task.Delay( 200 );`nSend( `"OnMouseButton`", `"MouseLeft`", true, 1 );`nawait Task.Delay( 120 );`nSend( `"OnMouseButton`", `"MouseLeft`", false, 1 );`nawait Task.Delay( 700 );`nreturn `"ok`";" ) }
	'Shot' { if ( -not ( Save-Window $Out ) ) { throw 'No picture from the game window.' }; "saved $Out" }
	'Stop' {
		$process = Get-Ours
		if ( $process ) { $null = $process.CloseMainWindow(); if ( -not $process.WaitForExit( 60000 ) ) { Stop-Process -Id $process.Id } }
		[IO.File]::Delete( $stateFile )
		'stopped'
	}
}
