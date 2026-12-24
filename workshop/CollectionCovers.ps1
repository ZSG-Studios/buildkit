# Redraws the two collection covers, workshop/cover-Release.jpg and cover-DEV.jpg: a 3x3 grid of addon covers.
# Every addon with a cover in Docs/Icons is redrawn from that file. The other tiles stay as the grid has them.
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot
Add-Type -AssemblyName System.Drawing
# Grid order. $null: no cover file in the repository.
$tiles = 'Extender', 'Circuit', 'Access', 'Blueprint', 'Stack', 'Align', 'Surface', 'Sign', 'Safeguard'
$jpg = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
$options = New-Object Drawing.Imaging.EncoderParameters 1
$options.Param[0] = New-Object Drawing.Imaging.EncoderParameter ([Drawing.Imaging.Encoder]::Quality), ([long]92)
foreach ($channel in 'Release', 'DEV') {
	$path = Join-Path $PSScriptRoot "cover-$channel.jpg"
	$old = [Drawing.Image]::FromStream((New-Object IO.MemoryStream (, [IO.File]::ReadAllBytes($path))))
	$grid = New-Object Drawing.Bitmap $old
	$old.Dispose()
	$g = [Drawing.Graphics]::FromImage($grid)
	$g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'
	for ($i = 0; $i -lt 9; $i++) {
		if (-not $tiles[$i]) { continue }
		$name = if ($tiles[$i] -eq 'Extender') { if ($channel -eq 'DEV') { 'Extender/DEV/thumb-square.png' } else { 'Extender/thumb-square.png' } }
			else { "$($tiles[$i])/$channel.png" }
		$file = Join-Path $repo "Docs/Icons/$name"
		if (-not (Test-Path $file)) { continue }
		$tile = [Drawing.Image]::FromFile($file)
		$to = New-Object Drawing.Rectangle (8 + 338 * ($i % 3)), (8 + 338 * [Math]::Floor($i / 3)), 332, 332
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
