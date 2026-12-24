# Step e of Docs/Workshop/Release-Run.md as one command, also used after each new Sign or Surface item. Records the new
# Workshop numbers in ReleaseRules.ps1 and, once the release Extender has one, puts its link where EXTENDER_LINK stands
# and takes "isn't public yet" out. It then checks that none is left, and commits what it changed. Nothing is uploaded.
#
# A number not passed here is taken from workshop/ids.json, where the upload saves it:
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/Set-ReleaseIds.ps1
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/Set-ReleaseIds.ps1 -Extender 1234567890
param(
	[long] $Extender,
	[long] $SignDev,
	[long] $Sign,
	[long] $SurfaceDev,
	[long] $Surface,
	# Say what would change and change nothing.
	[switch] $Show
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
. ( Join-Path $PSScriptRoot 'ReleaseRules.ps1' )
$rules = Join-Path $PSScriptRoot 'ReleaseRules.ps1'
$idFile = Join-Path $root 'workshop\ids.json'
$saved = if ( Test-Path -LiteralPath $idFile ) { Get-Content -Raw -LiteralPath $idFile | ConvertFrom-Json }
$utf8 = { param( $path ) $bytes = [IO.File]::ReadAllBytes( $path ); [Text.UTF8Encoding]::new( $bytes.Length -ge 3 -and $bytes[0] -eq 0xEF ) }

$changes = [ordered]@{}
$text = [IO.File]::ReadAllText( $rules )
$numbers = @( Get-ReleaseOwners | ForEach-Object Item )
$release = [long] $ReleaseExtender.Release.Item
foreach ( $one in @(
		@{ Key = 'sandbox_extender Release'; Given = $Extender; Held = $ReleaseExtender.Release.Item; Pattern = "(Release = @\{ Ident = 'sandbox_extender';[^}]*?Item = )0L" },
		@{ Key = 'sign Dev'; Given = $SignDev; Held = $ReleaseItems.sign.Dev; Pattern = '(\bsign\s*=\s*@\{[^}]*?Dev = )0L' },
		@{ Key = 'sign Release'; Given = $Sign; Held = $ReleaseItems.sign.Release; Pattern = '(\bsign\s*=\s*@\{ Release = )0L' },
		@{ Key = 'surface Dev'; Given = $SurfaceDev; Held = $ReleaseItems.surface.Dev; Pattern = '(\bsurface\s*=\s*@\{[^}]*?Dev = )0L' },
		@{ Key = 'surface Release'; Given = $Surface; Held = $ReleaseItems.surface.Release; Pattern = '(\bsurface\s*=\s*@\{ Release = )0L' } ) ) {
	$id = if ( $one.Given ) { $one.Given } elseif ( $saved ) { [long] $saved.( $one.Key ) } else { 0L }
	if ( -not $id ) { continue }
	if ( $one.Held ) {
		if ( $one.Held -ne $id ) { throw "$( $one.Key ) is already item $( $one.Held ), not $id." }
		continue
	}
	if ( $numbers -contains $id -or $changes.Values -contains $id ) { throw "Item $id is already taken; not recorded for $( $one.Key )." }
	if ( [regex]::Matches( $text, $one.Pattern ).Count -ne 1 ) { throw "ReleaseRules.ps1 has no open place for $( $one.Key )." }
	$text = [regex]::Replace( $text, $one.Pattern, "`${1}${id}L" )
	$changes[$one.Key] = $id
	if ( $one.Key -eq 'sandbox_extender Release' ) { $release = $id }
}

# The pages, readmes and changelogs that carry the link. The tool's own notes name the placeholder and keep it.
$pages = @()
$pages += Get-ChildItem -Path 'Docs\Workshop\*.md' | Where-Object Name -notin 'Publishing.md', 'Upload-Steps.md', 'Release-Run.md'
$pages += Get-Item -Path 'README.md'
$pages += Get-ChildItem -Path '*\README.md', '*\CHANGELOG.md' | Where-Object { $_.Directory.Name -ne 'workshop' }
$pages += Get-ChildItem -Path '..\circuit_turret\*.md' -ErrorAction SilentlyContinue
$placeholder = '(?<![A-Z_])EXTENDER_LINK(?![A-Z_])'
$edits = [ordered]@{}
if ( $release ) {
	$link = "https://steamcommunity.com/sharedfiles/filedetails/?id=$release"
	foreach ( $page in $pages ) {
		$before = [IO.File]::ReadAllText( $page.FullName )
		$after = $before -creplace $placeholder, $link
		$after = $after.Replace( " The Extender isn't public yet.", '' )
		if ( $page.Name -eq 'README.md' ) { $after = $after.Replace( 'these addons run in, not public yet:', 'these addons run in:' ) }
		if ( $after -cne $before ) { $edits[$page.FullName] = $after }
	}
}

foreach ( $key in $changes.Keys ) { "record: $key = $( $changes[$key] )" }
foreach ( $path in $edits.Keys ) { "link:   $path" }
if ( $Show ) { 'Nothing was changed.'; return }

$targets = @( if ( $changes.Count ) { $rules } ) + @( $edits.Keys )
$mine = @( $targets | Where-Object { $_.StartsWith( "$root\", 'OrdinalIgnoreCase' ) } )
if ( $mine.Count ) {
	$dirty = @( git status --porcelain -- $mine )
	if ( $dirty.Count ) { throw "Commit these first, or their other changes would go along:`n$( $dirty -join "`n" )" }
}
if ( $changes.Count ) { [IO.File]::WriteAllText( $rules, $text, ( & $utf8 $rules ) ) }
foreach ( $path in $edits.Keys ) { [IO.File]::WriteAllText( $path, $edits[$path], ( & $utf8 $path ) ) }

if ( $release ) {
	$left = @( $pages | Where-Object { [IO.File]::ReadAllText( $_.FullName ) -cmatch $placeholder } )
	if ( $left.Count ) { throw "EXTENDER_LINK is still in: $( ( $left | ForEach-Object FullName ) -join ', ' )" }
	'EXTENDER_LINK: none left.'
}
if ( Test-Path -LiteralPath $idFile ) { if ( git status --porcelain -- $idFile ) { $mine += $idFile } }
if ( $mine.Count ) {
	git add -- $mine
	git commit -q -m "Release: new Workshop numbers and the Extender link`n`nCo-Authored-By: Claude Sonnet 5.6 <noreply@anthropic.com>" -- $mine
	if ( $LASTEXITCODE ) { throw 'Not committed.' }
	"committed $( git log -1 --format=%h )"
}
else { 'Nothing to change.' }
