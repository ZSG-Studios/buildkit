<#
.SYNOPSIS
Pictures of the Blueprint sheet at every screen size: empty folder, a full folder with long names, and Delete
asking to be confirmed.

.DESCRIPTION
In the Buildkit test editor: copies a small build, adds two folders of its own to the Blueprint library (and takes
them out again), then sizes the game view with the editor's own view size from 720p to 4K and 4:3 to 32:9, and at
each size once more with the menu's ScreenPanel scaled, which is the only interface scale a sheet has. The view mode
is put back by the picture session. Look at every picture in -Out: the script only proves size and that the menu
is on screen.

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File integration/Tests/BuildkitBlueprintScreens.ps1
#>
param( [string] $Out = 'Exports/Release/blueprint-screens' )

$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot '../../tools/Workshop/Pictures.ps1' )
$script:PictureFolder = [IO.Path]::GetFullPath( [IO.Path]::Combine( $script:BuildkitRoot, $Out ) )
$sheet = Join-Path $PSScriptRoot 'BuildkitBlueprintScreens.cs.txt'
function Invoke-Sheet( [string] $Command, [hashtable] $With = @{} ) {
	$all = @{ COMMAND = $Command; NAME = ''; W = '0'; H = '0'; SCALE = '1'; OUT = '' }
	foreach ( $key in $With.Keys ) { $all[$key] = "$( $With[$key] )" }
	$answer = Invoke-HarnessScript $sheet $all
	if ( $answer.problem ) { throw $answer.problem }
}

$sizes = @(
	@( 1280, 720 ), @( 1920, 1080 ), @( 2560, 1440 ), @( 3840, 2160 ),
	@( 1024, 768 ), @( 1600, 1200 ), @( 1920, 1200 ), @( 2560, 1080 ), @( 3440, 1440 ), @( 3840, 1080 )
)
$scales = @( 0.75, 1, 1.5 )

Invoke-PictureSession 'blueprint-screens' {
	Step-Picture 'the Blueprint sheet' {
		Use-PictureTool 'blueprint'
		Invoke-PictureScene 'post' | Out-Null
		Start-Sleep -Seconds 1
		Start-PicturePress 'attack2' -Tap
		$held = $false
		for ( $i = 0; $i -lt 20 -and -not $held; $i++ ) {
			Start-Sleep -Milliseconds 500
			$held = ( Invoke-PictureScene 'post_held' ) -eq 'held'
		}
		if ( -not $held ) { throw 'The build was not copied.' }
		Stop-PicturePress
		Wait-PictureNotices
		try {
			Invoke-Sheet 'setup'
			foreach ( $size in $sizes ) {
				$w, $h = $size
				foreach ( $scale in $scales ) {
					$tag = "${w}x$h-$( [int]( $scale * 100 ) )"
					foreach ( $case in @( @( 'empty', 'bk empty' ), @( 'full', 'bk long names' ), @( 'delete', 'bk long names' ) ) ) {
						$name, $folder = $case
						Invoke-Sheet 'size' @{ W = $w; H = $h }
						Show-PictureMenu 'tools' $folder
						Invoke-Sheet 'scale' @{ SCALE = $scale }
						if ( $name -eq 'delete' ) { Invoke-Sheet 'arm' }
						Start-Sleep -Milliseconds 800
						$file = Join-Path $script:PictureFolder "$name-$tag.png"
						if ( Test-Path -LiteralPath $file ) { Remove-Item -LiteralPath $file }
						try { Invoke-Sheet 'shot' @{ W = $w; H = $h; OUT = $file }; Write-Host "  saved $name-$tag" }
						catch { $script:Failed.Add( "$name-$tag`: $_" ) }
						Hide-PictureMenu
					}
				}
			}
		}
		finally { Invoke-Sheet 'remove' }
	}
}
if ( $script:Failed.Count ) { $script:Failed | ForEach-Object { Write-Host "FAIL $_" }; exit 1 }
Write-Host "PASS pictures taken. Look at each one in $script:PictureFolder."
