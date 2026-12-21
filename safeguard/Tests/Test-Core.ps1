# Run with a fresh PowerShell 7 process to avoid stale Add-Type assemblies.
$ErrorActionPreference = 'Stop'
$core = Join-Path $PSScriptRoot '../Assets/Code/Core'
$managed = Join-Path $env:FACEPUNCH_ENGINE 'bin/managed'
$refs = @(Get-ChildItem "$PSHOME/ref/*.dll" -File | Select-Object -ExpandProperty FullName)
$refs += @("$managed/Sandbox.Engine.dll", "$managed/Sandbox.System.dll", "$managed/Sandbox.UI.dll")
$sources = @(Get-ChildItem -LiteralPath $core -File -Filter '*.Server.cs' | Select-Object -ExpandProperty FullName)
$sources += Join-Path $PSScriptRoot 'SafeguardCoreTests.cs'
Add-Type -ReferencedAssemblies $refs -Path $sources
[SafeguardCoreTests]::Run()
Write-Host 'PASS compiled Safeguard policy, shares and TrustedBuilders. Ran core policy and share cases.'
