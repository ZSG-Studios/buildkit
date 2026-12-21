# Exercise permanent exclusions in a fresh process so they never affect Play.
#Requires -Version 7.0
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$names = 'Access','Align','Blueprint','Circuit','Safeguard','Stack'
$namespace = 'GameItems_' + [Guid]::NewGuid().ToString('N')
$parts = foreach ($name in $names) {
    $folder = $name.ToLowerInvariant()
    Get-Content -Raw -LiteralPath "$root/$folder/Assets/$folder/Shared/${name}GameItems.csx"
}
$source = "using System; using System.Collections.Generic; namespace $namespace {`n" + ($parts -join "`n") + "`n}"
$types = Add-Type -TypeDefinition $source -PassThru
foreach ($name in $names) {
    $api = $types | Where-Object Name -eq "${name}GameItems"
    if (!$api::Allows('one') -or $api::Revision() -ne 0) { throw "$name did not start unrestricted" }
    if ($api::Exclude(@('one',' ')) -or !$api::Allows('one')) { throw "$name partial exclusion" }
    $ids = [string[]]@('one','two')
    $a = $api::Restrict($ids)
    $ids[1] = 'other'
    $b = $api::Restrict(@('two'))
    if ($api::Allows('one') -or $api::Allows('two') -or !$api::Allows('other')) { throw "$name scope snapshot" }
    if (!$api::Exclude(@('one')) -or !$api::Exclude(@('three'))) { throw "$name additive exclusion" }
    $a.Invoke()
    if ($api::Allows('two')) { throw "$name overlapping scope" }
    $b.Invoke()
    $revision = $api::Revision()
    $a.Invoke()
    if (!$api::Exclude(@('one','three')) -or $api::Revision() -ne $revision) { throw "$name repeated release or exclusion" }
    if ($api::Allows('one') -or $api::Allows('three') -or !$api::Allows('two')) { throw "$name release changed permanent rules" }
    "PASS $name game items"
}
