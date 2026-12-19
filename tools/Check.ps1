<#
.SYNOPSIS
Checks the four Buildkit addons for the rules in Docs/Rules.md.

.DESCRIPTION
Static checks (always run, no editor needed):
  - shared/ copies are up to date (Sync-Shared.ps1 -Check)
  - each project is an addon whose parent is facepunch.sandbox, with no Code folder
  - every script lives in Assets/<addon>/{Shared,Server,Client}, host-only scripts
    (*.server.csx) only in Server, and Server scripts are all host-only
  - every top-level type a script declares starts with the addon's prefix (or I + prefix)
  - every "#<addon>.key" phrase a script uses exists in that addon's .lang file

Compile check (-Compile): attaches to an open s&box editor for an addon project through
sbox-cli and reports its compile state. It never launches an editor.
#>
param(
	[switch] $Compile
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$failures = New-Object System.Collections.Generic.List[string]

function Fail( [string] $message ) { $failures.Add( $message ) }

$addons = @(
	@{ Folder = 'circuit';   Prefix = 'Circuit' }
	@{ Folder = 'blueprint'; Prefix = 'Blueprint' }
	@{ Folder = 'stack';     Prefix = 'Stack' }
	@{ Folder = 'align';     Prefix = 'Align' }
)

# Shared copies
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Sync-Shared.ps1') -Check
if ( $LASTEXITCODE -ne 0 ) { Fail 'shared/ copies are out of date: run tools/Sync-Shared.ps1' }

foreach ( $addon in $addons ) {
	$folder = Join-Path $root $addon.Folder
	$name = $addon.Folder
	$prefix = $addon.Prefix

	# Project file
	$projectPath = Join-Path $folder "$name.sbproj"
	if ( -not ( Test-Path $projectPath ) ) { Fail "${name}: missing $name.sbproj"; continue }
	$project = Get-Content $projectPath -Raw | ConvertFrom-Json
	if ( $project.Type -cne 'addon' ) { Fail "${name}: Type must be addon" }
	if ( $project.Metadata.ParentPackage -cne 'facepunch.sandbox' ) { Fail "${name}: ParentPackage must be facepunch.sandbox" }
	if ( Test-Path ( Join-Path $folder 'Code' ) ) { Fail "${name}: addons can't ship a Code folder; use .csx under Assets" }

	# Script layout
	$assets = Join-Path $folder 'Assets'
	$scriptRoot = Join-Path $assets $name
	$scripts = @( Get-ChildItem -Path $assets -Recurse -File -Filter '*.csx' )
	foreach ( $script in $scripts ) {
		$relative = $script.FullName.Substring( $assets.Length + 1 ).Replace( '\', '/' )
		$parts = $relative.Split( '/' )
		$isServerName = $script.Name.EndsWith( '.server.csx' )

		if ( $parts.Length -lt 3 -or $parts[0] -cne $name -or @( 'Shared', 'Server', 'Client' ) -cnotcontains $parts[1] ) {
			Fail "${name}: $relative must be under $name/Shared, $name/Server or $name/Client"
			continue
		}
		if ( $parts[1] -ceq 'Server' -and -not $isServerName ) { Fail "${name}: $relative is in Server but isn't host-only (*.server.csx)" }
		if ( $parts[1] -cne 'Server' -and $isServerName ) { Fail "${name}: $relative is host-only but not in Server" }

		# Top-level type names must carry the addon prefix
		$text = Get-Content $script.FullName -Raw
		$typePattern = '(?m)^(?:public |internal )?(?:sealed |static |abstract |partial )*(?:class|interface|struct|enum|record) (\w+)'
		foreach ( $match in [regex]::Matches( $text, $typePattern ) ) {
			$type = $match.Groups[1].Value
			if ( -not ( $type.StartsWith( $prefix ) -or $type.StartsWith( "I$prefix" ) ) ) {
				Fail "${name}: $relative declares $type, which must start with $prefix"
			}
		}
	}

	# Phrases
	$langPath = Join-Path $scriptRoot "$name.lang"
	if ( -not ( Test-Path $langPath ) ) { Fail "${name}: missing $name/$name.lang"; continue }
	$lang = Get-Content $langPath -Raw | ConvertFrom-Json
	$keys = @( $lang.PSObject.Properties.Name | Where-Object { $_ -ne '@prefix' } | ForEach-Object { "$name.$_" } )
	foreach ( $script in $scripts ) {
		$text = Get-Content $script.FullName -Raw
		foreach ( $match in [regex]::Matches( $text, "`"#?($name\.[a-z0-9_.]+)`"" ) ) {
			$key = $match.Groups[1].Value
			if ( $keys -cnotcontains $key ) { Fail "${name}: $($script.Name) uses phrase $key, which isn't in $name.lang" }
		}
	}
}

if ( $Compile ) {
	$engine = $env:FACEPUNCH_ENGINE
	if ( -not $engine ) { $engine = [Environment]::GetEnvironmentVariable( 'FACEPUNCH_ENGINE', 'User' ) }
	$cli = Join-Path $engine 'bin/managed/sbox-cli.exe'

	foreach ( $addon in $addons ) {
		$folder = Join-Path $root $addon.Folder
		Push-Location $folder
		try {
			$status = & $cli --call editor_status 2>$null
			if ( $LASTEXITCODE -ne 0 ) { Write-Host "SKIP $($addon.Folder): no editor has it open"; continue }
			$state = $status | ConvertFrom-Json
			if ( $state.LastCompileSucceeded -eq $false ) { Fail "$($addon.Folder): editor reports compile errors: $($state.LastCompileErrors)" }
			else { Write-Host "PASS $($addon.Folder): editor compile" }
		}
		finally { Pop-Location }
	}
}

if ( $failures.Count -gt 0 ) {
	$failures | ForEach-Object { Write-Host "FAIL $_" }
	exit 1
}

Write-Host 'PASS static checks'
