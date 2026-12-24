# Compiles extender/Code/Api with ApiTests.cs against the engine's DLLs and runs it. No editor needed.
# It does not apply the engine whitelist: that is only checked when the game compiles.
$ErrorActionPreference = 'Stop'

. ( Join-Path $PSScriptRoot '../../tools/Engine.ps1' )
$engine = Get-MasterEngine
$managed = Join-Path $engine 'bin/managed'
if ( -not (Test-Path (Join-Path $managed 'Sandbox.Engine.dll')) ) { throw "No engine DLLs in $managed" }

$root = Split-Path -Parent $PSScriptRoot
$work = Join-Path ([IO.Path]::GetTempPath()) 'buildkit-extender-tests'
New-Item -ItemType Directory -Force $work | Out-Null

# The SDK the engine builds with is often the per-user one.
$dotnet = Join-Path $env:USERPROFILE '.dotnet/dotnet.exe'
if ( Test-Path $dotnet ) { $env:DOTNET_ROOT = Split-Path -Parent $dotnet }
else { $dotnet = 'dotnet' }

$references = ('Sandbox.Engine', 'Sandbox.System', 'Sandbox.Graphics', 'Sandbox.UI' | ForEach-Object {
	"<Reference Include=`"$_`"><HintPath>$([Security.SecurityElement]::Escape((Join-Path $managed "$_.dll")))</HintPath></Reference>"
} ) -join ''
$sources = [Security.SecurityElement]::Escape( $root )

@"
<Project Sdk="Microsoft.NET.Sdk">
	<PropertyGroup>
		<OutputType>Exe</OutputType>
		<TargetFramework>net11.0</TargetFramework>
		<EnableDefaultCompileItems>false</EnableDefaultCompileItems>
		<TreatWarningsAsErrors>false</TreatWarningsAsErrors>
	</PropertyGroup>
	<ItemGroup>
		<Compile Include="$sources\Code\Api\*.cs" />
		<Compile Include="$sources\Code\Api\Services\ServiceGuard.cs" />
		<Compile Include="$sources\Code\Api\Services\ServiceOptions.cs" />
		<Compile Include="$sources\Tests\ApiTests.cs" />

		$references
	</ItemGroup>
</Project>
"@ | Set-Content -Encoding utf8 (Join-Path $work 'ExtenderTests.csproj')

& $dotnet run --project (Join-Path $work 'ExtenderTests.csproj')
exit $LASTEXITCODE
