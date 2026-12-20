<#
.SYNOPSIS
Shared helpers for driving the harness editor. Dot-source it: . "$PSScriptRoot/Harness.ps1"

.DESCRIPTION
The harness editor (sbox-cli --project harness) is one shared test bench. Only one check or
test run may drive it at a time, so every run takes harness/.lock first (created exclusively,
holding the caller's name) and waits while someone else holds it.
#>

$script:BuildkitRoot = Split-Path -Parent $PSScriptRoot
$script:HarnessFolder = Join-Path $script:BuildkitRoot 'harness'
$script:HarnessLock = Join-Path $script:HarnessFolder '.lock'

function Get-SboxCli {
	$engine = $env:FACEPUNCH_ENGINE
	if ( -not $engine ) { $engine = [Environment]::GetEnvironmentVariable( 'FACEPUNCH_ENGINE', 'User' ) }
	if ( -not $engine ) { $engine = 'C:\Program Files (x86)\Steam\steamapps\common\sbox' }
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

# The harness editor's process, or $null. Matched by its command line so other editors
# (another project's) are never touched.
function Get-HarnessProcess {
	Get-CimInstance Win32_Process -Filter "Name = 'sbox-dev.exe'" |
		Where-Object { $_.CommandLine -like '*harness.sbproj*' -and $_.CommandLine -like "*$script:BuildkitRoot*" } |
		ForEach-Object { Get-Process -Id $_.ProcessId -ErrorAction SilentlyContinue } |
		Select-Object -First 1
}

# Keeps the harness editor from crowding the PC: below-normal priority, and only the upper half
# of the CPU cores, so the cores Windows and the user's apps favour stay free even while it compiles.
function Set-HarnessLimits( $process ) {
	try { if ( $process.PriorityClass -ne 'BelowNormal' ) { $process.PriorityClass = 'BelowNormal' } } catch {}
	try {
		$cores = [Environment]::ProcessorCount
		if ( $cores -ge 4 -and $cores -le 62 ) {
			$all = ( [long]1 -shl $cores ) - 1
			$low = ( [long]1 -shl [int]( $cores / 2 ) ) - 1
			$mask = [IntPtr]( $all -bxor $low )
			if ( $process.ProcessorAffinity -ne $mask ) { $process.ProcessorAffinity = $mask }
		}
	} catch {}
}

# Starts the harness editor minimized at below-normal priority, so it never takes focus or
# starves the rest of the PC, and waits until it answers. Call it only while holding the lock.
function Start-HarnessEditor {
	$engine = Split-Path -Parent ( Split-Path -Parent ( Split-Path -Parent ( Get-SboxCli ) ) )
	$project = Join-Path $script:HarnessFolder 'harness.sbproj'
	$process = Start-Process -FilePath ( Join-Path $engine 'sbox-dev.exe' ) -ArgumentList @( '-project', "`"$project`"", '-mcp' ) -WindowStyle Minimized -PassThru
	Start-Sleep -Seconds 5
	Set-HarnessLimits $process
	Wait-HarnessEditor
}

# Waits until the harness editor answers (it takes a few minutes to load after starting).
function Wait-HarnessEditor {
	$cli = Get-SboxCli
	Push-Location $script:HarnessFolder
	try {
		for ( $i = 0; $i -lt 60; $i++ ) {
			& $cli --call editor_status *> $null
			if ( $LASTEXITCODE -eq 0 ) { return }
			Start-Sleep -Seconds 10
		}
		throw 'The harness editor did not answer within 10 minutes.'
	}
	finally { Pop-Location }
}

# Script loading in the editor leaks a little memory on every run. Before a run, while holding
# the lock: start the editor if it is gone, and restart it if it has grown past the limit.
function Confirm-HarnessEditor( [int] $MaxMemoryMB = 6144 ) {
	$process = Get-HarnessProcess
	if ( $process -and ( $process.PrivateMemorySize64 / 1MB ) -gt $MaxMemoryMB ) {
		Write-Host "Harness editor uses $( [int]( $process.PrivateMemorySize64 / 1MB ) ) MB; restarting it."
		Stop-Process -Id $process.Id -Force
		Start-Sleep -Seconds 5
		$process = $null
	}
	if ( -not $process ) { Start-HarnessEditor; return }
	Set-HarnessLimits $process
	Wait-HarnessEditor
}

# The editor console's current position. Pass it to Get-HarnessConsoleProblems after a run.
function Get-HarnessConsoleCursor {
	$output = Invoke-HarnessTool 'read_console' @{ limit = 1 }
	if ( $output -match 'Cursor:\s*(\d+)' ) { return [int] $Matches[1] }
	return 0
}

# Engine noise that isn't ours: hot-reload bookkeeping, frame-time and stall reports. Also our
# own stylesheets: the harness mounts no addon, so they can't be found here (Check.ps1 checks
# their paths statically instead).
$script:ConsoleNoise = @( '^\[hotload/', '^\[engine/ToolsStallMonitor\]', '^\[Generic\] Warn: Borealis\.Vulkan:', '^\[Generic\] Warn: HotloadObjectIndex took ', '^\[Generic\] Warn: Error opening stylesheet: /(circuit|blueprint|stack|align)/' )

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

# Calls one sbox-cli tool on the harness editor. Returns the raw output; throws on failure.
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
				$output = & $cli --call $Tool $json 2>&1
			}
			else {
				$output = & $cli --call $Tool 2>&1
			}
			if ( $LASTEXITCODE -eq 0 ) { break }
			if ( "$output" -notmatch 'No running editor|timeout|timed out' ) { break }
			Start-Sleep -Seconds 20
		}
		if ( $LASTEXITCODE -ne 0 ) {
			throw "sbox-cli $Tool failed (is the harness editor open? sbox-cli --project harness): $output"
		}
		return ( $output | Out-String )
	}
	finally { Pop-Location }
}

# Runs a run_csharp body file after replacing __KEY__ placeholders. Returns parsed JSON.
function Invoke-HarnessScript( [string] $BodyFile, [hashtable] $Replace = @{} ) {
	$body = Get-Content $BodyFile -Raw
	foreach ( $key in $Replace.Keys ) { $body = $body.Replace( "__${key}__", $Replace[$key] ) }
	# Sandbox's own scripts, which the bodies keep loaded (see CompileScripts.cs).
	$engine = Split-Path -Parent ( Split-Path -Parent ( Split-Path -Parent ( Get-SboxCli ) ) )
	$body = $body.Replace( '__SANDBOX__', ( Join-Path $engine 'addons\sandbox\Assets' ) )
	$path = Join-Path ( [IO.Path]::GetTempPath() ) ( 'buildkit-' + [guid]::NewGuid() + '.cs' )
	[IO.File]::WriteAllText( $path, $body, [Text.UTF8Encoding]::new( $false ) )
	try {
		$output = Invoke-HarnessTool 'run_csharp' @{ path = $path.Replace( '\', '/' ) }
		return $output | ConvertFrom-Json
	}
	finally { Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue }
}
