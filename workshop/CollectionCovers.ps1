# Redraws the two collection covers, workshop/cover-Release.jpg and cover-DEV.jpg: the eight addon covers from
# Docs/Icons in rows of three, three and two, the last row centred.
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot
Add-Type -AssemblyName System.Drawing
# Grid order.
$tiles = 'Circuit', 'Access', 'Blueprint', 'Stack', 'Align', 'Surface', 'Sign', 'Safeguard'
$jpg = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
$options = New-Object Drawing.Imaging.EncoderParameters 1
$options.Param[0] = New-Object Drawing.Imaging.EncoderParameter ([Drawing.Imaging.Encoder]::Quality), ([long]92)
foreach ($channel in 'Release', 'DEV') {
	$path = Join-Path $PSScriptRoot "cover-$channel.jpg"
	$old = [Drawing.Image]::FromStream((New-Object IO.MemoryStream (, [IO.File]::ReadAllBytes($path))))
	$grid = New-Object Drawing.Bitmap $old
	$old.Dispose()
	$g = [Drawing.Graphics]::FromImage($grid)
	# The margin colour, taken from the corner, clears the whole grid first.
	$g.Clear($grid.GetPixel(0, 0))
	$g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'
	for ($i = 0; $i -lt $tiles.Count; $i++) {
		$name = "$($tiles[$i])/$channel.png"
		$file = Join-Path $repo "Docs/Icons/$name"
		$tile = [Drawing.Image]::FromFile($file)
		$x = 8 + 338 * ($i % 3) + $(if ($i -ge 6) { 169 } else { 0 })
		$to = New-Object Drawing.Rectangle $x, (8 + 338 * [Math]::Floor($i / 3)), 332, 332
		$edges = New-Object Drawing.Imaging.ImageAttributes
		$edges.SetWrapMode('TileFlipXY')
		$g.DrawImage($tile, $to, 0, 0, $tile.Width, $tile.Height, 'Pixel', $edges)
		$edges.Dispose(); $tile.Dispose()
		"$channel $($tiles[$i]) from Docs/Icons/$name"
	}
	$g.Dispose()
	$grid.Save($path, $jpg, $options)
	$grid.Dispose()
	"$path  $([int]((Get-Item $path).Length / 1KB)) KB"
}
