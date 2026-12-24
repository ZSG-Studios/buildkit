# Puts the Buildkit addons and the Extender's tests into extender/Assets, for a local Extender. All of it is local
# only: ignored by git and not part of the published game.
#
#   .\Link-Addons.ps1 -Copy                  real copies of the last commit. Nothing is shared with Play, so both
#                                            editors can be open together
#   .\Link-Addons.ps1 -Copy -Commit <sha>    of that commit instead
#   .\Link-Addons.ps1                        links, so edits show at once. Play and this editor then rebuild each
#                                            other's compiled files, so only one of them may be open
#   .\Link-Addons.ps1 -CodeOnly              neither: an Extender with nothing in it that Sandbox does not have,
#                                            plus our own code
#
# Every way also links Circuit's voice adapter into extender/Code/CircuitVoice. That one is game code: the Extender
# does not compile without it, and a publish must include its source. It has no compiled files beside it.
param( [switch] $CodeOnly, [switch] $Copy, [string] $Commit = 'HEAD' )

$ErrorActionPreference = 'Stop'
if ( $CodeOnly -and $Copy ) { throw 'Pass -CodeOnly or -Copy, not both.' }
& ( Join-Path $PSScriptRoot 'Assert-EditorClosed.ps1' )
$root = Split-Path -Parent $PSScriptRoot
$note = Join-Path $PSScriptRoot '.addon-copies.txt'
$addons = 'circuit', 'blueprint', 'stack', 'align', 'access', 'safeguard', 'sign', 'surface'

function Test-Link( [string] $Path ) {
	return [bool] ( ( Get-Item -LiteralPath $Path -Force ).Attributes -band [IO.FileAttributes]::ReparsePoint )
}

# Every file under a folder. Any link stops it, so nothing here can ever reach an addon's own files.
function Get-CopiedFiles( [string] $Folder ) {
	if ( Test-Link $Folder ) { throw "$Folder is a link where copies were made. Nothing was removed; take that link away first." }
	foreach ( $child in Get-ChildItem -LiteralPath $Folder -Force ) {
		if ( $child.PSIsContainer -or ( $child.Attributes -band [IO.FileAttributes]::ReparsePoint ) ) { Get-CopiedFiles $child.FullName }
		else { $child.FullName }
	}
}

