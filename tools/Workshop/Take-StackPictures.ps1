# Stack's gallery pictures 03 to 06: a ring of crates and a spiral stair with the tool menu, a twisted tower and a row
# that kept its colour. Real copies made by the tool in Play, 1920x1080, in the testing scene (blue and yellow floor).
# Needs the Buildkit Play editor open and stopped. -Only takes a redo of some.
# The JPGs go to workshop/pictures/stack/next, not to gallery: the page tool uploads all of gallery, so a picture moves
# there only after someone has looked at it.
param( [string[]] $Only )
$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Pictures.ps1' )

$shapes = [ordered]@{ circle = '03-circle'; spiral = '04-spiral-stair'; tower = '05-twisted-tower'; colour = '06-coloured-row' }
Invoke-PictureSession 'stack-pictures' {
	foreach ( $shape in $shapes.Keys ) {
		if ( $Only -and $shape -notin $Only ) { continue }
		Step-Picture $shape {
			Use-PictureTool 'stack'
			Invoke-PictureScene 'stack_show' @{ STAGE = 'place'; SHAPE = $shape } | Out-Null
			Start-Sleep -Seconds 3
			if ( $shape -in 'circle', 'spiral' ) {
				Show-PictureMenu
				Wait-PictureNotices
				Save-Picture "stack_$shape"
			}
			else {
				Invoke-PictureScene 'stack_show' @{ STAGE = 'frame'; SHAPE = $shape } | Out-Null
				Wait-PictureNotices
				Save-Picture "stack_$shape" -Free
			}
		}
	}
}

Add-Type -AssemblyName System.Drawing
$next = Join-Path $script:BuildkitRoot 'workshop/pictures/stack/next'
New-Item -ItemType Directory -Force $next | Out-Null
foreach ( $shape in $shapes.Keys ) {
	if ( $script:Taken -notcontains "stack_$shape" ) { continue }
	$image = [Drawing.Image]::FromFile( ( Join-Path $script:PictureFolder "stack_$shape.png" ) )
	$target = Join-Path $next "$( $shapes[$shape] ).jpg"
	$codec = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
	$settings = [Drawing.Imaging.EncoderParameters]::new( 1 )
	$settings.Param[0] = [Drawing.Imaging.EncoderParameter]::new( [Drawing.Imaging.Encoder]::Quality, [long] 90 )
	$image.Save( $target, $codec, $settings )
	$image.Dispose()
	"$target $( ( Get-Item $target ).Length ) bytes"
}
