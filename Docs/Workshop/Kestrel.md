# Kestrel | Turret Mount: Workshop page

Nothing here goes to Steam without the user's yes.

## Change notes (release)

```text
The turret is now placed only from Circuit's parts list: Q > Circuit > Kestrel Turret.
It is no longer in the Entities tab. Placing a new one needs Buildkit | Circuit: https://steamcommunity.com/sharedfiles/filedetails/?id=3858906407
Turrets already in your saves still load and work.
On a new turret, one button wired to Fire is enough: your wires arm it. Aim at the turret to see why it is not firing.
Wire in a Player Filter from Circuit to choose which players it targets.
New inputs to hold fire, rest and switch players on or off as targets.
```

## Change notes (DEV)

```text
Development build. The turret is now placed only from Circuit's parts list: Q > Circuit > Kestrel Turret.
It is no longer in the Entities tab. Placing a new one needs Buildkit | Circuit: https://steamcommunity.com/sharedfiles/filedetails/?id=3860468182
Turrets already in your saves still load and work.
On a new turret, one button wired to Fire is enough: your wires arm it. Aim at the turret to see why it is not firing.
Wire in a Player Filter from Circuit to choose which players it targets.
New inputs to hold fire, rest and switch players on or off as targets.
```

## Page description (release)

```text
[b]Placing a turret needs [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3858906407]Buildkit | Circuit[/url].[/b]

[b]Kestrel • Release[/b]  |  [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3860470050]Try Kestrel DEV[/url]

Guard a workshop entrance with a pistol or cover a long approach with a rifle. Kestrel turns a gun from your inventory into a sentry that tracks hostile NPCs.

[h2]Set up a sentry[/h2]
[list]
[*]Open [b]Q → Circuit[/b] and choose [b]Kestrel Turret[/b] under Construction. Place the base on a flat surface with room for the barrel to turn.
[*]Equip a gun, aim at the base and press [b]Use[/b] to mount it. The turret starts disarmed. Press [b]Use[/b] again to arm it. Amber means armed and red means locked on.
[*]Press [b]Duck + Use[/b] to recover your gun. If your inventory is full or the mount breaks, the gun drops beside it. Detach it before saving or duplicating.
[/list]

[b]Compatible weapons[/b]
USP, Colt 1911, revolver, MP5, M4A1, sniper rifle, shotgun and RPG. With an RPG mounted, the turret does not fire at targets closer than 512 units.

[h2]Choose what it tracks[/h2]
While disarmed, press [b]Run + Use[/b] to cycle modes. NPC modes track hostile NPCs. Player modes also target other players, including teammates.

[b]Auto[/b] fires when a target is locked. In [b]Signal[/b] mode, arm the mount first. Use Sandbox’s Enable input to track and Fire to allow shots. Mounted and Locked outputs can drive indicator lights. Disconnect any other firing controls before mounting.

A gun on the mount does not use up ammo.

[h2]Wire it with Circuit[/h2]
The turret is a Circuit part, so Circuit can wire it, steer it and read it back.
[list]
[*]Aim [b]Wire[/b] at its base to connect it. Wire a Button to [b]Fire[/b], and a turret with a gun shoots while the button is on. Your wires arm it, and [b]Use[/b] switches it off; it stays off until you press Use again or a wired Enable goes from off to on. With only a filter wired it aims and waits for Fire.
[*]Wire a [b]Player Filter[/b] to [b]Filter[/b] to choose which players it targets. It never targets its owner.
[*]Wires on the mount are saved with your build, and other players see them.
[/list]

[b]Not firing? Aim at the turret[/b]
[list]
[*][b]Switched off by hand[/b] or [b]Not armed[/b]: press Use.
[*][b]Enable is off[/b]: turn on what is wired to Enable.
[*][b]Held[/b]: turn off what is wired to HoldFire or Rest.
[*][b]No target[/b]: bring a hostile NPC into view, or wire a Target or a Player Filter.
[*][b]No target the filter lets through[/b]: check the filter's rules. You are never a target.
[*][b]Waiting for Fire[/b]: turn on what is wired to Fire, or wire something to it.
[/list]

[b]Playing with friends?[/b] Use the same edition on the host and clients. Disable the DEV version of this addon before enabling Release.

[b]Testers wanted[/b]
Try mounting and removing a weapon, then check its fit at different angles. Include the weapon name, operating mode and a side view if you see clipping.

[b]Found a bug?[/b]
[url=https://github.com/ZSG-Studios/kestrel-turret/issues/new?labels=bug%2CKestrel%20Turret%20Mount&title=%5BKestrel%20Turret%20Mount%5D%20%5BRelease%5D%20&body=Kestrel%20Turret%20Mount%20%E2%80%A2%20Release%20%E2%80%A2%20Workshop%203860449104%0Ahttps%3A%2F%2Fsteamcommunity.com%2Fsharedfiles%2Ffiledetails%2F%3Fid%3D3860449104%0A%0AWorkshop%20build%20and%20map%0A%0ASolo%2C%20host%20or%20guest%0A%0ASteps%20to%20reproduce%0A1.%20%0A%0AExpected%20result%0A%0AActual%20result%0A%0AScreenshot%20or%20exact%20error%20text%20%28remove%20private%20information%29%0A]Report a bug on GitHub — Kestrel Turret Mount (Release)[/url]. We’ll resolve all reported issues within 24–48 hours of receiving your report.

Include your build, map, whether you played solo or as host or guest, steps to reproduce, and the expected and actual results. Attach a screenshot or the exact error if possible. Remove private information before posting.

[i]Kestrel by ZSG Studios • s&box Sandbox[/i]
```

