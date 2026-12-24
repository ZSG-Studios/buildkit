# The one place that decides which engine our tools run on. Dot-source it and call Get-MasterEngine.
# The s&box launcher rewrites the user's FACEPUNCH_ENGINE to whichever engine started last, so that variable alone
# can name Steam's engine. Nothing here writes it.

# The "game" folder of the local sbox-public build. Taken from -Engine, else from tools/engine.local.txt (one line
# with the path, never committed), else from FACEPUNCH_ENGINE. Throws on Steam's engine or anything not a source build.
function Get-MasterEngine( [string] $Engine ) {
	$file = Join-Path $PSScriptRoot 'engine.local.txt'
	$how = "Put the path of your sbox-public build's game folder in $file, or pass it."
	$found = @()
	if ( $Engine ) { $found = @( , @( 'the given engine', $Engine ) ) }
	elseif ( Test-Path -LiteralPath $file ) { $found = @( , @( $file, "$( Get-Content -LiteralPath $file -TotalCount 1 )".Trim() ) ) }
	else {
		# The launcher changes only the user setting; a shell can still hold the right one, or the other way round.
		foreach ( $scope in 'User', 'Process' ) {
			$value = [Environment]::GetEnvironmentVariable( 'FACEPUNCH_ENGINE', $scope )
			if ( $value ) { $found += , @( "FACEPUNCH_ENGINE ($scope)", $value ) }
		}
	}
	if ( -not $found ) { throw "No engine set. $how" }

	$refused = foreach ( $entry in $found ) {
		$source, $path = $entry
		if ( -not $path -or -not ( Test-Path -LiteralPath $path -PathType Container ) ) { "$source names no folder: '$path'."; continue }
		$path = ( Resolve-Path -LiteralPath $path ).ProviderPath.TrimEnd( '\', '/' )
		if ( $path -match '[\\/]steamapps([\\/]|$)' ) { "$source names Steam's engine: $path."; continue }
		# The folder above game/ is accepted too.
		if ( Test-Path -LiteralPath ( Join-Path $path 'game/bin/managed' ) ) { $path = Join-Path $path 'game' }
		if ( -not ( Test-Path -LiteralPath ( Join-Path ( Split-Path -Parent $path ) 'engine/Sandbox.Engine' ) ) -or -not ( Test-Path -LiteralPath ( Join-Path $path 'bin/managed/Sandbox.Engine.dll' ) ) ) {
			"$source is not a built sbox-public checkout: $path."; continue
		}
		return $path
	}
	throw "$( $refused -join ' ' ) $how"
}
