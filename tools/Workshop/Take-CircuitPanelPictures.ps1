<#
.SYNOPSIS
Takes Circuit's two panel pictures, the Wire panel and the part guide, at 1920x1080.

.DESCRIPTION
Needs the Buildkit Play editor open and stopped. Pictures go to Exports/Workshop/new as circuit_wire_panel and
circuit_guide. Both stand in front of the lit board from scenes/room.cs. Look at both pictures before using them.

With Play stopped it starts Play and stops it afterwards. In a Play these tools already started, it takes the editor's
lock, works in that Play and leaves it running. The view size and the tool settings are put back either way.

.PARAMETER Only
Take only these, for a redo after a fix: wire, guide.

.PARAMETER Extra
A script that is dot-sourced to add its own steps to $sets, such as the checks of one Play turn.

.PARAMETER Editor
Which test editor to lock. 0 takes the usual choice.
#>
param( [string[]] $Only, [string] $Extra, [int] $Editor = 0 )
$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Pictures.ps1' )

# Like Invoke-PictureScene, for a body that lives in this file.
function Invoke-PanelScene( [string] $Body ) {
	$code = [IO.File]::ReadAllText( ( Join-Path $PSScriptRoot 'common.cs' ) ) + "`n" + $Body
	$path = Join-Path ( [IO.Path]::GetTempPath() ) ( 'buildkit-picture-' + [guid]::NewGuid() + '.txt' )
	[IO.File]::WriteAllText( $path, $code, [Text.UTF8Encoding]::new( $false ) )
	try { $text = "$( ( Invoke-PictureScript 'game.cs' @{ CODE = $path } ).text )" }
	finally { Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue }
	if ( $text -like 'FAILED*' ) { throw $text }
	return $text
}

# Stands the player straight in front of the gate, so its port cards are in the middle and the tool menu is beside them.
$aimAtGate = @'
var gate = scene.GetAllComponents<CircuitComponent>().FirstOrDefault( x => x.WireLabel == "Either switch" );
if ( !gate.IsValid() ) return "FAILED no gate";
var at = gate.WorldPosition;
Look( (at + gate.WorldRotation.Forward * 80f).WithZ( 0 ), at );
return "ok";
'@

$gateAimed = @'
var wire = HeldTool() as CircuitWireTool;
// Middle mouse opens the panel; this is the same without the button.
if ( wire.IsValid() && !wire.Aimed.IsValid() ) wire.Open( wire.Looked, player.EyeTransform.ForwardRay );
var aimed = wire?.Aimed;
return aimed.IsValid() && aimed.WireLabel == "Either switch" ? "ok" : "FAILED the Wire tool is not on the gate";
'@

$tidy = @'
var either = scene.GetAllComponents<CircuitComponent>().FirstOrDefault( x => x.WireLabel == "Either switch" );
if ( !either.IsValid() ) return "FAILED no gate";
CircuitLimits.Reset();
// Unwired first, so the gate does not list a wire to a part that is gone. Its only output goes to the lamp.
if ( CircuitHost.Hooks().Unwire( me, either, "Out" ) is { } refused ) return "FAILED unwire: " + refused;
foreach ( var part in scene.GetAllComponents<CircuitComponent>().ToArray() )
{
	if ( part.WireLabel == "Hall light" ) part.GameObject.DestroyImmediate();
	else if ( part.WireLabel == "Light switch" ) part.WireLabel = "Porch";
}
return "ok";
'@

# The guide with empty hands, so no tool text or hand is behind it.
$openGuide = @'
var inventory = player.GetComponent<PlayerInventory>();
if ( inventory.ActiveWeapon.IsValid() ) inventory.SwitchWeapon( inventory.ActiveWeapon, true );
var lamp = scene.GetAllComponents<CircuitComponent>().FirstOrDefault( x => x.WireLabel == "Hall light" );
if ( !lamp.IsValid() ) return "FAILED no lamp";
CircuitHelpPanel.OpenAt( lamp, null );
return CircuitHelpPanel.IsOpen() ? "ok" : "FAILED the guide did not open";
'@

$guideWhole = @'
var guide = CircuitHelpPanel.Current();
if ( guide is null || guide.Selected != "display.lamp" ) return "FAILED the guide is not on the lamp";
foreach ( var panel in guide.Children )
{
	var box = panel.Box.Rect;
	if ( box.Left < 0 || box.Top < 0 || box.Right > Screen.Width || box.Bottom > Screen.Height ) return $"FAILED the guide is not whole on screen: {box}";
}
return "ok";
'@

$closeGuide = @'
CircuitHelpPanel.Current()?.Close();
return "ok";
'@

