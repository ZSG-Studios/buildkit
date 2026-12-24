# Makes the Access overview picture for the Workshop: the four hand items on one card, 1920x1080 jpg under 1 MiB.
#   powershell -File tools\Access\Overview.ps1            renders and lays out
#   -Layout lays out the tiles already rendered.
param([switch] $Layout)
$ErrorActionPreference = 'Stop'
$repo = Split-Path (Split-Path $PSScriptRoot)
$tiles = Join-Path $repo 'Exports\AccessOverview'
$out = Join-Path $repo 'workshop\pictures\access\gallery'
$blender = 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe'
if (-not $Layout) {
	New-Item -ItemType Directory -Force $tiles | Out-Null
	& $blender -b --factory-startup -P (Join-Path $PSScriptRoot 'Overview.py') -- ($repo -replace '\\', '/') ($tiles -replace '\\', '/') |
		Select-String '^SIZE|Error|line \d+'
}
Add-Type -AssemblyName System.Drawing
function Color([string] $hex) { [Drawing.ColorTranslator]::FromHtml($hex) }
function Brush([string] $hex) { New-Object Drawing.SolidBrush (Color $hex) }
function Font([string] $family, [single] $size, [string] $style = 'Regular') {
	New-Object Drawing.Font($family, $size, [Drawing.FontStyle]$style, [Drawing.GraphicsUnit]::Pixel)
}
function Card([single] $x, [single] $y, [single] $w, [single] $h, [single] $r) {
	$p = New-Object Drawing.Drawing2D.GraphicsPath
	$p.AddArc($x, $y, $r, $r, 180, 90); $p.AddArc($x + $w - $r, $y, $r, $r, 270, 90)
	$p.AddArc($x + $w - $r, $y + $h - $r, $r, $r, 0, 90); $p.AddArc($x, $y + $h - $r, $r, $r, 90, 90)
	$p.CloseFigure(); $p
}
$centre = New-Object Drawing.StringFormat
$centre.Alignment = 'Center'; $centre.LineAlignment = 'Center'
$image = New-Object Drawing.Bitmap 1920, 1080
$g = [Drawing.Graphics]::FromImage($image)
$g.SmoothingMode = 'AntiAlias'; $g.InterpolationMode = 'HighQualityBicubic'; $g.TextRenderingHint = 'AntiAliasGridFit'
$all = New-Object Drawing.Rectangle 0, 0, 1920, 1080
$g.FillRectangle((New-Object Drawing.Drawing2D.LinearGradientBrush($all, (Color '#2f6fb0'), (Color '#1b3d68'), 90.0)), $all)
$g.FillRectangle((Brush '#0f1f38'), 0, 0, 1920, 128)
$g.FillRectangle((Brush '#6cc4ff'), 0, 128, 1920, 6)
$g.DrawString('BUILDKIT  ACCESS', (Font 'Segoe UI' 26 'Bold'), (Brush '#6cc4ff'), 40, 14)
$g.DrawString('EQUIPMENT', (Font 'Segoe UI Black' 58 'Italic'), (Brush '#ffffff'), 34, 42)

$items = @(@('keys', 'Keys', 'Mechanical'), @('hackpad', 'Hackpad', 'Electronic'), @('lockpick', 'Lockpick', 'Mechanical'),
	@('tablet', 'Camera Tablet', 'Electronic'))
$gap = 16
$w = (1920 - $gap * 3) / 2
$h = (1080 - 134 - $gap * 3) / 2
for ($i = 0; $i -lt 4; $i++) {
	$cx = $gap + ($i % 2) * ($w + $gap)
	$cy = 134 + $gap + [Math]::Floor($i / 2) * ($h + $gap)
	$card = Card $cx $cy $w $h 20
	$g.FillPath((Brush '#dfe8f2'), $card)
	$g.SetClip($card)
	$g.FillRectangle((Brush '#0f1f38'), $cx, ($cy + $h - 66), $w, 66)
	$tile = [Drawing.Image]::FromFile((Join-Path $tiles "$($items[$i][0]).png"))
	$g.DrawImage($tile, [single]($cx + ($w - 830) / 2), [single]($cy + 6), [single]830, [single](830 * 420 / 900))
	$tile.Dispose()
	$g.ResetClip()
	$g.DrawString($items[$i][1], (Font 'Segoe UI' 34 'Bold'), (Brush '#ffffff'), (New-Object Drawing.RectangleF($cx, ($cy + $h - 66), $w, 66)), $centre)
	$g.DrawString($items[$i][2].ToUpper(), (Font 'Segoe UI' 22 'Bold'), (Brush '#1b3d68'), ($cx + 18), ($cy + 14))
}
New-Item -ItemType Directory -Force $out | Out-Null
$file = Join-Path $out '00-equipment.jpg'
$jpg = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
foreach ($quality in 92, 85, 78) {
	$options = New-Object Drawing.Imaging.EncoderParameters 1
	$options.Param[0] = New-Object Drawing.Imaging.EncoderParameter ([Drawing.Imaging.Encoder]::Quality), ([long]$quality)
	$image.Save($file, $jpg, $options)
	if ((Get-Item $file).Length -lt 1MB) { break }
}
$g.Dispose(); $image.Dispose()
"$file  $([int]((Get-Item $file).Length / 1KB)) KB"
