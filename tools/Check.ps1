<#
.SYNOPSIS
Checks the Buildkit addons for the rules in Docs/Rules.md.

.DESCRIPTION
Static checks (always run, no editor needed):
  - shared/ copies are up to date (Sync-Shared.ps1 -Check)
  - each project is an addon whose parent is facepunch.sandbox, with no Code folder
  - every script lives in Assets/<addon>/{Shared,Server,Client}, host-only scripts
    (*.server.csx) only in Server, and Server scripts are all host-only
  - every top-level type a script declares starts with the addon's prefix (or I + prefix)
  - every "#<addon>.key" phrase a script uses exists in that addon's .lang file

The optional compile check uses the same main-branch Play editor as Test.ps1.
#>
param(
	# Also compile the scripts in Buildkit Play.
	[switch] $Compile,

	# Limit -Compile to these addon folders, comma separated (circuit,blueprint,stack,align,access,safeguard). Default: all.
	[string] $Only
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$failures = New-Object System.Collections.Generic.List[string]
$declared = New-Object System.Collections.Generic.List[string]

function Fail( [string] $message ) { $failures.Add( $message ) }

$addons = @(
	@{ Folder = 'circuit';   Prefix = 'Circuit' }
	@{ Folder = 'blueprint'; Prefix = 'Blueprint' }
	@{ Folder = 'stack';     Prefix = 'Stack' }
	@{ Folder = 'align';     Prefix = 'Align' }
	@{ Folder = 'access';    Prefix = 'Access' }
	@{ Folder = 'safeguard'; Prefix = 'Safeguard' }
)

# Shared copies
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Sync-Shared.ps1') -Check
if ( $LASTEXITCODE -ne 0 ) { Fail 'shared/ copies are out of date: run tools/Sync-Shared.ps1' }

# With -Only, check just those addons, so one agent never sees another's work in progress.
foreach ( $addon in $addons | Where-Object { -not $Only -or ( $Only -split ',' ) -contains $_.Folder } ) {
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
	$testsFolder = Join-Path $folder 'Tests'
	$testScripts = @( if ( Test-Path $testsFolder ) { Get-ChildItem -Path $testsFolder -Recurse -File -Filter '*.csx' } )
	foreach ( $script in $testScripts ) {
		if ( $script.BaseName -notmatch "^$prefix" ) { Fail "${name}: Tests/$($script.Name) must start with $prefix" }
	}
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
			$declared.Add( "$type ($relative)" )
			if ( -not ( $type.StartsWith( $prefix ) -or $type.StartsWith( "I$prefix" ) ) ) {
				Fail "${name}: $relative declares $type, which must start with $prefix"
			}
		}
	}

	# Phrases
	$langPath = Join-Path $scriptRoot "$name.lang"
	if ( -not ( Test-Path $langPath ) ) { Fail "${name}: missing $name/$name.lang"; continue }
	$lang = Get-Content $langPath -Raw | ConvertFrom-Json
	if ( $lang.'@prefix' -cne $name ) { Fail "${name}: $name.lang must declare @prefix $name" }
	$keys = @( $lang.PSObject.Properties.Name | Where-Object { $_ -ne '@prefix' } | ForEach-Object { "$name.$_" } )
	# A key ending in a resource extension (".sound", ".model" …) is read as a file path in .sent files.
	foreach ( $key in $keys ) { if ( $key -match '\.(sound|model|material|prefab|scene|sent|vpcf|vmdl|vmat|vsnd|shader|json|png|jpg)$' ) { Fail "${name}: phrase $key ends like a resource file; rename it" } }
	foreach ( $script in $scripts ) {
		$text = Get-Content $script.FullName -Raw
		foreach ( $match in [regex]::Matches( $text, "`"#?($name\.[a-z0-9_.]+)`"" ) ) {
			$key = $match.Groups[1].Value
			if ( $key.EndsWith( '.' ) ) { continue } # a key prefix joined with a reason code at run time
			if ( $keys -cnotcontains $key ) { Fail "${name}: $($script.Name) uses phrase $key, which isn't in $name.lang" }
		}

		# Stylesheets: the harness mounts no addon, so a wrong path only shows in game. Check it here.
		foreach ( $match in [regex]::Matches( $text, 'StyleSheet\.Load\( "/([^"]+)" \)' ) ) {
			if ( -not ( Test-Path -LiteralPath ( Join-Path $assets $match.Groups[1].Value ) ) ) { Fail "${name}: $($script.Name) loads /$($match.Groups[1].Value), which doesn't exist under Assets" }
		}
	}
}

