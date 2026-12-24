<#
.SYNOPSIS
Takes the Workshop pictures that Docs/Workshop/Publishing.md lists as missing, in one run at 1920x1080.

.DESCRIPTION
Needs the Buildkit Play editor open and stopped. Pictures go to Exports/Workshop/new. Afterwards Play is stopped and
the view size, view mode, open scene, tool settings and Blueprint library are as they were. Look at every picture
before using it: the script checks size, menu position and account names in labels, not how a picture looks.
The Safeguard picture needs a second player and has its own script, Take-SharingPicture.ps1.

.PARAMETER Only
Take only these, for a redo after a fix: keys, tablet, align, mirror, blueprint, room, car, feed, sign, stack, surface.
#>
param( [string[]] $Only )
$ErrorActionPreference = 'Stop'
. ( Join-Path $PSScriptRoot 'Pictures.ps1' )

$sets = [ordered]@{
	keys = {
		Invoke-PictureScene 'door' | Out-Null
		Invoke-PictureScene 'hold' @{ SLUG = 'keys' } | Out-Null
		Start-Sleep -Seconds 3
		Invoke-PictureScene 'door_lock' | Out-Null
		Wait-PictureNotices
		Save-Picture 'first_keys_full'
		Start-PicturePress 'attack2' -Tap
		Save-Picture 'access_keys_door' -AfterPress
		Invoke-PictureScene 'door_open' | Out-Null
	}
	tablet = {
		Invoke-PictureScene 'cameras' | Out-Null
		Invoke-PictureScene 'hold' @{ SLUG = 'tablet' } | Out-Null
		Start-Sleep -Seconds 2
		Start-PicturePress 'attack1'
		Start-Sleep -Seconds 4
		Save-Picture 'access_tablet_feed'
	}
	align = {
		Use-PictureTool 'align'
		Invoke-PictureScene 'align' | Out-Null
		Show-PictureMenu
		Save-Picture 'align_before'
		Invoke-PictureScene 'align_move' | Out-Null
		Start-Sleep -Seconds 1
		Save-Picture 'align_after'
	}
	mirror = {
		Use-PictureTool 'align'
		Invoke-PictureScene 'mirror' | Out-Null
		Show-PictureMenu
		Save-Picture 'align_mirror'
	}
	blueprint = {
		Use-PictureTool 'blueprint'
		Invoke-PictureScene 'post' | Out-Null
		Start-Sleep -Seconds 1
		Start-PicturePress 'attack2' -Tap
		$held = $false
		for ( $i = 0; $i -lt 20 -and -not $held; $i++ ) {
			Start-Sleep -Milliseconds 500
			$held = ( Invoke-PictureScene 'post_held' ) -eq 'held'
		}
		if ( -not $held ) { throw 'The build was not copied.' }
		Stop-PicturePress
		Invoke-PictureScene 'post_aim' | Out-Null
		Start-Sleep -Seconds 2
		Wait-PictureNotices
		Save-Picture 'blueprint_paste'
		# Three saves in a folder of their own, so no other local save is in the picture.
		Invoke-PictureScene 'saves' | Out-Null
		try {
			Show-PictureMenu 'tools' 'Town builds'
			Save-Picture 'blueprint_library'
		}
		finally { Invoke-PictureScene 'saves_remove' | Out-Null }
	}
	room = {
		Use-PictureTool 'circuit_wire'
		Invoke-PictureScene 'room' | Out-Null
		Start-Sleep -Seconds 2
		Wait-PictureNotices
		Save-Picture 'circuit_room'
	}
	car = {
		Invoke-PictureScene 'car' | Out-Null
		Start-Sleep -Seconds 4
		Invoke-PictureScene 'car_camera' | Out-Null
		Start-Sleep -Seconds 1
		Save-Picture 'circuit_car' -Free
	}
	feed = {
		Invoke-PictureScene 'feed' | Out-Null
		Start-Sleep -Seconds 5
		Save-Picture 'circuit_feed' -Free
	}
	sign = {
		Use-PictureTool 'sign'
		Invoke-PictureScene 'signs' | Out-Null
		Start-Sleep -Seconds 2
		Save-Picture 'sign_builds' -Free
	}
	stack = {
		foreach ( $shape in 'row', 'stairs', 'curve' ) {
			Use-PictureTool 'stack'
			Invoke-PictureScene 'stack' @{ SHAPE = $shape } | Out-Null
			Show-PictureMenu
			Save-Picture "stack_$shape"
			Hide-PictureMenu
			Invoke-PictureScene 'clear' | Out-Null
		}
	}
	surface = {
		Use-PictureTool 'surface'
		Invoke-PictureScene 'surface' | Out-Null
		Start-Sleep -Seconds 1
		Save-Picture 'surface_before' -Free
		Invoke-PictureScene 'surface_apply' | Out-Null
		Start-Sleep -Seconds 2
		Save-Picture 'surface_after' -Free
		Invoke-PictureScene 'surface_pick' | Out-Null
		Show-PictureMenu
		Save-Picture 'surface_eyedropper'
	}
}
$unknown = @( $Only | Where-Object { $_ -and -not $sets.Contains( $_ ) } )
if ( $unknown.Count ) { throw "Unknown set: $( $unknown -join ', ' )" }

Invoke-PictureSession 'workshop-pictures' {
	foreach ( $name in $sets.PSBase.Keys ) {
		if ( -not $Only -or $name -in $Only ) { Step-Picture $name $sets[$name] }
	}
}
