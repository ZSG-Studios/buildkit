# Validate the two existing Workshop previews against the actual runtime roots.
# Input layout is <Previews>/{Release,DEV}/<addon>/manifest.json, an array of { Name, Size }.
param([Parameter(Mandatory)][string]$Previews, [string]$Kestrel)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$channels = 'DEV','Release'
$addons = @('access','align','blueprint','circuit','safeguard','stack')
if ($Kestrel) { $addons += 'circuit_turret' }
function Test-Entries($rows, $expected) {
    $index = @{}
    foreach ($row in $rows) {
        $key = [string]$row.Name
        if (!$key -or $key -cne $key.ToLowerInvariant() -or $key -match '(^/|\\|:|(^|/)\.\.(/|$))' -or
            $index.ContainsKey($key) -or [long]$row.Size -le 0) { throw "Bad or duplicate entry '$key'" }
        $index[$key] = [long]$row.Size
    }
    $diff = Compare-Object $expected @($index.Keys)
    if ($diff) { throw "Runtime mismatch: $($diff.InputObject -join ', ')" }
    return $index
}

# Reject deliberate mutations, including an entity missing its compiled partner.
$ok = [pscustomobject]@{ Name='entity/circuit/fixture.prefab'; Size=50 }
$compiled = [pscustomobject]@{ Name=$ok.Name+'_c'; Size=25 }
$expected = @($ok.Name,$compiled.Name)
$null = Test-Entries @($ok,$compiled) $expected
$bad = @(
    @{ rows=@($ok) },
    @{ rows=@($ok,$compiled,$ok) },
    @{ rows=@($ok,$compiled,@{Name='tests/test.csx';Size=1}) },
    @{ rows=@($ok,@{Name=$compiled.Name;Size=0}) },
    @{ rows=@($ok,@{Name=$compiled.Name.ToUpperInvariant();Size=1}) },
    @{ rows=@($ok,@{Name='../escape';Size=1}) }
)
foreach ($case in $bad) {
    $denied = $false
    try { $null = Test-Entries $case.rows $expected } catch { $denied = $true }
    if (!$denied) { throw 'Malformed test manifest accepted' }
}
foreach ($a in $addons) {
    $folder = if ($a -eq 'circuit_turret') { $Kestrel } else { Join-Path $root $a }
    $scope = if ($a -eq 'circuit_turret') { 'turret' } else { $a }
    $assets = (Resolve-Path "$folder/Assets").Path
    $project = Get-Content "$folder/$a.sbproj" -Raw | ConvertFrom-Json
    if ($project.Ident -cne $a -or $project.Type -ne 'addon' -or $project.Metadata.ParentPackage -cne 'zsg.sandbox_extender') { throw "$a project mismatch" }
    $dirs = @("$assets/$scope")
    if ($a -eq 'circuit') {
        if ('entity/circuit/*' -notin ($project.Resources -split '\s+')) { throw 'Circuit prefab coverage missing' }
        $dirs += "$assets/entity/circuit"
    }
    $paths = @('metadata.json')
    foreach ($file in Get-ChildItem -LiteralPath $dirs -File -Recurse) {
        if ($file.Extension -notin '.csx','.lang','.scss','.vtex_c','.vmdl','.vmat','.prefab','.sent','.png','.sound','.wav') { continue }
        $key = [IO.Path]::GetRelativePath($assets,$file.FullName).Replace('\','/').ToLowerInvariant()
        $paths += $key
        if ($file.Extension -eq '.wav') {
            $compiled = [IO.Path]::ChangeExtension($key, '.vsnd_c')
            if (!(Test-Path -LiteralPath (Join-Path $assets $compiled))) { throw "$key has not compiled" }
            $paths += $compiled
        }
        if ($file.Extension -in '.lang','.vmdl','.vmat','.prefab','.sent','.sound') {
            if (!(Test-Path -LiteralPath ($file.FullName+'_c'))) { throw "$key has not compiled" }
            $paths += ($key+'_c')
        }
    }
    $seen = @{}
    foreach ($channel in $channels) {
        $raw = Get-Content "$Previews/$channel/$a/manifest.json" -Raw | ConvertFrom-Json
        $seen[$channel] = Test-Entries $raw $paths
    }
    foreach ($key in $paths) {
        if ($key -ne 'metadata.json' -and $seen.DEV[$key] -ne $seen.Release[$key]) { throw "$key channel size mismatch" }
    }
    "$a passed both channels with $($paths.Count) entries each"
}
