# Buildkit | Circuit: Workshop page

## Change notes (release)

```text
- Connect almost anything to anything: the wire converts the value. A found player switches a light or shows their name on a Screen.
- One button runs a thruster, wheel, servo, hydraulic, magnet or force beam.
- A Player Filter goes straight into buttons, keypads, doors, sensors and magnets, with rules such as only you or listed players.
- Up to 8 cameras are live on Video Screens at once, instead of two.
- New parts: Zone, Player Info, Object Info, Prop Control. New gates: List, Look At, On Change, Random, Remap, Sequencer, Smooth.
- Buttons, keypads and doors say who used them.
- The Wire tool also connects Sandbox's own lights, thrusters, wheels and buttons.
- Automatic wires take the colour of the value they carry. Painted wires keep their colour.
- Parts attached to a Fading Door stay on while it is open.
- One Constant can set the PIN of several keypads and doors, hidden with Secret.
- If and Select work in any wiring order, and you can type their values.
- Five new ready examples in the guide on H.
- Everyone near a Screen in Video mode now sees its camera picture. Before, only its owner did.
- The Speaker no longer says words. It plays its ten sounds.
- The Advanced dropdown is gone. Every part and the Wire tool show all their options in one list.
- The Wire tool's port panel stays in one place and keeps its device while you look around.
- The guide on H is corrected: default values, setting names and door hardware.
- An old Microphone, Voice Command gate or Voice Speaker in a saved build now looks like an unlit Indicator named Removed. It keeps its wires and does nothing.
- The leftover files of those removed parts are gone.
```

## Change notes (DEV)

```text
Development build.
- Connect almost anything to anything: the wire converts the value. A found player switches a light or shows their name on a Screen.
- One button runs a thruster, wheel, servo, hydraulic, magnet or force beam.
- A Player Filter goes straight into buttons, keypads, doors, sensors and magnets, with rules such as only you or listed players.
- Up to 8 cameras are live on Video Screens at once, instead of two.
- New parts: Zone, Player Info, Object Info, Prop Control. New gates: List, Look At, On Change, Random, Remap, Sequencer, Smooth.
- Buttons, keypads and doors say who used them.
- The Wire tool also connects Sandbox's own lights, thrusters, wheels and buttons.
- Automatic wires take the colour of the value they carry. Painted wires keep their colour.
- Parts attached to a Fading Door stay on while it is open.
- One Constant can set the PIN of several keypads and doors, hidden with Secret.
- If and Select work in any wiring order, and you can type their values.
- Five new ready examples in the guide on H.
- Everyone near a Screen in Video mode now sees its camera picture. Before, only its owner did.
- The Speaker no longer says words. It plays its ten sounds.
- The Advanced dropdown is gone. Every part and the Wire tool show all their options in one list.
- The Wire tool's port panel stays in one place and keeps its device while you look around.
- The guide on H is corrected: default values, setting names and door hardware.
- An old Microphone, Voice Command gate or Voice Speaker in a saved build now looks like an unlit Indicator named Removed. It keeps its wires and does nothing.
- The leftover files of those removed parts are gone.
```

## Page description (release)

