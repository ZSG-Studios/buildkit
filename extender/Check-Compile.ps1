# Compiles the Extender's game code with the engine's compiler. No editor needed. Needs the .NET 11 SDK.
# A given -Engine is used as it is, so this also checks against a copy of Steam's engine.
param( [string] $Engine )

$ErrorActionPreference = 'Stop'
if ( -not $Engine ) { . ( Join-Path $PSScriptRoot '../tools/Engine.ps1' ); $Engine = Get-MasterEngine }
$dotnet = Join-Path $env:USERPROFILE '.dotnet/dotnet.exe'
if ( -not ( Test-Path -LiteralPath $dotnet ) ) { $dotnet = 'dotnet' }
$managed = Join-Path $Engine 'bin/managed'
$out = Join-Path ( [IO.Path]::GetTempPath() ) 'buildkit-extender-compile'

& $dotnet build ( Join-Path $PSScriptRoot 'Tools/Compile/Compile.csproj' ) "-p:Managed=$managed" --artifacts-path $out -nologo -v:q
if ( $LASTEXITCODE -ne 0 ) { throw 'The compile tool did not build.' }
$env:DOTNET_ROOT = Split-Path -Parent ( Get-Command $dotnet ).Source
& ( Join-Path $out 'bin/Compile/debug/Compile.exe' ) $managed ( Join-Path $PSScriptRoot 'Code' )
exit $LASTEXITCODE