$sets = [ordered]@{
	wire = {
		Use-PictureTool 'circuit_wire'
		Invoke-PictureScene 'room' | Out-Null
		Start-Sleep -Seconds 1
		# No lamp, whose range label covers the port cards, and a switch name short enough not to scroll in the panel.
		Invoke-PanelScene $tidy | Out-Null
		Invoke-PanelScene $aimAtGate | Out-Null
		Start-Sleep -Seconds 2
		Invoke-PanelScene $gateAimed | Out-Null
		Show-PictureMenu
		Save-Picture 'circuit_wire_panel'
	}
	guide = {
		Use-PictureTool 'circuit_wire'
		Invoke-PictureScene 'room' | Out-Null
		Start-Sleep -Seconds 1
		try {
			Invoke-PanelScene $openGuide | Out-Null
			Start-Sleep -Seconds 2
			Invoke-PanelScene $guideWhole | Out-Null
			Save-Picture 'circuit_guide'
		}
		finally { Invoke-PanelScene $closeGuide | Out-Null }
	}
}
if ( $Extra ) { . $Extra }

# Invoke-PictureSession for a Play that is already running: nothing is started, stopped or reopened.
function Invoke-AttachedRun( [scriptblock] $Pictures ) {
	$view = ( Invoke-PictureScript 'view.cs' @{ COMMAND = 'read' } ).view
	$since = Get-HarnessConsoleCursor
	try {
		Invoke-PictureScript 'view.cs' @{ COMMAND = 'force' } | Out-Null
		Start-Sleep -Seconds 1
		$size = ( Invoke-PictureScript 'view.cs' @{ COMMAND = 'read' } ).size
		if ( $size -ne '1920x1080' ) { throw "The game view is $size, not 1920x1080." }
		Invoke-PictureScript 'names.cs' @{ COMMAND = 'hide' } | Out-Null
		Invoke-PictureScene 'quiet' | Out-Null
		& $Pictures
		$problems = @( Get-HarnessConsoleProblems $since )
		if ( $problems.Count ) { Write-Host "Console:`n$( $problems -join "`n" )" }
		$edited = @( Get-HarnessChangedScripts )
		if ( $edited.Count ) { $script:Failed.Add( "NO RESULT: scripts changed during the run: $( $edited -join ', ' )" ) }
	}
	finally {
		foreach ( $undo in @(
			{ $r = Invoke-PictureScript 'settings.cs' @{ COMMAND = 'restore' }; if ( $r.problem ) { throw $r.problem } },
			{ Invoke-PictureScript 'names.cs' @{ COMMAND = 'show' } | Out-Null },
			{ $r = Invoke-PictureScript 'view.cs' @{ COMMAND = 'restore' }; if ( $r.problem ) { throw $r.problem } },
			{ $now = ( Invoke-PictureScript 'view.cs' @{ COMMAND = 'read' } ).view; if ( $view -and $now -ne $view ) { throw "The view was $view and is now $now." } } ) ) {
			try { & $undo } catch { $script:Failed.Add( "Putting back: $( "$_" -replace '\s+', ' ' )" ) }
		}
	}
}

$unknown = @( $Only | Where-Object { $_ -and -not $sets.Contains( $_ ) } )
if ( $unknown.Count ) { throw "Unknown set: $( $unknown -join ', ' )" }

$pictures = {
	foreach ( $name in @( $sets.PSBase.Keys ) ) {
		if ( -not $Only -or $name -in $Only ) { Step-Picture $name $sets[$name] }
	}
}

New-Item -ItemType Directory -Force $script:PictureFolder | Out-Null
Enter-Harness 'test:circuit-panel-pictures' 600 -Editor $Editor
$attached = $false
try {
	Confirm-HarnessEditor
	$attached = ( Invoke-HarnessTool 'editor_status' | ConvertFrom-Json ).IsPlaying
	if ( $attached ) {
		if ( -not ( Test-HarnessOwnPlay ) ) { throw 'A person started this Play, so it was left alone.' }
		$changed = @( Get-HarnessChangedScripts )
		if ( $changed.Count ) { throw "Play runs older code than the disk holds: $( $changed -join ', ' )" }
		Invoke-AttachedRun $pictures
	}
}
finally { Exit-Harness }
if ( -not $attached ) {
	Invoke-PictureSession 'circuit-panel-pictures' $pictures
	return
}
Write-Host "`n$( $script:Taken.Count ) pictures. Play was left running."
if ( $script:Failed.Count ) { throw "Not done:`n$( $script:Failed -join "`n" )" }
