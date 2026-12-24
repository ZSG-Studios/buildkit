<#
.SYNOPSIS
Builds the copy of extender/ that would be published on one channel. It never publishes.

.DESCRIPTION
The working folder holds junctions and hard links into our addons and tests (Link-Addons.ps1), and a publish
would follow them. This copies only the code, the translations and project settings it reads, Circuit's voice
adapter as ordinary files, the licence texts and our store pictures. Docs, tests, notes, tools and build output
stay behind.

No Sandbox asset goes in: everything under Assets at a path Sandbox has is left out, as every player has Sandbox's
files with the game. tools/Check-SandboxAssets.ps1 then has to find none in the result.

A file that is neither Sandbox's nor committed, an addon file, a link, or our own user name or home folder in
the result is a refusal: the problems are listed and the built folder is removed.

Only the copy gets the real organisation, name and title, and the licence and notice texts as package files.

-AllowUncommitted builds from uncommitted code of ours, to look at the list. Such a copy is not for publishing.

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File tools/New-ExtenderRelease.ps1 -Channel Dev
#>
param(
	[Parameter( Mandatory )][ValidateSet( 'Release', 'Dev' )][string] $Channel,
	[long] $WorkshopId,
	[string] $Out,
	[string] $Engine,
	[switch] $AllowUncommitted
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$extender = Join-Path $root 'extender'
. ( Join-Path $PSScriptRoot 'ReleaseRules.ps1' )
if ( -not $Out ) { $Out = Join-Path $root "Exports\ExtenderPublish$( if ( $Channel -eq 'Dev' ) { 'Dev' } )" }
$Out = [IO.Path]::GetFullPath( $Out )
# The Sandbox extender/ was built from, as extender/Update-Sandbox.ps1 picks it.
if ( -not $Engine ) { $Engine = & ( Join-Path $extender 'New-SandboxSnapshot.ps1' ) -NoFetch | Select-Object -Last 1 }
$sandbox = if ( $Engine ) { Join-Path $Engine 'addons\sandbox' }
if ( -not $sandbox -or -not ( Test-Path -LiteralPath ( Join-Path $sandbox 'sandbox.sbproj' ) ) ) { throw 'No Sandbox found: run extender/New-SandboxSnapshot.ps1 or pass -Engine.' }
if ( $Out -eq $root -or $Out.StartsWith( "$extender\", 'OrdinalIgnoreCase' ) -or $Out -eq $extender ) { throw "Refusing to build into $Out" }

$folders = 'Assets', 'Code', 'Editor', 'Localization', 'ProjectSettings'
$topFiles = 'sandbox_extender.sbproj', 'LICENSE.sandbox', 'THIRD_PARTY_NOTICES'
$addons = 'circuit', 'blueprint', 'stack', 'align', 'access', 'safeguard', 'sign', 'surface'
$buildFolders = 'obj', 'bin', '.vs', '.vscode', '.sbox'

$problems = [Collections.Generic.List[string]]::new()
$leftOut = [Collections.Generic.List[string]]::new()
$changed = [Collections.Generic.List[string]]::new()
$sandboxAssets = 0

# Every file under a folder, without going through any junction or link.
function Get-PlainFiles( [string] $Folder ) {
	foreach ( $child in Get-ChildItem -LiteralPath $Folder -Force ) {
		if ( $child.Attributes -band [IO.FileAttributes]::ReparsePoint ) { $name = $child.FullName.Substring( $extender.Length + 1 ); if ( $name -ne 'Code\CircuitVoice' ) { $script:leftOut.Add( "$name (link)" ) }; continue }
		if ( -not $child.PSIsContainer ) { $child; continue }
		if ( $child.Name -notin $buildFolders ) { Get-PlainFiles $child.FullName }
	}
}

function Test-Same( [string] $A, [string] $B ) {
	if ( ( Get-Item -LiteralPath $A ).Length -ne ( Get-Item -LiteralPath $B ).Length ) { return $false }
	return ( Get-FileHash -LiteralPath $A ).Hash -eq ( Get-FileHash -LiteralPath $B ).Hash
}

# Our own user name or home folder must not be in anything that is not Sandbox's.
$private = @( $env:USERNAME, ( $env:USERPROFILE -replace '\\', '/' ), ( git -C $root config user.email ) ) | Where-Object { $_ } | ForEach-Object { [regex]::Escape( $_ ) }
$textTypes = '.cs', '.csx', '.json', '.scss', '.razor', '.sbproj', '.scene', '.prefab', '.meta', '.config', '.lang', '.txt', '.md', '.shader', '.hlsl', '.vmdl', '.vmat', '.sound', '.sndef', ''

# What extender/Link-Addons.ps1 -Copy put into Assets, by its note: files, and folders that hold nothing else.
$copiedFiles = @{}
$copiedFolders = @()
foreach ( $line in Get-Content -LiteralPath ( Join-Path $extender '.addon-copies.txt' ) -ErrorAction SilentlyContinue ) {
	if ( $line -match '^file \w+ (.+)$' ) { $copiedFiles[$Matches[1]] = $true }
	elseif ( $line -match '^folder (.+)$' ) { $copiedFolders += "$( $Matches[1] )\" }
}

$tracked = @{}
git -C $root ls-files extender | ForEach-Object { $tracked[$_.Substring( 'extender/'.Length ).Replace( '/', '\' )] = $true }
$uncommitted = @( git -C $root status --porcelain --untracked-files=all -- extender circuit/Assets/Code/Voice | ForEach-Object { $_.Substring( 3 ) } )
foreach ( $path in $uncommitted ) {
	if ( $path -notmatch '^(extender/(Code|Assets|Editor|Localization|ProjectSettings)/|extender/sandbox_extender\.sbproj|circuit/Assets/Code/Voice/)' ) { continue }
	if ( -not $AllowUncommitted ) { $problems.Add( "not committed: $path" ) }
}

if ( Test-Path -LiteralPath $Out ) {
	if ( -not ( Test-Path -LiteralPath ( Join-Path $Out 'sandbox_extender.sbproj' ) ) ) { throw "$Out exists and is not an earlier copy made here. Remove it or pass another -Out." }
	if ( Get-ChildItem -LiteralPath $Out -Recurse -Force -Attributes ReparsePoint ) { throw "$Out holds links. Remove them by hand first; deleting through them would delete their targets." }
}
# The publisher writes a new item's number into the copy. It is checked before the earlier copy goes.
$recorded = $ReleaseExtender[$Channel].Item
$earlier = if ( Test-Path -LiteralPath $Out ) { Get-ProjectItem ( Join-Path $Out 'sandbox_extender.sbproj' ) } else { 0 }
if ( $earlier -and -not $recorded -and $WorkshopId -ne $earlier ) { throw "The earlier copy holds item $earlier. Record it in tools/ReleaseRules.ps1, or pass -WorkshopId $earlier." }
$item = if ( $WorkshopId ) { $WorkshopId } else { $recorded }
Assert-ReleaseItem $item 'sandbox_extender' $Channel $recorded
if ( $earlier ) { Assert-ReleaseItem $earlier 'sandbox_extender' $Channel $item }
if ( Test-Path -LiteralPath $Out ) { Remove-Item -LiteralPath $Out -Recurse -Force }

# What goes in: source path by path inside the copy.
$take = [ordered]@{}
foreach ( $folder in $folders ) {
	foreach ( $file in Get-PlainFiles ( Join-Path $extender $folder ) ) {
		$relative = $file.FullName.Substring( $extender.Length + 1 )
		if ( $copiedFiles[( $relative -replace '(_c|\.meta)$' )] -or ( $copiedFolders | Where-Object { $relative.StartsWith( $_, 'OrdinalIgnoreCase' ) } ) ) { $leftOut.Add( "$relative (addon copy)" ); continue }
		$original = Join-Path $sandbox $relative
		# Sandbox's assets, their compiled forms and what the editor wrote beside them stay with Sandbox.
		if ( $folder -eq 'Assets' ) {
			$source = $original -replace '(\.meta|_c|_d)$'
			if ( ( Test-Path -LiteralPath $original -PathType Leaf ) -or ( Test-Path -LiteralPath $source -PathType Leaf ) ) { $sandboxAssets++; continue }
		}
		if ( $file.Extension -eq '.md' ) { $leftOut.Add( "$relative (notes)" ); continue }
		# The editor writes these, and they name folders on this computer.
		if ( $relative -match '\\Properties\\launchSettings\.json$' ) { $leftOut.Add( "$relative (names folders on this computer)" ); continue }
		if ( Test-Path -LiteralPath $original -PathType Leaf ) {
			if ( -not ( Test-Same $file.FullName $original ) ) { $changed.Add( $relative ) }
		}
		elseif ( $tracked[$relative] ) { }
		elseif ( $file.Name -match '(_c|_d|\.csproj)$' ) { $leftOut.Add( "$relative (build output)" ); continue }
		else {
			# A file of an addon linked into a folder Sandbox also has, such as surface, is a hard link and not a junction.
			$parts = $relative -split '\\'
			$fromAddon = $parts.Count -gt 2 -and $parts[0] -eq 'Assets' -and $parts[1] -in $addons -and
				( Test-Path -LiteralPath ( Join-Path $root "$( $parts[1] )\Assets\$( $parts[1..($parts.Count - 1)] -join '\' )" ) )
			if ( $fromAddon ) { $leftOut.Add( "$relative (addon file)" ) }
			else { $problems.Add( "neither Sandbox's nor committed: extender\$relative" ) }
			continue
		}
		$take[$relative] = $file.FullName
	}
}
foreach ( $name in $topFiles ) {
	$path = Join-Path $extender $name
	if ( Test-Path -LiteralPath $path ) { $take[$name] = $path } else { $problems.Add( "missing: extender\$name" ) }
}

# The scene that reads the player's installed Sandbox and then opens Sandbox's own. Only a release has it: its being
# there is what makes Code/Extender/InstalledSandbox work.
if ( $tracked['Release\extender_start.scene'] ) { $take['Assets\scenes\extender_start.scene'] = Join-Path $extender 'Release\extender_start.scene' }
else { $problems.Add( 'not committed: extender\Release\extender_start.scene' ) }

# Circuit's voice adapter is game code, linked into Code/: the copy holds its source as ordinary files.
$voice = @( git -C $root ls-files circuit/Assets/Code/Voice )
if ( -not $voice ) { $problems.Add( 'no voice adapter source in circuit/Assets/Code/Voice' ) }
foreach ( $path in $voice ) {
	$take["Code\CircuitVoice\$( $path.Substring( 'circuit/Assets/Code/Voice/'.Length ).Replace( '/', '\' ) )"] = Join-Path $root $path
}

# The store pictures and loading screen are ours. The DEV copy takes the ones with its badge.
$art = Join-Path $root 'Docs/Icons/Extender'
$store = [ordered]@{ 'presentation\description.md' = Join-Path $extender 'presentation/description.md'; 'presentation\screenshots\loading.jpg' = Join-Path $art 'loading.jpg' }
foreach ( $name in 'thumb-square.png', 'thumb-wide.png', 'thumb-tall.png' ) { $store["presentation\$name"] = Join-Path $art "$( if ( $Channel -eq 'Dev' ) { 'DEV/' } )$name" }
foreach ( $name in $store.Keys ) { if ( Test-Path -LiteralPath $store[$name] ) { $take[$name] = $store[$name] } else { $problems.Add( "missing store file: $( $store[$name] )" ) } }

foreach ( $relative in $take.Keys ) {
	$target = Join-Path $Out $relative
	New-Item -ItemType Directory -Force ( Split-Path -Parent $target ) | Out-Null
	Copy-Item -LiteralPath $take[$relative] -Destination $target
}

$project = Join-Path $Out 'sandbox_extender.sbproj'
# The release names exist only in the copy. MIT asks for its text in every copy, so the licences and notices are
# package files and not just files beside the project.
$licences = [ordered]@{
	'Sandbox-LICENSE.txt'              = Join-Path $extender 'LICENSE.sandbox'
	'Sandbox-THIRD_PARTY_NOTICES.txt'  = Join-Path $extender 'THIRD_PARTY_NOTICES'
	'Buildkit-LICENSE.txt'             = Join-Path $root 'LICENSE'
	'Buildkit-THIRD_PARTY_NOTICES.txt' = Join-Path $root 'THIRD_PARTY_NOTICES.md'
}
New-Item -ItemType Directory -Force ( Join-Path $Out 'Assets\licenses' ) | Out-Null
foreach ( $name in $licences.Keys ) {
	if ( Test-Path -LiteralPath $licences[$name] ) { Copy-Item -LiteralPath $licences[$name] -Destination ( Join-Path $Out "Assets\licenses\$name" ) }
	else { $problems.Add( "missing licence text: $( $licences[$name] )" ) }
}
if ( Test-Path -LiteralPath $project ) {
	# The working project names Sandbox's files and the addons' notices here. Only our own go into the package.
	Set-ProjectValue $project 'Resources' 'licenses/*.txt'
	Set-ProjectValue $project 'StartupScene' 'scenes/extender_start.scene'
	Set-ProjectValue $project 'MapStartupScene' 'scenes/extender_start.scene'
	Set-ProjectValue $project 'Org' $ReleaseOrg
	Set-ProjectValue $project 'Ident' $ReleaseExtender[$Channel].Ident
	Set-ProjectValue $project 'Title' $ReleaseExtender[$Channel].Title
	if ( $item ) { Set-ProjectValue $project 'WorkshopId' ([long] $item) }
}

# Check the result itself, not the list that made it.
$built = @( Get-ChildItem -LiteralPath $Out -Recurse -Force -File | Sort-Object FullName )
foreach ( $item in Get-ChildItem -LiteralPath $Out -Recurse -Force -Attributes ReparsePoint ) { $problems.Add( "link in the copy: $( $item.FullName.Substring( $Out.Length + 1 ) )" ) }
foreach ( $file in $built ) {
	$relative = $file.FullName.Substring( $Out.Length + 1 )
	$original = Join-Path $sandbox $relative
	$inSandbox = Test-Path -LiteralPath $original -PathType Leaf
	$parts = $relative -split '\\'
	if ( $relative -match '(^|\\)(Tests|Docs|buildkit_tests)\\' -and -not $inSandbox ) { $problems.Add( "tests or notes in the copy: $relative" ) }
	if ( -not $inSandbox -and $parts[0] -eq 'Assets' -and $parts[1] -in ( $addons + 'entity' ) ) { $problems.Add( "addon file in the copy: $relative" ) }
	if ( $file.Extension -in $textTypes -and -not ( $inSandbox -and ( Test-Same $file.FullName $original ) ) ) {
		if ( Select-String -LiteralPath $file.FullName -Pattern $private -Quiet ) { $problems.Add( "private name or path inside: $relative" ) }
	}
}

# The hard stop for Fixes.md item 65: by path and by content, against the locked Sandbox and Steam's.
if ( Test-Path -LiteralPath $Out ) {
	$said = @( & powershell -NoProfile -ExecutionPolicy Bypass -File ( Join-Path $PSScriptRoot 'Check-SandboxAssets.ps1' ) -Folder $Out -Sandbox $sandbox )
	$said
	if ( $LASTEXITCODE -ne 0 ) { $problems.Add( 'Sandbox assets in the copy, listed above' ) }
}

"== $( $ReleaseExtender[$Channel].Title ): $ReleaseOrg.$( $ReleaseExtender[$Channel].Ident ), Workshop item $( if ( $item ) { $item } else { 'new' } )"
"== files in the copy ($( $built.Count ))"
$built | ForEach-Object { $_.FullName.Substring( $Out.Length + 1 ) }
"== left out ($( $leftOut.Count ))"
$leftOut
$top = @( Get-ChildItem -LiteralPath $extender -Force | Where-Object { $_.Name -notin $folders -and $_.Name -notin $topFiles } | ForEach-Object Name )
"not part of the game: $( $top -join ', ' )"
"$sandboxAssets files under Assets are Sandbox's and stayed out: they come from the player's own Sandbox."
if ( $changed.Count ) {
	"== Sandbox files that differ from the engine's ($( $changed.Count )), copied as they are here; Patch-Sandbox.ps1 makes these; Update-Sandbox.ps1 would put anything else back"
	$changed
}
if ( $problems.Count ) {
	"== REFUSED ($( $problems.Count ))"
	$problems
	Remove-Item -LiteralPath $Out -Recurse -Force
	exit 1
}
"== built $( $built.Count ) files, $( '{0:N1}' -f ( ( $built | Measure-Object Length -Sum ).Sum / 1MB ) ) MB, in $Out. Nothing was published."
if ( $AllowUncommitted -and $uncommitted ) { 'NOT FOR PUBLISHING: built from uncommitted code (-AllowUncommitted).' }
