# Circuit

**Needs the [Sandbox Extender](https://steamcommunity.com/sharedfiles/filedetails/?id=3862534806). It does not run in normal Sandbox.**

Start **Sandbox Extender** instead of Sandbox. The DEV edition needs the [DEV Sandbox Extender](https://steamcommunity.com/sharedfiles/filedetails/?id=3862505330). Builds, chip programs and tool settings saved in normal Sandbox stay on your PC but do not show up in the Extender.

[Workshop release](https://steamcommunity.com/sharedfiles/filedetails/?id=3858906407) · [Workshop DEV](https://steamcommunity.com/sharedfiles/filedetails/?id=3860468182) · [Learn Expression Chip](Docs/LearnExpression.md) · [Language reference](Docs/Chip.md) · [API guide](Docs/Architecture.md) · [Host permissions](Docs/Architecture.md#host-permission-hook) · [Changes](CHANGELOG.md)

Enable one version per session. Use DEV to test upcoming changes on a separate save.

Wire gates, sensors, screens, controls and physics devices together. Number and on/off ports also work with Sandbox signals.

Circuit is part of [Buildkit](../README.md) and does not need the other addons, only Sandbox Extender. On a server, the host must install Circuit. Use matching Circuit assets on the host and clients. For local development with Buildkit, use [Open-Play.ps1](../tools/Open-Play.ps1).

## Where to find it
Open **Q → Circuit** and select a device or gate directly. Its settings appear alongside the list. Close the menu and left-click a surface to place it. Wire, Expression chip and Door have their own entries. Align, Stack and Blueprint stay in **Q → Tools**.

Use **Wire** to connect ports, edit wires and watch live values. Use **Door** to fit hardware or turn an owned barrier into a **Fading Door**. Use **Expression Chip** for programmable logic.

### Name a device before placement

Enter a **Device label** before placing a component, gate, chip or door fitting. You can reuse a name for a group of devices. For example, name two buttons **Garage**. Each gets its own UUID when placed. Aim Wire at a device to copy that ID or change its name. A label is limited to 48 characters. Changing an existing device’s settings does not rename it.

For components and gates, expand **Inputs and outputs** to preview the starting ports and signal types. Live values and connections appear in Wire after placement.

### Edit a placed device

Aim Wire at a device you own or pin it, then press **Reload** (R by default) to open its settings. Enter a tag and press **Enter** or **Save label**. Use **Clear label** to remove it. Even devices with no other settings can be named. The UUID stays fixed. You can also click **Configure device** at the top of Wire. If you have no configurable target, pick one of your nearby devices by label and UUID prefix. The panel stays with that device while you move the cursor. Open **Advanced** for additional settings where available. Wait for **Changes applied** before choosing **Back to Wire**. Connections stay in place.

For **Player Filter**, choose **Allow** or **Block** beside a player. Click the selected choice again to clear it. **Selected** includes saved rules for offline players. For changes that replace hardware or rearrange ports, use the placement tool and review the affected wires first.

### Name boards, Use prompts and the part guide

Every part shows its name on a small board, and a long name scrolls. The board takes its district's colours, and each part and door fitting has a **Label tag colour** setting for the strip along it. Buttons, keypads and door fittings can show a Use prompt with your bound key. So far it has been confirmed on the Button only.

Once a Circuit part is in the world, press **H** to open the part guide on the part you are looking at, scrolled to the port the **Wire** tool is on. Looking at nothing opens the start page, and the key closes it again. Nothing appears until you press it. The guide has search, a page for every part and port, and examples you can spawn; a part from another addon shows its name, inputs and outputs. The Circuit tools list the key with their other key hints and have a guide button on their settings, and you can rebind the key in the guide. A host game can give these keys its own defaults, or turn the guide key off, through Sandbox Extender; a key you changed yourself stays unless the game turned the guide off.

## Tools
In the default catalog, search **component** to list the 25 device families or **gate** to list all 67 gates. You can also search by name, such as **Delay** or **XOR**. Search **inspect** or **pin** to find **Wire**.

Games can [limit available parts](Docs/Architecture.md#game-specific-catalog-restrictions). When loading a build, the host disables excluded Circuit devices and keeps their saved settings.

### Door

Choose a **bare door**. In Sandbox, spawn and freeze one of the five stock door leaves you own. Any player can fit a bare, unlocked Sandbox map door while it is fully open or closed. For double doors linked to each other by the map, fit one leaf and use Keys on either leaf to lock or unlock both. Nearby doors stay independent. The first fitting puts matching handles on both sides. Everyone can use an unlocked door. Only the installer can configure, wire or remove the fitting, which comes off when they disconnect. A static map decoration has no door mechanism. Games control which of their own doors can be fitted. A frame, loose handle or ordinary prop cannot take a fitting. Use **Fading Door** for a prop or Build Tool blockout.

Choose **Door**, select a handle or lock and aim at the door. The fitting sits on a compact faceplate on the opening edge. The lever points inward. **Model** changes the finish of the hardware, leaving the door itself intact. Left-click to install. The three locks lock the door immediately if closed, or when it next closes if fitted open. Undo releases the automatic lock. If you locked the door separately with Keys or Wire, unlock it before undoing the fitting. On a Sandbox map door, the installer can aim **Remover** at the door to take off the fitting. The map door stays in place. On a spawned prop door, use Undo to keep the panel because Remover deletes the prop.

- **Door handle** has no lock. Press Use to open or close the door. Keys cannot lock it.
- **Key lock** checks ownership and permissions. Crouch and press Use to toggle the lock.
- **Keypad** accepts four to six digits. Press Use on the numbered keys, then SET to configure it while locked. Moving across the gaps between keys keeps the entry. Looking away or waiting 20 seconds clears the unfinished entry. Enter the PIN and press OK to unlock.
- **Smart lock** lets the installer or owner press Use on the reader above the lever to unlock. Crouch and use the lever to toggle the lock manually.

With [Access](../access/README.md#other-players-locks) enabled, other players can open these locks with the Lockpick or Hackpad. A lock that locked itself, as fitted or after its unlock time, does so again. A door locked by hand, with Keys or with Wire stays unlocked until somebody locks it. With Safeguard installed, the server owner can stop this with `extender_set "safeguard.picking 0"`.

**Opening a door.** Smart and Keypad access unlocks the door without moving it. Press Use on the lever to open it. Set **Unlock time (seconds)** from 1 to 60 before fitting the lock. If nobody opens the door, it locks again after that time (5 seconds by default). Once opened, it locks again when closed. The timer never closes the door. If you lock an open door with Keys or Wire, you can still shut it. The lock engages once both leaves are fully closed. Unlocking before then cancels the request. Games that manage their own doors control their own lock timing.

**Quick entry.** On a configured keypad, press **Use** on **OK** with no digits entered. This works on both the standalone keypad and the door fitting. On a locked keypad door, use the lever once for quick entry and again to open. The owner can grant another player **Keypad** access in **Utilities → Safeguard → Sharing**. The other player never receives the code. Axis lock and collision permissions do not grant entry. Explicitly unlocking the door with Keys or Wire leaves it unlocked. A separate lock applied with Keys or Wire blocks PIN and quick entry until explicitly unlocked. Game permissions still apply.

Connect **Open**, **Close**, **Lock** or **Unlock** to an authorized source. Read **IsOpen**, **Locked** and **Denied** to display the result. A blocked swing leaves the door in place. Games authorize their own map doors through the [door adapter](Docs/Architecture.md#door-adapter).

**Two buttons, one door.** Connect the first button’s **Out** to **Open**. Choose **Any** in **Wire → Advanced → Combine inputs** before connecting the second button to **Open**. **Single** replaces a lone single wire. **All** requires both buttons together. Use sources you own, including those currently off.

On a Fading Door, choose **Hold** to keep the passage open while either button is held with **Any**. For a timed or toggle action, the combined signal must turn off before another press can trigger it. A held **Close** takes priority over **Open**.

### Choose a district

Before placing a device, gate or chip, open **Model** and choose **Industrial**, **Residential**, **Commercial** or **Underground**. Check the housing in the preview. The district leaves the ports unchanged. Editing an installed device or uploading a program to an existing chip keeps its housing. Door hardware also has a **Model** choice. The lock and handle share one finish. Fading Doors keep the original barrier.

### Wire (`circuit_wire`)
Choose a colour in **Wire**. Click an output and a compatible input to connect them directly. Either end can come first. On a part with a single clear choice you can click the body. Aim at a specific port when there is more than one compatible destination.

When devices overlap, press **middle mouse** to cycle through them without starting a connection. The visible port card takes priority over a device behind it.

The port panel stays on one device while you aim at its cards or use Wire settings. Press **K** to keep it, **L** to move to the next device and **J** to close it. Rebind these keys in Wire settings. These three keys have not been checked in game.

While you hold Wire, ranges, beams and sight lines are drawn on your screen for nearby parts that trace or search, with a label naming the source. Turn on **Trace straight ahead only** on a Target Finder to make it look along its face.

Aim at a part to see its live values in Wire settings. Choose **Pin** and turn off **Follow aim** to keep that part on screen while you aim elsewhere. Turn **Follow aim** back on to track the current target. **Unpin** clears the saved part. Only one part is watched at a time. Putting Wire away clears the pin, watch and unfinished edits.

Give each part a name in Wire settings. Aim at the part, enter up to 48 characters in **Device label** and choose **Save label**. For example, name two cameras **North gate** and **Loading dock** so you can tell them apart in the connection list. Labels also work on gates and Expression chips.

Every Circuit object has a **UUID**, even without a label. Renaming a device keeps its UUID and connections. A Blueprint copy gets its own UUID, so two copies can share a label and still be identified separately.

In an Expression chip, use `Device:wireName()` for the label and `Device:wireUUID()` for the unique ID of an entity input named `Device`. Use `entity():wireUUID()` for the chip itself. The program’s `@name` stays separate.

Choose **Edit** beside a connected input. For an output with several connections, choose the exact destination and input. Check the displayed source and destination before editing. Choose **Change source** or **Change destination**, then left-click a compatible port. A new destination must be free. You can also change the path, colour, thickness and visibility. The original connection carries its signal until **Save wire** succeeds. **Cancel edit** or Reload discards the draft.

| Control | While connecting | With no pending wire |
|---|---|---|
| Left click | Finish on a compatible port | Select the first port |
| Right click | Add a bend on a surface | Disconnect a port with exactly one connection. For several, use **Disconnect** in Wire settings. |
| Reload | Cancel the pending wire | Open settings for the displayed device if you own it and it supports live edits |

By default, wires appear while you hold Wire. Right-click a surface during a connection to add a bend. Bends follow their supports. Enable **Snap bends to 90°** for square corners. Turn on **Show cable during play** and choose **Cable thickness** for a visible cable. To show or hide an existing wire, choose **Edit** on its row, set **Show cable during play** and save. Click the starting port again to cancel a draft. Undo removes the last connection.

Choose **Match ports**, click one source, then click up to four destination devices. In Wire settings, review the matches under each device. Pick individual occupied inputs to replace or use **Replace all matches** across the preview. Select up to 64 inputs, then choose **Connect selected**. The whole selection must fit the remaining server allowance (30 connections per second by default). If it exceeds that allowance, select fewer inputs. If another player edits a destination, refresh and review the selection again. One undo restores replaced connections and preserves later edits.

A dot marks a connected port. Aim at it to see what it connects to. Moving an existing wire to an occupied input is refused. Port types must match, except that numbers and on/off convert automatically. Turn off **Show port names** for compact markers.

#### Connect more than one wire

**One output, several destinations.** Connect a Button’s **Out** to a Light’s **On** with **Cast Light** enabled. Start again from the same **Out** and connect a second Light. Both lights now follow the button. For an output with multiple connections, choose **Disconnect** beside the destination you want to remove.

**Several outputs, one input.** For a light you can operate from either side of a room, enable **Cast Light** and open **Wire → Advanced → Combine inputs** and choose **Any**. Connect the first Button’s **Out** to the Light’s **On**, then connect the second Button to that same input. The light stays on while either button is held.

| Mode | Input | Result |
| --- | --- | --- |
| Single | Any compatible type | Default. Connecting a new source replaces the previous single wire. |
| Any | On/off | On when at least one source is on. |
| All | On/off | On only when every connected source is on. |
| Sum | Number | Adds the connected values. |
| Min | Number | Uses the lowest value. |
| Max | Number | Uses the highest value. |

Choose the combining mode before adding a second source. Keep the same mode for later connections to that input. To remove just one connection, choose **Disconnect** beside its source in Wire settings. The remaining sources continue to drive the input. Remove native links with the Sandbox link tool.

### Filter a player signal

Open **Q → Circuit → Player Filter**. Choose a player by avatar or name in **Online** to allow them, or click **Block**. Click the checked option again to remove it. **Selected** shows everyone on your lists, including players who disconnected. Search by name or paste a 17-digit SteamID64 for an offline player. Place the gate with primary fire. To change an existing gate, right-click it to copy its list, change the choices, enable **Advanced → Edit**, then left-click that gate.

Wire a seat controller's **Driver** or a Ranger's **Entity** to **Player**. A saved allowlist admits only the players you selected. With only blocks, everyone else passes. Blocks win. Existing **AllowList** and **BlockList** text wires can further restrict the saved list. Each wired ID must be a SteamID64, separated by spaces or commas.

Connect **Allowed** to the device you want to trigger, or use **Blocked** for an indicator. With no player, both outputs are off. A nonempty blocklist alone allows other players. Empty lists and malformed IDs cannot grant access. Wire carries the lists as ordinary text. This gate filters a signal and grants no editing rights. It does not change normal use of doors, buttons or other controls.

### Place a gate
| Input | Does |
|---|---|
| Primary | Place the chosen gate on what you aim at: welded onto a prop, frozen on the world |
| Secondary | On a placed gate: copy its kind and settings, so the next one placed matches |

Select the gate itself under **Q → Circuit**. Its settings appear alongside the list. A red preview means placement is blocked.

### Place a device
| Input | Does |
|---|---|
| Primary | Place the chosen component on what you aim at: welded onto a prop, frozen on the world |
| Secondary | On a placed component: copy its kind and settings, so the next one placed matches |

Select a device to see its settings and modes. For example, choose **Data Connector** and then **Plug** or **Socket**. To change a barrier, choose **Door → Fading Door**.

### Expression Chip (`circuit_chip`)
| Input | Does |
|---|---|
| Primary | Place a chip on a surface or upload the editor program to one of your chips |
| Secondary | On a chip: copy its program (and its included files) into the editor |
| Reload | On a chip: restart it, clearing an error |

Code-only uploads keep the wiring. Changing a port name, direction, type, order or count requires confirmation even on an unwired chip. A reset supports up to 16 native Sandbox link pairs across both directions combined by default. This covers one link on each of the eight native inputs and eight native outputs. Each additional destination counts as another link. If cleanup is busy, the server asks you to slow down. Wait a moment and review the change again. The program and wires stay intact. Each link must still pass safety checks. Circuit wires count separately. If over the limit, disconnect excess links with the Sandbox link tool and upload again for a fresh review. To confirm, upload the same program to the same chip again within 10 seconds. This removes all remaining connections, even on unchanged ports. Reconnect any compatible links you need. **Cancel** keeps the running program and remaining wiring, but cannot restore manually removed links.

## Gates
Arithmetic, comparison, logic, memory (latch, toggle, counter), time (timer, pulse, delay), selection (if, select), trigonometry in degrees, vectors and angles, and text. See [Docs/Architecture.md](Docs/Architecture.md#gates) for every gate and its ports. In **Select**, wire a number to **Index** to choose the input (1 selects **A**). The first data wire determines the value type. Disconnecting the last data wire clears that choice even if **Index** is still connected.

Changing **Delay (seconds)** keeps your wires connected. Changes already in the queue keep their original timing. If you set the delay to zero, new values still wait behind any earlier changes. Once the queue is empty, the next change passes through immediately.

## Components
To build your first circuit, place **Button** and **Light**. Select **Wire** and click **Out** on the button and **On** on the light. Hold Use on the button to light it. Turn on Toggle to keep it lit after releasing the button.

| Group | Devices |
| --- | --- |
| Controls | Button, Keypad, Numpad, Seat Controller, Constant |
| Media | Camera, Screen, Light, Speaker, Microphone |
| Sensors | Motion Sensor, Range Sensor, Target Finder |
| Physics | Force Beam, Vector Thruster, Hoverball, Hydraulic Controller, Adjustable Weight, Weld Latch, Servo, Magnet, Wheel |
| Connections | Radio, Data Connector, Notifier |

**Edit placed device** applies the selected configuration to an existing part. Settings such as Hold and Toggle keep wires. When changing a function or mode, review the incoming and outgoing connections in tool settings. An asterisk marks a native Sandbox link. A reset supports up to 16 of these links by default. Click the same device again within 6 seconds to confirm removal of all listed connections. If the host cannot safely remove a native link, disconnect it in Sandbox before trying again.

**Link mechanisms** lets you select a placed Servo or Hydraulic Controller and click nearby compatible mechanisms to add or remove them. Green lines show the selection. A single eligible mechanism can be selected automatically. Connect Angle for Servo or Length for Hydraulic Controller.

**Wheel** hangs from the prop you place it on with a suspended wheel joint, so a vehicle is one prop with wheels on its sides. Wire **Throttle** (-1 to 1, positive drives forward), **Brake** (0 to 1, overrides throttle) and **Steer** (-1 to 1, positive turns right). A wheel with **Steer** unwired stays straight. It reports **Speed**, **Rpm** and **Grounded**. A wheel placed on the world is frozen. You can edit its settings with Wire while it is placed. **Torque limit** is 0 by default, which matches the torque to the weight of everything joined to the wheel; a number sets it exactly, and a high one can flip a light build. A car saved from a test build with 150000 keeps that limit, so set it to 0 with **Wire**. Driving works from wired values, a chip and seat keys. Driving with a second player and changing settings on a placed wheel are not confirmed yet.

**Notifier** shows a short on-screen notice each time **Send** turns on. The text is the wired **Message** or the **Notice text** setting, up to 48 characters. Its owner always gets the notice. Turn on **Others can subscribe** to let another player press **Use** on it to get the notices, and press Use again to stop. The host limits how often it sends. Subscribing with **Use** has not been confirmed in game yet.

**Vector Thruster** also has **Thrust** (units/s², gravity is 800) and **Push at mount point** settings. These are not yet checked in game.

Motion Sensor reports position, rotation and velocity simultaneously. Numpad has Listen and Send modes. Data Connector has Plug and Socket modes. Light can illuminate a room or act as a status indicator.

Place a **Speaker** and choose one of ten sounds, such as **Vehicle horn** or **Engine stop**. Use the speaker icon to audition the selection locally for up to three seconds. Click again to stop. Wire **Play** to start the sound when the signal turns on and stop it when the signal turns off. Enable **Loop** to repeat while powered. Wired **Volume** and **Pitch** override the settings. A wired volume of zero is silent.

A Speaker can also say written words. Each time **Say** turns on, it speaks the wired **Text**, or **Words to say** when Text is unwired, up to 160 characters and at most one line every two seconds. **Voice** is 0 (low), 1 (normal) or 2 (high), **Speaking speed** runs from 0.6 to 1.6, and **Mute speech** silences it for you only. It uses the voices installed on your own computer, so each player may hear a different one. If that gives nothing, it falls back to the recorded word clips that come with Circuit. How it sounds has not been checked by ear yet.

On **Light**, a Circuit wire connected to **Level** takes priority over a Sandbox signal on the same input. Disconnect all Circuit wires from **Level** to use the Sandbox signal. A connected zero shows the low end of the gradient. **Color** overrides the gradient, including black. **On** controls room lighting when **Cast Light** is enabled.

The face of a component is the side facing away from the surface it was placed on: beams, screens and thrust use it.

### Turn a prop or blockout into a fading door

1. Choose **Door → Fading Door** and left-click a prop or Build Tool blockout you own. The barrier keeps its model and position. While open, it stays visible at 55% of its original opacity. Closing restores its original tint and opacity.
2. Choose **Circuit → Controls → Keypad**. Place it, enter four to six digits with **Use** and press **SET**. Connect **Grant** on the Keypad to **Open** on the barrier with **Wire**. Enter the PIN and press **OK** to test it.
3. Timed activation opens the passage for the configured delay. Hold keeps the passage open while powered, including when power returns before an obstruction clears. Toggle changes state on each rising edge. Close takes priority in every mode. After Close, release Open and activate it again to reopen. The prop waits for the opening to clear before becoming solid again.
4. Undo the Fading Door action to remove the behaviour and keep the original prop. Undo any later wiring actions first.

### Microphone and voice commands

The **Microphone**, the **Voice Command** gate, the Speaker's **Voice** mode and the **Voice Controls** sample come with Sandbox Extender, which includes the [voice adapter](Docs/Architecture.md#voice-integration) they need. Recording and recognition have not been confirmed in game yet.

Connect **Microphone** to **Speaker → Voice** for playback or the **Voice Command** gate for spoken controls.

- **Voice command** — Set **Voice commands** to up to eight comma-separated phrases, for example `lights on, lights off`. Use up to 32 characters per phrase. Wire its **Source** to **Mic** on a Voice Command gate. Wire a Constant with one of those phrases into **Phrase** and hold **Enable** high. Request **Listen** and approve it locally. Say the phrase to pulse **Matched**. Try a Light first. Speech can be misheard, so keep permissions and lock checks separate.
- **Recorded message** — Choose **Speaker → Voice** and connect the Microphone’s **Source** to the Speaker’s **Source**. Request **Record** and approve it locally. Hold push-to-talk and speak during the recording window of just under five seconds. Other players may hear normal voice chat while you record. The host receives the clip and holds it in memory for up to 60 seconds. Wait for **Ready**, then pulse **Play** and approve playback. Only you hear the replay from your speaker. Use **Stop** to end playback and **Clear** on the Microphone to discard the recording.
- **Expression** — Open the **Voice Controls** sample. Use `Mic:voiceMatched()` to check a match, `Mic:voiceCommand()` for the command number or `Mic:voiceMatched(2)` for the second phrase. These calls expose matches only. They cannot listen to the microphone or read recordings.

Command listening uses the configured list without keeping a transcript. Recording is a separate action. A Wire signal can request access, but only the player at the microphone can approve it.

### Aim a new Camera

Place a **Camera** from the Circuit tab. Once placement succeeds, you see through the lens. Move the mouse to frame the shot. Left-click to **Set camera** and return to your player view. Right-click or press Reload to **Leave view** without changing the original direction. The rotating lens shows which way the camera points.

This setup opens only on initial placement. Editing a camera or pasting a copy leaves your view alone. To steer an installed camera, wire its **Angle** input. Disconnect it to return to the direction you set.

If you also have [Access](../access/README.md#camera-tablet), equip the **Camera Tablet** from **Weapon → Utility**. Hold left-click to watch your own cameras without a Screen. Once raised, right-click to change pages. Give each camera a **Device label** in Wire to identify its picture.

### Set up a Screen

Choose Text, Console, Pixels, Video, Gauge, Progress Bar or Graph. **Screen size** adjusts the housing from half to double size. For a meter, wire **Value** and choose the minimum, maximum and units.

For a live picture, set **Screen** to **Video**, then connect the Camera’s **Camera** output to the Screen’s **Camera** input. Wire **Position** to move the viewpoint or **Angle** to steer it. Each unwired input follows the physical lens. **Relative to itself** uses the camera’s local coordinates. Turn it off for world coordinates.

To watch a feed on a Video Screen, you must own both devices. The picture appears on the Screen while you keep control of your own view. **Off** on the Screen blanks that Screen. **Off** on the Camera cuts the feed to all its Screens.

Wall-mounted Video Screens render up to two feeds locally, with at most one capture per update. One nearby screen can use 768 × 432 at up to 24 frames per second. Distant and secondary screens use 320 × 180 at up to 10 frames per second. Actual rates depend on your frame rate. The host sends the feed identity and camera pose. The video stays on your machine.

## What parts look like
The 67 gates share a housing with an operation symbol. Screen modes share one housing, as do both Numpad modes. A Fading Door keeps the selected prop. Use the placement preview to check the face and orientation before installing a part.

- **Keypad** — Aim directly at each key and press **Use**. Enter four to six digits and press **SET** to configure your own pad. Enter the PIN and press **OK** to try it. Press **RESET** twice to clear your own PIN. The face masks your digits and leaves you in control of the player.
- **Sensors and physics** — Use the placement preview to check which way a sensor or thruster will face.
- **Data Connector** — Place one **Plug** and one **Socket**. Check that their mating faces line up.

Nearby instrument readings and screen text share up to 48 panels within 500 units (about 12 metres) of the camera. Move closer if a reading is difficult to see.

## Expression Chip
**[Write your first Expression program](Docs/LearnExpression.md)** · [Language and function reference](Docs/Chip.md)

Open **Q → Circuit → Expression chip**. Try **Counter** with a button, **Hologram Spinner** with a speed input or **Chat Command** with a light. The [walkthrough](Docs/LearnExpression.md#build-a-counter) shows each connection and the values to expect.

- **Write and check.** Click suggestions to complete names or insert functions. **Check** compiles on the host. Click a problem to jump to its line.
- **Save and reuse.** Save a name like `lib/math` in your library. Use [includes](Docs/Chip.md#include-and-files) to share code between programs.
- **Place or update.** Left-click a surface to place a chip or aim at your chip to upload. Review [what happens to existing wires](Docs/LearnExpression.md#change-the-program) before changing ports.
- **Connect.** Each `@inputs` and `@outputs` name becomes a Circuit port. The first eight numeric inputs and outputs also map to Sandbox signals in declaration order, independently for `In1` through `In8` and `Out1` through `Out8`.

**Read a web page.** A chip can read pages from sites the server owner has allowed, for example with `extender_web_allow "circuit example.com"` in the server console. By default only the host's own chips may ask. See [the web functions](Docs/Chip.md#web-sandbox-extender-only).

A halted chip shows its error above it. Read the [troubleshooting guide](Docs/LearnExpression.md#troubleshooting) and [host limits](Docs/Chip.md#limits). If the server asks you to slow down, wait before checking, uploading or restarting again.

## Copying a circuit with Blueprint

If Blueprint is installed, include the devices and any props supporting wire bends in the selection. Save the build, load it and paste it. Check the new connections with **Wire**. A routed bend follows the copied support. A Chip keeps its program and included files. Wired inputs read from the pasted sources and unwired inputs start at their defaults.

Only current-format Circuit parts and wires can be pasted. If a build mixes supported and unsupported Circuit data, Blueprint refuses the whole paste before placing anything. The original file stays intact. There is no automatic conversion. Keep the original and rebuild unsupported parts with the current tools.

## With Sandbox wires
Number and on/off ports show up in Sandbox's own wiring, so you can drive a light, thruster or door from a gate, or feed a button into a gate, with the normal Sandbox link tool. The Circuit wire tool connects Circuit components to each other.

## Destructible parts

A server owner can let weapons and explosions damage and destroy Circuit parts. It is off by default and has not been confirmed in game yet. The server owner turns it on in the console with `extender_set "circuit.destructible 1"`, and `extender_set "circuit.damage_multiplier 2"` scales every part's health from 0.01 to 1000. Saved values stay across restarts; `extender_unset` puts one back to its default. Server code can set `CircuitDamageSettings.State().Enabled` and `.Multiplier` instead.

Health before the multiplier: keypads and door lock hardware 250, physics parts 150, displays 60, gates 50, everything else 100. `extender_set "circuit.health.display.lamp 500"` changes one type. A destroyed part is gone, with its wires. Damaged health is not saved, and a copied or loaded part starts whole.

Destroyed door lock hardware comes off and leaves the door, unlocked if that hardware had locked it. An open door keeps it until it is closed and hit again. A fading door follows its prop, not this setting. Safeguard and other damage rules can still cancel or change every hit.

## Performance and limits
Circuit is built for busy servers (64 players and more, each with wired contraptions and chips). Every component evaluates at most a few times per tick, so a gate wired into itself carries on next tick instead of freezing the server, and each per-tick pass costs only what is active: idle gates, unlinked outputs and idle chips cost nothing per tick. Forcers, weld latches and data sockets only act on what their owner may touch: their own props, props nobody owns, never another player.

Every budget below is in the policy objects (`CircuitPolicy`, its `Components`, and `CircuitChipPolicy`), so a server (DarkRP Next, for example) can tune it; 0 turns a budget off where noted.

**Time lanes.** The steady host lanes share an 8 ms budget per fixed step at the default 50 Hz. Removal and other event lanes have separate budgets. Individual steps can run longer. Besides the lanes, gate evaluations that a player's action, a stock input or a paste sets off between two steps settle at once up to their own server-wide allowance, `MaxWorkMsBetweenSteps` (8 ms per step interval), and that time is charged to the next step's gate lane (at most one full lane), so a busy frame is followed by a lighter step. Circuit's share is split into lanes, each a time budget per step; work already in progress can finish beyond its budget. Remaining work carries over to the next step.

| Lane | Default | Work in it |
|---|---|---|
| `MaxWorkMsPerTick` (gates) | 2 ms | gate evaluations and the tidy-up sweeps (dead wires, owner changes, departed and inert components); evaluation time spent between steps (a wire made, a paste, a stock Sandbox input) is carried into the next step, up to one full lane |
| `ServerTimePerTickMs` (chips) | 2.5 ms | every chip run: turns, input, chat and start runs |
| `RemovedEventMsPerTick` (chip `removed` events) | 2 ms | chips' `removed` events when many chips go at once |
| `RemovalMsPerTick` (removal) | 0.5 ms | resetting native links and destroying a chip's holograms past `ImmediateRoots` (8), at most `RemoveObjectsPerTick` (64) objects a step; skipped on catch-up steps |
| `GroupMsPerTick` / `GroupChecksPerTick` (grouping) | 0.25 ms / 32 checks | joining wired roots with at most one ManualLink pair per root pair (making a pair, the sweep's grouping repair, releasing pairs whose last wire went); runs on catch-up steps too |

These are the 64-player defaults. Before them a single step could spend 20 ms on gates, 12 ms on chips and any amount on `removed` events; a host with fewer players can raise them in the policy (the old values are in the table below).

| Budget | Default | Per | Protects |
|---|---|---|---|
| `MaxComponentsPerPlayer` | 1000 | player | object count from one player (components that arrive past it by paste, dupe or an owner change stay inert) |
| `MaxComponentsTotal` | 0 (off) | server | object count on the server (the same: newcomers past it stay inert) |
| `SpawnsPerSecond` / `LinksPerSecond` | 10 / 30 | player | spawn and wire spam |
| `MaxWiresPerComponent` / `MaxWiresPerPlayer` | 64 / 2000 | component / player | the joiner snapshot and per-player counts (a wire is data; the group pairs joining roots are at most one per root pair) |
| `MaxEvaluationsPerTick` | 4 | component | feedback loops |
| `MaxWorkPerTick` | 4000 | server | evaluations per tick (about 90 ms at 23 µs each; the time budgets below are the real ceiling) |
| `MaxWorkPerOwnerPerTick` | 2000 | player | one player's busy circuits starving everyone else's (owners are served in turn) |
| `MaxWorkMsPerOwnerPerTick` / `MaxWorkMsPerTick` | 1 / 2 (were 8 / 20) | player / server | host time spent evaluating gates per tick, timed as they run (chips have their own time budgets); the rest waits a tick |
| `MaxWorkMsBetweenSteps` | 8 | server | gate evaluations a player's action, a stock input or a paste sets off between two steps: they settle at once up to this, the rest wait for the step, and the time is charged to the next step's gate lane |
| `MaxNativeResetPairs` | 16 | confirmed edit | Safety ceiling for native Sandbox links removed together. Each pair uses two objects from the shared removal budget. Values above 16 are capped at 16. Zero or less blocks resets involving native links. Circuit wires count separately. |
| `RemovalMsPerTick` / `RemoveObjectsPerTick` / `ImmediateRoots` | 0.5 / 64 / 8 | server | destroying many holograms at once: up to `ImmediateRoots` go at once, the rest are taken (no longer counted, found or usable as targets) and destroyed in the removal lane |
| `PruneComponentsPerTick` | 64 | server | the tidy-up sweep's cost per tick |
| `ReadoutEveryTicks` / `MaxReadoutChars` | 5 / 256 | watcher | readout traffic: only the player watching the component in Wire receives its readout |
| `ReadoutWatchesPerSecond` | 10 | player | watch-request spam |
| `PhysicsQueriesPerOwnerPerTick` / `PhysicsQueriesPerTick` | 64 / 512 | player / server | traces and sphere queries (rangers, forcers, finders, chip finds) |
| `RangerTracesPerSecond` | 20 | ranger | traces from one ranger |
| `FinderScansPerSecond` / `FinderMaxRange` | 10 / 2048 | finder | sphere queries and how much they touch |
| `SocketScansPerSecond` | 4 | socket | plug searches |
| `SoundsPerSecond` / `SoundsPerPlayerPerSecond` / `SoundsPerSecondTotal` | 4 / 20 / 200 | emitter / player / server | sound broadcasts (chip sounds share the player's and server's windows) |
| `ScreenUpdatesPerSecond` | 8 | screen | screen traffic: changes in between are batched |
| `IndicatorUpdatesPerSecond` | 10 | lamp / indicator | look traffic: level and colour are rounded to 8 bits and sent at most this often on average, with a burst of as many (they share the screens' `DisplayCharsPerPlayerPerSecond`, 4 a send) |
| `MaxMembersPerChannel` | 64 | channel | wireless fan-out: one send reaches at most this many components; more radios wait, silent, until a member leaves |
| `DisplayCharsPerPlayerPerSecond` | 32768 | player | text and picture traffic from all of one player's screens |
| `MaxPressDistance` / `PressesPerSecond` | 200 / 10 | player | pressing other players' buttons from afar or in a loop |
| `MaxAcceleration`, `MaxRange`, `MaxHoverSpeed`, `MaxCameraDistance` | 10000, 4096, 1000, 4096 | component | physics and reach |
| `MaxChipsPerPlayer` | 32 | player | chips |
| `OpsPerTick` / `SoftOpsPerTick` / `OpsBurst` | 1200 (was 4000) / 500 / 20000 | chip | interpreted work per tick and on average |
| `TimePerRunMs` / `SoftTimePerTickMs` / `TimeBurstMs` | 5 (was 12) / 8 / 1000 | chip | wall-clock time per run and on average. A single long stretch in a run, such as a stall of the server, halts the chip only the third time in a short while. The chip lane always admits one run, so a step's chip time is at most `ServerTimePerTickMs` plus this plus one such stretch |
| `OwnerTimePerTickMs` | 1 (was 8) | player | CPU time of all of one player's chips per tick (applied as set; chat runs, input runs, turns and pasted chips' starts all count) |
| `ServerTimePerTickMs` | 2.5 (was 12) | server | CPU time of every chip per tick (applied as set); chips take turns across owners in a ring that starts each step with the owner after the last one served, and within an owner the least recently run go first |
| `RemovedEventMsPerTick` | 2 | server | chips' `removed` events per step: once spent, the rest of that step's removed chips skip their event |
| `CompilesPerSecond` | 4 | player | compiles from the tool, scripted `reset()` and chips that arrive with a program (paste, dupe, load; a cached program is free) |
| `CompileCacheEntries` | 64 | server | recompiling the same program (pasting many copies compiles once) |
| `ChatRunsPerSpeakerPerSecond` | 2 | speaker | chat spam running other players' chips |
| `MaxHologramsPerChip` / `MaxHologramsPerPlayer` / `MaxHologramsTotal` | 64 / 128 / 4096 | chip / player / server | networked hologram objects |
| `HologramModelLoadsPerTick` / `HologramModelLoadsPerPlayerPerTick` / `HologramModelLoadsServerPerTick` | 4 / 8 / 32 | chip / player / server | model loads |
| `FindsPerSecond`, `MaxFindRange`, `MaxFindResults` | 10, 4096, 64 | chip | find queries (they also use the physics query budget) |
| `MaxChipMemoryCells`, `MaxTimers`, `PrintsPerSecond` | 131072, 32, 4 | chip | memory, timers and chat output |

Earlier local play-mode measurements (one machine, scripts interpreted): an idle tick with about 520 live gates costs 0.26 ms (1.9 ms when every component is swept every tick); 100 idle chips add almost nothing once they sleep (0.17 ms per tick including the sweep, 0.75 ms before chips slept); detaching 200 components costs about 1–2 ms; compiling a small program costs about 0.25–0.6 ms and a cache hit 0.02 ms. The integration scale test's 2000 wired gates tick idle in about 0.4 ms.

With the lanes (same machine): 2000 gates all changing at once settle over 27–79 steps with no step over 2.05 ms of gate time (the largest single item 0.12–0.34 ms), where before one step took up to its old 20 ms budget; 64 chips with a costly `removed` event removed in one call cost 3.1–4.6 ms instead of 60–87 ms (2 events ran, 62 skipped); a 64-member wireless channel emptying at once makes 0 deliveries (nobody is left to reset), where each leaver used to send a reset to every remaining member (about 2000 sends).

**Wires are data.** A wire used to be three networked objects: a `circuit_link` under each root and a beam. Now it is a record on the target component (delivered on the host, drawn on clients from the synced source list), and two wired roots share at most one unnetworked `ManualLink` pair — and only when joints don't already join them. 1,900 wires used to be about 3,800 extra networked link objects plus 1,900 beam components; now they are none of those, with at most one pair (two small unnetworked objects) per root pair — 10 cross-contraption wires make at most 20 pair objects — unnetworked ones, where the old build made 20 networked link objects for the same wires (two per wire) plus a beam component each. Undo is one hidden token per click (never networked, never saved) instead of the networked link pair per wire, and destroying 2,000 wired gates no longer drags thousands of link objects along with them. A burst of wiring doesn't make all its pairs at once: the grouping lane makes a few a step (about 0.25 ms a step plus one pair, and one pair costs about a millisecond and a half — two new objects), so a 64-spoke hub wired in one tick completes its pairs over the next second or so.

## Known limits
Accepted trade-offs, with the reason:
- **Combined inputs.** Only fixed on/off and number inputs support combining Circuit wires. Use Single for automatic types. Use individual connections for these inputs. Match ports cannot replace a combined input.
- **The Circuit wire tool wires Circuit to Circuit only.** Scripts can't find stock components' signal ports (attribute reflection is blocked), so use Sandbox's own link tool between Circuit and stock entities; it works because Circuit's number and on/off ports are real signal ports.
- **Port values aren't saved.** After a duplicate, a save or a Blueprint paste, unwired inputs start at their defaults and wired inputs are pulled fresh from their sources.
- **Catalogue search matches English names.** Scripts can't translate text, so the search compares against English search words kept with each entry (its shown name and common synonyms, such as "join" or "concat" for Join text) and the last part of its phrase key, not the translated titles. A player searching in another language finds entries only by those English words.
- **Secondary (copy settings) isn't rate limited.** It changes only your own tool, on your machine; nothing reaches the server until you place.
- **Chip memory counts a string each time it is stored.** Scripts can't tell one string object from an equal copy, so an array holding the same long string many times counts it many times; counting equal text once would let a chip keep many real copies. A legal chip that keeps one long string in thousands of slots can therefore reach `MaxChipMemoryCells`; server owners can raise that budget in `CircuitChipPolicy`. Data built and thrown away within one tick isn't counted by the memory budget (the size-based op costs and the per-tick ops quota limit it instead).
- **A target finder's outputs can be up to a tenth of a second old** (it looks 10 times a second, so many finders don't each run a physics query every tick).
- **Components nobody owns share one sound rate.** Sound emitters whose owner has left (or that were never owned) count together as one player for `SoundsPerPlayerPerSecond`, so between them they start at most 20 sounds a second. Giving each one its own window would let orphaned emitters escape the per-owner limit.
- **The chip memory walk's time isn't asserted by tests.** The walk after each run is timed into the tick's CPU time, so the soft time quota covers it, but how long it takes depends on the host; the tests check only that its timer is stopped afterwards.
- **Readouts are cut and per watcher.** Wire shows at most `MaxReadoutChars` (256) characters of a component's ports, ending in "…", and only for the aimed or pinned component; a chip's readout starts with its ops and CPU µs. Syncing every readout to everyone cost megabytes a second on a full server.
- **A screen shows its newest content at most 8 times a second.** Faster changes in between are skipped, not queued; a player whose screens send more than `DisplayCharsPerPlayerPerSecond` characters in a second sees updates wait for the next second. Same-colour pixel runs aren't merged into one draw (the look can't be checked by the automated tests).
- **Busy circuits run a tick late under load.** When an owner passes `MaxWorkPerOwnerPerTick` or `MaxWorkMsPerOwnerPerTick` (or the server `MaxWorkPerTick` or `MaxWorkMsPerTick`), the rest of their components evaluate next tick; when chips pass `OwnerTimePerTickMs` or `ServerTimePerTickMs`, their timers and intervals run on a later tick (late, not lost), and input changes and chat lines are handled on the chip's next turn. Within one owner the chips that waited longest go first, so with many busy chips each runs about every (chips / turns per tick) ticks. The time budgets are measured, so how much fits in a tick depends on the host's speed.
- **Components past a component cap stay inert.** One that arrives past `MaxComponentsPerPlayer` or `MaxComponentsTotal` (a Blueprint or Duplicator paste, a save, an owner given afterwards) keeps its place but doesn't evaluate, think, send or count; its readout says "Too many components". It comes alive within a few seconds once there is room. The place tools refuse instead.
- **A held chat line can't be hidden, and only the latest waits.** When a chip's owner has no chip time left, a chat line is held for the chip's next turn; by then the message was already shown, so `hideChat` doesn't apply, and a newer line replaces a held one.
- **Pasted chips may start a few seconds late.** A chip that arrives with a program compiles within its owner's `CompilesPerSecond` and chip time (copies of a program already compiled start at once); the rest wait a tick or more.
- **A full wireless channel leaves radios silent.** Past `MaxMembersPerChannel` a radio or numpad neither hears nor sends on that channel until a member leaves; it gives no error.
- **Lamps and indicators show their newest look at most 10 times a second on average.** A few quick changes show at once (up to 10 in a burst); faster changes after that are skipped, and the level and colour are rounded to 8-bit steps.
- **Sensors keep their last reading when the physics budget is spent.** A ranger, forcer or finder over its owner's or the server's queries this tick keeps its outputs; a chip's find returns an empty array and `findCanQuery()` reads 0. A ranger traces at most 20 times a second, a forcer with Force 0 doesn't trace (its Hit output reads off), a socket looks for plugs 4 times a second, and a finder looks no further than 2048 units.
- **Ownership changes are picked up by the sweep.** Per-owner counts (components, wires, chips) follow an owner given right after placing at once, but a later ownership transfer is noticed when the sweep reaches the component (at most a few seconds on a large server).
- **New Sandbox links on a Circuit output start repeating when the sweep finds them.** A changed value is sent down a new stock Sandbox link at once; repeating an unchanged value every tick (for thrusters) starts when the sweep reaches the component, at most a few seconds on a large server.
- **Wires pasted with Blueprint count toward `MaxWiresPerPlayer` but aren't refused.** The cap is checked when a player wires; a paste brings its wires as they were.
- **Chip sounds reach every client.** They share the owner's and server's sound windows, but aren't filtered by distance (scripts can't pick connections by position cheaply).
- **No per-player ops budget.** Chips are bounded per player and server by CPU time (`OwnerTimePerTickMs`, `ServerTimePerTickMs`), which covers what ops would; a separate `OpsPerPlayerPerTick` wasn't added.
- **A chip's holograms removed by something else count until the chip next runs.** A sleeping chip doesn't check its holograms every tick, so one deleted by cleanup keeps counting toward the caps until the chip wakes.
- **Wire beams and screens draw only within 3000 units of your view** (`CircuitView.DrawDistance`), and never on a dedicated server, so a full map doesn't draw thousands of lines and pixels every frame.
- **Big contraptions settle over several steps.** With the 64-player gate lane (2 ms a step) a change that reaches thousands of gates settles over many steps (2000 gates: 27–79 steps on the test machine) instead of within one; owners are served in turn, so each owner's gates move at the same pace. Hosts with fewer players can raise `MaxWorkMsPerTick`.
- **A gate step can spend the lane plus two items, not one.** The tidy-up sweeps check the lane once per batch of 16 components, so a batch that starts just inside the lane can finish past it (one item), and the step's first evaluation always runs, so time carried in from between steps can slow a step but never stall it (the second). The worst step is therefore `MaxWorkMsPerTick` plus the largest sweep batch plus the largest evaluation; the budget test asserts that bound (`limit + 2 × largest item`), which is wider than the shared acceptance rule of lane plus one item.
- **Chips get less per step by default.** `OpsPerTick` 1200, `TimePerRunMs` 5, `OwnerTimePerTickMs` 1 and `ServerTimePerTickMs` 2.5 (were 4000, 12, 8 and 12) keep a full server smooth; a chip that did more per tick halts with "Tick quota exceeded" or runs less often. Hosts can raise them in `CircuitChipPolicy`.
- **A chip's `removed` event may not run during a mass removal.** When many chips go in one step (a cleanup, an undo, a player leaving), the events share `RemovedEventMsPerTick` (2 ms); the rest of that step's chips are removed without their event. A chip removed on its own always runs it.
- **Wireless resets reach members at the next step.** When a member leaves, the slots it sent go back to their defaults for the remaining members at the next step, once per slot, not at once.
- **Many holograms are destroyed over a few steps.** A chip that clears more than `ImmediateRoots` (8) holograms at once (removed, halted, reset, or deleting in a loop) hands them to the removal queue and nothing is destroyed in that frame, however many chips cleared at once: the step's one removal-lane drain destroys them, at most `RemoveObjectsPerTick` (64) objects a step, so 64 holograms are gone about one step later and every chip that cleared in the same frame shares that cap. They stop counting and can't be found or targeted at once but stay visible until then. Destroy is deferred by the engine, so each step's destroy cost lands at the start of the next frame.
- **Not yet done (planned):** holograms in one networked set instead of a networked object each, budgets that adapt to the measured step time, frame-driven tests of the lanes (the tests drive steps directly), and runs with real joined clients (`-joinlocal`).

## Not automated
These need a person with mouse and keyboard in a real game:
- Connect two parts with Wire. Check the port cards and wire colour. Add a bend on a movable prop, move the prop and check the bend follows. Put Wire away and check that only cables marked **Show cable during play** stay visible. Test cancelling a draft and disconnecting a port.
- A wire's link pair getting its owner before it is network spawned: the test sees both ends owned and enabled afterwards, but can't see the order (read `CircuitWireTool.Link`).
- Wire beams drawing between components and following them as they move; beams on a client that joined later.
- Select a device and a gate directly in **Q → Circuit**. Check the preview on props and world surfaces, secondary copy, Undo, search, headings, selection highlight and both themes.
- Aim at two parts in turn, pin the first and check its values while aiming at the second. Unpin and reopen the menu twice. Check that port rows still respond. Edit one branch of a shared output and verify that the other branches stay connected.
- Driving stock entities through Sandbox's link tool (thruster, light, door) and a button into a gate, in play.
- Clients: readouts and native outputs syncing to a second player; refusal messages appearing.
- Duplicator/save round trip of a wired contraption through Sandbox's UI.
- Tool RPC refusal `not_yours` (aiming at someone else's prop): the host has access to everything, so it can't be triggered in a single-player test.
- Forcers, latches and sockets leaving a second player's props (and that player) alone: tested with a component nobody owns against a prop of yours, since the host has access to everything.
- Try Button and Keypad with Use, both Numpad modes, Seat Controller from a real seat, Camera on a Video Screen, all seven Screen modes, Light and Speaker. Check physics under load and mate a Data Connector Plug with a Socket.
- Confirm the Entities menu has no Circuit entries. Check that Circuit tools are absent from Tools, gates and devices have separate sections under Circuit and that placement and undo work after a script reload.
- The time lanes under real frames: the tests call the step directly and time it, so how a full server feels (frame pacing, catch-up steps, the deferred destroy cost landing next frame) needs a real 64-player session.
- Expression Chip editor: typing in the multi-line editor, inline syntax colours, clicking completions, the problems list and jumping to a line, the sample list, Save/Delete/New in the file library (the open file's accent border and check, the red notice for a bad name or a missing file, the buttons' look), and the tool's primary/secondary/reload input with real traces and its Upload program / Place chip hint (the host halves of upload, check, copy and reset are tested).
- Chips in play: the red error label over a halted chip; `print` reaching the owner's chat and `hint` notices; real chat messages reaching `event chat` and `hideChat` hiding them (the host path is tested with direct calls); holograms drawing on clients (the synced model and colour are tested on the host); sounds being heard; `applyForce` moving props physically over time (the capped force is tested); chip native signals in Sandbox's link tool.
- Copying or uploading to someone else's chip (`not_yours`): the host has access to everything in a single-player test.
- Owner RPCs refusing other clients: the chip tool's `Answer` and `Receive` are `[Rpc.Owner( NetFlags.HostOnly )]`, so another player can't swap your program or fake results; a single-player test has no second client to try.
- Chip editor confirmations: New, opening a file or sample, copying a chip over unsaved changes, and Delete need a second click within 3 seconds (the guard's logic is tested; the notice and clicks aren't).
- Unwiring from a client: right-click reads the host’s synced `WireEnds` for the aimed input or output. If several wires share that port, choose the exact connection in Wire settings.
- A second player's chat reaching another player's chip (and not being hidden by it): a single-player test has one connection, so this is tested with a chip owned by nobody.
- Save a wired Chip, a typed Select gate and a bend on a supporting prop with Blueprint. Restart the map, load the build, paste it and change the copied input. Check the output, move the copied support and undo the paste. Try a mixed unsupported build separately and confirm nothing appears.
- With a guest watching a part in Wire, change an input on the host. Verify the guest sees the new value and that switching away ends the watch.
- Check screen text at close range, then step beyond 500 units. Check a Video Screen as the owner and as a second player. Only the owner should see the picture. Check that disabling either endpoint clears the picture without changing the player’s view.
- Pressing a button from across the map does nothing; pressing it by hand works.
