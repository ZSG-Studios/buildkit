# Warns when a locked commit of a path in a GitHub repository is out of date. One or two lines, always exit 0, and the
# lock is only read. No login; answers are kept for an hour per locked commit.
#
#   .\tools\Check-Lock.ps1                                       the lock extender/SandboxBase.txt
#   .\tools\Check-Lock.ps1 -Lock <file>                          "repository", "path", "commit" and optionally "tree" lines
#   .\tools\Check-Lock.ps1 -Repository owner/name -Path <folder> -Commit <id> [-Tree <id>]
#   .\tools\Check-Lock.ps1 -Folder <clone> -Commit <id> -Path a,b,c   against that clone's HEAD, with git only
#
# -Path takes several paths, commas between them: it warns only if one of them changed.
#
# Only commits that change the path count. The folder's tree at the newest of them is compared with ours, as a locked
# commit that did not change the folder is not in its list. It never says "up to date" without having compared.
param(
	[string] $Lock,
	[string] $Repository,
	[string[]] $Path,
	[string] $Commit,
	[string] $Folder,
	[string] $Tree,
	[string] $Api = 'https://api.github.com'
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

function Write-Result( [string[]] $Lines, [bool] $Stale ) {
	foreach ( $line in $Lines ) {
		if ( $Stale ) { Write-Host $line -ForegroundColor Yellow } else { Write-Host $line }
	}
}

$name = 'lock'
try {
	if ( $Lock -or -not $Commit ) {
		if ( -not $Lock ) { $Lock = Join-Path ( Split-Path -Parent $PSScriptRoot ) 'extender/SandboxBase.txt' }
		$read = @{}
		foreach ( $line in Get-Content -LiteralPath $Lock ) {
			$key, $value = $line.Trim() -split '\s+', 2
			if ( $key -and -not $key.StartsWith( '#' ) ) { $read[$key] = $value }
		}
		if ( -not $Repository ) { $Repository = $read.repository }
		if ( -not $Path ) { $Path = $read.path; if ( -not $Tree ) { $Tree = $read.tree } }
		if ( -not $Commit ) { $Commit = $read.commit }
	}
	$paths = @( $Path -split ',' | ForEach-Object { $_.Trim().Trim( '/' ) } | Where-Object { $_ } )
	if ( -not ( $paths.Count -and $Commit -and ( $Repository -or $Folder ) ) ) { throw 'a path, a commit and a repository or folder are needed' }
	$one = [string] $paths[0]
	$what = if ( $paths.Count -eq 1 ) { $one } else { "($($paths.Count) paths)" }
	$repo = ( $Repository -replace '^.*github\.com[/:]', '' -replace '\.git$', '' ).Trim( '/' )
	$name = if ( $Folder ) { "$(Split-Path -Leaf $Folder) $what" } else { "$($repo.Split('/')[-1]) $what" }
	$short = { param( $id ) $id.Substring( 0, [math]::Min( 9, $id.Length ) ) }

	if ( $Folder ) {
		if ( -not ( Test-Path -LiteralPath ( Join-Path $Folder '.git' ) ) ) { throw "no repository at $Folder" }
		$full = git -C $Folder rev-parse -q --verify "$Commit^{commit}"
		if ( $LASTEXITCODE ) {
			Write-Result @( "Lock check: our commit $(& $short $Commit) of $name was not found in $Folder, so how far behind is unknown." ) $true
		} else {
			git -C $Folder diff --quiet $full HEAD -- @paths
			if ( $LASTEXITCODE -gt 1 ) { throw 'git could not compare' }
			if ( $LASTEXITCODE -eq 0 ) {
				Write-Result @( "Lock up to date: $name at $(& $short $Commit)." ) $false
			} else {
				$behind = [int] ( git -C $Folder rev-list --count "$full..HEAD" -- @paths )
				$newest = git -C $Folder log -1 --format=%H HEAD -- @paths
				$age = [int] [math]::Floor( ( [DateTimeOffset]::UtcNow.ToUnixTimeSeconds() - [long] ( git -C $Folder log -1 --format=%ct $full ) ) / 86400 )
				$count = if ( $behind ) { "$behind change$(if ( $behind -gt 1 ) { 's' }) behind" } else { 'different from that clone' }
				Write-Result @( "OUTDATED LOCK: $name is $count.", "Ours $(& $short $Commit) ($age day$(if ( $age -ne 1 ) { 's' }) old), newest $(& $short $newest)." ) $true
			}
		}
		$global:LASTEXITCODE = 0
		return
	}

	$key = "$Api|$repo|$($paths -join ',')|$Commit|$Tree".ToLowerInvariant()
	$sha = [Security.Cryptography.SHA256]::Create()
	$id = -join ( $sha.ComputeHash( [Text.Encoding]::UTF8.GetBytes( $key ) )[0..11] | ForEach-Object { $_.ToString( 'x2' ) } )
	$kept = Join-Path ( [IO.Path]::GetTempPath() ) "lock-check\$id.txt"
	if ( ( Test-Path -LiteralPath $kept ) -and ( [DateTime]::UtcNow - ( Get-Item -LiteralPath $kept ).LastWriteTimeUtc ).TotalMinutes -lt 60 ) {
		$lines = @( Get-Content -LiteralPath $kept )
		Write-Result ( $lines | Select-Object -Skip 1 ) ( $lines[0] -eq 'stale' )
		return
	}

	[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
	$clock = [Diagnostics.Stopwatch]::StartNew()
	# One budget of about five seconds for all the questions.
	function Get-Api( [string] $Url ) {
		$left = [math]::Floor( 6 - $clock.Elapsed.TotalSeconds )
		if ( $left -lt 1 ) { throw 'GitHub took too long' }
		$answer = Invoke-RestMethod -Uri "$Api/repos/$repo/$Url" -TimeoutSec $left -Headers @{ 'User-Agent' = 'lock-check'; Accept = 'application/vnd.github+json' }
		# Windows PowerShell hands a list over as one object.
		$answer | ForEach-Object { $_ }
	}
	function Get-Tree( [string] $At ) {
		$parent = if ( $one.Contains( '/' ) ) { $one.Substring( 0, $one.LastIndexOf( '/' ) ) } else { '' }
		$entry = Get-Api "contents/$($parent)?ref=$At" | Where-Object { $_.path -ceq $one }
		if ( $entry ) { $entry.sha }
	}

	if ( $paths.Count -gt 1 ) {
		# The id of every path at both commits, in two questions whatever their number.
		function Get-Ids( [string] $At ) {
			$listed = Get-Api "git/trees/$($At)?recursive=1"
			if ( $listed.truncated ) { throw 'the repository is too large to compare several paths online' }
			$ids = [Collections.Generic.Dictionary[string, string]]::new( [StringComparer]::Ordinal )
			foreach ( $entry in $listed.tree ) { $ids[$entry.path] = $entry.sha }
			$ids
		}
		$mine = $null
		try { $mine = Get-Ids $Commit } catch {
			if ( [int] $_.Exception.Response.StatusCode -notin 404, 422 ) { throw }
		}
		if ( -not $mine ) {
			Write-Result @( "Lock check: our commit $(& $short $Commit) of $name was not found on GitHub, so what changed is unknown." ) $true
			$global:LASTEXITCODE = 0
			return
		}
		$theirs = Get-Ids 'HEAD'
		$changed = @( $paths | Where-Object { $mine[$_] -cne $theirs[$_] } )
		$stale = $changed.Count -gt 0
		$lines = if ( $stale ) { @( "OUTDATED LOCK: $name is behind, $($changed.Count) of them changed.", "Ours $(& $short $Commit), changed: $($changed[0])$(if ( $changed.Count -gt 1 ) { ' and more' })." ) }
			else { @( "Lock up to date: $name at $(& $short $Commit)." ) }
		New-Item -ItemType Directory -Force ( Split-Path $kept ) | Out-Null
		Set-Content -LiteralPath $kept -Value ( @( $(if ( $stale ) { 'stale' } else { 'current' }) ) + $lines )
		Write-Result $lines $stale
		$global:LASTEXITCODE = 0
		return
	}

	$query = [Uri]::EscapeDataString( $one )
	$newest = @( Get-Api "commits?path=$query&per_page=100" )
	if ( -not $newest.Count ) { throw "no commit changes $one" }
	$head = $newest[0]

	# Ours may be a commit GitHub does not have, such as one never pushed.
	$ours = $null
	try { $ours = Get-Api "commits/$Commit" } catch {
		if ( [int] $_.Exception.Response.StatusCode -notin 404, 422 ) { throw }
	}
	$oursTree = if ( $Tree ) { $Tree } elseif ( $ours ) { Get-Tree $Commit }

	$stale = $true
	if ( $oursTree -and ( Get-Tree $head.sha ) -eq $oursTree ) {
		$stale = $false
		$lines = @( "Lock up to date: $name at $(& $short $Commit)." )
	} elseif ( -not $ours ) {
		$lines = @( "Lock check: our commit $(& $short $Commit) of $name was not found on GitHub, so how far behind is unknown.",
			"Newest change there: $(& $short $head.sha)." )
	} else {
		$age = [int] ( [DateTime]::UtcNow - ( [DateTime] $ours.commit.committer.date ).ToUniversalTime() ).TotalDays
		# The last change to the path that ours already has; what is listed above it, ours does not.
		$base = @( Get-Api "commits?sha=$Commit&path=$query&per_page=1" )
		$behind = -1
		for ( $i = 0; $base.Count -and $i -lt $newest.Count; $i++ ) { if ( $newest[$i].sha -eq $base[0].sha ) { $behind = $i; break } }
		$count = if ( $behind -gt 0 ) { "$behind change$(if ( $behind -gt 1 ) { 's' }) behind" }
			elseif ( $behind -eq 0 ) { 'different from the default branch' }
			else { 'behind by a number that could not be counted' }
		$lines = @( "OUTDATED LOCK: $name is $count.",
			"Ours $(& $short $Commit) ($age day$(if ( $age -ne 1 ) { 's' }) old), newest $(& $short $head.sha)." )
	}

	New-Item -ItemType Directory -Force ( Split-Path $kept ) | Out-Null
	Set-Content -LiteralPath $kept -Value ( @( $(if ( $stale ) { 'stale' } else { 'current' }) ) + $lines )
	Write-Result $lines $stale
} catch {
	$why = $_.Exception.Message
	$status = try { [int] $_.Exception.Response.StatusCode } catch { 0 }
	if ( $status -in 403, 429 ) { $why = 'GitHub rate limit' } elseif ( $status -eq 404 ) { $why = 'repository or path not found' }
	Write-Result @( "Lock check: couldn't check $name ($why)." ) $true
}
$global:LASTEXITCODE = 0
