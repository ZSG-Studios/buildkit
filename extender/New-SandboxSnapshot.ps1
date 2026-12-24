# Fetches the one Sandbox the Extender and its hosts are built from, as SandboxBase.txt locks it, and returns its folder.
# Sandbox's files go to <Out>/addons/sandbox, so <Out> also works as -Engine. Nothing of it is ever tracked here.
#
#   $base = & .\extender\New-SandboxSnapshot.ps1 | Select-Object -Last 1
#
#   -NoFetch   only check the folder that is there; stop if it is missing
#   -Have      folders of an existing Sandbox to take matching files from instead of downloading them
#
# The code comes from Facepunch/sbox-public on GitHub (only game/addons/sandbox, at the locked commit). The pictures,
# models, sounds and compiled assets git does not hold come from Facepunch's artifact server, listed by its manifest
# for that commit, the same source the engine's own setup uses. A folder that is there and matches downloads nothing.
# A tree id or checksum that does not match stops with a message, and no folder is returned.
#
# Not part of the checksum, as the engine or a tool writes them on each machine: obj, bin, .bin, .sbox, .vs, .vscode,
# *.csproj, launchSettings.json and compiled shaders (*.shader_c, checked against the manifest when fetched).
param(
	[string] $Out,
	[string[]] $Have,
	[switch] $NoFetch,
	[string] $Lock = ( Join-Path $PSScriptRoot 'SandboxBase.txt' )
)

$ErrorActionPreference = 'Stop'

