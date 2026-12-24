# The one script that builds the patched Sandbox: Sandbox's files, unchanged but for Patches/. Never edit the copied
# files by hand. Extender's own code lives only in Code/Api and Code/Extender, which this leaves alone.
#
#   .\Update-Sandbox.ps1                    into extender/, from the Sandbox SandboxBase.txt locks, which
#                                           New-SandboxSnapshot.ps1 fetches. It stops if that is missing or changed
#   .\Update-Sandbox.ps1 -Engine <folder>   from that engine's own addons/sandbox instead
#   .\Update-Sandbox.ps1 -Source <folder>   from another Sandbox; it is only read. Steam's needs -Target too
#   .\Update-Sandbox.ps1 -Target <folder>   into a build folder for a host game: Sandbox, the patches, Code/Api,
#                                           Code/Extender and Code/CircuitVoice, all real files. Nothing there is
#                                           deleted, and a folder holding a game project is refused.
param(
	[string] $Engine,
	[string] $Source,
	[string] $Target = $PSScriptRoot
)

$ErrorActionPreference = 'Stop'
# The locked Sandbox unless -Engine names another, such as a local engine's own.
if ( -not $Engine -and -not $Source ) { $Engine = & ( Join-Path $PSScriptRoot 'New-SandboxSnapshot.ps1' ) -NoFetch | Select-Object -Last 1 }
if ( -not $Source ) {
	$Source = Join-Path $Engine 'addons/sandbox'
}
$source = [IO.Path]::GetFullPath( $Source ).TrimEnd( '\', '/' )
$out = [IO.Path]::GetFullPath( $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath( $Target ) ).TrimEnd( '\', '/' )
$own = $out -ieq $PSScriptRoot
# Steam ships most assets compiled only, so mirroring it here would delete the sources this folder holds.
if ( $own -and $source -match '[\\/]steamapps([\\/]|$)' ) { throw 'A Steam Sandbox is never copied into extender/. Build it with -Target <empty folder>.' }
if ( -not $own ) {
	if ( "$out\".StartsWith( "$source\", [StringComparison]::OrdinalIgnoreCase ) -or $out -match '[\\/]steamapps([\\/]|$)' ) {
		throw "Nothing is ever written into Sandbox or Steam: $out"
	}
	if ( Test-Path -Path ( Join-Path $out '*.sbproj' ) ) { throw "$out is a game project. Build into an empty folder and copy from there." }
}
if ( -not ( Test-Path -LiteralPath (Join-Path $source 'sandbox.sbproj') ) ) { throw "No Sandbox at $source" }

# A mirroring copy follows a link and deletes what it points at, which here is addon source. So every link is taken
# down first (the link only, never its target) and Link-Addons.ps1 puts them back afterwards.
function Remove-ExtenderLinks( [string] $Folder ) {
	foreach ( $child in Get-ChildItem -LiteralPath $Folder -Directory -Force ) {
		if ( $child.Attributes -band [IO.FileAttributes]::ReparsePoint ) { [IO.Directory]::Delete( $child.FullName ) }
		else { Remove-ExtenderLinks $child.FullName }
	}
}

if ( $own ) { & ( Join-Path $PSScriptRoot 'Assert-EditorClosed.ps1' ) }
# Before anything is touched: stop if a file the patches change is no longer the same.
& (Join-Path $PSScriptRoot 'Patch-Sandbox.ps1') -Source $source -Check

if ( -not $own ) {
	$root = Split-Path -Parent $PSScriptRoot
	$copies = [ordered]@{}
	foreach ( $folder in 'Code', 'Editor', 'Assets', 'Localization', 'ProjectSettings' ) { $copies[$folder] = Join-Path $source $folder }
	$copies['Code/Api'] = Join-Path $PSScriptRoot 'Code/Api'
	$copies['Code/Extender'] = Join-Path $PSScriptRoot 'Code/Extender'
	$copies['Code/CircuitVoice'] = Join-Path $root 'circuit/Assets/Code/Voice'
	foreach ( $folder in $copies.Keys ) {
		if ( -not ( Test-Path -LiteralPath $copies[$folder] ) ) { continue }
		robocopy $copies[$folder] (Join-Path $out $folder) /E /XJ /XD obj bin .vs .vscode /XF *.csproj /NFL /NDL /NJH /NJS /NP | Out-Null
		if ( $LASTEXITCODE -ge 8 ) { throw "Copying $folder failed (robocopy $LASTEXITCODE)." }
	}
	foreach ( $notice in 'LICENSE', 'THIRD_PARTY_NOTICES' ) {
		$from = Join-Path $source $notice
		if ( Test-Path -LiteralPath $from ) { Copy-Item -LiteralPath $from -Destination $out -Force }
	}
	& (Join-Path $PSScriptRoot 'Patch-Sandbox.ps1') -Source $source -Output $out
	Write-Host "Sandbox from $source built in $out"
	exit 0
}

$copied = Get-Content -LiteralPath ( Join-Path $PSScriptRoot '.addon-copies.txt' ) -TotalCount 1 -ErrorAction SilentlyContinue
$linked = Test-Path -LiteralPath ( Join-Path $PSScriptRoot 'Assets/circuit' )
# Copies go out the careful way first, so an edited one is kept and not mirrored over.
if ( $copied ) { & (Join-Path $PSScriptRoot 'Link-Addons.ps1') -CodeOnly }
foreach ( $folder in 'Code', 'Editor', 'Assets', 'Localization', 'ProjectSettings' ) {
	$target = Join-Path $PSScriptRoot $folder
	if ( Test-Path -LiteralPath $target ) { Remove-ExtenderLinks $target }
	$keep = @( (Join-Path $target 'Api'), (Join-Path $target 'Extender') )
	robocopy (Join-Path $source $folder) $target /MIR /XJ /XD obj bin .vs .vscode $keep /XF *.csproj /NFL /NDL /NJH /NJS /NP | Out-Null
	if ( $LASTEXITCODE -ge 8 ) { throw "Copying Sandbox $folder failed (robocopy $LASTEXITCODE)." }
}
# Sandbox's presentation/ is not copied: its pictures and description are Facepunch's. Our description is committed in
# presentation/description.md, and the pictures and loading screen come from Docs/Icons/Extender.
$presentation = Join-Path $PSScriptRoot 'presentation'
$art = Join-Path (Split-Path -Parent $PSScriptRoot) 'Docs/Icons/Extender'
foreach ( $old in 'backgrounds', 'screenshots' ) {
	$path = Join-Path $presentation $old
	if ( Test-Path -LiteralPath $path ) { Remove-Item -LiteralPath $path -Recurse -Force }
}
New-Item -ItemType Directory -Force (Join-Path $presentation 'screenshots') | Out-Null
foreach ( $name in 'thumb-square.png', 'thumb-wide.png', 'thumb-tall.png' ) {
	Copy-Item -LiteralPath (Join-Path $art $name) -Destination $presentation -Force
}
Copy-Item -LiteralPath (Join-Path $art 'loading.jpg') -Destination (Join-Path $presentation 'screenshots') -Force
Copy-Item -LiteralPath (Join-Path $source 'THIRD_PARTY_NOTICES') -Destination $PSScriptRoot -Force
Write-Host "Sandbox copied from $source"
& (Join-Path $PSScriptRoot 'Patch-Sandbox.ps1') -Source $source
# Code/CircuitVoice always comes back, as the game does not compile without it; the asset links only if they were there.
if ( $copied ) { & (Join-Path $PSScriptRoot 'Link-Addons.ps1') -Copy -Commit ( $copied -replace '^commit ', '' ) }
else { & (Join-Path $PSScriptRoot 'Link-Addons.ps1') -CodeOnly:(-not $linked) }
