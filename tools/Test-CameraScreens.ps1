<#
.SYNOPSIS
Two-player check: everyone near a Video Screen sees its camera's picture, whoever placed it.

.DESCRIPTION
Hosts the Buildkit Play editor, places a camera and a Screen, then joins one game window, so that player is a late
joiner. Both machines must show the picture from the same pose: placed by the host, camera moved, placed by the guest.
Off on either part, a change of owner and a removed camera must clear it on both. The Camera Tablet lists the camera
for its owner only. "Placed by the guest" means the host places it and gives the guest both parts, not that the
guest clicks. Then both hold the Wire tool while the camera looks at wired parts: each player sees the tool's lines
and readouts in the world, the Screen shows the parts, cables and Pixels screen without them.
Wires are checked on the way: both players know which kind of value an If passes on, and nothing about a Secret.
Pictures of both screens go to -Out: look at them too. Ends with the Play editor stopped as it was.

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Test-CameraScreens.ps1
#>
param( [string] $Out = 'Exports/Release/A/camera-screens' )

$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Workshop/Pictures.ps1' )
$script:PictureFolder = [IO.Path]::GetFullPath( [IO.Path]::Combine( $script:BuildkitRoot, $Out ) )
$compare = Join-Path $PSScriptRoot 'Compare-Game.ps1'
. ( Join-Path $PSScriptRoot 'SharedAssets.ps1' )
$game = 0

# Runs a scene file in the joined game. common.cs is host code, so the file stands on its own.
function Invoke-GuestScene( [string] $Name, [hashtable] $With = @{} ) {
	$code = [IO.File]::ReadAllText( ( Join-Path $PSScriptRoot "Workshop/scenes/$Name.cs" ) )
	foreach ( $key in $With.Keys ) { $code = $code.Replace( "__${key}__", "$( $With[$key] )" ) }
	$path = Join-Path ( [IO.Path]::GetTempPath() ) ( 'buildkit-guest-' + [guid]::NewGuid() + '.txt' )
	[IO.File]::WriteAllText( $path, $code, [Text.UTF8Encoding]::new( $false ) )
	$editor = $script:HarnessEditorId
	$script:HarnessEditorId = $script:game
	try { $text = "$( ( Invoke-PictureScript 'game.cs' @{ CODE = $path } ).text )" }
	finally { $script:HarnessEditorId = $editor; Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue }
	if ( -not $text -or $text -like 'FAILED*' ) { throw "joined game: $text" }
	return $text
}
# The host reads with the same file, also without common.cs.
function Invoke-HostAlone( [string] $Name, [hashtable] $With = @{} ) {
	$guest = $script:game; $script:game = $script:HarnessEditorId
	try { Invoke-GuestScene $Name $With } finally { $script:game = $guest }
}
function Read-Screens {
	$path = ( Join-Path $PSScriptRoot 'Workshop/scenes/screen_read.cs' )
	[pscustomobject]@{ Host = "$( ( Invoke-PictureScript 'game.cs' @{ CODE = $path } ).text )"; Guest = Invoke-GuestScene 'screen_read' }
}
# Waits up to ten seconds for both machines to show the picture, or for both to show none.
function Assert-Screens( [string] $Case, [bool] $Shown, [string] $Owner = '', [string] $NotPose = '' ) {
	$last = $null
	for ( $i = 0; $i -lt 20; $i++ ) {
		Start-Sleep -Milliseconds 500
		$last = Read-Screens
		$good = $true
		foreach ( $side in 'Host', 'Guest' ) {
			$wanted = "screen=True feed=$Shown picture=$Shown drawn=$Shown "
			if ( -not $last.$side.StartsWith( $wanted ) ) { $good = $false }
			if ( $Owner -and $last.$side -notmatch "own=$( $side -eq $Owner ) " ) { $good = $false }
		}
		$poses = @( $last.Host, $last.Guest | ForEach-Object { ( $_ -split 'pose=' )[1] } )
		if ( $Shown -and ( $poses[0] -ne $poses[1] -or ( $NotPose -and $poses[0] -eq $NotPose ) ) ) { $good = $false }
		if ( $good ) { Write-Host "  PASS $Case"; return $poses[0] }
	}
	$script:Failed.Add( "$Case. Host: $( $last.Host ). Guest: $( $last.Guest )" )
	Write-Host "  FAIL $Case"
	return $poses[0]
}
function Save-Both( [string] $Name ) {
	Save-Picture "$Name-host"
	$file = Join-Path $script:PictureFolder "$Name-guest.png"
	if ( Test-Path -LiteralPath $file ) { Remove-Item -LiteralPath $file }
	& powershell -NoProfile -ExecutionPolicy Bypass -File $compare Shot -Out $file | Out-Null
	if ( $LASTEXITCODE -or -not ( Test-Path -LiteralPath $file ) ) { throw "No picture of the joined game: $Name" }
	Write-Host "  saved $Name-guest"
}
# The Wire tool's helpers are in each player's world, its Screen leaves them out and still shows the Pixels screen.
function Assert-Helpers {
	$path = ( Join-Path $PSScriptRoot 'Workshop/scenes/screen_helpers_read.cs' )
	$wanted = 'helpers=True hidden=True pixels=True picture=True'
	for ( $i = 0; $i -lt 20; $i++ ) {
		Start-Sleep -Milliseconds 500
		$onHost = "$( ( Invoke-PictureScript 'game.cs' @{ CODE = $path } ).text )"
		$onGuest = Invoke-GuestScene 'screen_helpers_read'
		if ( $onHost -eq $wanted -and $onGuest -eq $wanted ) { Write-Host '  PASS no tool helpers on the Screen'; return }
	}
	$script:Failed.Add( "no tool helpers on the Screen. Host: $onHost. Guest: $onGuest" )
	Write-Host '  FAIL no tool helpers on the Screen'
}
# Both players must know the same kinds, and give an Automatic wire the same tone.
function Assert-Kinds( [string] $Case, [string] $Wanted ) {
	$path = ( Join-Path $PSScriptRoot 'Workshop/scenes/wire_kinds_read.cs' )
	for ( $i = 0; $i -lt 20; $i++ ) {
		Start-Sleep -Milliseconds 500
		$onHost = "$( ( Invoke-PictureScript 'game.cs' @{ CODE = $path } ).text )"
		$onGuest = Invoke-GuestScene 'wire_kinds_read'
		if ( $onHost -eq $Wanted -and $onGuest -eq $Wanted ) { Write-Host "  PASS $Case"; return }
	}
	$script:Failed.Add( "$Case. Wanted: $Wanted. Host: $onHost. Guest: $onGuest" )
	Write-Host "  FAIL $Case"
}
# 7 minimizes the joined game, 4 brings it back; neither takes the focus.
Add-Type -Namespace Screens -Name Window -MemberDefinition '[DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h, int show);'
function Set-Window( [int] $Show ) { [Screens.Window]::ShowWindowAsync( ( Get-Process -Id $script:game ).MainWindowHandle, $Show ) | Out-Null }
function Set-Screens( [string] $What ) { Invoke-PictureScene 'screen_change' @{ WHAT = $What } | Out-Null }

