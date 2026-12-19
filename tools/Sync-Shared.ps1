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
)

$templates = Get-ChildItem -Path (Join-Path $root 'shared') -Filter '*.tmpl'
$stale = @()

foreach ( $addon in $addons ) {
	foreach ( $template in $templates ) {
		# Kit.csx.tmpl -> CircuitKit.csx
		$name = $addon.Prefix + $template.Name.Substring( 0, $template.Name.Length - '.tmpl'.Length )
		$target = Join-Path $root "$($addon.Folder)/Assets/$($addon.Folder)/Shared/$name"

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
