# Rebuilds the gate faces of the value parts (item 103). GT numbers are stable artwork IDs; 67 is retired.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$field = Join-Path $PSScriptRoot '../../circuit/Assets/circuit/field'
# id, category, its colour (taken from that category's existing faces), number, the word or two words.
$faces = @(
    @('gate_list',      'SELECTION',  'gate_select',      68, @('LIST')),
    @('gate_random',    'ARITHMETIC', 'gate_add',         69, @('RANDOM')),
    @('gate_remap',     'ARITHMETIC', 'gate_add',         70, @('REMAP')),
    @('gate_smooth',    'TIMING',     'gate_delay',       71, @('SMOOTH')),
    @('gate_look_at',   'VECTORS',    'gate_distance',    72, @('LOOK AT')),
    @('gate_sequencer', 'TIMING',     'gate_delay',       73, @('SEQUENCER')),
    @('gate_on_change', 'TIMING',     'gate_delay',       74, @('ON', 'CHANGE'))
)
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

foreach ($entry in $faces) {
    $name, $category, $sample, $number, $words = $entry
    $vector = @(Get-ChildItem $field -Filter "$sample.png") + @(Get-ChildItem $field -Filter 'gate_vector_distance.png')
    $source = [Drawing.Bitmap]::new($vector[0].FullName)
    $accent = [Drawing.SolidBrush]::new($source.GetPixel(20, 20))
    $source.Dispose()
    $face = [Drawing.Bitmap]::new(1536, 1024)
    $canvas = [Drawing.Graphics]::FromImage($face)
    $canvas.SmoothingMode = 'AntiAlias'
    try {
        $canvas.Clear($dark.Color)
        $canvas.FillRectangle($accent, 0, 0, 1536, 217)
        Draw-GateText $category Arial Bold $dark 350 108 560 82
        Draw-GateText "GT / $number" Consolas Bold $dark 1268 108 340 70
        if ($words.Count -eq 2) {
            Draw-GateText $words[0] Bahnschrift Bold $cream 768 365 1340 196
            Draw-GateText $words[1] Bahnschrift Bold $cream 768 609 1340 196
        }
        else { Draw-GateText $words[0] Bahnschrift Bold $cream 768 487 1340 300 }
        $canvas.FillRectangle($accent, 86, 794, 1364, 9)
        foreach ($x in 86, 1386) {
            $canvas.FillPolygon($accent, [Drawing.Point[]]@(
                [Drawing.Point]::new($x, 860), [Drawing.Point]::new(($x + 63), 897), [Drawing.Point]::new($x, 934)
            ))
        }
        Draw-GateText 'IN' Bahnschrift Regular $gray 252 897 78 56
        Draw-GateText 'BUILDKIT   /   CIRCUIT' Bahnschrift Regular $gray 768 897 650 62
        Draw-GateText 'OUT' Bahnschrift Regular $gray 1258 897 140 56
        $face.Save((Join-Path $field "$name.png"), [Drawing.Imaging.ImageFormat]::Png)
    } finally {
        $canvas.Dispose()
        $face.Dispose()
        $accent.Dispose()
    }
    $material = (Get-Content -Raw (Join-Path $field 'gate_add.vmat')).Replace('gate_add.png', "$name.png")
    [IO.File]::WriteAllText((Join-Path $field "$name.vmat"), $material)
}
foreach ($brush in $dark, $cream, $gray) { $brush.Dispose() }