Invoke-PictureSession 'camera-screens' {
	try {
		Step-Picture 'camera and Screen for everyone' {
			$lobby = Join-Path ( [IO.Path]::GetTempPath() ) "buildkit-camera-lobby-$PID.cs"
			[IO.File]::WriteAllText( $lobby, 'Networking.CreateLobby( new Sandbox.Network.LobbyConfig { Privacy = Sandbox.Network.LobbyPrivacy.Private } ); await Task.Delay( 1500 ); return Networking.IsHost;' )
			try { Invoke-HarnessTool 'run_csharp' @{ path = $lobby.Replace( '\', '/' ) } | Out-Null } finally { Remove-Item -LiteralPath $lobby }

			# Placed before the other player is there, so that player joins late.
			Invoke-PictureScene 'screen_build' @{ OWNER = 'host' } | Out-Null
			Invoke-PictureScene 'wire_kinds' @{ WHAT = 'build' } | Out-Null
			# Join-Guest adds our files while the game is still loading. Added after it is in, the models stay ERROR.
			$answer = @( & powershell -NoProfile -ExecutionPolicy Bypass -File ( Join-Path $PSScriptRoot 'Join-Guest.ps1' ) -Window )
			if ( $LASTEXITCODE ) { throw "The game did not join: $answer" }
			$script:game = [int]$answer[-1]
			[IO.File]::WriteAllText( ( Join-Path ( [IO.Path]::GetTempPath() ) 'buildkit-compare/game.pid' ), "$script:game" )
			for ( $i = 0; $i -lt 30 -and ( Invoke-PictureScene 'guest' ) -ne 'here'; $i++ ) { Start-Sleep -Seconds 2 }
			Invoke-PictureScript 'names.cs' @{ COMMAND = 'hide' } | Out-Null
			$editor = $script:HarnessEditorId
			$script:HarnessEditorId = $script:game
			try { Invoke-PictureScript 'names.cs' @{ COMMAND = 'hide' } | Out-Null } finally { $script:HarnessEditorId = $editor }
			Invoke-HostAlone 'screen_look' @{ SIDE = 60 } | Out-Null
			for ( $i = 0; $i -lt 30; $i++ ) { try { Invoke-GuestScene 'screen_look' @{ SIDE = 0 } | Out-Null; break } catch { if ( $i -eq 29 ) { throw }; Start-Sleep -Seconds 2 } }

			$first = Assert-Screens 'placed by the host, seen by a late joiner' $true 'Host'
			Save-Both '1-host-places'
			Assert-Kinds 'wire kinds for a late joiner' 'passing=String/12 empty=none/0'
			Invoke-PictureScene 'wire_kinds' @{ WHAT = 'number' } | Out-Null
			Assert-Kinds 'the kind changed' 'passing=Number/10 empty=none/0'
			Invoke-PictureScene 'wire_kinds' @{ WHAT = 'secret' } | Out-Null
			Assert-Kinds 'no kind from a Secret' 'passing=none/0 empty=none/0'
			Set-Screens 'move'
			Assert-Screens 'camera moved' $true 'Host' $first | Out-Null
			Save-Both '2-moved'
			# Straight ahead, up, down, left, right and back at the wall: both games still draw it. Look at each picture.
			foreach ( $way in 'ahead', 'up', 'down', 'left', 'right', 'behind' ) {
				Set-Screens "aim-$way"
				Assert-Screens "camera aimed $way" $true 'Host' | Out-Null
				Save-Both "2-aim-$way"
			}
			# The other player minimizes the game and comes back: the picture is drawn again within two seconds.
			$before = Invoke-GuestScene 'screen_hash'
			Set-Window 7
			Set-Screens 'aim-ahead'
			Start-Sleep -Seconds 3
			Set-Window 4
			$after = $before
			for ( $i = 0; $i -lt 4 -and $after -eq $before; $i++ ) { Start-Sleep -Milliseconds 500; $after = Invoke-GuestScene 'screen_hash' }
			if ( $after -eq $before ) { $script:Failed.Add( 'No new picture after the other game was minimized and restored' ); Write-Host '  FAIL picture after minimize and restore' }
			else { Write-Host '  PASS picture after minimize and restore' }
			Save-Both '2-restored'
			Set-Screens 'camera-off'
			Assert-Screens 'camera off' $false | Out-Null
			Save-Both '3-off'
			Set-Screens 'camera-on'
			Assert-Screens 'camera on again' $true | Out-Null
			Set-Screens 'screen-off'
			Assert-Screens 'Screen off' $false | Out-Null
			Set-Screens 'screen-on'
			Assert-Screens 'Screen on again' $true | Out-Null

			Invoke-PictureScene 'screen_build' @{ OWNER = 'guest' } | Out-Null
			Assert-Screens 'placed for the guest' $true 'Guest' | Out-Null
			Save-Both '4-guest-owns'
			Set-Screens 'camera-to-host'
			Assert-Screens 'the camera changed owner' $false 'Host' | Out-Null
			Set-Screens 'camera-to-guest'
			Assert-Screens 'the camera is the guest''s again' $true 'Guest' | Out-Null
			Set-Screens 'camera-gone'
			Assert-Screens 'the camera was removed' $false | Out-Null

			Invoke-PictureScene 'screen_helpers' | Out-Null
			Invoke-HostAlone 'screen_helpers_tool' | Out-Null
			Invoke-GuestScene 'screen_helpers_tool' | Out-Null
			Assert-Helpers
			Save-Both '5-wire-tool'

			$code = Join-Path ( [IO.Path]::GetTempPath() ) "buildkit-camera-owner-$PID.txt"
			[IO.File]::WriteAllText( $code, 'return CircuitFeedCameraTests.OtherOwner() ?? "";' )
			try { $said = "$( ( Invoke-PictureScript 'game.cs' @{ CODE = $code } ).text )" } finally { Remove-Item -LiteralPath $code }
			Write-Host "  OtherOwner: $said"
			if ( $said -notmatch '^(ok|PASS|)$' ) { $script:Failed.Add( "OtherOwner: $said" ) }
		}
	}
	finally { try { & powershell -NoProfile -ExecutionPolicy Bypass -File $compare Stop | Out-Null } catch { Write-Host "Closing the joined game: $_" } }
}
Write-Host 'PASS everyone near a Screen sees its picture. Look at the pictures too.'
