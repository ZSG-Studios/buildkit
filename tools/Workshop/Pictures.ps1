# Shared by Take-Pictures.ps1 and Take-SharingPicture.ps1. Everything here talks to the running Buildkit Play editor.
. ( Join-Path ( Split-Path -Parent $PSScriptRoot ) 'Harness.ps1' )
$script:PictureFolder = Join-Path $script:BuildkitRoot 'Exports/Workshop/new'
$script:Taken = [Collections.Generic.List[string]]::new()
$script:Failed = [Collections.Generic.List[string]]::new()
$script:PlayStarted = $false

function Invoke-PictureScript( [string] $File, [hashtable] $With = @{} ) {
	return Invoke-HarnessScript ( Join-Path $PSScriptRoot $File ) $With
}

# Runs a body in the game's own script context, with common.cs in front of it. Throws what the body calls a failure.
function Invoke-PictureScene( [string] $Name, [hashtable] $With = @{} ) {
	$code = [IO.File]::ReadAllText( ( Join-Path $PSScriptRoot 'common.cs' ) ) + "`n" +
		[IO.File]::ReadAllText( ( Join-Path $PSScriptRoot "scenes/$Name.cs" ) )
	foreach ( $key in $With.Keys ) { $code = $code.Replace( "__${key}__", "$( $With[$key] )" ) }
	$path = Join-Path ( [IO.Path]::GetTempPath() ) ( 'buildkit-picture-' + [guid]::NewGuid() + '.txt' )
	[IO.File]::WriteAllText( $path, $code, [Text.UTF8Encoding]::new( $false ) )
	try { $text = "$( ( Invoke-PictureScript 'game.cs' @{ CODE = $path } ).text )" }
	finally { Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue }
	if ( $text -like 'FAILED*' ) { throw $text }
	return $text
}

# Selects a tool and remembers its saved settings before anything changes them.
function Use-PictureTool( [string] $Tool ) {
	Invoke-PictureScene 'tool' @{ TOOL = $Tool } | Out-Null
	Start-Sleep -Milliseconds 600
	Invoke-PictureScript 'settings.cs' @{ COMMAND = 'remember' } | Out-Null
}

function Show-PictureMenu( [string] $Page = 'tools', [string] $Folder = '' ) {
	$menu = Invoke-PictureScript 'menu.cs' @{ COMMAND = 'open'; PAGE = $Page; FOLDER = $Folder }
	if ( $menu.problem ) { throw $menu.problem }
	Start-Sleep -Milliseconds 1200
}
function Hide-PictureMenu { Invoke-PictureScript 'menu.cs' @{ COMMAND = 'close'; PAGE = ''; FOLDER = '' } | Out-Null }

# Holds or taps an attack key for the player. -Tap presses once after half a second.
function Start-PicturePress( [string] $Key, [switch] $Tap ) {
	Invoke-PictureScene 'press' @{ KEY = $Key; HOLD = "$( -not $Tap )".ToLowerInvariant() } | Out-Null
}
# Waits until the notices have faded, so none covers the picture.
function Wait-PictureNotices( [int] $Seconds = 20 ) {
	for ( $i = 0; $i -lt $Seconds * 2; $i++ ) { if ( ( Invoke-PictureScene 'notices' ) -eq '0' ) { return }; Start-Sleep -Milliseconds 500 }
	throw 'Notices still cover the picture.'
}
function Stop-PicturePress { Invoke-PictureScene 'release' | Out-Null }

# Saves one 1920x1080 picture. -Free uses the scene's own camera without the HUD. -AfterPress waits for a tap first.
function Save-Picture( [string] $Name, [switch] $Free, [switch] $AfterPress ) {
	$path = Join-Path $script:PictureFolder "$Name.png"
	if ( Test-Path -LiteralPath $path ) { Remove-Item -LiteralPath $path }
	$shot = Invoke-PictureScript 'shot.cs' @{ OUT = $path; FREE = "$Free".ToLowerInvariant(); PRESSED = "$AfterPress".ToLowerInvariant() }
	if ( $shot.problem ) { throw $shot.problem }
	if ( -not ( Test-Path -LiteralPath $path ) ) { throw 'No picture was written.' }
	$bytes = [IO.File]::ReadAllBytes( $path )
	$width = $bytes[18] * 256 + $bytes[19]
	$height = $bytes[22] * 256 + $bytes[23]
	if ( $width -ne 1920 -or $height -ne 1080 ) { Remove-Item -LiteralPath $path; throw "Wrong size: ${width}x$height" }
	$script:Taken.Add( $Name )
	Write-Host "  saved $Name"
}

# One picture's steps. A failure is listed at the end and the rest still run. The set is cleared either way.
function Step-Picture( [string] $Name, [scriptblock] $Steps ) {
	Write-Host $Name
	try { & $Steps }
	catch { $script:Failed.Add( "$Name`: $( "$_" -replace '\s+', ' ' )" ); Write-Host "  FAILED $_" }
	finally {
		foreach ( $undo in { Stop-PicturePress }, { Hide-PictureMenu }, { Invoke-PictureScene 'clear' | Out-Null } ) {
			try { & $undo } catch { $script:Failed.Add( "$Name (clearing the set): $( "$_" -replace '\s+', ' ' )" ) }
		}
	}
}

