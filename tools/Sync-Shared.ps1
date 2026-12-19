<#
.SYNOPSIS
Stamps the shared Buildkit files in shared/ into each addon with that addon's prefix.

.DESCRIPTION
Every addon carries its own copy (for example circuit/Assets/circuit/Shared/CircuitKit.csx),
so no addon depends on another. Run this after editing anything in shared/, then commit the
template and the generated copies together. Use -Check to fail when a copy is out of date.
#>
param(
	[switch] $Check
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

$addons = @(
	@{ Folder = 'circuit';   Prefix = 'Circuit';   Addon = 'Circuit' }
	@{ Folder = 'blueprint'; Prefix = 'Blueprint'; Addon = 'Blueprint' }
	@{ Folder = 'stack';     Prefix = 'Stack';     Addon = 'Stack' }
	@{ Folder = 'align';     Prefix = 'Align';     Addon = 'Align' }
	# Not an addon: cross-addon tests, which get the test helpers only.
	@{ Folder = 'integration'; Prefix = 'Buildkit'; Addon = 'Buildkit'; TestsOnly = $true }
)

# shared/*.tmpl go to each addon's Assets/<addon>/Shared (shipped);
# shared/tests/*.tmpl go to each addon's Tests folder (never shipped).
$templates = @( Get-ChildItem -Path (Join-Path $root 'shared') -Filter '*.tmpl' -File | ForEach-Object { @{ File = $_; Into = 'Assets/{0}/Shared' } } )
$templates += @( Get-ChildItem -Path (Join-Path $root 'shared/tests') -Filter '*.tmpl' -File -ErrorAction SilentlyContinue | ForEach-Object { @{ File = $_; Into = 'Tests' } } )
$stale = @()

foreach ( $addon in $addons ) {
	foreach ( $entry in $templates ) {
		if ( $addon.TestsOnly -and $entry.Into -ne 'Tests' ) { continue }
		$template = $entry.File
		# Kit.csx.tmpl -> CircuitKit.csx
		$name = $addon.Prefix + $template.Name.Substring( 0, $template.Name.Length - '.tmpl'.Length )
		$into = $entry.Into -f $addon.Folder
		$target = Join-Path $root "$($addon.Folder)/$into/$name"

		$text = [IO.File]::ReadAllText( $template.FullName )
		$text = $text.Replace( '{{Prefix}}', $addon.Prefix ).Replace( '{{Addon}}', $addon.Addon )

		$current = if ( Test-Path $target ) { [IO.File]::ReadAllText( $target ) } else { $null }
		if ( $current -eq $text ) { continue }

		if ( $Check ) {
			$stale += $target
			continue
		}

		New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
		[IO.File]::WriteAllText( $target, $text, [Text.UTF8Encoding]::new( $false ) )
		Write-Host "updated $target"
	}
}

if ( $stale.Count -gt 0 ) {
	Write-Error ( "Out of date, run tools/Sync-Shared.ps1:`n" + ( $stale -join "`n" ) )
}
