<#
.SYNOPSIS
Takes Safeguard's guards page picture at 1920x1080 and puts it in workshop/pictures/safeguard/gallery.

.DESCRIPTION
Needs the Buildkit Play editor open and stopped. Look at the picture before committing it.
The sharing picture, which needs a second player, is Take-SharingPicture.ps1.
#>
$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Pictures.ps1' )

function Press-PageButton( [string] $Caption ) {
	$answer = Invoke-PictureScript 'menu.cs' @{ COMMAND = 'page-button'; PAGE = ''; FOLDER = $Caption }
	if ( $answer.problem ) { throw $answer.problem }
	Start-Sleep -Seconds 1
}

Invoke-PictureSession 'safeguard-pictures' {
	Step-Picture 'guards' {
		Show-PictureMenu 'safeguard'
		Start-Sleep -Seconds 1
		Press-PageButton 'Server'
		Press-PageButton 'Guards'
		Wait-PictureNotices
		Save-Picture 'safeguard_05-guards'
	}
}

if ( $script:Taken.Contains( 'safeguard_05-guards' ) ) {
	Add-Type -AssemblyName System.Drawing
	$codec = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
	$options = New-Object Drawing.Imaging.EncoderParameters 1
	$options.Param[0] = New-Object Drawing.Imaging.EncoderParameter ( [Drawing.Imaging.Encoder]::Quality ), ( [long]92 )
	$image = [Drawing.Image]::FromFile( ( Join-Path $script:PictureFolder 'safeguard_05-guards.png' ) )
	$image.Save( ( Join-Path $script:BuildkitRoot 'workshop/pictures/safeguard/gallery/06-guards.jpg' ), $codec, $options )
	$image.Dispose()
}
