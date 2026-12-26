<#
.SYNOPSIS
Launches a second local game instance that joins the Play editor WITH the addon files.

.DESCRIPTION
The addons reach a guest as the server package "local.buildkit_play", which a client installs only
if it has that project registered. A plain guest therefore gets the scripts but none of the models,
sounds, styles or language files. This launches the guest with its own remote-control server,
registers play/play.sbproj and its asset folder in it and reconnects. It also keeps published Buildkit Workshop copies, which would override the checkout, off the guest.

Run it while holding the Play lock, with the editor in Play and hosting (network_start_hosting).
Returns the guest's process id. Stop-Process that id and call network_disconnect when done.
#>
param(
	[int] $TimeoutSeconds = 120,
	# 2 for a second guest beside the first.
	[ValidateRange( 1, 8 )][int] $Instance = 1,
	# A visible 1080p window that takes no focus, for pictures of the window itself. A minimized one draws nothing.
	[switch] $Window
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Engine.ps1')
$engine = Get-MasterEngine
$cli = Join-Path $engine 'bin\managed\sbox-cli.exe'
$project = Join-Path (Split-Path -Parent $PSScriptRoot) 'play\play.sbproj'

# The host also advertises whatever this Steam account subscribes to, and a guest prefers those files over
# the local ones. Published Buildkit copies are older than the checkout, so take them out of the host's
# list for this session. Subscriptions and downloaded files are not touched.
$steam = (Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath
$stale = @()
if ($steam) {
	$stale = @(Get-ChildItem (Join-Path $steam 'steamapps\workshop\content\590830\*\metadata.json') -ErrorAction SilentlyContinue |
		Where-Object { (Get-Content -LiteralPath $_.FullName -Raw) -match '"Title"\s*:\s*"(\[DEV\] )?(Buildkit|Kestrel) \|' } |
		ForEach-Object { $_.Directory.Name })
}
if ($stale.Count) {
	$ids = ($stale | ForEach-Object { "`"$_`"" }) -join ', '
	$hide = @"
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
var dllType = AppDomain.CurrentDomain.GetAssemblies().Select( a => a.GetType( "Sandbox.GameInstanceDll" ) ).First( t => t is not null );
var items = dllType.GetField( "WorkshopItems", flags ).GetValue( dllType.GetProperty( "Current", flags ).GetValue( null ) );
var table = items.GetType().GetProperty( "StringTable", flags )?.GetValue( items ) ?? items.GetType().GetField( "StringTable", flags ).GetValue( items );
foreach ( var id in new[] { $ids } ) table.GetType().GetMethod( "Remove", flags, new[] { typeof( string ) } ).Invoke( table, new object[] { id } );
return "guest-hidden";
"@
	$file = Join-Path ([IO.Path]::GetTempPath()) 'buildkit-hide-workshop.cs'
	[IO.File]::WriteAllText($file, $hide)
	$json = (@{ path = $file.Replace('\', '/') } | ConvertTo-Json -Compress).Replace('"', '\"')
	$previous = $ErrorActionPreference
	$ErrorActionPreference = 'Continue'
	$answer = (& $cli --connect (Split-Path -Parent $project) --call run_csharp $json 2>&1 | Out-String)
	$ErrorActionPreference = $previous
	if ($answer -notmatch 'guest-hidden') { throw "Could not hide the old Workshop copies from the guest: $answer" }
}

. (Join-Path $PSScriptRoot 'Harness.ps1')
. (Join-Path $PSScriptRoot 'SharedAssets.ps1')
if ( ( Get-OurHost 55333 ) -ne $project ) { throw 'Port 55333 is not hosted by Buildkit Play.' }
Wait-SharedAssets $project
$start = "-joinlocal +net_local_port 55333 +instanceid $Instance -mcp -sw"
$guest = if ( $Window ) { Start-HarnessWindow ( Join-Path $engine 'sbox.exe' ) "$start -w 1920 -h 1080" }
else { (Start-Process (Join-Path $engine 'sbox.exe') -ArgumentList "$start -w 1280 -h 720" -WorkingDirectory $engine -PassThru -WindowStyle Minimized).Id }
try {
	Add-PlayToGuest $guest $TimeoutSeconds
	Assert-GuestAddons $guest
	$script:HarnessEditorId = $guest
	Assert-HarnessNoWorkshopAddons
	Assert-GuestDownloads $guest
	Assert-HarnessCode $guest
}
catch {
	Stop-Process -Id $guest -ErrorAction SilentlyContinue
	throw
}
$guest
