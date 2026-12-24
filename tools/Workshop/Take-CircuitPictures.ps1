<#
.SYNOPSIS
Takes Circuit's feature pictures 01 to 05 at 1920x1080 and puts them in workshop/pictures/circuit/gallery.

.DESCRIPTION
Needs the Buildkit Play editor open and stopped. Look at every picture before committing it.
06 is the Wire panel and 07 the guide, from Take-CircuitPanelPictures.ps1.

.PARAMETER Only
Take only these, for a redo: door, camera-feed, screens, vehicle, chip-program.
#>
param( [string[]] $Only )
$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Pictures.ps1' )

$sets = [ordered]@{
	'door' = {
		Invoke-PictureScene 'circuit_door' | Out-Null
		Start-Sleep -Seconds 1
		Invoke-PictureScene 'door_lock' | Out-Null
		Start-Sleep -Seconds 3
		Save-Picture 'circuit_01-door' -Free
	}
	'camera-feed' = {
		Invoke-PictureScene 'circuit_feed' | Out-Null
		Start-Sleep -Seconds 5
		Save-Picture 'circuit_02-camera-feed' -Free
	}
	'screens' = {
		Invoke-PictureScene 'circuit_screens' | Out-Null
		Start-Sleep -Seconds 6
		Save-Picture 'circuit_03-screens' -Free
	}
	'vehicle' = {
		Invoke-PictureScene 'circuit_car' | Out-Null
		Start-Sleep -Seconds 4
		Invoke-PictureScene 'circuit_car_camera' | Out-Null
		Start-Sleep -Seconds 1
		Save-Picture 'circuit_04-vehicle' -Free
	}
	'chip-program' = {
		Use-PictureTool 'circuit_chip'
		Invoke-PictureScene 'circuit_chip' | Out-Null
		Start-Sleep -Seconds 3
		Show-PictureMenu 'circuit'
		Invoke-PictureScene 'circuit_chip_scroll' | Out-Null
		Start-Sleep -Seconds 1
		Save-Picture 'circuit_05-chip-program'
	}
}
$unknown = @( $Only | Where-Object { $_ -and -not $sets.Contains( $_ ) } )
if ( $unknown.Count ) { throw "Unknown set: $( $unknown -join ', ' )" }

try {
	Invoke-PictureSession 'circuit-pictures' {
		foreach ( $name in $sets.PSBase.Keys ) {
			if ( -not $Only -or $name -in $Only ) { Step-Picture $name $sets[$name] }
		}
	}
}
finally {
	Add-Type -AssemblyName System.Drawing
	$gallery = Join-Path $script:BuildkitRoot 'workshop/pictures/circuit/gallery'
	$codec = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
	$options = New-Object Drawing.Imaging.EncoderParameters 1
	$options.Param[0] = New-Object Drawing.Imaging.EncoderParameter ( [Drawing.Imaging.Encoder]::Quality ), ( [long]92 )
	foreach ( $name in @( $script:Taken ) ) {
		$image = [Drawing.Image]::FromFile( ( Join-Path $script:PictureFolder "$name.png" ) )
		$image.Save( ( Join-Path $gallery ( $name.Substring( 8 ) + '.jpg' ) ), $codec, $options )
		$image.Dispose()
		Write-Host "  in the gallery: $( $name.Substring( 8 ) ).jpg"
	}
}
