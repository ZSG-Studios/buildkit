# Align's gallery pictures 04 to 06 (05 is the lines picture after the click), at 1920x1080. Needs the Buildkit Play editor open and stopped.
param( [string[]] $Only )
$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Pictures.ps1' )
Add-Type -AssemblyName System.Drawing
$gallery = Join-Path $script:BuildkitRoot 'workshop/pictures/align/gallery'

Invoke-PictureSession 'align-gallery' {
	foreach ( $set in @( @( 'lines', '05-lines-after' ), @( 'turn', '06-turn' ) ) ) {
		$shot, $file = $set
		if ( $Only -and $shot -notin $Only ) { continue }
		Step-Picture $shot {
			Use-PictureTool 'align'
			Invoke-PictureScene 'align_gallery' @{ SHOT = $shot } | Out-Null
			Start-Sleep -Seconds 1
			Show-PictureMenu
			Wait-PictureNotices
			if ( $shot -eq 'lines' ) {
				Save-Picture '04-lines-before'
				$text = Invoke-PictureScene 'align_gallery_go'
				Start-Sleep -Seconds 1
			}
			Save-Picture $file
			foreach ( $png in Get-ChildItem $script:PictureFolder -Filter '*.png' | Where-Object { $_.BaseName -in $script:Taken } ) {
				$image = [Drawing.Image]::FromFile( $png.FullName )
				try { $image.Save( ( Join-Path $gallery "$( $png.BaseName ).jpg" ), [Drawing.Imaging.ImageFormat]::Jpeg ) }
				finally { $image.Dispose() }
			}
		}
	}
}
