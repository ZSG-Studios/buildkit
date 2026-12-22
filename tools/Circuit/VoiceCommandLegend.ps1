# Rebuild only the Voice Command gate face. GT numbers are stable artwork IDs.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$destination = Join-Path $PSScriptRoot '../../circuit/Assets/circuit/field/gate_voice_command.png'
$face = [Drawing.Bitmap]::new(1536,1024)
$canvas = [Drawing.Graphics]::FromImage($face)
$canvas.SmoothingMode = 'AntiAlias'
$green = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#61b04e'))
$dark = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#172324'))
$cream = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#f6f1d9'))
$gray = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#bdc8bc'))

function Draw-GateText($text, $font, $style, $brush, $x, $y, $width, $height) {
    $path = [Drawing.Drawing2D.GraphicsPath]::new([Drawing.Drawing2D.FillMode]::Winding)
    $transform = [Drawing.Drawing2D.Matrix]::new()
    $family = [Drawing.FontFamily]::new($font)
    try {
        $path.AddString($text, $family, [int][Drawing.FontStyle]$style, 256, [Drawing.PointF]::Empty, [Drawing.StringFormat]::GenericTypographic)
        $box = $path.GetBounds()
        $scale = [Math]::Min($height / $box.Height, $width / $box.Width)
        $transform.Translate($x, $y)
        $transform.Scale($scale, $scale)
        $transform.Translate(-($box.Left + $box.Width / 2), -($box.Top + $box.Height / 2))
        $path.Transform($transform)
        $canvas.FillPath($brush, $path)
    } finally {
        $path.Dispose()
        $family.Dispose()
        $transform.Dispose()
    }
}

try {
    $canvas.Clear($dark.Color)
    $canvas.FillRectangle($green, 0, 0, 1536, 217)
    Draw-GateText 'LOGIC' Arial Bold $dark 350 108 560 82
    Draw-GateText 'GT / 67' Consolas Bold $dark 1268 108 340 70
    Draw-GateText 'VOICE' Bahnschrift Bold $cream 768 365 1340 196
    Draw-GateText 'COMMAND' Bahnschrift Bold $cream 768 609 1340 196
    $canvas.FillRectangle($green, 86, 794, 1364, 9)
    foreach ($x in 86,1386) {
        $canvas.FillPolygon($green, [Drawing.Point[]]@(
            [Drawing.Point]::new($x,860), [Drawing.Point]::new(($x + 63),897), [Drawing.Point]::new($x,934)
        ))
    }
    Draw-GateText 'IN' Bahnschrift Regular $gray 252 897 78 56
    Draw-GateText 'BUILDKIT   /   CIRCUIT' Bahnschrift Regular $gray 768 897 650 62
    Draw-GateText 'OUT' Bahnschrift Regular $gray 1258 897 140 56
    $face.Save($destination, [Drawing.Imaging.ImageFormat]::Png)
} finally {
    $canvas.Dispose()
    $face.Dispose()
    foreach ($brush in $green,$dark,$cream,$gray) { $brush.Dispose() }
}
