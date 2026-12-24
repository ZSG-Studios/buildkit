<#
.SYNOPSIS
Takes Sign's gallery pictures at 1920x1080 into Exports/Workshop/new. Needs the Buildkit Play editor open and stopped.
.PARAMETER Only
Take only these: fonts, effects, live, shop, menu.
#>
param( [string[]] $Only )
$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Pictures.ps1' )

Invoke-PictureSession 'sign-pictures' {
	foreach ( $set in 'menu', 'fonts', 'effects', 'live', 'shop' ) {
		if ( $Only -and $set -notin $Only ) { continue }
		Step-Picture "sign_$set" {
			Use-PictureTool 'sign'
			Invoke-PictureScene 'sign_set' @{ SET = $set; STEP = 'build' } | Out-Null
			Start-Sleep -Seconds 1
			Invoke-PictureScene 'sign_set' @{ SET = $set; STEP = 'hang' } | Out-Null
			if ( $set -eq 'menu' ) { Show-PictureMenu; Start-Sleep -Seconds 1; Save-Picture "sign_$set" }
			else { Start-Sleep -Seconds 2; Save-Picture "sign_$set" -Free }
		}
	}
}