```text
[b]Runs in normal Sandbox again and needs nothing else.[/b]
What you saved in Sandbox Extender, such as chip programs, stays on your PC but doesn't show up in normal Sandbox.
Removed: Microphone, Voice Command, the Speaker's Voice mode and spoken words, web pages in chips, weapon damage to parts. Saved builds with a removed part still load.

[b]Circuit • Release[/b]  |  [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3860468182]Try Circuit DEV[/url]  |  [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3862535585]Whole Buildkit collection[/url]

Build a garage that lights up when you arrive, a dashboard for your vehicle or a camera station overlooking your base. Circuit lets you wire working parts together. Start with a switch, then add logic or write your own Expression chip.

[h2]Light a room from either entrance[/h2]
[list]
[*]Open [b]Q → Circuit[/b]. Place a [b]Button[/b] by the door and a [b]Light[/b] with [b]Cast Light[/b] enabled. Choose an Industrial, Residential, Commercial or Underground finish.
[*]Select [b]Wire[/b]. Click [b]Out[/b] on the Button, then [b]On[/b] on the Light. Hold [b]Use[/b] on the Button to light the room.
[*]Place a second Button. Click [b]On[/b] on the Light first, choose [b]Any[/b] under [b]Combine inputs[/b] in the Wire settings, then click [b]Out[/b] on the second Button. Either button now works. For a switch that stays on, enable [b]Toggle[/b] on a Button.
[/list]

[h2]Connect anything[/h2]
[list]
[*]Click any output, then any input. The wire converts the value: a player into text gives their name, a player into on/off is on while there is one, and a list gives its first entry.
[*]Wire a Button into [b]On[/b] of a Vector Thruster, Wheel, Servo or Magnet and it runs. No maths needed.
[*]Wire a [b]Player Filter[/b] straight into a button, keypad, door or sensor to decide who counts: only you, the players you pick or everyone else.
[*]Press [b]H[/b] for the guide and place a ready example: a door for chosen players only, an alarm zone that shows who is there or a light that follows you.
[/list]

[h2]Follow the signal[/h2]
Aim Wire at a device to see live readings on the [b]HUD[/b]. Point at a port to see its connections. Press [b]Tool Menu[/b] (middle mouse by default) to cycle through overlapping parts. Choose [b]Pin[/b] and turn off [b]Follow aim[/b] to keep watching one device.

One output can drive several parts. Edit a specific connection to move either end, add bends or change the cable’s colour, thickness or visibility. The original signal keeps flowing until you choose [b]Save wire[/b].

[h2]Build a working machine[/h2]
[list]
[*]Use the default catalog’s [b]73 gates[/b] for logic, maths, timing, memory, vectors and text. Combine a Range Sensor’s [b]Hit[/b] output with an armed switch through AND to trigger an alarm.
[*]Use a Seat Controller and Motion Sensor for vehicle controls and a speed gauge. Drive servos, hydraulics, magnets and vector thrusters. Send signals by Radio or join detachable builds with a Plug and Socket.
[*]Show values on a [b]Screen[/b] as text, a gauge, a progress bar or a graph. Try Console or Pixels for a custom display.
[*]Place a [b]Camera[/b], aim with the mouse and left-click to set the view. Right-click to keep its original direction. Connect [b]Camera[/b] to [b]Camera[/b] on a Screen of yours in Video mode. Everyone near the Screen sees the picture.
[*]Give parts names in Wire and use the [b]Expression chip[/b] editor for custom programs. A chip can read a device’s label and unique ID.
[/list]

[h2]Plan a bigger circuit[/h2]
[list]
[*]Search for a part by name in Circuit, or type [b]gate[/b] to browse every logic and maths operation.
[*]Use [b]Any[/b] and [b]All[/b] for switches. Try [b]Sum[/b], [b]Min[/b] or [b]Max[/b] on a numeric input and [b]First[/b] on anything. Single is the default and replaces a lone wire.
[*]Choose [b]Match ports[/b] to preview connections from one source to up to four devices. Review each replacement, connect the selection and undo it as a group.
[*]Use [b]Player Filter[/b] to allow or block players by name or SteamID64. Door and building permissions still apply.
[*]Try the [b]Counter[/b], [b]Hologram Spinner[/b] and [b]Chat Command[/b] chip samples. Check code, jump to error lines, save reusable files and expose named inputs and outputs. The first eight numeric ports in each direction also work with Sandbox signals.
[/list]

[h2]Fit a door or make a passage[/h2]
[list]
[*]Choose [b]Door[/b] to fit a key lock, keypad or smart lock to a supported bare door. Try a frozen stock door you own or an unlocked map door at rest. A fitting on a linked double door controls both leaves. Unlocked public doors remain usable by everyone.
[*]For a door without a lock, choose [b]Door handle[/b] in the same tool.
[*]Set a keypad PIN with four to six digits. Owners and players granted [b]Keypad[/b] access in Safeguard can press OK with no digits for quick entry without sharing the PIN. Game permissions still apply.
[*]Choose [b]Fading Door[/b] for a prop or blockout. Wire two Buttons to [b]Open[/b] with [b]Any[/b] and use [b]Hold[/b] for a passage you can operate from either side.
[*]The optional [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3860442624]Buildkit | Access[/url] addon supplies [b]Keys[/b] and the [b]Camera Tablet[/b] under [b]Weapon → Utility[/b]. On a fitting you control, close the door and use Keys to lock with left-click or unlock with right-click. The Tablet shows your camera feeds only to you, without a wired Screen. Games can restrict access.
[/list]

[h2]Drive and fly[/h2]
[list]
[*]Hang [b]Wheels[/b] on a prop and wire [b]Throttle[/b], [b]Brake[/b] and [b]Steer[/b]. Their torque matches the weight they move, unless you set a [b]Torque limit[/b].
[*]One Expression Chip can fly, hover or drive a whole build from a Seat Controller, with Vector Thrusters, a Hoverball and wheels.
[*]The Hoverball carries everything joined to its prop, so a loaded build no longer sinks it.
[/list]

[h2]Find your way around[/h2]
[list]
[*]Press [b]H[/b] on a part to open its guide: every part and port, plus examples you can spawn.
[*]Every part has a name board. Give it your own name and a tag colour.
[*]While you hold Wire, ranges, beams and sight lines are drawn for parts that look or search.
[/list]

[h2]Sound and notices[/h2]
[list]
[*]A [b]Speaker[/b] plays ten preset sounds. Wire [b]Play[/b] and adjust Loop, Volume and Pitch.
[*]A [b]Notifier[/b] shows you a short notice when [b]Send[/b] turns on. Other players receive it only if you allow it and they subscribe.
[/list]

[b]Playing with friends?[/b] Use the same edition on the host and clients. Disable the DEV version of this addon before enabling Release.

[b]Testers wanted[/b]
Help us test placement, wiring and chip startup. Include the part name, port names and exact error. If a model is missing, tell us which housing you picked and whether the host and guest saw the same thing.

[b]Found a bug?[/b]
[url=https://github.com/ZSG-Studios/buildkit/issues/new?labels=bug%2CCircuit&title=%5BCircuit%5D%20%5BRelease%5D%20&body=Circuit%20%E2%80%A2%20Release%20%E2%80%A2%20Workshop%203858906407%0Ahttps%3A%2F%2Fsteamcommunity.com%2Fsharedfiles%2Ffiledetails%2F%3Fid%3D3858906407%0A%0AWorkshop%20build%20and%20map%0A%0ASolo%2C%20host%20or%20guest%0A%0ASteps%20to%20reproduce%0A1.%20%0A%0AExpected%20result%0A%0AActual%20result%0A%0AScreenshot%20or%20exact%20error%20text%20%28remove%20private%20information%29%0A]Report a bug on GitHub — Circuit (Release)[/url]. We’ll resolve all reported issues within 24–48 hours of receiving your report.

Include your build, map, whether you played solo or as host or guest, steps to reproduce, and the expected and actual results. Attach a screenshot or the exact error if possible. Remove private information before posting.

[i]Buildkit by ZSG Studios • s&box Sandbox[/i]
```