$locked = @{}
foreach ( $line in Get-Content -LiteralPath $Lock ) {
	$key, $value = $line.Trim() -split '\s+', 2
	if ( $key -and -not $key.StartsWith( '#' ) ) { $locked[$key] = $value }
}
foreach ( $key in 'repository', 'path', 'commit', 'tree', 'artifacts', 'files', 'checksum' ) {
	if ( -not $locked[$key] ) { throw "$Lock has no '$key' line." }
}
# Says so if the locked folder has changed upstream since. It never stops anything.
$warn = Join-Path ( Split-Path $PSScriptRoot ) 'tools\Check-Lock.ps1'
if ( Test-Path -LiteralPath $warn ) { & $warn -Lock $Lock }
$commit = $locked.commit
if ( $commit -notmatch '^[0-9a-f]{40}$' ) { throw "$Lock must name the full commit id." }
if ( -not $Out ) { $Out = Join-Path ( Split-Path ( Split-Path $PSScriptRoot ) ) "SandboxBase\$($commit.Substring( 0, 9 ))" }
$Out = [IO.Path]::GetFullPath( $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath( $Out ) ).TrimEnd( '\' )
if ( $Out -match '[\\/]steamapps([\\/]|$)' ) { throw "Sandbox is never written into Steam: $Out" }

function Get-Hash( [byte[]] $Bytes ) {
	$sha = [Security.Cryptography.SHA256]::Create()
	try { -join ( $sha.ComputeHash( $Bytes ) | ForEach-Object { $_.ToString( 'x2' ) } ) } finally { $sha.Dispose() }
}

# One line per file, in ordinal path order, so that every machine gets the same text.
function Get-Sums( [string] $Folder, [switch] $All ) {
	$names = [Collections.Generic.List[string]]::new()
	foreach ( $file in [IO.Directory]::EnumerateFiles( $Folder, '*', 'AllDirectories' ) ) {
		$name = $file.Substring( $Folder.Length + 1 ).Replace( '\', '/' )
		if ( -not $All -and $name -match '(^|/)(obj|bin|\.bin|\.sbox|\.vs|\.vscode)/|\.csproj$|(^|/)launchSettings\.json$|\.shader_c$' ) { continue }
		$names.Add( $name )
	}
	$names.Sort( [StringComparer]::Ordinal )
	foreach ( $name in $names ) { "$( (Get-FileHash -LiteralPath "$Folder\$name").Hash.ToLowerInvariant() )  $name" }
}

function Assert-Locked( [string[]] $Sums, [string] $What ) {
	$sum = Get-Hash ( [Text.Encoding]::UTF8.GetBytes( ( $Sums -join "`n" ) + "`n" ) )
	if ( $Sums.Count -ne [int] $locked.files -or $sum -ne $locked.checksum ) {
		# The list stays, to compare with the record of a folder that did match.
		[IO.File]::WriteAllLines( "$Out.found.sha256", [string[]] $Sums )
		throw "$What is not the locked Sandbox: $($Sums.Count) files, checksum $sum; $Lock says $($locked.files), $($locked.checksum). What was found is listed in $Out.found.sha256. It is not used."
	}
}

# An empty folder is as good as a missing one.
if ( -not $NoFetch -and ( Test-Path -LiteralPath $Out -PathType Container ) -and -not ( Get-ChildItem -LiteralPath $Out -Force ) ) { [IO.Directory]::Delete( $Out ) }
if ( Test-Path -LiteralPath $Out ) {
	$sandbox = Join-Path $Out 'addons\sandbox'
	if ( -not ( Test-Path -LiteralPath $sandbox ) ) { throw "$Out holds no addons\sandbox. Move it away and run again." }
	Assert-Locked @( Get-Sums $sandbox ) $Out
	return $Out
}
if ( $NoFetch ) { throw "The locked Sandbox is not at $Out. Fetch it with extender\New-SandboxSnapshot.ps1." }

$partial = "$Out.partial-$PID"
if ( Test-Path -LiteralPath $partial ) { throw "$partial is left from an earlier run. Remove it." }
try {
	# Only the locked path, at the locked commit: no history, and no file contents from anywhere else.
	$clone = Join-Path $partial 'git'
	New-Item -ItemType Directory -Force $clone | Out-Null
	git -C $clone init -q
	git -C $clone config core.longpaths true
	git -C $clone config core.autocrlf false
	git -C $clone remote add origin $locked.repository
	git -C $clone sparse-checkout set --no-cone '/.gitattributes' "/$($locked.path)/"
	Write-Host "Fetching $($locked.path) at $commit from $($locked.repository)"
	git -C $clone fetch -q --depth 1 --filter=blob:none origin $commit
	if ( $LASTEXITCODE ) { throw "git could not fetch $commit from $($locked.repository)." }
	$tree = git -C $clone rev-parse "${commit}:$($locked.path)"
	if ( $LASTEXITCODE -or $tree -ne $locked.tree ) { throw "$($locked.path) at $commit is tree $tree; $Lock says $($locked.tree). What was found is listed in $Out.found.sha256. It is not used." }
	git -C $clone checkout -q --detach $commit
	if ( $LASTEXITCODE ) { throw 'git could not check the files out.' }

	$sandbox = Join-Path $partial 'out\addons\sandbox'
	robocopy ( Join-Path $clone $locked.path ) $sandbox /E /XJ /XD obj bin .bin .sbox .vs .vscode /XF *.csproj /NFL /NDL /NJH /NJS /NP | Out-Null
	if ( $LASTEXITCODE -ge 8 ) { throw "Copying the checkout failed (robocopy $LASTEXITCODE)." }

	# What git does not hold, each file checked against the manifest's hash.
	Add-Type -AssemblyName System.Net.Http
	[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
	[Net.ServicePointManager]::DefaultConnectionLimit = 32
	$local = Test-Path -LiteralPath $locked.artifacts
	$client = [Net.Http.HttpClient]::new()
	$client.Timeout = [TimeSpan]::FromMinutes( 5 )
	$manifestFile = Join-Path $partial 'manifest.json'
	if ( $local ) { Copy-Item -LiteralPath "$($locked.artifacts)\manifests\$commit.json" $manifestFile }
	else { [IO.File]::WriteAllBytes( $manifestFile, $client.GetByteArrayAsync( "$($locked.artifacts)/manifests/$commit.json" ).GetAwaiter().GetResult() ) }
	$manifest = Get-Content -Raw -LiteralPath $manifestFile | ConvertFrom-Json
	if ( $manifest.commit -ne $commit ) { throw "The artifact manifest is for $($manifest.commit), not $commit." }
	$prefix = "$($locked.path)/"
	$wanted = [Collections.Generic.List[object]]::new()
	foreach ( $entry in $manifest.files ) {
		if ( -not $entry.path.StartsWith( $prefix, [StringComparison]::Ordinal ) ) { continue }
		$name = $entry.path.Substring( $prefix.Length )
		if ( -not $All -and $name -match '(^|/)\.\.(/|$)|[:\\]|^/' -or $entry.sha256 -notmatch '^[0-9a-f]{64}$' ) { throw "The manifest names a bad file: $($entry.path)" }
		$to = Join-Path $sandbox $name
		New-Item -ItemType Directory -Force ( Split-Path $to ) | Out-Null
		$found = $null
		foreach ( $folder in $Have ) {
			$from = Join-Path $folder $name
			if ( ( Test-Path -LiteralPath $from ) -and ( Get-FileHash -LiteralPath $from ).Hash -eq $entry.sha256 ) { $found = $from; break }
		}
		if ( $found ) { Copy-Item -LiteralPath $found -Destination $to } else { $wanted.Add( @{ To = $to; Sha = $entry.sha256; Name = $name; Size = [long] $entry.size } ) }
	}
	$bytes = 0; foreach ( $file in $wanted ) { $bytes += $file.Size }
	Write-Host "$($wanted.Count) artifacts to get from $($locked.artifacts), $([math]::Round( $bytes / 1MB )) MB"

	for ( $attempt = 1; $wanted.Count -and $attempt -le 3; $attempt++ ) {
		$failed = [Collections.Generic.List[object]]::new()
		for ( $at = 0; $at -lt $wanted.Count; $at += 32 ) {
			$batch = @( $wanted.GetRange( $at, [math]::Min( 32, $wanted.Count - $at ) ) )
			$tasks = @( foreach ( $file in $batch ) {
				if ( $local ) { $null } else { $client.GetByteArrayAsync( "$($locked.artifacts)/artifacts/$($file.Sha)" ) }
			} )
			for ( $i = 0; $i -lt $batch.Count; $i++ ) {
				$file = $batch[$i]
				try {
					$data = if ( $local ) { [IO.File]::ReadAllBytes( "$($locked.artifacts)\artifacts\$($file.Sha)" ) } else { $tasks[$i].GetAwaiter().GetResult() }
					if ( ( Get-Hash $data ) -ne $file.Sha ) { throw 'wrong hash' }
					[IO.File]::WriteAllBytes( $file.To, $data )
				} catch {
					Write-Host "Attempt $attempt failed for $($file.Name): $($_.Exception.Message)"
					$failed.Add( $file )
				}
			}
		}
		$wanted = $failed
	}
	if ( $wanted.Count ) { throw "$($wanted.Count) artifacts could not be fetched, such as $($wanted[0].Name)." }

	$sums = @( Get-Sums $sandbox )
	Assert-Locked $sums 'What was fetched'
	# The record beside it lists every file there, for a host game to check and note.
	$built = Join-Path $partial 'out'
	$all = @( Get-Sums $sandbox -All )
	[IO.File]::WriteAllLines( ( Join-Path $built 'checksums.sha256' ), [string[]] $all )
	[IO.File]::WriteAllLines( ( Join-Path $built 'SNAPSHOT.txt' ), [string[]] @( "master-commit $commit", "sandbox-tree $($locked.tree)", "files $($all.Count)",
		"checksums-sha256 $( (Get-FileHash -LiteralPath ( Join-Path $built 'checksums.sha256' )).Hash.ToLowerInvariant() )" ) )
	Move-Item -LiteralPath $built -Destination $Out
} finally {
	if ( Test-Path -LiteralPath $partial ) { Remove-Item -LiteralPath $partial -Recurse -Force }
}
Write-Host "Sandbox in $Out"
$global:LASTEXITCODE = 0
$Out
