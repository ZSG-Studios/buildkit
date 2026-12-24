<#
.SYNOPSIS
Checks the Buildkit addons for the rules in Docs/Rules.md.

.DESCRIPTION
Static checks (always run, no editor needed):
  - shared/ copies are up to date (Sync-Shared.ps1 -Check)
  - each project is an addon whose parent is the Sandbox Extender (zsg.sandbox_extender), with no Code folder
  - every script lives in Assets/<addon>/{Shared,Server,Client}, host-only scripts
    (*.server.csx) only in Server, and Server scripts are all host-only
  - every top-level type a script declares starts with the addon's prefix (or I + prefix)
  - every "#<addon>.key" phrase a script uses exists in that addon's .lang file

The optional compile check uses the same main-branch Play editor as Test.ps1.
#>
param(
	# Also compile the scripts in Buildkit Play.
	[switch] $Compile,
	# Leaves the Kestrel turret, a project of its own, out of the Steam check; its console problems are shown but do not fail this check.
	[switch] $SeparateTurret,

	# -Only filters addon-specific static checks and report rows (e.g. stack,align). -Compile reads diagnostics for all mounted scripts.
	[string] $Only
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$failures = New-Object System.Collections.Generic.List[string]
$declared = New-Object System.Collections.Generic.List[string]

function Fail( [string] $message ) { $failures.Add( $message ) }

# The compile check drives an editor and compiles twice more beside it, so it waits while memory is nearly gone.
if ( $Compile ) {
	. ( Join-Path $PSScriptRoot 'Harness.ps1' )
	Wait-HarnessRoom
}

$addons = @(
	@{ Folder = 'circuit';   Prefix = 'Circuit' }
	@{ Folder = 'blueprint'; Prefix = 'Blueprint' }
	@{ Folder = 'stack';     Prefix = 'Stack' }
	@{ Folder = 'align';     Prefix = 'Align' }
	@{ Folder = 'access';    Prefix = 'Access' }
	@{ Folder = 'sign';   Prefix = 'Sign' }
	@{ Folder = 'surface';    Prefix = 'Surface' }
	@{ Folder = 'safeguard'; Prefix = 'Safeguard' }
)

# Shared copies
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Sync-Shared.ps1') -Check
if ( $LASTEXITCODE -ne 0 ) { Fail 'shared/ copies are out of date: run tools/Sync-Shared.ps1' }

# A GameObjectSystem declared in a script can stop the scene loading. These three load today.
$knownSystems = @( 'SafeguardStartup.server.csx', 'SafeguardViewStartup.csx', 'BuildkitSafeguardStartup.server.csx' )
foreach ( $folder in @( $addons.Folder ) + @( 'integration', 'play/Assets/Server' ) ) {
	$path = Join-Path $root $folder
	foreach ( $file in Get-ChildItem $path -Recurse -File -Filter '*.csx' -ErrorAction SilentlyContinue ) {
		if ( $knownSystems -notcontains $file.Name -and ( Get-Content -Raw -LiteralPath $file.FullName ) -match '(?m)^[^/\r\n]*\bclass\s+\w+[^\r\n{]*:\s*(?:Sandbox\.)?GameObjectSystem\b' ) {
			Fail "$folder/$( $file.Name ) declares a GameObjectSystem, which a script must not do. Use a component."
		}
	}
}

# Shared checks still run when -Only filters the addon-specific checks below.
foreach ( $addon in $addons | Where-Object { -not $Only -or ( $Only -split ',' ) -contains $_.Folder } ) {
	$folder = Join-Path $root $addon.Folder
	$name = $addon.Folder
	$prefix = $addon.Prefix

	# Project file
	$projectPath = Join-Path $folder "$name.sbproj"
	if ( -not ( Test-Path $projectPath ) ) { Fail "${name}: missing $name.sbproj"; continue }
	$project = Get-Content $projectPath -Raw | ConvertFrom-Json
	if ( $project.Type -cne 'addon' ) { Fail "${name}: Type must be addon" }
	if ( $project.Metadata.ParentPackage -cne 'zsg.sandbox_extender' ) { Fail "${name}: ParentPackage must be zsg.sandbox_extender" }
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

		# Sandbox's AddNotice and SendNotice show their text as given, so a "#addon.key" reaches the player raw.
		# Allowed: a key resolved first (Resolve or Phrase), or a local notice whose label is set to tokenize.
		foreach ( $call in [regex]::Matches( $text, 'Notices\.(AddNotice|SendNotice)\s*\([^;]*;' ) ) {
			if ( ( $call.Value -replace '(Resolve|Phrase)\s*\(\s*"#[^"]*"', '' ) -notmatch '"#[a-z_]*\.?[a-z_]*[."]' ) { continue }
			if ( $call.Groups[1].Value -ceq 'AddNotice' -and $text -match 'Tokenize = true' ) { continue }
			Fail "${name}: $($script.Name) passes a phrase key to Notices.$($call.Groups[1].Value), which shows it as is"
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

# The Sandbox Extender is a game with its own compiled Code folder, checked by its own script without an editor.
# Its copy of Sandbox (extender/Update-Sandbox.ps1) is not committed, so a checkout without it is skipped.
if ( $Compile -and ( Test-Path ( Join-Path $root 'extender' ) ) -and ( -not $Only -or ( $Only -split ',' ) -contains 'extender' ) ) {
	if ( Test-Path ( Join-Path $root 'extender/Assets' ) ) {
		& powershell -NoProfile -ExecutionPolicy Bypass -File ( Join-Path $root 'extender/Check-Compile.ps1' )
		if ( $LASTEXITCODE -ne 0 ) { Fail 'extender: the game code does not compile (extender/Check-Compile.ps1)' }
		else { Write-Host 'PASS extender: game code compiles' }
	}
	else { Write-Host 'SKIPPED extender: run extender/Update-Sandbox.ps1 to copy Sandbox in first' }
}

# Players run Steam's engine, which can lack what master has. It compiles everything from a copy and never starts
# Steam's s&box. Not filtered by -Only, so no later check can skip it.
if ( $Compile ) {
	& powershell -NoProfile -ExecutionPolicy Bypass -File ( Join-Path $PSScriptRoot 'Check-Steam.ps1' ) $( if ( $SeparateTurret ) { '-NoTurret' } )
	if ( $LASTEXITCODE -ne 0 ) { Fail 'steam: does not compile with Steam''s engine (tools/Check-Steam.ps1)' }
	else { Write-Host 'PASS steam: compiles with Steam''s engine' }
}

if ( $Compile -and $Only -ne 'extender' ) {
	. ( Join-Path $PSScriptRoot 'Harness.ps1' )
& ( Join-Path $PSScriptRoot 'Check-Lock.ps1' )
	$selected = @( $addons | Where-Object { -not $Only -or ( $Only -split ',' ) -contains $_.Folder } )
	# Cross-addon tests compile against all addons together.
	$folders = @( $selected | ForEach-Object { $_.Folder } ) + @( if ( ( Test-Path ( Join-Path $root 'integration' ) ) -and ( -not $Only -or ( $Only -split ',' ) -contains 'integration' ) ) { 'integration' } )

	$startedPlay = $false
	Enter-Harness "check-compile:$( $folders -join ',' )" -AnyEditor
	try {
		Wait-HarnessRoom
		Confirm-HarnessEditor
		Stop-HarnessLeftoverPlay
		foreach ( $attempt in 1, 2 ) {
		$sources = @( foreach ( $folder in @( $addons.Folder ) + @( 'integration', 'play/Assets/Server', '../circuit_turret/Assets' ) ) {
			Get-ChildItem ( Join-Path $root $folder ) -Recurse -File -Filter '*.csx' -ErrorAction SilentlyContinue } )
		$newest = ( $sources | Measure-Object LastWriteTimeUtc -Maximum ).Maximum.Ticks
		$shared = Join-Path ( [IO.Path]::GetTempPath() ) "buildkit-compile-$( $script:HarnessEditorId )-$( $sources.Count )-$newest-$( $folders -join '.' )$( if ( $SeparateTurret ) { '-turret' } ).txt"
		$edited = @()
		if ( Test-Path $shared ) {
			Write-Host 'Using the result of an identical compile check of these unchanged scripts.'
			Get-Content $shared | ForEach-Object { if ( $_ ) { Fail $_ } }
		}
		else {
		$first = $failures.Count
		$status = Invoke-HarnessTool 'editor_status' | ConvertFrom-Json
		if ( $status.IsPlaying -or $status.SceneHasUnsavedChanges ) { throw 'Finish play and save pending scene changes before compiling.' }
		if ( $status.IsCompiling -or -not $status.LastCompileSucceeded ) { throw 'Wait for the editor to finish compiling successfully.' }
		Update-HarnessScripts | ForEach-Object { Fail "compile: $_" }
		# After the reload: what the replaced scripts log while they are being dropped is not the new code's.
		$cursor = Get-HarnessConsoleCursor
		Open-HarnessTestScene
		Invoke-HarnessTool 'play_start' | Out-Null
		$startedPlay = $true
		Wait-HarnessPlay
		$report = Invoke-HarnessScript ( Join-Path $PSScriptRoot 'CompileScripts.cs' ) @{ ROOT = $root; ADDONS = ( $folders -join ',' ) }
		foreach ( $folder in $folders ) {
			$result = $report.( $folder )
			if ( $result -eq 'ok' ) { Write-Host "PASS ${folder}: scripts compile" }
			else { $result | ForEach-Object { Fail "${folder}: $_" } }
		}
		# Warnings and errors count as failures: fix them as they appear.
		foreach ( $problem in @( Get-HarnessConsoleProblems $cursor ) ) {
			if ( $SeparateTurret -and "$problem" -match '(?i)kestrel|^\S*\bturret/' ) { Write-Host "TURRET (its own project, not counted here): $problem" }
			else { Fail "console: $problem" }
		}
		$edited = @( Get-HarnessChangedScripts )
		if ( -not $edited.Count ) { Set-Content -LiteralPath $shared -Value @( $failures | Select-Object -Skip $first ) }
		}
		if ( -not $edited.Count ) { break }
		# Play ran older code than the disk holds now, so nothing from this attempt counts.
		$failures.RemoveRange( $first, $failures.Count - $first )
		Write-Host "NO RESULT: scripts changed during the check: $( $edited -join ', ' )"
		if ( $attempt -eq 2 ) { throw 'Scripts changed during both attempts. Run it once nobody is saving scripts.' }
		Write-Host 'Starting over once with the new code.'
		Invoke-HarnessTool 'play_stop' | Out-Null
		$startedPlay = $false
		Start-Sleep -Seconds 3
		}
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
