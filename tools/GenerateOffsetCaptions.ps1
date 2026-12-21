#requires -Version 7.0
# Regenerate only the English cases inside each offset panel's Caption method.
# Supply -PanelRoot for a staged overlay whose .lang files still live in BuildkitRoot.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateNotNullOrEmpty()][string] $BuildkitRoot,
    [ValidateNotNullOrEmpty()][string] $PanelRoot = $BuildkitRoot,
    [switch] $Check
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$source = (Resolve-Path -LiteralPath $BuildkitRoot).ProviderPath
$target = (Resolve-Path -LiteralPath $PanelRoot).ProviderPath
$utf8 = [Text.UTF8Encoding]::new($false, $true)
$common = @('setting.grid_lock', 'axis.reset', 'axis.smaller', 'axis.larger',
            'axis.x', 'axis.y', 'axis.z', 'axis.pitch', 'axis.yaw', 'axis.roll')
$edits = [Collections.Generic.List[object]]::new()
$total = 0
foreach ($name in 'Stack', 'Align') {
    $id = $name.ToLowerInvariant()
    $base = "$id/Assets/$id"
    $locale = Join-Path $source "$base/$id.lang"
    $path = Join-Path $target "$base/Client/${name}OffsetPanel.csx"
    $lang = [IO.File]::ReadAllText($locale, $utf8) | ConvertFrom-Json -AsHashtable
    if ($lang['@prefix'] -cne $id) { throw "Incorrect prefix in $locale" }
    $keys = if ($id -ceq 'stack') { $common + @('setting.offset', 'setting.rotation') }
            else { $common + @('setting.offset_position', 'setting.offset_angles') }

    # Match the method and its default branch exactly. Never replace surrounding code.
    $text = [IO.File]::ReadAllText($path, $utf8)
    $block = [regex]::Matches($text, '(?m)^\tinternal static string Caption\( string key, string resolved \)\r?\n\t\{\r?\n\t\tif \( resolved != key && resolved != key\.Substring\( 1 \) \) return resolved;\r?\n\t\tswitch \( key \)\r?\n\t\t\{(?<newline>\r?\n)(?<cases>(?:\t\t\tcase [^\r\n]*\r?\n)*)\t\t\tdefault: return resolved;\r?$')
    if ($block.Count -ne 1) { throw "Expected one generated Caption switch in $path" }
    $cases = $block[0].Groups['cases']
    $newline = $block[0].Groups['newline'].Value
    $rows = foreach ($key in $keys) {
        if (!$lang.Contains($key)) { throw "Missing $id.$key" }
        $value = $lang[$key]['en']
        if ($value -isnot [string] -or [string]::IsNullOrWhiteSpace($value)) { throw "Invalid English for $id.$key" }
        $literal = ConvertTo-Json -InputObject $value -Compress
        "`t`t`t" + ('case "#{0}.{1}": return {2};' -f $id, $key, $literal)
    }
    $total += $rows.Count
    $expected = ($rows -join $newline) + $newline
    if (![string]::Equals($expected, $cases.Value, [StringComparison]::Ordinal)) {
        $bytes = [IO.File]::ReadAllBytes($path)
        $bom = $bytes.Length -ge 3 -and $bytes[0] -eq 239 -and $bytes[1] -eq 187 -and $bytes[2] -eq 191
        $edits.Add([pscustomobject]@{
            Path = $path
            Text = $text.Remove($cases.Index, $cases.Length).Insert($cases.Index, $expected)
            Encoding = [Text.UTF8Encoding]::new($bom, $true)
        })
    }
}
if ($total -ne 24) { throw "Expected 24 captions, got $total" }
if ($Check -and $edits.Count) { throw "Offset caption drift in $($edits.Path -join ', ')" }
foreach ($edit in $edits) { [IO.File]::WriteAllText($edit.Path, $edit.Text, $edit.Encoding) }
Write-Output "Verified $total offset captions. Changed $($edits.Count) files."
