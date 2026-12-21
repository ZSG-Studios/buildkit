# Single shared Buildkit Play editor and test lock.
$script:BuildkitRoot = Split-Path -Parent $PSScriptRoot
$script:HarnessFolder = Join-Path $script:BuildkitRoot 'play'
$script:HarnessLock = Join-Path $script:HarnessFolder '.lock'

function Get-SboxCli {
	$engine = $env:FACEPUNCH_ENGINE
	if ( -not $engine ) { $engine = [Environment]::GetEnvironmentVariable( 'FACEPUNCH_ENGINE', 'User' ) }
	if ( -not $engine ) { throw 'Set FACEPUNCH_ENGINE to the local master game directory.' }
	return Join-Path $engine 'bin/managed/sbox-cli.exe'
}

function Enter-Harness( [string] $Owner = 'check', [int] $TimeoutSeconds = 900 ) {
	$deadline = ( Get-Date ).AddSeconds( $TimeoutSeconds )
	while ( $true ) {
		try {
			$stream = [IO.File]::Open( $script:HarnessLock, 'CreateNew', 'Write', 'None' )
			$bytes = [Text.Encoding]::UTF8.GetBytes( "$Owner $PID $( Get-Date -Format o )" )
			$stream.Write( $bytes, 0, $bytes.Length )
			$stream.Close()
			return
		}
		catch [IO.IOException] {
			# Someone else holds it. Clear it only if its process is gone (a crashed run).
			$holder = Get-Content $script:HarnessLock -ErrorAction SilentlyContinue
			$holderPid = ( "$holder" -split ' ' )[1]
			if ( $holderPid -and -not ( Get-Process -Id $holderPid -ErrorAction SilentlyContinue ) ) {
				Remove-Item -LiteralPath $script:HarnessLock -ErrorAction SilentlyContinue
				continue
			}
			if ( ( Get-Date ) -gt $deadline ) { throw "Harness is busy ($holder); gave up after $TimeoutSeconds s" }
			Start-Sleep -Seconds 3
		}
	}
}

