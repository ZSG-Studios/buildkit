# The one place that decides which engine our tools run on: the s&box that Steam installed. Dot-source it and call
# Get-SteamEngine. FACEPUNCH_ENGINE is never read: the s&box launcher rewrites it, and it can name a folder that is gone.

# The s&box folder in the Steam library that has it installed, from Steam's own list of libraries.
function Get-SteamEngine {
	$client = ( Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue ).SteamPath
	if ( -not $client ) { $client = Join-Path ${env:ProgramFiles(x86)} 'Steam' }
	$libraries = @( $client )
	$list = Join-Path $client 'steamapps/libraryfolders.vdf'
	if ( Test-Path -LiteralPath $list ) { $libraries += [regex]::Matches( [IO.File]::ReadAllText( $list ), '"path"\s+"([^"]+)"' ) | ForEach-Object { $_.Groups[1].Value.Replace( '\\', '\' ) } }
	foreach ( $library in $libraries ) {
		# Not Join-Path: it throws for a library on a drive that is not there now.
		$engine = [IO.Path]::GetFullPath( "$library/steamapps/common/sbox" )
		# A folder left behind in another library has no manifest.
		if ( [IO.File]::Exists( "$library/steamapps/appmanifest_590830.acf" ) -and [IO.File]::Exists( "$engine/bin/managed/Sandbox.Engine.dll" ) ) { return $engine }
	}
	throw "Steam's s&box was not found in: $( $libraries -join ', ' ). Install s&box in Steam."
}
