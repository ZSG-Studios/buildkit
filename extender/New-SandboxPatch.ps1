# Writes Patches/NNNN-name.patch from your edits to copied Sandbox files. Edit the files in extender/, then:
#
#   .\extender\New-SandboxPatch.ps1 -Name spawn-filter -Why 'Lets addons hide spawn entries.' -Files Code/A.cs,Code/B.razor
#
# The patch is the difference between Sandbox's files with the earlier patches applied, and yours. To redo an existing
# patch, pass its full file name as -Name (0001-workshop-both-sources.patch) after editing; patches after it are
# left out of the starting point.
param(
	[Parameter(Mandatory)][string] $Name,
	[Parameter(Mandatory)][string] $Why,
	[Parameter(Mandatory)][string[]] $Files,
	[string] $Engine
)

$ErrorActionPreference = 'Stop'
# The locked Sandbox unless -Engine names another, such as a local engine's own.
if ( -not $Engine ) { $Engine = & ( Join-Path $PSScriptRoot 'New-SandboxSnapshot.ps1' ) -NoFetch | Select-Object -Last 1 }
$utf8 = [Text.UTF8Encoding]::new( $false )
$sandbox = Join-Path $Engine 'addons/sandbox'
$folder = Join-Path $PSScriptRoot 'Patches'
New-Item -ItemType Directory -Force $folder | Out-Null

function Read-Lf( [string] $Path ) { [IO.File]::ReadAllText( $Path ).Replace( "`r`n", "`n" ) }
function Get-TextHash( [string] $Text ) {
	$sha = [Security.Cryptography.SHA256]::Create()
	-join ( $sha.ComputeHash( $utf8.GetBytes( $Text ) ) | ForEach-Object { $_.ToString( 'x2' ) } )
}

$existing = @( Get-ChildItem -LiteralPath $folder -Filter '*.patch' | Sort-Object Name )
if ( $Name -match '^\d{4}-.+\.patch$' ) { $fileName = $Name }
else {
	$last = 0
	if ( $existing.Count ) { $last = [int] $existing[-1].Name.Substring( 0, 4 ) }
	$fileName = '{0:0000}-{1}.patch' -f ( $last + 1 ), $Name
}

$stage = Join-Path ([IO.Path]::GetTempPath()) "extender-new-patch-$([guid]::NewGuid().ToString('N'))"
try {
	foreach ( $side in 'a', 'b' ) { New-Item -ItemType Directory -Force (Join-Path $stage $side) | Out-Null }

	# The starting point: Sandbox's files with every earlier patch applied.
	$earlier = @( $existing | Where-Object { $_.Name -lt $fileName } )
	$hashes = @()
	foreach ( $file in $Files ) {
		$file = $file.Replace( '\', '/' )
		$source = Join-Path $sandbox $file
		if ( -not ( Test-Path -LiteralPath $source ) ) { throw "$file is not a Sandbox file. New files of ours belong in Code/Extender and need no patch." }
		$hashes += "Sandbox-SHA256: $( Get-TextHash ( Read-Lf $source ) ) $file"
		foreach ( $side in 'a', 'b' ) { New-Item -ItemType Directory -Force (Split-Path -Parent (Join-Path $stage "$side/$file")) | Out-Null }
		[IO.File]::WriteAllText( (Join-Path $stage "a/$file"), ( Read-Lf $source ), $utf8 )
		[IO.File]::WriteAllText( (Join-Path $stage "b/$file"), ( Read-Lf (Join-Path $PSScriptRoot $file) ), $utf8 )
	}
	Push-Location -LiteralPath (Join-Path $stage 'a')
	try {
		foreach ( $patch in $earlier ) {
			$normal = Join-Path $stage 'earlier.patch'
			[IO.File]::WriteAllText( $normal, ( Read-Lf $patch.FullName ), $utf8 )
			# Only the files being patched now; the others are not in the stage.
			$only = ( $Files | ForEach-Object { "--include=$($_.Replace( '\', '/' ))" } ) -join ' '
			$said = cmd /c "git -c core.autocrlf=false apply --whitespace=nowarn $only ..\earlier.patch 2>&1"
			if ( $LASTEXITCODE -ne 0 ) { throw "$($patch.Name) does not apply.`n$($said -join "`n")" }
		}
	}
	finally { Pop-Location }

	Push-Location -LiteralPath $stage
	try { cmd /c 'git -c core.autocrlf=false diff --no-index --no-color --no-prefix a b > new.patch' } finally { Pop-Location }
	$diff = Read-Lf (Join-Path $stage 'new.patch')
	if ( -not $diff.Trim() ) { throw 'No difference: edit the files in extender/ first.' }
	[IO.File]::WriteAllText( (Join-Path $folder $fileName), "$Why`n$($hashes -join "`n")`n$diff", $utf8 )
}
finally {
	Remove-Item -LiteralPath $stage -Recurse -Force
}

& (Join-Path $PSScriptRoot 'Patch-Sandbox.ps1') -Engine $Engine -Check
Write-Host "wrote extender/Patches/$fileName"
