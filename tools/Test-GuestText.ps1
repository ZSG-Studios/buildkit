<#
.SYNOPSIS
Release check: a real second client gets all our files and shows every addon's texts.

.DESCRIPTION
Starts Play in the Buildkit editor with a private session, joins one game window, and requires 0 failed downloads of
our files, every key of every addon's .lang file to resolve in that game, and no raw key in the tool sheets, port cards
and guide. Labels that are empty in the joined game but not in the host's Play fail too. Saves pictures of the joined
game, then closes it and stops Play. No other editor may use the addon folders (SharedAssets.ps1).

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Test-GuestText.ps1
#>
param( [string] $Out = 'Exports/Release/A/guest-text' )

$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Harness.ps1' )
. ( Join-Path $PSScriptRoot 'SharedAssets.ps1' )
$compare = Join-Path $PSScriptRoot 'Compare-Game.ps1'
$work = Join-Path ( [IO.Path]::GetTempPath() ) "buildkit-guest-text-$PID"
New-Item -ItemType Directory -Force $work | Out-Null
$failed = [Collections.Generic.List[string]]::new()

$keys = foreach ( $file in Get-ChildItem ( Join-Path $BuildkitRoot '*\Assets\*\*.lang' ) | Where-Object { $script:SharedAddons -contains $_.BaseName } ) {
	foreach ( $match in [regex]::Matches( [IO.File]::ReadAllText( $file.FullName ), '(?m)^\s*"([^"]+)"\s*:\s*\{' ) ) { "$( $file.BaseName ).$( $match.Groups[1].Value )" }
}
[IO.File]::WriteAllLines( "$work\keys.txt", [string[]]( $keys | Sort-Object -Unique ) )
$body = [IO.File]::ReadAllText( ( Join-Path $PSScriptRoot 'GuestText.cs' ) ).Replace( '__KEYS__', "$work\keys.txt" )
[IO.File]::WriteAllText( "$work\all.cs", $body.Replace( '__CARDS__', '' ) )
[IO.File]::WriteAllText( "$work\cards.cs", $body.Substring( 0, $body.IndexOf( '__CARDS__' ) ) + 'return "PROBLEMS " + string.Join( " | ", problems );' )
[IO.File]::WriteAllText( "$work\host.cs", 'Networking.CreateLobby( new Sandbox.Network.LobbyConfig { Privacy = Sandbox.Network.LobbyPrivacy.Private } ); await Task.Delay( 1500 ); return Networking.IsHost;' )
[IO.File]::WriteAllText( "$work\ready.cs", 'return Player.FindLocalPlayer().IsValid() && Player.FindLocalPlayer().GameObject.Components.Get<PlayerInventory>( FindMode.EverythingInSelfAndDescendants )?.GetWeapon<Toolgun>() is not null;' )

function Invoke-Body( [int] $Process, [string] $Name ) {
	$script:HarnessEditorId = $Process
	( Invoke-HarnessTool 'run_csharp' @{ path = "$work\$Name.cs".Replace( '\', '/' ) } | Out-String ).Trim()
}
function Get-Line( [string] $Report, [string] $Name ) { [regex]::Match( $Report, "(?m)^$Name (.*)$" ).Groups[1].Value.Trim() }

Enter-Harness 'test:guest-text' -Editor 1 -TimeoutSeconds 1800
$editor = 0
$playing = $false
try {
	Confirm-HarnessEditor
	$editor = ( Get-HarnessProcess ).Id
	$problems = @( Update-HarnessScripts )
	if ( $problems ) { throw "The scripts do not compile: $( $problems[0] )" }
	Open-HarnessTestScene
	Invoke-HarnessTool 'play_start' | Out-Null
	$playing = $true
	Wait-HarnessPlay
	Invoke-Body $editor 'host' | Out-Null
	$answer = & powershell -NoProfile -ExecutionPolicy Bypass -File $compare Client -Port 55333 -Width 1920 -Height 1080
	if ( $LASTEXITCODE ) { throw "The game did not join: $answer" }
	$answer | Out-Host
	$game = [int][regex]::Match( "$answer", 'game pid (\d+)' ).Groups[1].Value
	for ( $i = 0; $i -lt 30; $i++ ) { try { if ( ( Invoke-Body $game 'ready' ) -match 'true' ) { break } } catch { }; Start-Sleep -Seconds 2 }

	$guest = Invoke-Body $game 'all'
	& powershell -NoProfile -ExecutionPolicy Bypass -File $compare Shot -Out "$Out-guide.png"
	# The port cards once more, for a picture with the menus closed.
	& powershell -NoProfile -ExecutionPolicy Bypass -File $compare Key -Key KEY_ESCAPE | Out-Null
	Invoke-Body $game 'cards' | Out-Null
	& powershell -NoProfile -ExecutionPolicy Bypass -File $compare Shot -Out "$Out-cards.png"
	Assert-GuestDownloads $game
	$own = Invoke-Body $editor 'all'

	Write-Host "joined game: $( ( $guest -split "`n" )[0] )"
	Write-Host "host:        $( ( $own -split "`n" )[0] )"
	# A running editor can lag behind a text added since it opened. The joined game has just read the files, so it decides.
	if ( Get-Line $own 'UNRESOLVED' ) { Write-Host "not yet read by the open editor: $( Get-Line $own 'UNRESOLVED' )" }
	Write-Host "panels seen: $( Get-Line $guest 'PANELS' )"
	if ( $guest -notmatch '^keys=([1-9]\d*) unresolved=0 ' ) { $failed.Add( "texts that do not resolve: $( Get-Line $guest 'UNRESOLVED' )" ) }
	foreach ( $name in 'RAW', 'PROBLEMS' ) { if ( Get-Line $guest $name ) { $failed.Add( "$name in the joined game: $( Get-Line $guest $name )" ) } }
	$empty = @( ( Get-Line $guest 'EMPTY' ) -split ' \| ' | Where-Object { $_ -and ( ( Get-Line $own 'EMPTY' ) -split ' \| ' ) -notcontains $_ } )
	if ( $empty ) { $failed.Add( "empty only in the joined game: $( $empty -join ' | ' )" ) }
	$unseen = @( ( Get-Line $own 'PANELS' ) -split ',' | Where-Object { $_ -and ( ( Get-Line $guest 'PANELS' ) -split ',' ) -notcontains $_ } )
	if ( $unseen ) { $failed.Add( "panels only the host shows: $( $unseen -join ', ' )" ) }
}
catch { $failed.Add( ( "$_" -replace '\s+', ' ' ) ) }
finally {
	try { & powershell -NoProfile -ExecutionPolicy Bypass -File $compare Stop | Out-Null } catch { }
	try { if ( $playing ) { $script:HarnessEditorId = $editor; Invoke-HarnessTool 'play_stop' | Out-Null } }
	finally { Exit-Harness; Remove-Item -LiteralPath $work -Recurse -ErrorAction SilentlyContinue }
}
$failed | ForEach-Object { Write-Host "FAIL $_" }
if ( $failed.Count ) { exit 1 }
Write-Host 'PASS a joined game shows every text'
