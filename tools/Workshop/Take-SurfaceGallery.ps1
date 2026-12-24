<#
.SYNOPSIS
Surface's Workshop gallery, 02 to 06: one feature each, the same prop before (left) and after (right).

.DESCRIPTION
Needs the Buildkit Play editor open and stopped. Real game pictures at 1920x1080, without the HUD. The PNGs go to
Exports/Workshop/new and JPGs under 1 MiB to workshop/pictures/surface/gallery. 01-eyedropper.jpg is not touched.
Look at every picture before committing it.

.PARAMETER Only
Take only these, for a redo: material, tint, glow, metal, scale.
#>
param( [string[]] $Only )
$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Pictures.ps1' )

$brick = 'Material = "materials/sbox/wall/wall_brick_b_blend_dirt.vmat"'
# Glow did not show on the chair's own material; texture scale needs a material with a clear pattern.
$plain = 'Material = "materials/default.vmat"'
$shots = [ordered]@{
	material = @{ File = '02-material'; MODEL = 'models/citizen_props/crate01.vmdl'; YAW = 25; BEFORE = 'default( SurfaceSettings )'
		AFTER = "new SurfaceSettings { $brick }" }
	tint = @{ File = '03-tint'; MODEL = 'models/sbox/home/sofa/sofa.vmdl'; YAW = 200; BEFORE = 'default( SurfaceSettings )'
		AFTER = 'new SurfaceSettings { Tint = new Color( 0.2f, 0.55f, 1f ), Brightness = 1.3f }' }
	glow = @{ File = '04-glow'; MODEL = 'models/sbox/home/wooden_chair/wooden_chair.vmdl'; YAW = 205; BEFORE = "new SurfaceSettings { $plain }"
		AFTER = 'new SurfaceSettings { Material = "materials/default.vmat", Glow = 3f, GlowColor = new Color( 0.1f, 0.9f, 1f ) }' }
	metal = @{ File = '05-gloss-and-metal'; MODEL = 'models/sbox/home/wooden_table_01/wooden_table_01.vmdl'; YAW = 25; BEFORE = 'default( SurfaceSettings )'
		AFTER = 'new SurfaceSettings { UseMetalness = true, Metalness = 0.6f, Gloss = 4f }' }
	scale = @{ File = '06-texture-scale'; MODEL = 'models/citizen_props/crate01.vmdl'; YAW = 25; BEFORE = "new SurfaceSettings { $brick }"
		AFTER = "new SurfaceSettings { $brick, Scale = new Vector2( 3, 3 ) }" }
}
$unknown = @( $Only | Where-Object { $_ -and -not $shots.Contains( $_ ) } )
if ( $unknown.Count ) { throw "Unknown picture: $( $unknown -join ', ' )" }

$gallery = Join-Path ( Split-Path -Parent ( Split-Path -Parent $PSScriptRoot ) ) 'workshop/pictures/surface/gallery'
function Save-Gallery( [string] $Name, [string] $File ) {
	Add-Type -AssemblyName System.Drawing
	$image = [Drawing.Image]::FromFile( ( Join-Path $script:PictureFolder "$Name.png" ) )
	try {
		$codec = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
		$quality = [Drawing.Imaging.EncoderParameters]::new( 1 )
		$quality.Param[0] = [Drawing.Imaging.EncoderParameter]::new( [Drawing.Imaging.Encoder]::Quality, [long] 90 )
		$out = Join-Path $gallery "$File.jpg"
		$image.Save( $out, $codec, $quality )
		if ( ( Get-Item -LiteralPath $out ).Length -ge 1MB ) { throw "$File.jpg is 1 MiB or more." }
	}
	finally { $image.Dispose() }
}

Invoke-PictureSession 'surface-gallery' {
	foreach ( $key in $shots.Keys ) {
		if ( $Only -and $key -notin $Only ) { continue }
		$p = $shots[$key]
		Step-Picture $key {
			Use-PictureTool 'surface'
			Invoke-PictureScene 'surface_pair' @{ MODEL = $p.MODEL; YAW = $p.YAW; BEFORE = $p.BEFORE; AFTER = $p.AFTER } | Out-Null
			Start-Sleep -Seconds 3
			Save-Picture "surface_$key" -Free
			Save-Gallery "surface_$key" $p.File
		}
	}
}