## Page description (DEV)

```text
[b]This is a development build.[/b]
[b]Runs in normal Sandbox again and needs nothing else.[/b]
What you saved in Sandbox Extender, such as chip programs, stays on your PC but doesn't show up in normal Sandbox.
Removed: Microphone, Voice Command, the Speaker's Voice mode and spoken words, web pages in chips, weapon damage to parts. Saved builds with a removed part still load.

[b]Circuit • DEV[/b]  |  [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3858906407]Get the release version[/url]  |  [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3862535472]Whole Buildkit DEV collection[/url]

Build a garage that lights up when you arrive, a dashboard for your vehicle or a camera station overlooking your base. Circuit lets you wire working parts together. Start with a switch, then add logic or write your own Expression chip.

[h2]Light a room from either entrance[/h2]
[list]
[*]Open [b]Q → Circuit[/b]. Place a [b]Button[/b] by the door and a [b]Light[/b] with [b]Cast Light[/b] enabled. Choose an Industrial, Residential, Commercial or Underground finish.
[*]Select [b]Wire[/b]. Click [b]Out[/b] on the Button, then [b]On[/b] on the Light. Hold [b]Use[/b] on the Button to light the room.
[*]Place a second Button. Click [b]On[/b] on the Light first, choose [b]Any[/b] under [b]Combine inputs[/b] in the Wire settings, then click [b]Out[/b] on the second Button. Either button now works. For a switch that stays on, enable [b]Toggle[/b] on a Button.
[/list]

[h2]Connect anything[/h2]
[list]
[*]Click any output, then any input. The wire converts the value: a player into text gives their name, a player into on/off is on while there is one, and a list gives its first entry.
[*]Wire a Button into [b]On[/b] of a Vector Thruster, Wheel, Servo or Magnet and it runs. No maths needed.
[*]Wire a [b]Player Filter[/b] straight into a button, keypad, door or sensor to decide who counts: only you, the players you pick or everyone else.
[*]Press [b]H[/b] for the guide and place a ready example: a door for chosen players only, an alarm zone that shows who is there or a light that follows you.
[/list]

[h2]Follow the signal[/h2]
Aim Wire at a device to see live readings on the [b]HUD[/b]. Point at a port to see its connections. Press [b]Tool Menu[/b] (middle mouse by default) to cycle through overlapping parts. Choose [b]Pin[/b] and turn off [b]Follow aim[/b] to keep watching one device.

One output can drive several parts. Edit a specific connection to move either end, add bends or change the cable’s colour, thickness or visibility. The original signal keeps flowing until you choose [b]Save wire[/b].

[h2]Build a working machine[/h2]
[list]
[*]Use the default catalog’s [b]73 gates[/b] for logic, maths, timing, memory, vectors and text. Combine a Range Sensor’s [b]Hit[/b] output with an armed switch through AND to trigger an alarm.
[*]Use a Seat Controller and Motion Sensor for vehicle controls and a speed gauge. Drive servos, hydraulics, magnets and vector thrusters. Send signals by Radio or join detachable builds with a Plug and Socket.
[*]Show values on a [b]Screen[/b] as text, a gauge, a progress bar or a graph. Try Console or Pixels for a custom display.
[*]Place a [b]Camera[/b], aim with the mouse and left-click to set the view. Right-click to keep its original direction. Connect [b]Camera[/b] to [b]Camera[/b] on a Screen of yours in Video mode. Everyone near the Screen sees the picture.
[*]Give parts names in Wire and use the [b]Expression chip[/b] editor for custom programs. A chip can read a device’s label and unique ID.
[/list]

[h2]Plan a bigger circuit[/h2]
[list]
[*]Search for a part by name in Circuit, or type [b]gate[/b] to browse every logic and maths operation.
[*]Use [b]Any[/b] and [b]All[/b] for switches. Try [b]Sum[/b], [b]Min[/b] or [b]Max[/b] on a numeric input and [b]First[/b] on anything. Single is the default and replaces a lone wire.
[*]Choose [b]Match ports[/b] to preview connections from one source to up to four devices. Review each replacement, connect the selection and undo it as a group.
[*]Use [b]Player Filter[/b] to allow or block players by name or SteamID64. Door and building permissions still apply.
[*]Try the [b]Counter[/b], [b]Hologram Spinner[/b] and [b]Chat Command[/b] chip samples. Check code, jump to error lines, save reusable files and expose named inputs and outputs. The first eight numeric ports in each direction also work with Sandbox signals.
[/list]

[h2]Fit a door or make a passage[/h2]
[list]
[*]Choose [b]Door[/b] to fit a key lock, keypad or smart lock to a supported bare door. Try a frozen stock door you own or an unlocked map door at rest. A fitting on a linked double door controls both leaves. Unlocked public doors remain usable by everyone.
[*]For a door without a lock, choose [b]Door handle[/b] in the same tool.
[*]Set a keypad PIN with four to six digits. Owners and players granted [b]Keypad[/b] access in Safeguard can press OK with no digits for quick entry without sharing the PIN. Game permissions still apply.
[*]Choose [b]Fading Door[/b] for a prop or blockout. Wire two Buttons to [b]Open[/b] with [b]Any[/b] and use [b]Hold[/b] for a passage you can operate from either side.
[*]The optional [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3860469667]Buildkit | Access[/url] addon supplies [b]Keys[/b] and the [b]Camera Tablet[/b] under [b]Weapon → Utility[/b]. On a fitting you control, close the door and use Keys to lock with left-click or unlock with right-click. The Tablet shows your camera feeds only to you, without a wired Screen. Games can restrict access.
[/list]

[h2]Drive and fly[/h2]
[list]
[*]Hang [b]Wheels[/b] on a prop and wire [b]Throttle[/b], [b]Brake[/b] and [b]Steer[/b]. Their torque matches the weight they move, unless you set a [b]Torque limit[/b].
[*]One Expression Chip can fly, hover or drive a whole build from a Seat Controller, with Vector Thrusters, a Hoverball and wheels.
[*]The Hoverball carries everything joined to its prop, so a loaded build no longer sinks it.
[/list]

[h2]Find your way around[/h2]
[list]
[*]Press [b]H[/b] on a part to open its guide: every part and port, plus examples you can spawn.
[*]Every part has a name board. Give it your own name and a tag colour.
[*]While you hold Wire, ranges, beams and sight lines are drawn for parts that look or search.
[/list]

[h2]Sound and notices[/h2]
[list]
[*]A [b]Speaker[/b] plays ten preset sounds. Wire [b]Play[/b] and adjust Loop, Volume and Pitch.
[*]A [b]Notifier[/b] shows you a short notice when [b]Send[/b] turns on. Other players receive it only if you allow it and they subscribe.
[/list]

[b]Playing with friends?[/b] Use the same edition on the host and clients. Disable the DEV version of this addon before enabling Release.

[b]Testers wanted[/b]
Help us test placement, wiring and chip startup. Include the part name, port names and exact error. If a model is missing, tell us which housing you picked and whether the host and guest saw the same thing.

[b]Found a bug?[/b]
[url=https://github.com/ZSG-Studios/buildkit/issues/new?labels=bug%2CCircuit&title=%5BCircuit%5D%20%5BDEV%5D%20&body=Circuit%20%E2%80%A2%20DEV%20%E2%80%A2%20Workshop%203860468182%0Ahttps%3A%2F%2Fsteamcommunity.com%2Fsharedfiles%2Ffiledetails%2F%3Fid%3D3860468182%0A%0AWorkshop%20build%20and%20map%0A%0ASolo%2C%20host%20or%20guest%0A%0ASteps%20to%20reproduce%0A1.%20%0A%0AExpected%20result%0A%0AActual%20result%0A%0AScreenshot%20or%20exact%20error%20text%20%28remove%20private%20information%29%0A]Report a bug on GitHub — Circuit (DEV)[/url]. We’ll resolve all reported issues within 24–48 hours of receiving your report.

Include your build, map, whether you played solo or as host or guest, steps to reproduce, and the expected and actual results. Attach a screenshot or the exact error if possible. Remove private information before posting.

[i]Buildkit by ZSG Studios • s&box Sandbox[/i]
```
