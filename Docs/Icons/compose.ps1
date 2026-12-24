# Rebuilds every cover and Review.png from source/<name>.png. Writes only inside this folder. A name does one addon.
param([string]$Name)
Add-Type -AssemblyName System.Drawing
Add-Type -Path "$PSScriptRoot\Covers.cs" -ReferencedAssemblies System.Drawing, System.Core
[Covers]::All($PSScriptRoot, $(if ($Name) { $Name } else { [NullString]::Value }))