# Test fixtures are mounted in Play and otherwise appear in the player's Tools menu.
foreach ( $name in @( $addons.Folder ) + @( 'integration' ) ) {
	if ( $Only -and ( $Only -split ',' ) -notcontains $name ) { continue }
	$tests = Join-Path $root "$name/Tests"
	if ( -not ( Test-Path $tests ) ) { continue }
	foreach ( $file in Get-ChildItem $tests -Recurse -File -Filter '*.csx' ) {
		$source = Get-Content -Raw -LiteralPath $file.FullName
		foreach ( $tool in [regex]::Matches( $source, '(?m)^\s*(?<attributes>(?:\[[^\]]+\]\s*)*)(?:(?:public|internal|sealed|abstract|partial|static)\s+)*class\s+(\w+)\s*:\s*(?:Sandbox\.)?ToolMode\b' ) ) {
			if ( $tool.Groups['attributes'].Value -notmatch '\bHiddenToolMode(?:Attribute)?\b' ) {
				Fail "$name/Tests/$($file.Name) declares a visible test tool. Reuse a hidden configuration helper."
			}
		}
	}
}

# Across addons: a top-level type name declared twice would collide when the addons load together.
$declared | Group-Object { ( $_ -split ' ' )[0] } | Where-Object { $_.Count -gt 1 } | ForEach-Object { Fail "type $( $_.Name ) is declared more than once: $( $_.Group -join ', ' )" }

if ( $Compile ) {
	. ( Join-Path $PSScriptRoot 'Harness.ps1' )
	$selected = @( $addons | Where-Object { -not $Only -or ( $Only -split ',' ) -contains $_.Folder } )
	# Cross-addon tests compile against all addons together.
	$folders = @( $selected | ForEach-Object { $_.Folder } ) + @( if ( ( Test-Path ( Join-Path $root 'integration' ) ) -and ( -not $Only -or ( $Only -split ',' ) -contains 'integration' ) ) { 'integration' } )

	$startedPlay = $false
	Enter-Harness "check-compile:$( $folders -join ',' )"
	try {
		Confirm-HarnessEditor
		$status = Invoke-HarnessTool 'editor_status' | ConvertFrom-Json
		if ( $status.IsPlaying -or $status.SceneHasUnsavedChanges ) { throw 'Finish play and save pending scene changes before compiling.' }
		$cursor = Get-HarnessConsoleCursor
		if ( $status.IsCompiling -or -not $status.LastCompileSucceeded ) { throw 'Wait for the editor to finish compiling successfully.' }
		Invoke-HarnessTool 'play_start' | Out-Null
		$startedPlay = $true
		Start-Sleep -Seconds 15
		$report = Invoke-HarnessScript ( Join-Path $PSScriptRoot 'CompileScripts.cs' ) @{ ROOT = $root; ADDONS = ( $folders -join ',' ) }
		foreach ( $folder in $folders ) {
			$result = $report.( $folder )
			if ( $result -eq 'ok' ) { Write-Host "PASS ${folder}: scripts compile" }
			else { $result | ForEach-Object { Fail "${folder}: $_" } }
		}
		# Warnings and errors count as failures: fix them as they appear.
		Get-HarnessConsoleProblems $cursor | ForEach-Object { Fail "console: $_" }
	}
	catch { Fail "compile: $_" }
	finally {
		try { if ( $startedPlay ) { Invoke-HarnessTool 'play_stop' | Out-Null } }
		finally { Exit-Harness }
	}
}

if ( $failures.Count -gt 0 ) {
	$failures | ForEach-Object { Write-Host "FAIL $_" }
	exit 1
}

Write-Host 'PASS static checks'
