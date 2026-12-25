<#
.SYNOPSIS
Stamps the shared Buildkit files in shared/ into each addon with that addon's prefix.

.DESCRIPTION
Every addon carries its own copy (for example circuit/Assets/circuit/Shared/CircuitKit.csx),
so no addon depends on another. Run this after editing anything in shared/, then commit the
template and the generated copies together. Use -Check to fail when a copy is out of date.

Sources and where they go (Name is the template file name without .tmpl):
  shared/*.tmpl             -> <folder>/Assets/<folder>/Shared/<Prefix><Name>  (shipped to everyone)
  shared/server/*.tmpl      -> <folder>/Assets/<folder>/Server/<Prefix><Name>  (host only; addons only)
  shared/tests/*.tmpl       -> <folder>/Tests/<Prefix><Name>                   (every entry, integration too)
  shared/addon-tests/*.tmpl -> <folder>/Tests/<Prefix><Name>                   (addons only)

Tokens: {{Prefix}} (type prefix), {{Addon}} (display name), {{Folder}} (lowercase folder name).
An addon's Skip list names template files it doesn't get; a copy left over from before is
removed (or, with -Check, reported).
#>
param(
	[switch] $Check
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

$addons = @(
	@{ Folder = 'circuit';   Prefix = 'Circuit';   Addon = 'Circuit';   Skip = @() }
	@{ Folder = 'blueprint'; Prefix = 'Blueprint'; Addon = 'Blueprint'; Skip = @() }
	@{ Folder = 'stack';     Prefix = 'Stack';     Addon = 'Stack';     Skip = @() }
	# Align removes nothing in bulk and serves one request at a time, so it has no removal queue, owner ring or tick meter.
	@{ Folder = 'align';     Prefix = 'Align';     Addon = 'Align';     Skip = @( 'Removal.server.csx.tmpl', 'RemovalQueue.server.csx.tmpl', 'OwnerRing.server.csx.tmpl', 'RemovalTests.csx.tmpl', 'OwnerRingTests.csx.tmpl', 'TickMeter.server.csx.tmpl', 'TickMeterTests.csx.tmpl' ) }
	# Sign and Surface never remove in bulk and have no host work to budget: no removal queue, owner ring, tick budget or clock.
	@{ Folder = 'sign';   Prefix = 'Sign';   Addon = 'Sign';   Skip = @( 'Removal.server.csx.tmpl', 'RemovalQueue.server.csx.tmpl', 'OwnerRing.server.csx.tmpl', 'TickBudget.server.csx.tmpl', 'TickMeter.server.csx.tmpl', 'Clock.server.csx.tmpl', 'RemovalTests.csx.tmpl', 'OwnerRingTests.csx.tmpl', 'TickBudgetTests.csx.tmpl', 'TickMeterTests.csx.tmpl' ) }
	@{ Folder = 'surface';    Prefix = 'Surface';    Addon = 'Surface';    Skip = @( 'Removal.server.csx.tmpl', 'RemovalQueue.server.csx.tmpl', 'OwnerRing.server.csx.tmpl', 'TickBudget.server.csx.tmpl', 'TickMeter.server.csx.tmpl', 'Clock.server.csx.tmpl', 'RemovalTests.csx.tmpl', 'OwnerRingTests.csx.tmpl', 'TickBudgetTests.csx.tmpl', 'TickMeterTests.csx.tmpl', 'Owners.server.csx.tmpl', 'OwnersTests.csx.tmpl' ) }
	@{ Folder = 'access'; Prefix = 'Access'; Addon = 'Access'; ItemsOnly = $true; Skip = @() }
	@{ Folder = 'safeguard'; Prefix = 'Safeguard'; Addon = 'Safeguard'; TestsOnly = $true; Skip = @() }
	# Not an addon: cross-addon tests, which get the test helpers only.
	@{ Folder = 'integration'; Prefix = 'Buildkit'; Addon = 'Buildkit'; TestsOnly = $true; Skip = @() }
)

function Get-Templates( [string] $from, [string] $into, [bool] $addonOnly ) {
	$path = Join-Path $root $from
	if ( -not ( Test-Path $path ) ) { return @() }
	@( Get-ChildItem -Path $path -Filter '*.tmpl' -File | Sort-Object Name | ForEach-Object { @{ File = $_; From = $from; Into = $into; AddonOnly = $addonOnly } } )
}

$templates = @()
$templates += Get-Templates 'shared' 'Assets/{0}/Shared' $true
$templates += Get-Templates 'shared/server' 'Assets/{0}/Server' $true
$templates += Get-Templates 'shared/tests' 'Tests' $false
$templates += Get-Templates 'shared/addon-tests' 'Tests' $true
$stale = @()

foreach ( $addon in $addons ) {
	foreach ( $entry in $templates ) {
		if ( $entry.File.Name -eq 'GameItems.csx.tmpl' ) {
			if ( $addon.Folder -eq 'integration' ) { continue }
		}
		elseif ( $addon.ItemsOnly -or ($addon.TestsOnly -and $entry.AddonOnly) ) { continue }
		$template = $entry.File
		# Only these two runners use the standalone scene sampler.
		if ( $template.Name -like "FixedPressure*.tmpl" -and $addon.Folder -notin "stack", "circuit" ) { continue }
		# Kit.csx.tmpl -> CircuitKit.csx; TickBudget.server.csx.tmpl -> StackTickBudget.server.csx
		$name = $addon.Prefix + $template.Name.Substring( 0, $template.Name.Length - '.tmpl'.Length )
		$into = $entry.Into -f $addon.Folder
		$target = Join-Path $root "$($addon.Folder)/$into/$name"

		# Blueprint owns its FIFO batch queue. Skip would delete this required source.
		if ( $addon.Folder -eq 'blueprint' -and $template.Name -eq 'RemovalQueue.server.csx.tmpl' ) {
			if ( !(Test-Path -LiteralPath $target -PathType Leaf) ) { throw "Missing Blueprint queue: $target" }
			continue
		}

		if ( $addon.Skip -contains $template.Name ) {
			if ( Test-Path $target ) {
				if ( $Check ) { $stale += "$target (skipped for $($addon.Folder); delete it)"; continue }
				Remove-Item -LiteralPath $target
				Write-Host "removed $target (skipped for $($addon.Folder))"
			}
			continue
		}

		$text = [IO.File]::ReadAllText( $template.FullName )
		$text = $text.Replace( '{{Prefix}}', $addon.Prefix ).Replace( '{{Addon}}', $addon.Addon ).Replace( '{{Folder}}', $addon.Folder )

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
