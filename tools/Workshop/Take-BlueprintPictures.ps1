<#
.SYNOPSIS
Takes the Blueprint Workshop pictures after 01-library: choosing a build, its preview, the preview turned, the copy
placed beside the original and a row made from the same copy.

.DESCRIPTION
Needs the Buildkit Play editor open and stopped. Pictures go to Exports/Workshop/new/blueprint_*.png.
#>
$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Pictures.ps1' )

function Set-Aim( $Y, $FromX = -40, $FromY = $Y ) {
	Invoke-PictureScene 'post_at' @{ Y = $Y; FROMX = $FromX; FROMY = $FromY } | Out-Null
	Start-Sleep -Seconds 2
}

# One tap pastes; the key is let go before the next one.
function Add-Copy {
	Start-PicturePress 'attack1' -Tap
	Start-Sleep -Seconds 5
	Stop-PicturePress
}

Invoke-PictureSession 'blueprint-pictures' {
	Step-Picture 'blueprint' {
		Use-PictureTool 'blueprint'
		Invoke-PictureScene 'post' | Out-Null
		Start-Sleep -Seconds 2
		Wait-PictureNotices
		Save-Picture 'blueprint_area'

		Start-PicturePress 'attack2' -Tap
		$held = $false
		for ( $i = 0; $i -lt 20 -and -not $held; $i++ ) {
			Start-Sleep -Milliseconds 500
			$held = ( Invoke-PictureScene 'post_held' ) -eq 'held'
		}
		if ( -not $held ) { throw 'The build was not copied.' }
		Stop-PicturePress

		Invoke-PictureScene 'post_aim' | Out-Null
		Start-Sleep -Seconds 2
		Wait-PictureNotices
		Save-Picture 'blueprint_paste'

		# The preview faces the way the player does, so standing to the side turns it.
		Set-Aim -90 40 -230
		Save-Picture 'blueprint_turned'

		# The last two shots use the player's own view: a camera of our own comes out washed out.
		Set-Aim -75
		Add-Copy
		Invoke-PictureScene 'post_view' @{ FROM = '-110, 0, 0'; AT = '190, 0, 30' } | Out-Null
		Start-Sleep -Seconds 2
		Wait-PictureNotices
		Save-Picture 'blueprint_pasted'

		Invoke-PictureScene 'post_again' | Out-Null
		Start-PicturePress 'attack2' -Tap
		Start-Sleep -Seconds 3
		Stop-PicturePress
		if ( ( Invoke-PictureScene 'post_held' ) -ne 'held' ) { throw 'The build was not copied again.' }
		Set-Aim -225
		Add-Copy
		Set-Aim -375
		Add-Copy
		Invoke-PictureScene 'post_view' @{ FROM = '-190, 130, 0'; AT = '190, -170, 20' } | Out-Null
		Start-Sleep -Seconds 2
		Wait-PictureNotices
		Save-Picture 'blueprint_row'
	}
}
