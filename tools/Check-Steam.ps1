# Compiles the addons as players will, with Steam's s&box: plain Sandbox (code whitelist on), then every addon script
# on it, then asks Steam's script resolver for the engine type names they use. The Server pass also asks it for every
# engine and .NET member they use, as the script engine refuses one only when its line first runs (SteamCheck/ScriptMembers.cs).
# Compile only: Steam's folder is only read and copied from, nothing there is started. Play tests stay on master.
#   .\tools\Check-Steam.ps1                     Steam's engine with Steam's own Sandbox, what players have
#   .\tools\Check-Steam.ps1 -Master             our master build with its own Sandbox instead, what players get next
#   .\tools\Check-Steam.ps1 -Sandbox <folder>   another addons/sandbox folder
#   -Code <folder>              check on this game code (a host game's whole Code) instead of Sandbox's
#   -Scripts <folder>,<folder>  check the scripts under these folders too, along with ours, which they may use
#   -Tests                      check all test scripts too, in the Server pass (tests run on the host)
#   -Realm Client|Server|Both   a client has no SERVER symbol and no .server.csx; Both (default) checks each
param(
	[switch] $Master,
	[string] $Steam,
	[string] $Sandbox,
	[string] $Code,
	[string[]] $Scripts,
	[ValidateSet( 'Client', 'Server', 'Both' )][string] $Realm = 'Both',
	# Leaves the Kestrel turret, a project of its own, out.
	[switch] $NoTurret,
	# Checks every addon's tests and the integration tests too.
	[switch] $Tests
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if ( $Master ) {
	. ( Join-Path $PSScriptRoot 'Engine.ps1' )
	$Steam = Get-MasterEngine
}
if ( -not $Steam ) {
	$client = ( Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue ).SteamPath
	if ( -not $client ) { $client = Join-Path ${env:ProgramFiles(x86)} 'Steam' }
	$libraries = @( $client )
	$list = Join-Path $client 'steamapps/libraryfolders.vdf'
	if ( Test-Path -LiteralPath $list ) { $libraries += [regex]::Matches( [IO.File]::ReadAllText( $list ), '"path"\s+"([^"]+)"' ) | ForEach-Object { $_.Groups[1].Value.Replace( '\\', '\' ) } }
	$Steam = $libraries | ForEach-Object { Join-Path $_ 'steamapps/common/sbox' } | Where-Object { Test-Path -LiteralPath ( Join-Path $_ 'bin/managed/Sandbox.Engine.dll' ) } | Select-Object -First 1
}
if ( -not $Steam -or -not ( Test-Path -LiteralPath ( Join-Path $Steam 'bin/managed/Sandbox.Engine.dll' ) ) ) { throw 'No Steam s&box found. Pass -Steam <folder of sbox>.' }
$engineName = if ( $Master ) { 'master' } else { 'Steam' }
if ( -not $Sandbox ) { $Sandbox = Join-Path $Steam 'addons/sandbox' }
if ( -not $Code ) {
	$Code = Join-Path $Sandbox 'Code'
	if ( -not ( Test-Path -LiteralPath $Code ) ) { throw "No Sandbox code at $Code." }
}
$version = Join-Path $Steam '.version'
Write-Host "engine: $Steam$( if ( Test-Path -LiteralPath $version ) { " ($( ( Get-Content -LiteralPath $version -TotalCount 1 ).Trim() ))" } )"
Write-Host "game code: $Code"

$dotnet = Join-Path $env:USERPROFILE '.dotnet/dotnet.exe'
if ( -not ( Test-Path -LiteralPath $dotnet ) ) { $dotnet = ( Get-Command dotnet ).Source }
$env:DOTNET_ROOT = Split-Path -Parent $dotnet

# The engine is run from a copy, as it may write beside its files. One copy per Steam build, kept for the next run.
$dll = Get-Item -LiteralPath ( Join-Path $Steam 'bin/managed/Sandbox.Engine.dll' )
$cache = Join-Path ([IO.Path]::GetTempPath()) "buildkit-steam-$($dll.Length)-$($dll.LastWriteTimeUtc.Ticks)"
if ( -not ( Test-Path -LiteralPath $cache ) ) {
	$partial = "$cache.partial-$PID"
	foreach ( $folder in 'bin', 'core' ) {
		robocopy ( Join-Path $Steam $folder ) ( Join-Path $partial $folder ) /E /XJ /NFL /NDL /NJH /NJS /NP | Out-Null
		if ( $LASTEXITCODE -ge 8 ) { throw "Copying Steam's $folder failed (robocopy $LASTEXITCODE)." }
	}
	try { [IO.Directory]::Move( $partial, $cache ) }
	catch { if ( -not ( Test-Path -LiteralPath $cache ) ) { throw }; Remove-Item -LiteralPath $partial -Recurse -Force }
}

$work = Join-Path ([IO.Path]::GetTempPath()) "buildkit-steam-run-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Force $work | Out-Null
try {
	$build = Join-Path $work 'sandbox'
	# Copied, as the check writes beside the code it compiles.
	robocopy (Resolve-Path -LiteralPath $Code).Path (Join-Path $build 'Code') /E /XJ /XD obj bin .vs .vscode /XF *.csproj /NFL /NDL /NJH /NJS /NP | Out-Null
	if ( $LASTEXITCODE -ge 8 ) { throw "Copying $Code failed (robocopy $LASTEXITCODE)." }

	$addons = @( 'circuit', 'blueprint', 'stack', 'align', 'access', 'safeguard', 'sign', 'surface' | ForEach-Object { Join-Path $root "$_/Assets" } )
	$turret = Join-Path ( Split-Path -Parent $root ) 'circuit_turret/Assets'
	if ( $NoTurret ) { Write-Host 'note: the turret is left out' }
	elseif ( Test-Path -LiteralPath $turret ) { $addons += $turret }
	else { Write-Host 'note: ../circuit_turret is not there, the turret is not checked' }
	$testFolders = @( if ( $Tests ) { 'circuit', 'blueprint', 'stack', 'align', 'access', 'safeguard', 'sign', 'surface', 'integration' | ForEach-Object { Join-Path $root "$_/Tests" } } )
	# -File hands a list over as one string.
	if ( $Scripts ) { $addons += @( $Scripts | ForEach-Object { $_ -split ',' } | ForEach-Object { (Resolve-Path -LiteralPath $_).Path } ) }

	# The names to ask for, collected as tools/ScriptTypes.ps1 does: words that stand where only a type can.
	$texts = [ordered]@{}
	foreach ( $file in Get-ChildItem -LiteralPath ( $addons + $testFolders ) -Recurse -File | Where-Object { $_.Extension -eq '.csx' -or ( $_.Extension -eq '.txt' -and $_.FullName -match '[\\/](turret|sign)[\\/]circuit[\\/]' ) } ) {
		$text = [regex]::Replace( [IO.File]::ReadAllText( $file.FullName ), '(?s)/\*.*?\*/', '' )
		$text = [regex]::Replace( $text, '"(\\.|[^"\\\r\n])*"', '""' )
		$texts[$file.FullName] = [regex]::Replace( $text, '//.*', '' )
	}
	$ours = [Collections.Generic.HashSet[string]]::new()
	foreach ( $m in [regex]::Matches( ($texts.PSBase.Values -join "`n"), '\b(?:class|struct|enum|record|interface)\s+(\w+)' ) ) { [void]$ours.Add( $m.Groups[1].Value ) }
	$used = [Collections.Generic.HashSet[string]]::new()
	foreach ( $text in $texts.PSBase.Values ) {
		$members = [Collections.Generic.HashSet[string]]::new()
		foreach ( $m in [regex]::Matches( $text, '(?m)^\s*(?:(?:public|private|protected|internal|static|override|virtual|async|sealed|readonly)\s+)+(?:\([^()]*\)|[\w.?]+(?:<[^;(){}=]*>)?(?:\[\])?\??)\s+(\w+)\s*(?:\(|\{|=>)' ) ) { [void]$members.Add( $m.Groups[1].Value ) }
		foreach ( $m in [regex]::Matches( $text, '(?<![\w.])(?:new\s+|typeof\(\s*|<\s*|(?:is|as)\s+)?(?:Sandbox\.(?:UI\.)?)?([A-Z]\w*)(?=\s*[.<({\[]|\s+[a-z_]\w*\s*[=;,)]|>)' ) ) {
			$name = $m.Groups[1].Value
			if ( -not $ours.Contains( $name ) -and -not $members.Contains( $name ) ) { [void]$used.Add( $name ) }
		}
	}
	$names = Join-Path $work 'names.txt'
	Set-Content -LiteralPath $names -Value @( $used | Sort-Object )

	$tool = Join-Path $work 'tool'
	& $dotnet build ( Join-Path $PSScriptRoot 'SteamCheck/Sandbox.Test.Engine.csproj' ) "-p:Managed=$( Join-Path $cache 'bin/managed' )" --artifacts-path $tool -nologo -v:q | Out-Null
	if ( $LASTEXITCODE -ne 0 ) { throw 'The Steam check tool did not build.' }
	$exit = 0
	$expected = @( Get-Content -LiteralPath ( Join-Path $PSScriptRoot 'SteamCheck/csharp-expected.txt' ) | Where-Object { $_ -and -not $_.StartsWith( '#' ) } )
	foreach ( $pass in $( if ( $Realm -eq 'Both' ) { 'Server', 'Client' } else { $Realm } ) ) {
		Write-Host "-- $pass"
		$folders = @( $addons; if ( $pass -eq 'Server' ) { $testFolders } )
		$said = @( & ( Join-Path $tool 'bin/Sandbox.Test.Engine/debug/Sandbox.Test.Engine.exe' ) $cache ( Join-Path $build 'Code' ) $names $pass.ToLowerInvariant() @folders )
		if ( $LASTEXITCODE -ne 0 ) { $exit = 1 }
		$said | Where-Object { $_ -notmatch '^C#: |^\s+at |\sGeneric\s|\sRuntime\s' } | ForEach-Object { Write-Host $_ }

		# Only with every script there: a client's files name host types in places they never reach.
		if ( $pass -ne 'Server' ) { continue }

		# The C# pass reads scripts more strictly than the script engine. What it says on master too is in
		# csharp-expected.txt; anything else is likely a member this engine does not have.
		$found = @( $said | Where-Object { $_ -like 'C#: *' } | ForEach-Object { $_.Substring( 4 ) } | Sort-Object -Unique )
		$new = @( $found | Where-Object { $_ -cnotin $expected } )
		foreach ( $line in $new ) { Write-Host "member: $line" }
		# Our own scripts always give some of the expected lines: none means the pass did not run.
		if ( $new.Count -or -not $found.Count ) { Write-Host "FAIL members: $($new.Count) not expected, $($found.Count) read"; $exit = 1 }
		else { Write-Host "PASS members: nothing unexpected" }
	}
}
finally {
	Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
}
if ( $exit -ne 0 ) { Write-Host "FAIL $engineName compile"; exit 1 }
Write-Host "PASS $engineName compile"
