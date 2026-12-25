# The Extender's release and the public copy may hold only our code and our own assets (Fixes.md item 65). Lists every
# file under -Folder that is not code and is Sandbox's: the same content, or the same path with other content, source or
# compiled. Compared with the fetched Sandbox at the locked commit and, read only, with the Steam install's.
# Exits 1 when anything is left that SandboxAssets-Allowed.txt does not allow; with -Report it only prints.
#
#   tools/Check-SandboxAssets.ps1 -Folder <release copy, unpacked snapshot or publish preview> [-Report] [-List <file>]
param(
	[Parameter(Mandatory)] [string] $Folder,
	[switch] $Report,
	[string] $List,
	[string] $Sandbox,
	[string] $Steam = 'C:\Program Files (x86)\Steam\steamapps\common\sbox\addons\sandbox',
	[string] $Allowed
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
if (!$Allowed) { $Allowed = Join-Path $PSScriptRoot 'SandboxAssets-Allowed.txt' }
$pinFile = Join-Path $repo 'extender/SandboxBase.txt'
$fetched = Join-Path (Split-Path -Parent $repo) 'SandboxBase'
if ($Sandbox) { $references = @($Sandbox) }
elseif (Test-Path -LiteralPath $pinFile) {
	$pin = ((Get-Content -LiteralPath $pinFile | Where-Object { $_ -match '^commit\s' }) -split '\s+')[1]
	$references = @(Join-Path $fetched "$($pin.Substring(0, 9))/addons/sandbox")
}
else {
	# Without the pin: every Sandbox fetched earlier, and the engine's own.
	. (Join-Path $PSScriptRoot 'Engine.ps1')
	$references = @(Get-ChildItem -Path "$fetched/*/addons/sandbox" -Directory -ErrorAction SilentlyContinue | ForEach-Object FullName)
	$own = Join-Path (Get-MasterEngine) 'addons/sandbox'
	if (Test-Path -LiteralPath $own) { $references += $own }
}
if (!$references.Count) { throw 'No Sandbox to compare with: no fetched one and none in the engine folder.' }
foreach ($one in $references) { if (!(Test-Path -LiteralPath $one)) { throw "No Sandbox at $one." } }
if (!(Test-Path -LiteralPath $Folder)) { throw "No folder $Folder." }

# Code is not listed: Sandbox's code is MIT and may be given out. Shaders count as assets.
$code = '\.(cs|csx|razor|scss|css|csproj|sln|slnx|ps1)$'
$sha = [Security.Cryptography.SHA1]::Create()

function Get-ContentHash([string]$path) {
	$bytes = [IO.File]::ReadAllBytes($path)
	if (!$bytes.Length) { return $null }
	# Text files compare without regard to line ends.
	if ([Array]::IndexOf($bytes, [byte]0, 0, [Math]::Min(8192, $bytes.Length)) -lt 0) {
		$latin = [Text.Encoding]::GetEncoding(28591)
		$bytes = $latin.GetBytes($latin.GetString($bytes).Replace("`r`n", "`n"))
	}
	[BitConverter]::ToString($sha.ComputeHash($bytes))
}

function Get-Files([string]$root) {
	$full = (Resolve-Path -LiteralPath $root).Path.TrimEnd('\')
	foreach ($f in Get-ChildItem -LiteralPath $full -Recurse -File -Force) {
		$relative = $f.FullName.Substring($full.Length + 1).Replace('\', '/')
		if ($relative -notmatch '(^|/)(\.git|\.sbox|obj|bin)/') { [pscustomobject]@{ Path = $relative; Full = $f.FullName; Size = $f.Length } }
	}
}

# Sandbox's non-code files by path (with and without the leading Assets/, as packages have none) and by content.
$paths = @{}
$contents = @{}
$sources = @($references)
if (Test-Path -LiteralPath $Steam) { $sources += $Steam } else { Write-Warning "No Steam Sandbox at $Steam; compared with the fetched one only." }
foreach ($source in $sources) {
	foreach ($f in Get-Files $source) {
		if ($f.Path -match $code) { continue }
		$hash = Get-ContentHash $f.Full
		foreach ($key in @($f.Path, ($f.Path -replace '^Assets/', '')) | Select-Object -Unique) {
			if (!$paths[$key]) { $paths[$key] = @{} }
			if ($hash) { $paths[$key][$hash] = $true }
		}
		# A .meta holds only settings, so two unrelated ones can be alike: those count by path alone.
		if ($hash -and $f.Path -notmatch '\.meta$') { $contents[$hash] = $f.Path }
	}
}

$rules = @()
if (Test-Path -LiteralPath $Allowed) {
	foreach ($line in Get-Content -LiteralPath $Allowed) {
		if ($line -match '^\s*(#|$)') { continue }
		if ($line -notmatch '^\s*(\S.*?)\s+#\s*(\S.*)$') { throw "An exception needs a reason ('path  # why'): $line" }
		$rule, $why = $Matches[1], $Matches[2]
		$pin = if ($rule -match '^(.*?)\s+sha1:([0-9a-f]{40})$') { $rule = $Matches[1]; $Matches[2] }
		$rules += [pscustomobject]@{ Path = $rule; Sha1 = $pin }
	}
}

$found = New-Object System.Collections.Generic.List[object]
$allowedCount = 0
$seen = 0
foreach ($f in Get-Files $Folder) {
	$seen++
	if ($f.Path -match $code) { continue }
	# The path as it is, or any tail of it that still names a folder (a copy may sit below extender/ or similar).
	$parts = $f.Path.Split('/')
	$match = $null
	for ($i = 0; $i -lt $parts.Count; $i++) {
		$tail = $parts[$i..($parts.Count - 1)] -join '/'
		if ($i -gt 0 -and $i -eq $parts.Count - 1 -and $parts[$i - 1] -ne 'Assets') { break }
		# A bare name at the top (LICENSE, .gitignore) says nothing about whose file it is: that needs the content.
		foreach ($key in @($tail, ($tail -replace '_c$', ''))) { if ($key.Contains('/') -and $paths.ContainsKey($key)) { $match = $key; break } }
		if ($match) { break }
	}
	$hash = Get-ContentHash $f.Full
	$how = if ($match -and $hash -and $paths[$match][$hash]) { 'same content' }
		elseif ($hash -and $f.Path -notmatch '\.meta$' -and $contents[$hash]) { 'same content' }
		elseif ($match) { 'same path, other content' }
	if (!$how) { continue }
	$plain = if ($hash) { $hash.Replace('-', '').ToLowerInvariant() }
	if (@($rules | Where-Object { $f.Path -like $_.Path -and (!$_.Sha1 -or $_.Sha1 -eq $plain) }).Count) { $allowedCount++; continue }
	$kind = if ($f.Path -match '\.([^./]+)$') { $Matches[1].ToLowerInvariant() } else { '(none)' }
	$found.Add([pscustomobject]@{ Path = $f.Path; Kind = $kind; How = $how; Size = $f.Size })
}

"Sandbox assets in ${Folder}: $($found.Count) of $seen files, $('{0:N1}' -f (($found | Measure-Object Size -Sum).Sum / 1MB)) MB ($allowedCount allowed by exception)"
$found | Group-Object Kind | ForEach-Object {
	[pscustomobject]@{
		Kind = $_.Name; Files = $_.Count
		SameContent = @($_.Group | Where-Object How -eq 'same content').Count
		OtherContent = @($_.Group | Where-Object How -ne 'same content').Count
		MB = '{0:N2}' -f (($_.Group | Measure-Object Size -Sum).Sum / 1MB)
	}
} | Sort-Object { [double]$_.MB } -Descending | Format-Table -AutoSize | Out-String -Width 120
$lines = @($found | Sort-Object Path | ForEach-Object { "$($_.How)`t$($_.Size)`t$($_.Path)" })
if ($List) { [IO.File]::WriteAllLines($List, [string[]]$lines) } else { $lines }
if ($found.Count -and !$Report) { exit 1 }
