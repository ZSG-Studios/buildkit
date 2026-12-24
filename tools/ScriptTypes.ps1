# Asks the game's own script resolver for every engine type name our scripts use, and lists the ones it refuses.
# A script that names a refused type still compiles: its method fails when first called, so a button just does nothing.
# Needs the Buildkit Play editor with these scripts built.  .\tools\ScriptTypes.ps1
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Harness.ps1')
$root = Split-Path -Parent $PSScriptRoot
$temp = Join-Path ([IO.Path]::GetTempPath()) 'buildkit-script-types'
New-Item -ItemType Directory -Force $temp | Out-Null

# Names used in our scripts, without comments and string text, less the names our scripts declare.
$files = git -C $root ls-files '*/Assets/*.csx' '*/Tests/*.csx'
$code = [ordered]@{}
foreach ( $file in $files ) {
	$path = Join-Path $root $file
	if ( -not (Test-Path -LiteralPath $path) ) { continue }
	$text = [regex]::Replace( [IO.File]::ReadAllText( $path ), '(?s)/\*.*?\*/', '' )
	$text = [regex]::Replace( $text, '"(\\.|[^"\\\r\n])*"', '""' )
	$code[$file] = [regex]::Replace( $text, '//.*', '' )
}
$ours = [Collections.Generic.HashSet[string]]::new()
foreach ( $m in [regex]::Matches( ($code.PSBase.Values -join "`n"), '\b(?:class|struct|enum|record|interface)\s+(\w+)' ) ) { [void]$ours.Add( $m.Groups[1].Value ) }
# A name in a place where only a type, or a property of the same name, can stand, with the files that use it so.
$used = @{}
foreach ( $file in $code.PSBase.Keys ) {
	# A file that declares a method or property of a name means that member, not a type. Only in that file:
	# elsewhere the same word can still be the engine type, as with Clipboard.
	$members = [Collections.Generic.HashSet[string]]::new()
	foreach ( $m in [regex]::Matches( $code[$file], '(?m)^\s*(?:(?:public|private|protected|internal|static|override|virtual|async|sealed|readonly)\s+)+(?:\([^()]*\)|[\w.?]+(?:<[^;(){}=]*>)?(?:\[\])?\??)\s+(\w+)\s*(?:\(|\{|=>)' ) ) { [void]$members.Add( $m.Groups[1].Value ) }
	foreach ( $m in [regex]::Matches( $code[$file], '(?<![\w.])(?:new\s+|typeof\(\s*|<\s*|(?:is|as)\s+)?(?:Sandbox\.(?:UI\.)?)?([A-Z]\w*)(?=\s*[.<({\[]|\s+[a-z_]\w*\s*[=;,)]|>)' ) ) {
		$name = $m.Groups[1].Value
		if ( $ours.Contains( $name ) -or $members.Contains( $name ) ) { continue }
		if ( -not $used.ContainsKey( $name ) ) { $used[$name] = [Collections.Generic.HashSet[string]]::new() }
		[void]$used[$name].Add( $file )
	}
}
Set-Content -LiteralPath (Join-Path $temp 'names.txt') -Value @( $used.PSBase.Keys | Sort-Object )

$probe = @'
var used = new System.Collections.Generic.HashSet<string>( System.IO.File.ReadAllLines( @"__NAMES__" ) );
var engine = new System.Collections.Generic.HashSet<string>();
foreach ( var assembly in System.AppDomain.CurrentDomain.GetAssemblies() )
{
	var from = assembly.GetName().Name;
	if ( from != "Sandbox.Engine" && from != "Sandbox.System" && from != "Sandbox.UI" && from != "Sandbox.Filesystem" && from != "Sandbox.Reflection" ) continue;
	foreach ( var type in assembly.GetExportedTypes() )
		if ( !type.IsNested && !type.IsGenericType && !type.IsSubclassOf( typeof( System.Attribute ) ) ) engine.Add( type.Name );
}
// As a generic argument a usable type compiles, or is turned down only for being static or ambiguous.
bool Resolves( string name )
{
	try { Game.Scripting.Run<string>( "System.Collections.Generic.List<" + name + "> a = null; return \"ok\";" ); return true; }
	catch ( System.Exception e ) { return e.Message.Contains( "is ambiguous" ) || e.Message.Contains( "cannot be used as a value type" ); }
}
// Controls: a check that cannot tell these two apart proves nothing.
foreach ( var unusable in new[] { "InputFocus", "Clipboard" } )
	if ( Resolves( unusable ) ) return "BLIND: the resolver accepted " + unusable;
foreach ( var usable in new[] { "Button", "Vector3", "Networking" } )
	if ( !Resolves( usable ) ) return "BLIND: the resolver refused " + usable;
var checked_ = 0;
var refused = new System.Collections.Generic.List<string>();
foreach ( var name in used )
{
	if ( !engine.Contains( name ) ) continue;
	checked_++;
	if ( !Resolves( name ) ) refused.Add( name );
}
refused.Sort();
return "checked=" + checked_ + " refused=" + string.Join( ",", refused );
'@.Replace( '__NAMES__', (Join-Path $temp 'names.txt') )
$call = Join-Path $temp 'resolve.cs'
[IO.File]::WriteAllText( $call, $probe )

Enter-Harness 'script-types' -Editor 1 -TimeoutSeconds 300
$started = $false
try {
	Confirm-HarnessEditor
	if ( (Invoke-HarnessTool 'editor_status' | ConvertFrom-Json).IsPlaying ) { throw 'Stop play before running this.' }
	Open-HarnessTestScene
	Invoke-HarnessTool 'play_start' | Out-Null
	$started = $true
	Wait-HarnessPlay
	$reply = ( Invoke-HarnessTool 'run_csharp' @{ path = $call } | Out-String ).Trim()
}
finally {
	try { if ( $started ) { Invoke-HarnessTool 'play_stop' | Out-Null } }
	finally { Exit-Harness }
}

if ( $reply -notmatch 'checked=(\d+) refused=([\w,]*)' ) { Write-Host "FAIL script types: $reply"; exit 1 }
$count = [int]$Matches[1]
$refused = @( $Matches[2] -split ',' | Where-Object { $_ } )
if ( $count -eq 0 ) { Write-Host 'FAIL script types: nothing was checked'; exit 1 }
foreach ( $name in $refused ) {
	$where = git -C $root grep -n -w $name -- @( $used[$name] ) | Select-Object -First 3
	Write-Host "FAIL script types: scripts cannot use $name`n  $($where -join "`n  ")"
}
if ( $refused.Count ) { exit 1 }
Write-Host "PASS script types: the resolver accepts all $count engine type names our scripts use"
