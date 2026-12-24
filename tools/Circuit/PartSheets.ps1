# Makes Circuit's part pictures for the Workshop: every part in its four styles, grouped, 1920x1080 jpg under 1 MiB.
#   powershell -File tools\Circuit\PartSheets.ps1                        shoot every part, lay out every sheet
#   powershell -File tools\Circuit\PartSheets.ps1 -Part input.button      shoot that part again, lay out
#   -Layout shoots nothing. -Sheet 1 lays out one sheet only.
param([int] $Sheet = 0, [string[]] $Part = @(), [switch] $Layout)
$ErrorActionPreference = 'Stop'
$repo = Split-Path (Split-Path $PSScriptRoot)
$tiles = Join-Path $repo 'Exports\PartSheets'
$out = Join-Path $repo 'workshop\pictures\circuit\gallery'
$blender = 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe'
if (-not $Layout) {
	& $blender -b --factory-startup -P (Join-Path $PSScriptRoot 'PartSheets.py') -- ($repo -replace '\\', '/') ($tiles -replace '\\', '/') ($Part -join ',') |
		Select-String '^DONE|Error|line \d+'
}
Add-Type -AssemblyName System.Drawing
$data = Get-Content -Raw (Join-Path $tiles 'sheets.json') | ConvertFrom-Json
if ($data.missing) { Write-Warning "No body to draw: $($data.missing -join ', ')" }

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
$styles = @(@('Industrial', '#9db093'), @('Residential', '#d09571'), @('Commercial', '#4a9fd6'), @('Underground', '#9a9b90'))
$jpg = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
New-Item -ItemType Directory -Force $out | Out-Null

for ($s = 1; $s -le $data.sheets.Count; $s++) {
	if ($Sheet -and $s -ne $Sheet) { continue }
	$page = $data.sheets[$s - 1]
	$parts = @($page.parts)
	$image = New-Object Drawing.Bitmap 1920, 1080
	$g = [Drawing.Graphics]::FromImage($image)
	$g.SmoothingMode = 'AntiAlias'; $g.InterpolationMode = 'HighQualityBicubic'; $g.TextRenderingHint = 'AntiAliasGridFit'
	$all = New-Object Drawing.Rectangle 0, 0, 1920, 1080
	$g.FillRectangle((New-Object Drawing.Drawing2D.LinearGradientBrush($all, (Color '#2f6fb0'), (Color '#1b3d68'), 90.0)), $all)

	$g.FillRectangle((Brush '#0f1f38'), 0, 0, 1920, 128)
	$g.FillRectangle((Brush '#6cc4ff'), 0, 128, 1920, 6)
	$g.DrawString('BUILDKIT  CIRCUIT', (Font 'Segoe UI' 26 'Bold'), (Brush '#6cc4ff'), 40, 14)
	$g.DrawString($page.title.ToUpper(), (Font 'Segoe UI Black' 58 'Italic'), (Brush '#ffffff'), 34, 42)
	# Every sheet has the same sixteen slots, so parts and names are one size throughout.
	$columns = 4; $rows = 4; $gap = 12; $top = 176; $caption = 50
	$w = (1920 - $gap * ($columns + 1)) / $columns
	$h = (1080 - $top - $gap * $rows) / $rows
	$quarter = ($w - 8) / 4
	$side = [Math]::Min($quarter, $h - $caption - 6)
	# The four styles once, as heads over the places they take in every slot below.
	$headFont = Font 'Segoe UI' 15 'Bold'
	for ($c = 0; $c -lt $columns; $c++) {
		for ($k = 0; $k -lt 4; $k++) {
			$hx = $gap + $c * ($w + $gap) + 4 + $k * $quarter
			$g.DrawString($styles[$k][0], $headFont, (Brush '#ffffff'), (New-Object Drawing.RectangleF(($hx - 8), 138, ($quarter + 16), 26)), $centre)
			$g.FillRectangle((Brush $styles[$k][1]), [single]($hx + 14), [single]166, [single]($quarter - 28), [single]5)
		}
	}
	$nameFont = Font 'Segoe UI' 34 'Bold'
	for ($i = 0; $i -lt $columns * $rows; $i++) {
		$cx = $gap + ($i % $columns) * ($w + $gap)
		$cy = $top + [Math]::Floor($i / $columns) * ($h + $gap)
		$card = Card $cx $cy $w $h 16
		if ($i -ge $parts.Count) {
			$g.FillPath((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(60, 223, 232, 242))), $card)
			$g.DrawString('BUILDKIT', $nameFont, (New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(90, 255, 255, 255))), (New-Object Drawing.RectangleF($cx, $cy, $w, $h)), $centre)
			continue
		}
		$g.FillPath((Brush '#dfe8f2'), $card)
		$g.SetClip($card)
		$g.FillRectangle((Brush '#0f1f38'), $cx, ($cy + $h - $caption), $w, $caption)
		for ($k = 0; $k -lt 4; $k++) {
			$tile = [Drawing.Image]::FromFile((Join-Path $tiles "$($parts[$i].id)_$k.png"))
			$tx = $cx + 4 + $k * $quarter + ($quarter - $side) / 2
			$g.DrawImage($tile, [single]$tx, [single]($cy + ($h - $caption - $side) / 2), [single]$side, [single]$side)
			$tile.Dispose()
		}
		$g.ResetClip()
		$g.DrawString($parts[$i].name, $nameFont, (Brush '#ffffff'), (New-Object Drawing.RectangleF($cx, ($cy + $h - $caption), $w, $caption)), $centre)
	}
	$slug = ($page.title.ToLower() -replace '[^a-z]+', '-').Trim('-')
	$file = Join-Path $out ('{0:00}-parts-{1}.jpg' -f ($s + 7), $slug)
	foreach ($quality in 92, 85, 78) {
		$options = New-Object Drawing.Imaging.EncoderParameters 1
		$options.Param[0] = New-Object Drawing.Imaging.EncoderParameter ([Drawing.Imaging.Encoder]::Quality), ([long]$quality)
		$image.Save($file, $jpg, $options)
		if ((Get-Item $file).Length -lt 1MB) { break }
	}
	$g.Dispose(); $image.Dispose()
	"$file  $($parts.Count) parts  $([int]((Get-Item $file).Length / 1KB)) KB"
}