function Confirm-MainProject {
	$branch = git -C $script:BuildkitRoot branch --show-current
	$primary = (git -C $script:BuildkitRoot worktree list --porcelain | Select-Object -First 1)
	if ( $branch -ne 'main' -or $primary -ne ('worktree ' + $script:BuildkitRoot.Replace('\','/')) ) {
		throw 'Buildkit Play requires the main branch in the primary checkout.'
	}
}

function Get-HarnessProcess {
	$project = Join-Path $script:HarnessFolder 'play.sbproj'
	$instances = @( Get-CimInstance Win32_Process -Filter "Name = 'sbox-dev.exe'" )
	$matched = @( $instances | Where-Object {
		$_.CommandLine.Replace('/','\').IndexOf( $project, [StringComparison]::OrdinalIgnoreCase ) -ge 0
	} )
	if ( $matched.Count -gt 1 -or ( !$matched.Count -and ( $instances | Where-Object { $_.CommandLine -notmatch '(?i)\.sbproj\b' } ) ) ) {
		throw 'Duplicate or unidentified editor. Verify the project before launching Buildkit Play.'
	}
	if ( $matched.Count ) {
		$process = Get-Process -Id $matched[0].ProcessId -ErrorAction Stop
		$engine = Split-Path -Parent ( Split-Path -Parent ( Split-Path -Parent ( Get-SboxCli ) ) )
		if ( $process.Path -ne ( Join-Path $engine 'sbox-dev.exe' ) ) { throw 'Buildkit Play is open under a different engine.' }
		return $process
	}
}

function Start-HarnessEditor( [switch] $Interactive ) {
	Confirm-MainProject
	if ( Get-HarnessProcess ) { return }
	$engine = Split-Path -Parent ( Split-Path -Parent ( Split-Path -Parent ( Get-SboxCli ) ) )
	$project = Join-Path $script:HarnessFolder 'play.sbproj'
	$style = if ( $Interactive ) { 'Normal' } else { 'Hidden' }
	Start-Process -FilePath ( Join-Path $engine 'sbox-dev.exe' ) -ArgumentList @( '-project', "`"$project`"", '-mcp' ) -WindowStyle $style
}

# Waits until the Buildkit Play editor answers (it takes a few minutes to load after starting).
function Wait-HarnessEditor {
	$cli = Get-SboxCli
	Push-Location $script:HarnessFolder
	try {
		for ( $i = 0; $i -lt 60; $i++ ) {
			& $cli --connect $script:HarnessFolder --call editor_status *> $null
			if ( $LASTEXITCODE -eq 0 ) { return }
			Start-Sleep -Seconds 10
		}
		throw 'The Buildkit Play editor did not answer within 10 minutes.'
	}
	finally { Pop-Location }
}

function Confirm-HarnessEditor {
	& ( Join-Path $PSScriptRoot 'Open-Play.ps1' ) -NoLaunch
	Confirm-MainProject
	$project = Join-Path $script:HarnessFolder 'play.sbproj'
	$editors = @( & ( Get-SboxCli ) --list | ConvertFrom-Json | ForEach-Object { $_ } |
		Where-Object { $_.kind -eq 'editor' -and $_.project -eq $project } )
	if ( $editors.Count -ne 1 ) { throw "Expected one running Buildkit Play editor for $project." }
	$script:HarnessEditorId = $editors[0].pid
	$process = Get-HarnessProcess
	if ( !$process -or $process.Id -ne $script:HarnessEditorId ) { throw 'Buildkit Play process mismatch.' }
	$status = Invoke-HarnessTool 'editor_status' | ConvertFrom-Json
	if ( $status.Paths.ProjectRoot -ne $script:HarnessFolder -or $status.Paths.Engine -ne ( Split-Path -Parent $process.Path ) ) {
		throw 'Buildkit Play engine or project path mismatch.'
	}
}

# The editor console's current position. Pass it to Get-HarnessConsoleProblems after a run.
function Get-HarnessConsoleCursor {
	$output = Invoke-HarnessTool 'read_console' @{ limit = 1 }
	if ( $output -match 'Cursor:\s*(\d+)' ) { return [int] $Matches[1] }
	return 0
}

# Missing Buildkit styles are errors in the shared Play project.
$script:ConsoleNoise = @( '^\[hotload/', '^\[engine/ToolsStallMonitor\]', '^\[Generic\] Warn: Borealis\.Vulkan:', '^\[Generic\] Warn: HotloadObjectIndex took ' )

# Every warning and error logged since $Since, except engine noise, as distinct message texts
# (first line, with its first indented detail line). A run holds the lock, so they are its own.
function Get-HarnessConsoleProblems( [int] $Since ) {
	$output = Invoke-HarnessTool 'read_console' @{ since = $Since; minimumLevel = 'Warn'; limit = 2000 }
	$problems = [System.Collections.Generic.List[string]]::new()
	$current = $null
	foreach ( $line in ( $output -split "`r?`n" ) ) {
		if ( $line -match '^\d\d:\d\d:\d\d (\[.*)$' ) {
			if ( $current ) { $problems.Add( $current ) }
			$entry = $Matches[1]
			$current = if ( $script:ConsoleNoise | Where-Object { $entry -match $_ } ) { $null } else { $entry }
		}
		elseif ( $current -and $line -match '^\s+(\S.*)$' -and $current -notmatch ' \| ' ) {
			$current = "$current | $( $Matches[1] )"
		}
	}
	if ( $current ) { $problems.Add( $current ) }
	return @( $problems | Group-Object | ForEach-Object { if ( $_.Count -gt 1 ) { "$( $_.Name ) (x$( $_.Count ))" } else { $_.Name } } )
}

function Exit-Harness {
	Remove-Item -LiteralPath $script:HarnessLock -ErrorAction SilentlyContinue
}

# Calls one sbox-cli tool on the Buildkit Play editor. Returns the raw output; throws on failure.
function Invoke-HarnessTool( [string] $Tool, [hashtable] $Arguments = $null ) {
	$cli = Get-SboxCli
	Push-Location $script:HarnessFolder
	try {
		# A busy editor can stall for a minute and then report that no editor is open or time out.
		# Those are transient, so retry them a few times before giving up.
		for ( $attempt = 1; $attempt -le 6; $attempt++ ) {
			if ( $Arguments ) {
				$json = $Arguments | ConvertTo-Json -Compress
				if ( $PSVersionTable.PSVersion -lt [version]'7.3' -or $PSNativeCommandArgumentPassing -eq 'Legacy' ) {
					$json = $json.Replace( '"', '\"' )
				}
				$output = & $cli --connect $script:HarnessEditorId --call $Tool $json 2>&1
			}
			else {
				$output = & $cli --connect $script:HarnessEditorId --call $Tool 2>&1
			}
			if ( $LASTEXITCODE -eq 0 ) { break }
			if ( "$output" -notmatch 'No running editor|timeout|timed out' ) { break }
			Start-Sleep -Seconds 20
		}
		if ( $LASTEXITCODE -ne 0 ) {
			throw "sbox-cli $Tool failed (is the Buildkit Play editor open? tools/Open-Play.ps1): $output"
		}
		return ( $output | Out-String )
	}
	finally { Pop-Location }
}

# Runs a run_csharp body file after replacing __KEY__ placeholders. Returns parsed JSON.
function Invoke-HarnessScript( [string] $BodyFile, [hashtable] $Replace = @{} ) {
	$body = Get-Content $BodyFile -Raw
	foreach ( $key in $Replace.Keys ) { $body = $body.Replace( "__${key}__", $Replace[$key] ) }
	$path = Join-Path ( [IO.Path]::GetTempPath() ) ( 'buildkit-' + [guid]::NewGuid() + '.cs' )
	[IO.File]::WriteAllText( $path, $body, [Text.UTF8Encoding]::new( $false ) )
	try {
		$output = Invoke-HarnessTool 'run_csharp' @{ path = $path.Replace( '\', '/' ) }
		return $output | ConvertFrom-Json
	}
	finally { Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue }
}
