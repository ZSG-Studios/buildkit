<#
.SYNOPSIS
Opens and drives one editor on the Sandbox Extender, or on Steam's Sandbox to compare with.

.DESCRIPTION
Open starts the editor without taking focus and waits for it. Key and Click go through the engine's input router,
so the desktop keyboard and mouse stay the user's. Shot saves the game camera with its UI. Close asks the window
to close; it never kills the process. Only one editor of ours should be open at a time.

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Extender-Editor.ps1 Open
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Extender-Editor.ps1 Call -Tool play_start
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Extender-Editor.ps1 Key -Key KEY_Q -Down
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Extender-Editor.ps1 Shot -Out Exports/Compare/extender-spawnmenu.png
#>
param(
	[Parameter( Mandatory, Position = 0 )][ValidateSet( 'Open', 'Call', 'Run', 'Key', 'Click', 'Text', 'Size', 'Shot', 'Close' )][string] $Action,
	[switch] $Sandbox,
	[string] $Tool,
	[hashtable] $Arguments,
	[string] $Code,
	[string] $Key,
	[switch] $Down,
	[switch] $Up,
	[int] $X,
	[int] $Y,
	[string] $Text,
	[int] $Width = 1280,
	[int] $Height = 720,
	[switch] $Reset,
	[string] $Out
)

$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Harness.ps1' )
. ( Join-Path $PSScriptRoot 'SharedAssets.ps1' )
$engine = Split-Path -Parent ( Split-Path -Parent ( Split-Path -Parent ( Get-SboxCli ) ) )
# Sandbox to compare with is the engine's own game/addons/sandbox: the editor refuses a second copy of
# facepunch.sandbox. It must be the locked tree and untouched, since the editor writes into the project it opens.
$repository = Split-Path -Parent $engine
$sandboxProject = Join-Path $engine 'addons\sandbox\sandbox.sbproj'
function Get-SandboxChanges { @( git -C $repository status --porcelain -- game/addons/sandbox ) }
if ( $Sandbox -and $Action -eq 'Open' ) {
	$locked = ( Get-Content ( Join-Path $script:BuildkitRoot 'extender\SandboxBase.txt' ) | Where-Object { $_ -like 'tree *' } ) -replace '^tree ', ''
	$tree = git -C $repository rev-parse HEAD:game/addons/sandbox
	if ( $tree -ne $locked -or ( Get-SandboxChanges ) ) { throw "The engine's Sandbox is not the locked, unchanged one (tree $tree)." }
}
$project = if ( $Sandbox ) { $sandboxProject } else { Join-Path $script:BuildkitRoot 'extender\sandbox_extender.sbproj' }

function Find-Editor {
	@( Get-CimInstance Win32_Process -Filter "Name = 'sbox-dev.exe'" |
		Where-Object { $_.CommandLine.Replace( '/', '\' ).IndexOf( $project, [StringComparison]::OrdinalIgnoreCase ) -ge 0 } )
}

$editors = @( Find-Editor )
if ( $Action -eq 'Open' ) {
	Assert-OnlySharedEditor $project
	if ( -not $editors ) {
		$env:FACEPUNCH_ENGINE = $engine
		Start-HarnessWindow ( Join-Path $engine 'sbox-dev.exe' ) "-project `"$project`" -mcp +net_local_port $script:ExtenderPort" | Out-Null
	}
}
if ( $Action -eq 'Open' ) {
	$ErrorActionPreference = 'Continue'
	for ( $i = 0; $i -lt 90; $i++ ) {
		Start-Sleep -Seconds 10
		$editors = @( Find-Editor )
		if ( $editors ) { & ( Get-SboxCli ) --connect $editors[0].ProcessId --call editor_status *> $null; if ( $LASTEXITCODE -eq 0 ) { "ready: pid $( $editors[0].ProcessId )"; exit 0 } }
	}
	throw "The editor on $project did not answer within 15 minutes."
}
if ( $editors.Count -ne 1 ) { throw "Expected one editor on $project, found $( $editors.Count ). Run Open first." }
$script:HarnessEditorId = $editors[0].ProcessId

function Invoke-Code( [string] $Body ) {
	$path = Join-Path ( [IO.Path]::GetTempPath() ) ( 'buildkit-extender-' + [guid]::NewGuid() + '.cs' )
	[IO.File]::WriteAllText( $path, $Body, [Text.UTF8Encoding]::new( $false ) )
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
	'Call' {
		if ( $Tool -eq 'network_spawn_instance' ) { Wait-SharedAssets $project }
		Invoke-HarnessTool $Tool $Arguments
		if ( $Tool -eq 'play_start' ) { try { Wait-HarnessPlay } catch { Invoke-HarnessTool 'play_stop' | Out-Null; throw } }
	}
	'Run' { Invoke-Code $Code }
	'Key' {
		# Neither switch is a tap; -Down holds the key until a later -Up.
		$body = ''
		if ( $Down -or -not $Up ) { $body += "Send( `"OnKey`", `"$Key`", `"$Key`", true, false );`nawait Task.Delay( 200 );`n" }
		if ( $Up -or -not $Down ) { $body += "Send( `"OnKey`", `"$Key`", `"$Key`", false, false );`nawait Task.Delay( 400 );`n" }
		Invoke-Code ( $send + $body + 'return "ok";' )
	}
	'Click' {
		Invoke-Code ( $send + "Send( `"OnMousePositionChange`", ${X}f, ${Y}f, 1f, 1f );`nawait Task.Delay( 200 );`nSend( `"OnMouseButton`", `"MouseLeft`", true, 1 );`nawait Task.Delay( 120 );`nSend( `"OnMouseButton`", `"MouseLeft`", false, 1 );`nawait Task.Delay( 700 );`nreturn `"ok`";" )
	}
	'Text' { Invoke-Code ( $send + "foreach ( var c in `"$Text`" ) { Send( `"OnText`", c.ToString() ); await Task.Delay( 60 ); }`nreturn `"ok`";" ) }
	'Size' {
		$to = if ( $Reset ) { 'default' } else { "new Vector2( $Width, $Height )" }
		Invoke-Code "Editor.SceneViewWidget.Current.SetForceResolution( $to ); return `"ok`";"
	}
	'Shot' {
		$reply = Invoke-HarnessTool 'camera_screenshot' @{ width = $Width; height = $Height; includeUi = $true }
		$file = [regex]::Match( $reply, '[A-Za-z]:\\[^\r\n]*?\.png' ).Value
		if ( -not $file -or -not ( Test-Path -LiteralPath $file ) ) { throw "No picture: $reply" }
		New-Item -ItemType Directory -Force ( Split-Path -Parent ( [IO.Path]::GetFullPath( $Out ) ) ) | Out-Null
		Copy-Item -LiteralPath $file -Destination $Out -Force
		"saved $Out"
	}
	'Close' {
		$status = Invoke-HarnessTool 'editor_status' | ConvertFrom-Json
		if ( $status.IsPlaying ) { Invoke-HarnessTool 'play_stop' | Out-Null; $status = Invoke-HarnessTool 'editor_status' | ConvertFrom-Json }
		if ( $status.SceneHasUnsavedChanges ) { throw 'The scene has unsaved changes: left open.' }
		$process = Get-Process -Id $script:HarnessEditorId
		$null = $process.CloseMainWindow()
		if ( -not $process.WaitForExit( 120000 ) ) { throw 'The editor did not close; left running.' }
		if ( $Sandbox -and ( Get-SandboxChanges ) ) { Write-Warning "The editor changed the engine's Sandbox: $( Get-SandboxChanges )" }
		'closed'
	}
}
