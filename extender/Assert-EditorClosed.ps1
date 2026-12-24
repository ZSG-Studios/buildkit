# Stops when the Extender's own editor is open. An open editor writes compiled files back into Assets while links are
# taken down, which leaves a real folder where a link belongs, and the next link run then skips what is in it.
param( $Editors = ( Get-CimInstance Win32_Process -Filter "Name = 'sbox-dev.exe'" ) )

$project = Join-Path $PSScriptRoot 'sandbox_extender.sbproj'
foreach ( $editor in $Editors ) {
	if ( "$( $editor.CommandLine )".Replace( '/', '\' ).IndexOf( $project, [StringComparison]::OrdinalIgnoreCase ) -ge 0 ) {
		throw "The Extender's editor is open (process $( $editor.ProcessId )). Close it first; nothing was changed."
	}
}