## Page description (DEV)

```text
[b]This is a development build.[/b]
[b]Placing a turret needs [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3860468182]Buildkit | Circuit[/url].[/b]

[b]Kestrel • DEV[/b]  |  [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3860449104]Kestrel Release[/url]

Guard a workshop entrance with a pistol or cover a long approach with a rifle. Kestrel turns a gun from your inventory into a sentry that tracks hostile NPCs.

[h2]Set up a sentry[/h2]
[list]
[*]Open [b]Q → Circuit[/b] and choose [b]Kestrel Turret[/b] under Construction. Place the base on a flat surface with room for the barrel to turn.
[*]Equip a gun, aim at the base and press [b]Use[/b] to mount it. The turret starts disarmed. Press [b]Use[/b] again to arm it. Amber means armed and red means locked on.
[*]Press [b]Duck + Use[/b] to recover your gun. If your inventory is full or the mount breaks, the gun drops beside it. Detach it before saving or duplicating.
[/list]

[b]Compatible weapons[/b]
USP, Colt 1911, revolver, MP5, M4A1, sniper rifle, shotgun and RPG. With an RPG mounted, the turret does not fire at targets closer than 512 units.

[h2]Choose what it tracks[/h2]
While disarmed, press [b]Run + Use[/b] to cycle modes. NPC modes track hostile NPCs. Player modes also target other players, including teammates.

[b]Auto[/b] fires when a target is locked. In [b]Signal[/b] mode, arm the mount first. Use Sandbox’s Enable input to track and Fire to allow shots. Mounted and Locked outputs can drive indicator lights. Disconnect any other firing controls before mounting.

A gun on the mount does not use up ammo.

[h2]Wire it with Circuit[/h2]
The turret is a Circuit part, so Circuit can wire it, steer it and read it back.
[list]
[*]Aim [b]Wire[/b] at its base to connect it. Wire a Button to [b]Fire[/b], and a turret with a gun shoots while the button is on. Your wires arm it, and [b]Use[/b] switches it off; it stays off until you press Use again or a wired Enable goes from off to on. With only a filter wired it aims and waits for Fire.
[*]Wire a [b]Player Filter[/b] to [b]Filter[/b] to choose which players it targets. It never targets its owner.
[*]Wires on the mount are saved with your build, and other players see them.
[/list]

[b]Not firing? Aim at the turret[/b]
[list]
[*][b]Switched off by hand[/b] or [b]Not armed[/b]: press Use.
[*][b]Enable is off[/b]: turn on what is wired to Enable.
[*][b]Held[/b]: turn off what is wired to HoldFire or Rest.
[*][b]No target[/b]: bring a hostile NPC into view, or wire a Target or a Player Filter.
[*][b]No target the filter lets through[/b]: check the filter's rules. You are never a target.
[*][b]Waiting for Fire[/b]: turn on what is wired to Fire, or wire something to it.
[/list]

[b]Playing with friends?[/b] Use the same edition on the host and clients. Disable the DEV version of this addon before enabling Release.

[b]Testers wanted[/b]
Try mounting and removing a weapon, then check its fit at different angles. Include the weapon name, operating mode and a side view if you see clipping.

[b]Found a bug?[/b]
[url=https://github.com/ZSG-Studios/kestrel-turret/issues/new?labels=bug%2CKestrel%20Turret%20Mount&title=%5BKestrel%20Turret%20Mount%5D%20%5BDEV%5D%20&body=Kestrel%20Turret%20Mount%20%E2%80%A2%20DEV%20%E2%80%A2%20Workshop%203860470050%0Ahttps%3A%2F%2Fsteamcommunity.com%2Fsharedfiles%2Ffiledetails%2F%3Fid%3D3860470050%0A%0AWorkshop%20build%20and%20map%0A%0ASolo%2C%20host%20or%20guest%0A%0ASteps%20to%20reproduce%0A1.%20%0A%0AExpected%20result%0A%0AActual%20result%0A%0AScreenshot%20or%20exact%20error%20text%20%28remove%20private%20information%29%0A]Report a bug on GitHub — Kestrel Turret Mount (DEV)[/url]. We’ll resolve all reported issues within 24–48 hours of receiving your report.

Include your build, map, whether you played solo or as host or guest, steps to reproduce, and the expected and actual results. Attach a screenshot or the exact error if possible. Remove private information before posting.

[i]Kestrel by ZSG Studios • s&box Sandbox[/i]
```