# Pictures of older code than the disk holds do not count, so the set is taken over once.
function Invoke-PictureSession( [string] $Owner, [scriptblock] $Pictures ) {
	foreach ( $attempt in 1, 2 ) {
		$script:Edited = @()
		$script:Taken.Clear()
		$script:Failed.Clear()
		$script:PlayStarted = $false
		try { Invoke-PictureRun $Owner $Pictures }
		catch { if ( -not $script:Edited.Count ) { throw }; Write-Host $_ }
		if ( -not $script:Edited.Count ) { return }
		Write-Host "NO RESULT: scripts changed while the pictures were taken: $( $script:Edited -join ', ' )"
	}
	throw 'Scripts changed during both attempts. Take the pictures once nobody is saving scripts.'
}

# Takes the editor's lock, starts Play at 1920x1080, runs the pictures and puts everything back.
# BUILDKIT_PICTURE_PID takes them in that open Extender test copy instead: its scripts are fixed and its scene stays.
function Invoke-PictureRun( [string] $Owner, [scriptblock] $Pictures ) {
	$env:FACEPUNCH_ENGINE = Get-MasterEngine
	New-Item -ItemType Directory -Force $script:PictureFolder | Out-Null
	$copy = [int] $env:BUILDKIT_PICTURE_PID
	if ( -not $copy ) { Enter-Harness "test:$Owner" 1200 }
	$scenePath = $null
	$view = $null
	try {
		if ( $copy ) {
			$script:HarnessEditorId = $copy
			if ( ( Invoke-HarnessTool 'editor_status' | ConvertFrom-Json ).IsPlaying ) { Invoke-HarnessTool 'play_stop' | Out-Null; Start-Sleep -Seconds 2 }
		}
		else { Confirm-HarnessEditor }
		$status = Invoke-HarnessTool 'editor_status' | ConvertFrom-Json
		if ( $status.IsPlaying ) { throw 'Someone is in Play. Stop it first.' }
		if ( $status.SceneHasUnsavedChanges ) { throw 'The open scene has unsaved changes.' }
		$scenePath = $status.ActiveScenePath
		$compile = @( if ( -not $copy ) { Update-HarnessScripts } )
		if ( $compile.Count ) { throw "The scripts do not compile: $( $compile -join ' | ' )" }
		if ( $copy ) {
			# Its own start map is a dark hall. The bright flat one, set each time: an earlier run may have left another.
			$code = Join-Path ( [IO.Path]::GetTempPath() ) "buildkit-picture-map-$PID.cs"
			'var s = ResourceLibrary.Get<SceneFile>( "scenes/extender_start.scene" ); if ( s is null ) return "no scene"; Editor.EditorScene.OpenScene( s ); LaunchArguments.Map = "maps/dev/preview_flat.vpk"; return "ok";' | Set-Content -LiteralPath $code -Encoding ascii
			$answer = "$( Invoke-HarnessTool 'run_csharp' @{ path = $code.Replace( '\', '/' ) } )"
			Remove-Item -LiteralPath $code
			if ( $answer -notmatch '\bok\b' ) { throw "The map was not set: $answer" }
		}
		else { Open-HarnessTestScene }
		$view = ( Invoke-PictureScript 'view.cs' @{ COMMAND = 'read' } ).view
		$since = Get-HarnessConsoleCursor
		$script:PlayStarted = $true
		Invoke-HarnessTool 'play_start' | Out-Null
		Wait-HarnessPlay
		Invoke-PictureScript 'view.cs' @{ COMMAND = 'force' } | Out-Null
		Start-Sleep -Seconds 1
		$size = ( Invoke-PictureScript 'view.cs' @{ COMMAND = 'read' } ).size
		if ( $size -ne '1920x1080' ) { throw "The game view is $size, not 1920x1080." }
		Invoke-PictureScript 'names.cs' @{ COMMAND = 'hide' } | Out-Null
		Invoke-PictureScene 'quiet' | Out-Null
		& $Pictures
		$script:Edited = @( if ( -not $copy ) { Get-HarnessChangedScripts } )
		$problems = @( Get-HarnessConsoleProblems $since )
		if ( $problems.Count ) { Write-Host "Console:`n$( $problems -join "`n" )" }
	}
	finally {
		$restore = [ordered]@{}
		if ( $script:PlayStarted ) {
			$restore['tool settings'] = { $r = Invoke-PictureScript 'settings.cs' @{ COMMAND = 'restore' }; if ( $r.problem ) { throw $r.problem } }
			$restore['names'] = { Invoke-PictureScript 'names.cs' @{ COMMAND = 'show' } | Out-Null }
			$restore['view size'] = { $r = Invoke-PictureScript 'view.cs' @{ COMMAND = 'restore' }; if ( $r.problem ) { throw $r.problem } }
			$restore['Play'] = { Invoke-HarnessTool 'play_stop' | Out-Null; Start-Sleep -Seconds 3 }
			$restore['view mode'] = {
				$now = ( Invoke-PictureScript 'view.cs' @{ COMMAND = 'read' } ).view
				if ( $view -and $now -ne $view ) { throw "The view was $view and is now $now." }
			}
		}
		if ( -not $copy -and $scenePath -and $scenePath -ne 'scenes/testing_scene.scene' ) {
			$restore['open scene'] = { Invoke-HarnessTool 'open_scene' @{ path = $scenePath } | Out-Null }
		}
		try {
			foreach ( $what in $restore.Keys ) {
				try { & $restore[$what] } catch { $script:Failed.Add( "Putting back the $what`: $( "$_" -replace '\s+', ' ' )" ) }
			}
		}
		finally { if ( -not $copy ) { Exit-Harness } }
	}
	Write-Host "`n$( $script:Taken.Count ) pictures in $script:PictureFolder"
	if ( $script:Failed.Count ) { throw "Not done:`n$( $script:Failed -join "`n" )" }
}
