# Learn Expression Chip scripting

Build a button-operated counter, change how much it counts, then try a spinning hologram and a chat-controlled light. You only need Circuit and a Sandbox session where you can build.

**Expression Chip** runs your program on the host. You write the rules and Circuit turns your input and output names into ports. The language is inspired by Wiremod Expression 2. If you already write E2, check the [compatibility notes](Chip.md#differences-from-expression-2) before porting a program.

[Build a counter](#build-a-counter) · [Read the code](#read-the-code) · [Change the program](#change-the-program) · [Try a hologram](#try-a-hologram) · [Control a light from chat](#control-a-light-from-chat) · [Troubleshooting](#troubleshooting) · [Language reference](Chip.md)

## Build a counter

Each press adds one. Holding the button down should leave the count steady.

1. Open **Q → Circuit → Button**. Leave **Toggle** off, close the menu and left-click to place a button.
2. Open **Q → Circuit → Expression chip**. Under **Samples and saved programs**, choose **Counter**, or paste the complete program below into **Program**. Save any work you want to keep before switching samples.
3. Select **Check**. Look for **No problems found**. If a problem appears, click it to jump to that line.
4. Enter `lessons/counter` in **File name** and select **Save**. Close the menu and left-click a clear surface near the button to place the chip.
5. Select **Q → Circuit → Wire**. Click **Out** on the button, then **Up** on the chip.
6. Aim Wire at the chip. In its settings choose **Pin** and turn off **Follow aim**. Keep Wire equipped. Aim at the button and press **Use** twice, releasing it each time. Check **Count** in Wire settings. It should read **2**.

```text
@name Counter
@inputs Up Down Reset
@outputs Count

# ~Up is true when this run happened because Up changed.
if (~Up & Up) { Count++ }
if (~Down & Down) { Count-- }
if (~Reset & Reset) { Count = 0 }
```

![The Circuit tab with Counter open in the Expression chip editor. Check and Save sit above the code, with three samples below.](ExpressionEditor.png)

### Add controls and a display

Place two more momentary buttons and a **Screen** in **Gauge** mode. Set the gauge range to 0–10. Make these connections with **Wire**.

| From | To | What to try |
| --- | --- | --- |
| First Button → Out | Counter → Up | Two presses take the count from 0 to 2. |
| Second Button → Out | Counter → Down | One press takes it from 2 to 1. |
| Third Button → Out | Counter → Reset | One press returns it to 0. |
| Counter → Count | Screen → Value | The gauge follows the count. |

The gauge range only controls the display. The program still lets you count below zero or above ten.

## Read the code

The lines beginning with `@` describe the chip. The lines beginning with `#` in this example are comments. A variable name starts with a capital letter. Here all four ports carry numbers because we left out the type.

- `@name Counter` gives the placed chip a name.
- `@inputs Up Down Reset` creates three read-only inputs. An unwired number starts at zero.
- `@outputs Count` creates an output. An output remembers its last value between runs, so the next press can add to it.
- `if (condition) { action }` runs the action when the condition is true. Zero is false. A nonzero number is true.
- `Count++` adds one, `Count--` subtracts one and `Count = 0` assigns zero.

### Why check Up twice?

The main program runs at startup and, by default, whenever an input changes. A button changes on both press and release. In `~Up & Up`, the first part asks whether **Up** caused this run. The second asks whether the button is down now. The `&` requires both.

| What happened | `~Up` | `Up` | Add one? |
| --- | --- | --- | --- |
| Press Up | 1 | 1 | Yes |
| Release Up | 1 | 0 | No |
| Press Down while holding Up | 0 | 1 | No |

If you wrote only `if (Up)`, pressing Down while holding Up would also add one. If you wrote only `if (~Up)`, releasing Up would add another one.

## Change the program

Make the Up button add five while Down still subtracts one.

1. Equip **Expression chip**. Right-click your chip to copy its current program into the editor. Save a copy as `lessons/counter-five`.
2. Replace just the first `if` line with the following line.

```text
if (~Up & Up) { Count += 5 }
```

3. Select **Check**, then **Save**. Aim at the **existing chip** and left-click when the hint says **Upload program**.
4. Press Reset, Up, then Down. The count should go from **0 → 5 → 4**.

**Save** writes to your library. **Upload program** changes the running chip. **Place chip** creates another one. Press **Reload** while aiming at a chip to restart its current program and clear its stored state.

> **Protect your wiring.** Changing only the arithmetic keeps the wires. Renaming, reordering, adding, removing or retyping ports, or changing their direction, triggers a review. Confirming removes **all** the chip’s connections, even those on unchanged ports. Choose **Cancel** to keep the old program and wiring. To accept the reset, repeat the same upload on the same chip within 10 seconds.

For private memory, declare a variable with `@persist`. Use it when the program needs to remember a value that other parts don’t need as a port. A plain variable normally starts fresh each run.

## Try a hologram

Choose **Hologram Spinner** in the editor and place it on a **new** surface. A blue cube should spin above the chip. Unlike the counter, this sample needs to keep moving while its inputs stay still.

```text
@name Hologram Spinner
@inputs Speed
@outputs Angle
@persist Height

if (first()) {
    Height = 40
    holoCreate(1, entity():pos() + vec(0, 0, Height), vec(0.5, 0.5, 0.5), ang(), vec(0, 150, 255), "cube")
    runOnTick(1)
}

Angle = (Angle + (Speed ?: 90) * tickInterval()) % 360
holoPos(1, entity():pos() + vec(0, 0, Height))
holoAng(1, ang(0, Angle, 0))
```

- `first()` runs the setup block once per start. It sets the height, creates hologram 1 and requests a run each tick.
- `entity():pos()` reads the chip’s position. Adding `vec(0, 0, Height)` moves the cube upward.
- `Speed ?: 90` uses 90 degrees per second when Speed is zero. Multiplying by `tickInterval()` turns that speed into the angle to add this tick. `% 360` wraps each turn.
- `holoPos` and `holoAng` update the same cube. The program only creates it once.

Try wiring a **Constant** set to `45` into **Speed**. One revolution now takes about eight seconds. Try `-45` to reverse it. To make zero stop the cube, replace `(Speed ?: 90)` with `Speed` and upload the change.

## Control a light from chat

Place the **Chat Command** sample on a new chip. Place a **Light** with **Cast Light** enabled and wire the chip’s **Light** output to the Light’s **On** input.

| Type in chat as the chip owner | Expected result |
| --- | --- |
| `!on` | The light turns on and you see “Light on”. |
| `!off` | The light turns off. |
| `!say hello world` | The chip’s **Said** output contains `hello world`. Inspect it with Wire. |

<details>
<summary>Show the complete Chat Command program</summary>

```text
@name Chat Command
@outputs Light Said:string

event chat(Who:entity, Text:string, Team:number) {
    if (Who != owner()) { exit() }

    local Words = Text:lower():explode(" ")
    switch (Words[1, string]) {
        case "!on",
            Light = 1
            hideChat(1)
            print("Light on")
            break
        case "!off",
            Light = 0
            hideChat(1)
            print("Light off")
            break
        case "!say",
            Said = Text:sub(6)
            hideChat(1)
            break
    }
}
```

</details>

Open the sample and find `event chat(Who:entity, Text:string, Team:number)`. This block runs when a player chats. `if (Who != owner()) { exit() }` ignores other players. s’s chat messages and leaves ordinary conversation alone.

Notice `@outputs Light Said:string`. **Light** is a number and **Said** is text. When wiring, choose a destination that accepts that type.

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| A button counts every other press | Turn **Toggle** off. The counter increments when the signal changes to on. |
| Count changes but the gauge stays still | Check **Count → Value** and the gauge range. Read the raw number with Wire. |
| The editor reports an error | Click the first problem, check capitalization, braces and input types, then select **Check** again. Use `==` to compare values and `=` to assign one. |
| The chip still runs the previous version | Upload to the existing chip after saving. Right-click it to read back what it runs. Save any pending edits first. |
| A warning says connections will be removed | Cancel and compare the port declarations with the running version, including their order. |
| A chip halts | Read the reason above it. Move one-time setup inside `if (first())`, avoid unbounded loops and only request tick updates when needed. Fix the program and upload it. |

Continue with [variables and operators](Chip.md#variables), [functions](Chip.md#functions), [events and timers](Chip.md#events-and-run-causes), [sharing code with includes](Chip.md#include-and-files), [limits](Chip.md#limits) or the [function reference](Chip.md#function-reference).
