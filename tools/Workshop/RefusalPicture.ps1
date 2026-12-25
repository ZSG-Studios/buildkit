<#
.SYNOPSIS
Safeguard's gallery picture 02, saved from a guest's own screen: the refusal notice after a blocked grab.

.DESCRIPTION
Dot-source inside a run that already holds the editor lock and has the guest joined, make the guest try the host's
prop, then at once: Save-RefusalPicture -Guest <guest process id>. It hides the account names in the guest's game
(the host shows as Builder, the guest as Riley), draws that screen with its interface at 1920x1080 and writes
Exports/Workshop/new/safeguard_02-protected.png. It refuses if an account name is still on screen. The notice is only
up for a few seconds, so call it within two of the press. Look at the picture before it goes into the gallery.
#>
. ( Join-Path $PSScriptRoot 'Pictures.ps1' )

function Save-RefusalPicture( [int] $Guest ) {
	$editor = $script:HarnessEditorId
	try {
		$script:HarnessEditorId = $Guest
		Invoke-PictureScript 'names.cs' @{ COMMAND = 'hide' } | Out-Null
		Save-Picture 'safeguard_02-protected'
	}
	finally { $script:HarnessEditorId = $editor }
}
