# Checks every example addon against the Extender's code and the engine's script compiler. No editor needed.
# It does not run the examples in Play.
# A given -Engine is used as it is, so this also checks against a copy of Steam's engine.
param( [string] $Engine )

$ErrorActionPreference = 'Stop'
if ( -not $Engine ) { . ( Join-Path $PSScriptRoot '../../../tools/Engine.ps1' ); $Engine = Get-MasterEngine }
$managed = Join-Path $Engine 'bin/managed'
if ( -not ( Test-Path -LiteralPath ( Join-Path $managed 'Sandbox.Engine.dll' ) ) ) { throw "No engine DLLs in $managed" }

# The SDK the engine builds with is often the per-user one.
$dotnet = Join-Path $env:USERPROFILE '.dotnet/dotnet.exe'
if ( Test-Path -LiteralPath $dotnet ) { $env:DOTNET_ROOT = Split-Path -Parent $dotnet }
else { $dotnet = 'dotnet' }

$examples = Split-Path -Parent $PSScriptRoot
$code = Join-Path ( Split-Path -Parent $examples ) 'Code'
$out = Join-Path ( [IO.Path]::GetTempPath() ) 'buildkit-extender-examples'

& $dotnet build ( Join-Path $PSScriptRoot 'Sandbox.Test.Engine.csproj' ) "-p:Managed=$managed" --artifacts-path $out -nologo -v:q
if ( $LASTEXITCODE -ne 0 ) { throw 'The check tool did not build.' }

$addons = Get-ChildItem -LiteralPath $examples -Directory |
	Where-Object { Test-Path -LiteralPath ( Join-Path $_.FullName 'Assets' ) } | ForEach-Object FullName
& ( Join-Path $out 'bin/Sandbox.Test.Engine/debug/Sandbox.Test.Engine.exe' ) $Engine $code ( Join-Path $PSScriptRoot 'Smoke.csx' ) @addons
exit $LASTEXITCODE