# Takes out what -Copy put in, by its note: the copies, and what the editor made from them. A copy that was edited,
# or a file someone added beside the copies, is moved to Exports/ExtenderEdits instead.
function Remove-AddonCopies {
	if ( -not ( Test-Path -LiteralPath $note ) ) { return }
	$hashes = @{}
	$folders = @()
	foreach ( $line in [IO.File]::ReadAllLines( $note ) ) {
		$kind, $rest = $line -split ' ', 2
		if ( $kind -eq 'folder' ) { $folders += Join-Path $PSScriptRoot $rest }
		elseif ( $kind -eq 'file' ) { $hash, $name = $rest -split ' ', 2; $hashes[( Join-Path $PSScriptRoot $name )] = $hash }
	}
	$found = @( foreach ( $folder in $folders ) {
		# A link further up would lead out of here just the same.
		for ( $above = Split-Path -Parent $folder; $above.Length -gt $PSScriptRoot.Length; $above = Split-Path -Parent $above ) {
			if ( ( Test-Path -LiteralPath $above ) -and ( Test-Link $above ) ) { throw "$above is a link where copies were made. Nothing was removed; take that link away first." }
		}
		if ( Test-Path -LiteralPath $folder ) { Get-CopiedFiles $folder }
	} )
	# Copies inside a folder Sandbox also has: only they and what was compiled from them.
	foreach ( $file in $hashes.Keys ) {
		if ( $folders | Where-Object { $file.StartsWith( "$_\", [StringComparison]::OrdinalIgnoreCase ) } ) { continue }
		$above = Split-Path -Parent $file
		if ( -not ( Test-Path -LiteralPath $above ) ) { continue }
		if ( Test-Link $above ) { throw "$above is a link where copies were made. Nothing was removed; take that link away first." }
		$found += @( $file, "${file}_c", "$file.meta" ) | Where-Object { Test-Path -LiteralPath $_ }
	}
	$kept = Join-Path $root "Exports\ExtenderEdits\$( Get-Date -Format 'yyyy-MM-dd-HHmmss' )"
	$moved = 0
	foreach ( $file in $found ) {
		$ours = if ( $hashes.ContainsKey( $file ) ) { ( Get-FileHash -LiteralPath $file ).Hash -eq $hashes[$file] } else { $file -match '(_c|\.meta)$|\.generated\.' }
		if ( $ours ) { [IO.File]::Delete( $file ); continue }
		$to = Join-Path $kept $file.Substring( $PSScriptRoot.Length + 1 )
		[IO.Directory]::CreateDirectory( ( Split-Path -Parent $to ) ) | Out-Null
		[IO.File]::Move( $file, $to )
		$moved++
	}
	foreach ( $folder in $folders ) {
		if ( -not ( Test-Path -LiteralPath $folder ) ) { continue }
		# Deepest first, and only ever an empty folder: one that still holds something stops this.
		$empty = @( Get-ChildItem -LiteralPath $folder -Recurse -Directory -Force | Sort-Object { $_.FullName.Length } -Descending | ForEach-Object FullName ) + $folder
		foreach ( $path in $empty ) { [IO.Directory]::Delete( $path ) }
	}
	[IO.File]::Delete( $note )
	Write-Host "took out $( $found.Count - $moved ) copied or compiled files"
	if ( $moved ) { Write-Warning "$moved files had been edited or added here. They are now in $kept" }
}

# Takes the links down. Only the link itself goes, never what it points at.
function Remove-AddonLinks {
	foreach ( $name in @( 'entity/circuit', 'buildkit_tests/extender', 'turret' ) + $addons ) {
		$item = Get-Item -LiteralPath ( Join-Path $PSScriptRoot "Assets/$name" ) -Force -ErrorAction SilentlyContinue
		if ( -not $item ) { continue }
		if ( $item.Attributes -band [IO.FileAttributes]::ReparsePoint ) { [IO.Directory]::Delete( $item.FullName ) }
		else {
			# A folder Sandbox also has, such as surface: take down the links inside it, and what was compiled beside them.
			foreach ( $entry in Get-ChildItem -LiteralPath $item.FullName -Force ) {
				if ( $entry.Attributes -band [IO.FileAttributes]::ReparsePoint ) { [IO.Directory]::Delete( $entry.FullName ) }
				elseif ( $entry.LinkType -eq 'HardLink' ) { Remove-Item -LiteralPath $entry.FullName, "$( $entry.FullName )_c" -ErrorAction SilentlyContinue }
			}
		}
	}
}

# Real copies of what a commit holds: no half-saved work, and no compiled files made by another project's editor.
function Copy-Addons {
	$sha = git -C $root rev-parse --verify "$Commit^{commit}"
	if ( $LASTEXITCODE ) { throw "No commit $Commit." }
	$sources = [ordered]@{}
	foreach ( $addon in $addons ) { $sources["$addon/Assets/$addon"] = "Assets\$addon" }
	$sources['circuit/Assets/entity/circuit'] = 'Assets\entity\circuit'
	$sources['extender/Tests'] = 'Assets\buildkit_tests\extender'
	foreach ( $source in @( $sources.Keys ) ) { if ( -not ( git -C $root ls-tree $sha -- $source ) ) { $sources.Remove( $source ) } }
	$stage = Join-Path ( [IO.Path]::GetTempPath() ) "buildkit-addon-copies-$PID"
	[IO.Directory]::CreateDirectory( $stage ) | Out-Null
	try {
		git -C $root archive --format=tar -o "$stage.tar" $sha -- @( $sources.Keys )
		if ( $LASTEXITCODE ) { throw 'git archive failed.' }
		& "$env:SystemRoot\System32\tar.exe" -xf "$stage.tar" -C $stage
		if ( $LASTEXITCODE ) { throw 'Unpacking the commit failed.' }
		$stage = ( Get-Item -LiteralPath $stage ).FullName
		$plan = [ordered]@{}
		foreach ( $source in $sources.Keys ) {
			$from = ( Get-Item -LiteralPath ( Join-Path $stage $source ) ).FullName
			foreach ( $file in Get-ChildItem -LiteralPath $from -Recurse -File -Force ) { $plan["$( $sources[$source] )\$( $file.FullName.Substring( $from.Length + 1 ) )"] = $file.FullName }
		}
		# The turret is a project beside this one, without git: its files as they are on disk.
		$turret = Join-Path ( Split-Path -Parent $root ) 'circuit_turret\Assets\turret'
		$turretFiles = 0
		if ( Test-Path -LiteralPath $turret ) {
			foreach ( $file in Get-ChildItem -LiteralPath $turret -Recurse -File -Force | Where-Object { $_.Name -notmatch '(_c|\.meta)$|\.generated\.' } ) {
				$plan["Assets\turret\$( $file.FullName.Substring( $turret.Length + 1 ) )"] = $file.FullName
				$turretFiles++
			}
		}
		$lines = [Collections.Generic.List[string]]::new()
		$lines.Add( "commit $sha" )
		$made = [ordered]@{}
		foreach ( $name in @( $plan.Keys ) ) {
			if ( $name -match '_c$' ) { $plan.Remove( $name ); continue }
			$target = Join-Path $PSScriptRoot $name
			# Sandbox has a surface folder too. Its files are never replaced.
			foreach ( $taken in $target, "${target}_c", "$target.meta" ) { if ( Test-Path -LiteralPath $taken ) { throw "$taken is already there. Nothing was copied." } }
			$top = $null
			for ( $folder = Split-Path -Parent $name; $folder -and -not ( Test-Path -LiteralPath ( Join-Path $PSScriptRoot $folder ) ); $folder = Split-Path -Parent $folder ) { $top = $folder }
			if ( $top ) { $made[$top] = $true }
			$lines.Add( "file $( ( Get-FileHash -LiteralPath $plan[$name] ).Hash ) $name" )
		}
		foreach ( $folder in $made.Keys ) { $lines.Add( "folder $folder" ) }
		# The note first, so that a copy cut short can still be taken out.
		[IO.File]::WriteAllLines( $note, $lines )
		foreach ( $name in $plan.Keys ) {
			$target = Join-Path $PSScriptRoot $name
			[IO.Directory]::CreateDirectory( ( Split-Path -Parent $target ) ) | Out-Null
			[IO.File]::Copy( $plan[$name], $target )
		}
		Write-Host "copied $( $plan.Count - $turretFiles ) addon files of commit $( $sha.Substring( 0, 9 ) ) and $turretFiles turret files from disk"
	}
	finally { Remove-Item -LiteralPath $stage, "$stage.tar" -Recurse -Force -ErrorAction SilentlyContinue }
}

Remove-AddonCopies
if ( $CodeOnly -or $Copy ) { Remove-AddonLinks }
if ( $Copy ) { Copy-Addons }

# Keys are paths under extender/, values paths under the repository root.
$links = [ordered]@{ 'Code/CircuitVoice' = 'circuit/Assets/Code/Voice' }
if ( $CodeOnly -or $Copy ) { $addons = @() }
else {
	$links['Assets/entity/circuit'] = 'circuit/Assets/entity/circuit'
	$links['Assets/buildkit_tests/extender'] = 'extender/Tests'
}
foreach ( $addon in $addons ) {
	$folder = "$addon/Assets/$addon"
	if ( -not ( Test-Path -LiteralPath ( Join-Path $root $folder ) ) ) { continue }
	$existing = Get-Item -LiteralPath ( Join-Path $PSScriptRoot "Assets/$addon" ) -Force -ErrorAction SilentlyContinue
	if ( $existing -and -not ( $existing.Attributes -band [IO.FileAttributes]::ReparsePoint ) ) {
		# Sandbox has its own folder of that name (surface), so link the addon's entries inside it.
		foreach ( $entry in Get-ChildItem -LiteralPath ( Join-Path $root $folder ) | Where-Object Name -NotLike '*_c' ) {
			$links["Assets/$addon/$($entry.Name)"] = "$folder/$($entry.Name)"
		}
	}
	else { $links["Assets/$addon"] = $folder }
}
foreach ( $name in $links.Keys ) {
	$link = Join-Path $PSScriptRoot $name
	$target = Join-Path $root $links[$name]
	if ( ( Test-Path -LiteralPath $link ) -or -not ( Test-Path -LiteralPath $target ) ) { continue }
	New-Item -ItemType Directory -Force ( Split-Path -Parent $link ) | Out-Null
	# A folder gets a junction. A single file gets a hard link, which needs no elevation.
	$type = if ( Test-Path -LiteralPath $target -PathType Container ) { 'Junction' } else { 'HardLink' }
	New-Item -ItemType $type -Path $link -Target $target | Out-Null
	Write-Host "linked extender/$name -> $($links[$name])"
}
