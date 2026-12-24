# The only changes to copied Sandbox files: Patches/NNNN-name.patch, applied in name order. Update-Sandbox.ps1 runs
# this; README.md says how to add a patch.
#
# Each patch has "Sandbox-SHA256: <hash> <path>" for every file it changes: the SHA-256, with LF line ends, of Sandbox's
# own file it was written for. Nothing in extender/ is touched unless every hash matches and every patch applies.
# Patched files are rebuilt from Sandbox's each time, so running this twice changes nothing.
#
# -Check only checks. -Output writes the patched files somewhere else than extender/. -Source is the Sandbox folder to
# patch, the locked one (New-SandboxSnapshot.ps1) unless -Engine or -Source names another; it is only read.
param(
	[string] $Engine,
	[string] $Output = $PSScriptRoot,
	[string] $Source,
	[switch] $Check
)

$ErrorActionPreference = 'Stop'
# The locked Sandbox unless -Engine names another, such as a local engine's own.
if ( -not $Engine -and -not $Source ) { $Engine = & ( Join-Path $PSScriptRoot 'New-SandboxSnapshot.ps1' ) -NoFetch | Select-Object -Last 1 }
$utf8 = [Text.UTF8Encoding]::new( $false )
$sandbox = if ( $Source ) { $Source } elseif ( $Engine ) { Join-Path $Engine 'addons/sandbox' } else { throw 'No Sandbox found: run New-SandboxSnapshot.ps1, or pass -Engine or -Source.' }

function Read-Lf( [string] $Path ) { [IO.File]::ReadAllText( $Path ).Replace( "`r`n", "`n" ) }
function Get-TextHash( [string] $Text ) {
	$sha = [Security.Cryptography.SHA256]::Create()
	-join ( $sha.ComputeHash( $utf8.GetBytes( $Text ) ) | ForEach-Object { $_.ToString( 'x2' ) } )
}

$patches = @( Get-ChildItem -LiteralPath ( Join-Path $PSScriptRoot 'Patches' ) -Filter '*.patch' | Sort-Object Name )
$stage = Join-Path ([IO.Path]::GetTempPath()) "extender-patch-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Force $stage | Out-Null
try {
	$files = [ordered]@{}
	foreach ( $patch in $patches ) {
		$text = Read-Lf $patch.FullName
		$hashes = @{}
		foreach ( $m in [regex]::Matches( $text, '(?m)^Sandbox-SHA256: ([0-9a-f]{64}) (.+)$' ) ) {
			$hashes[$m.Groups[2].Value.Trim()] = $m.Groups[1].Value
		}
		$changed = @( [regex]::Matches( $text, '(?m)^\+\+\+ b/(.+)$' ) | ForEach-Object { $_.Groups[1].Value.Trim() } )
		if ( $changed.Count -eq 0 ) { throw "$($patch.Name) changes no file." }

		foreach ( $file in $changed ) {
			if ( -not $hashes.ContainsKey( $file ) ) { throw "$($patch.Name) has no Sandbox-SHA256 line for $file." }
			$from = Join-Path $sandbox $file
			if ( -not ( Test-Path -LiteralPath $from ) -or ( Get-TextHash ( Read-Lf $from ) ) -ne $hashes[$file] ) {
				throw "Sandbox's $file has changed since $($patch.Name) was written. Nothing was updated. Compare the new file with extender/Patches/$($patch.Name), redo the patch and set the new hash."
			}
			if ( -not $files.Contains( $file ) ) {
				$copy = Join-Path $stage $file
				New-Item -ItemType Directory -Force (Split-Path -Parent $copy) | Out-Null
				[IO.File]::WriteAllText( $copy, ( Read-Lf $from ), $utf8 )
				$files[$file] = $copy
			}
		}

		[IO.File]::WriteAllText( (Join-Path $stage 'current.patch'), $text, $utf8 )
		Push-Location -LiteralPath $stage
		try {
			$said = cmd /c 'git -c core.autocrlf=false apply --whitespace=nowarn current.patch 2>&1'
			if ( $LASTEXITCODE -ne 0 ) { throw "$($patch.Name) does not apply on top of the patches before it. Nothing was updated.`n$($said -join "`n")" }
		}
		finally { Pop-Location }
	}

	if ( $Check ) { return }

	foreach ( $file in $files.Keys ) {
		$target = Join-Path $Output $file
		$wanted = Read-Lf $files[$file]
		if ( ( Test-Path -LiteralPath $target ) -and ( Read-Lf $target ) -ceq $wanted ) { continue }
		New-Item -ItemType Directory -Force (Split-Path -Parent $target) | Out-Null
		[IO.File]::WriteAllText( $target, $wanted, $utf8 )
		Write-Host "patched $file"
	}
}
finally {
	Remove-Item -LiteralPath $stage -Recurse -Force
}
