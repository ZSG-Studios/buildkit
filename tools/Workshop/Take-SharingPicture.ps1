<#
.SYNOPSIS
Takes Safeguard's sharing picture, gallery 03, at 1920x1080 and puts it in workshop/pictures/safeguard/gallery.
Look at it before committing. It needs a second player.

.DESCRIPTION
Needs the Buildkit Play editor open and stopped, Steam running, and memory for one more game instance.
It hosts Play, starts a local guest with tools/Join-Guest.ps1 and waits for it (up to four minutes). The guest shares
this account, so the picture calls the guest Riley and the host Builder. Only this editor's labels change, and only
until Play stops. Afterwards the guest is closed and everything is put back as in Take-Pictures.ps1.
#>
$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Pictures.ps1' )
$script:Guest = $null

Invoke-PictureSession 'workshop-sharing' {
	try {
		Step-Picture 'sharing' {
			# Play may host by itself already.
			if ( -not ( Invoke-HarnessTool 'network_status' | ConvertFrom-Json ).IsActive ) { Invoke-HarnessTool 'network_start_hosting' | Out-Null }
			$script:Guest = & ( Join-Path $script:BuildkitRoot 'tools/Join-Guest.ps1' ) -TimeoutSeconds 240 | Select-Object -Last 1
			for ( $i = 0; $i -lt 30 -and ( Invoke-PictureScene 'guest' ) -ne 'here'; $i++ ) { Start-Sleep -Seconds 2 }
			if ( ( Invoke-PictureScene 'guest' ) -ne 'here' ) { throw 'The guest has no player.' }
			Invoke-PictureScript 'names.cs' @{ COMMAND = 'hide' } | Out-Null
			Invoke-PictureScene 'sharing' | Out-Null
			Start-Sleep -Seconds 1
			Show-PictureMenu 'safeguard'
			$pick = Invoke-PictureScript 'menu.cs' @{ COMMAND = 'pick-builder'; PAGE = ''; FOLDER = '' }
			if ( $pick.problem ) { throw $pick.problem }
			Start-Sleep -Seconds 1
			Save-Picture 'safeguard_sharing'
		}
	}
	finally {
		if ( $script:Guest ) { Stop-Process -Id $script:Guest -ErrorAction SilentlyContinue; Start-Sleep -Seconds 2 }
		if ( ( Invoke-HarnessTool 'network_status' | ConvertFrom-Json ).IsActive ) { Invoke-HarnessTool 'network_disconnect' | Out-Null }
	}
}

if ( $script:Taken.Contains( 'safeguard_sharing' ) ) {
	Add-Type -AssemblyName System.Drawing
	$codec = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
	$options = New-Object Drawing.Imaging.EncoderParameters 1
	$options.Param[0] = New-Object Drawing.Imaging.EncoderParameter ( [Drawing.Imaging.Encoder]::Quality ), ( [long]92 )
	$image = [Drawing.Image]::FromFile( ( Join-Path $script:PictureFolder 'safeguard_sharing.png' ) )
	$image.Save( ( Join-Path $script:BuildkitRoot 'workshop/pictures/safeguard/gallery/03-sharing.jpg' ), $codec, $options )
	$image.Dispose()
}
