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
				$json = ( $Arguments | ConvertTo-Json -Compress ).Replace( '"', '\"' )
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
	$path = Join-Path ( [IO.Path]::GetTempPath() ) ( 'buildkit-' + [guid]::NewGuid() + '.cs' )
	[IO.File]::WriteAllText( $path, $body, [Text.UTF8Encoding]::new( $false ) )
	try {
		$output = Invoke-HarnessTool 'run_csharp' @{ path = $path.Replace( '\', '/' ) }
		return $output | ConvertFrom-Json
	}
	finally { Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue }
}
