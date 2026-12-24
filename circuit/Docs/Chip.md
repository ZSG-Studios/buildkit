# Expression Chip

The Expression Chip runs small programs on the host, written in a language that follows
Wiremod's Expression 2. A chip's `@inputs` and `@outputs` are real Circuit ports, so it wires
like any gate. This page is the language guide and the full function reference.

**[Start with the illustrated Expression Chip tutorial](LearnExpression.md)** for a wired counter, a spinning hologram and a chat-controlled light.

[Quick start](#quick-start) · [Directives](#directives) · [Types](#types) ·
[Variables](#variables) · [Operators](#operators) · [Statements](#statements) ·
[Functions](#functions) · [Events and run causes](#events-and-run-causes) ·
[#include and files](#include-and-files) · [Limits](#limits) · [Samples](#samples) ·
[Function reference](#function-reference) · [Differences from Expression 2](#differences-from-expression-2)

## Quick start

1. Open **Q → Circuit → Expression chip**. The settings panel is the editor.
2. Write a program, or pick a sample from the list. **Check** compiles it on the host and lists
   problems with their line numbers; click one to jump to it.
3. Primary fire on a surface places a chip running the program. Primary fire on one of your
   chips uploads the program to it. Code-only changes keep the wiring. Changing a port’s name,
   direction, order or type, or adding or removing a port, requires confirmation. Confirming
   disconnects **every wire on that chip**. [Review the upload steps](LearnExpression.md#change-the-program).
4. Secondary fire on a chip copies its program into the editor. Reload restarts a chip (clears
   a halt and resets its `@persist` values).
5. **Save** stores the program under a name in your data folder (`circuit/chips/`); use `/` for
   folders (`lib/math`). Saved files can be `#include`d by other programs.

```
@name Blinker
@outputs Light
@persist On

interval(500)      # run again in half a second
On = !On
Light = On
```

## Directives

Directives go at the top of the chip's own source, one per line.

| Directive | Meaning |
| --- | --- |
| `@name Text` | The chip's name (`ChipName` on the component) |
| `@inputs A B:number Pos:vector [X Y]:string` | Input ports. Untyped names are numbers; `[X Y]:type` types several |
| `@outputs ...` | Output ports, same syntax |
| `@persist ...` | Variables kept between runs (not ports) |
| `@trigger all` / `@trigger none` / `@trigger A B` | Which input changes run the main body (default: all) |
| `@strict` | Plain globals keep their values between runs too |
| `@model`, `@autoupdate` | Accepted and ignored (Expression 2 compatibility) |

Separate names with spaces or commas. Port names ignore case, so `Ab` and `AB` are one name. A
chip can have 64 inputs and 64 outputs. The editor lists the ports of your program under **Ports**,
and **Add input** / **Add output** write them into these lines for you. While holding the chip tool,
the HUD shows the ports of the chip you aim at.

Port types: `number`, `bool`, `string`, `vector`, `angle`, `entity`, `array`, `table` (also `normal`
for number). Number inputs and outputs also appear as native Sandbox signals (`In1`..`In8`,
`Out1`..`Out8`, in declaration order), so a chip can drive and read Sandbox's own wiring.

## Types

| Type | Literal / constructor | Default |
| --- | --- | --- |
| number | `1`, `-2.5`, `0x1F`, `1e3` | 0 |
| string | `"text"` with `\n \t \" \\` escapes | `""` |
| vector | `vec(X, Y, Z)` | `vec(0, 0, 0)` |
| angle | `ang(Pitch, Yaw, Roll)` | `ang(0, 0, 0)` |
| entity | `entity()`, `owner()`, `noentity()` | no entity |
| array | `array(1, "a", vec())` | empty |
| table | `table()` | empty |

Numbers are doubles; there is no separate boolean - 0 is false, anything else is true, and
comparisons give 0 or 1. Arrays and tables are shared by reference (like Expression 2); use
`:clone()` for a copy. Read typed items with `A[I, number]` / `T["key", string]` and write
them with `A[I, number] = 5`. `S[N]` gives the N-th character of a string.

## Variables

Names start with a capital letter (`Count`, `Pos2`). A variable gets its type from its first
assignment and keeps it: `X = 1` then `X = "a"` is an error.

- **Inputs** are read-only, **outputs** are written to set the port, **persists** keep their
  values between runs.
- **Plain globals** (assigned without a directive) start fresh on every run unless `@strict`.
- `local X = 1` makes a variable that lives until the end of its block. Function parameters
  and locals never leak.
- `$X` is the change of an input, output or persist since the last run; `~X` is 1 when this
  run happened because input X changed; `->X` is 1 when port X is wired.

## Operators

Lowest precedence first:

| Operators | Meaning |
| --- | --- |
| `A ? B : C`, `A ?: B` | Conditional; `A ?: B` is A when A is true, else B |
| `\|`, `\|\|` | Or (both short-circuit) |
| `&`, `&&` | And (both short-circuit) |
| `\|\|\|`, `^^`, `&&&` | Bitwise or, xor, and |
| `==`, `!=` | Equality (any type) |
| `<`, `>`, `<=`, `>=` | Comparison (numbers) |
| `<<`, `>>` | Bit shifts |
| `+`, `-` | Add, subtract; `+` also joins strings (`"a" + 1` is `"a1"`) |
| `*`, `/`, `%` | Multiply, divide, modulo (`%` has the divisor's sign) |
| `-A`, `!A`, `+A` | Negate, not, plus |
| `A ^ B` | Power (right to left) |
| `A:f()`, `A[I, type]` | Method call, index |

Vectors take `+ - * /` with vectors (per component) and numbers; angles take `+ -` with
angles and `* /` with numbers. Assignment forms: `=`, `+=`, `-=`, `*=`, `/=`, `%=`, `^=`,
`X++`, `X--`, chained `A = B = 3`.

## Statements

```
if (X > 1) { ... } elseif (X < 0) { ... } else { ... }
while (I < 10) { I++ }
do { I++ } while (I < 10)
for (I = 1, 10) { ... }            # inclusive; for (I = 10, 1, -1) counts down
foreach (K, V:number = Array) { }  # K is the index; items of other types are skipped
foreach (K:string, V:vector = Table) { }
switch (X) { case 1, ... break  case 2, ...  default, ... }   # cases fall through until break
break   continue   return   exit()
```

Comments are `# to the end of the line` and `#[ block ]#`. Statements may be separated by
newlines, spaces or commas.

## Functions

```
function number twice(X) { return X * 2 }           # untyped parameters are numbers
function string greet(Name:string) { return "Hi " + Name }
function void shout(S:string) { print(S:upper()) }   # "void" may be left out
function number vector:sum() { return This:x() + This:y() + This:z() }   # a method; the receiver is This
```

Functions can be declared anywhere (they are hoisted), overloaded by parameter types, and
can call themselves; recursion is limited (see [Limits](#limits)). A function can't be named
like a built-in function with the same parameters, and its return type is checked.

## Events and run causes

The **main body** (everything outside functions and events) runs when the chip starts, when a
trigger input changes, when the `interval` or a `timer` is due, every tick with
`runOnTick(1)`, and for chat with `runOnChat(1)`. Helpers tell you why it ran: `first()`,
`duped()`, `inputClk()`, `~Input`, `clk()`, `clk("name")`, `tickClk()`, `chatClk()`.

Events run their own block instead of the main body:

| Event | Runs |
| --- | --- |
| `event tick() { }` | Every tick |
| `event input(Name:string) { }` | When an input changes (after the main body) |
| `event chat(Player:entity, Message:string, Team:number) { }` | For every chat message from a player with a pawn; `hideChat(1)` hides it if the owner said it |
| `event removed(Resetting:number) { }` | When the chip is removed, reset or reprogrammed |

## #include and files

If you have unsaved changes, repeat **New**, opening a different program or copying a chip
within three seconds to confirm. Editing the draft after the warning requires a fresh
confirmation. **Delete** always asks for a second click.

`#include "lib/math"` pulls in the saved file `lib/math` from your library. Included files may
declare functions and statements (which run where the include is) and may include other files,
but may not have directives. The editor sends a program together with every file it includes,
so the chip keeps working after you change or delete the files; a chip copied with secondary
fire brings its included files into the editor too. Errors inside an included file name that
file and its line.

Files are plain text under `FileSystem.Data/circuit/chips/` with a `.txt` extension. Names use
letters, digits, spaces, `-` and `_`; `/` separates folders.

## Limits

Every limit is a field of `CircuitChipPolicy` on the host (defaults shown). The defaults are sized for 64 players sharing one host (Buildkit's 8 ms a step, 40% of a 20 ms step); a host with fewer players can raise the time and ops limits.

| Limit | Default | When it's passed |
| --- | --- | --- |
| `OpsPerTick` | 1200 ops (was 4000) | Ops in one tick (every run together); the chip halts with "Tick quota exceeded" |
| `SoftOpsPerTick` / `OpsBurst` | 500 / 20000 | Ops over the soft average build a debt; past the burst the chip halts |
| `TimePerRunMs` | 5 ms (was 12) | Wall-clock time of one run (main body or one event); the chip halts with "Run time quota exceeded". A stall of the host counts too, so a run that is over only because of one long stretch between two time checks goes on; the third such run halts the chip, and one is forgiven after 500 ticks (about 10 s) without another. It also bounds the one run the chip lane always admits: a step's chip time is at most `ServerTimePerTickMs` plus this plus one such stretch |
| `SoftTimePerTickMs` / `TimeBurstMs` | 8 / 1000 ms | Like the soft ops quota, for the time runs take; one stretch between two time checks adds at most 100 ms |
| `OwnerTimePerTickMs` | 1 ms (was 8) | CPU time all of one player's chips may use for tick work, input runs, chat runs and starts in one tick (applied as set: a larger `SoftTimePerTickMs` doesn't raise it). Past it their other chips wait for a later tick: timers and intervals run late, not lost, and an input change or the latest chat line is handled on the chip's next turn |
| `ServerTimePerTickMs` | 2.5 ms (was 12) | The same for every chip on the server (applied as set); turns go one chip per player round a ring of owners that starts each step with the owner after the last one served, so no player's chips always go first, and within a player the chips that waited longest go first, so each busy chip runs about every (chips / turns per tick) ticks |
| `RemovedEventMsPerTick` | 2 ms | Time every chip's `removed` event may use in one step. When many chips go at once (a cleanup, an undo, a player leaving) the rest of that step's chips are removed without running their event; a chip removed on its own always runs it |
| (the error label) | — | The red error line over a halted chip is drawn only where there is a view (within 3000 units of the camera, never on a dedicated server) and hides, rather than disappears, past the edge of that range |
| `MaxCallDepth` | 32 | Function calls nested deeper halt the chip |
| `MaxSourceChars` | 65536 | Upload refused (source plus includes) |
| `CompilesPerSecond` | 4 | Checks, uploads and resets per player per second; more are refused (`Slow down a little`). `reset()` from a program counts too: past it the restart waits for a later tick, and so does a chip that arrives with a program (pasted, duplicated, loaded) unless its program is already cached. A scripted restart keeps the soft quota debts; the tool's reset clears them |
| `CompileCacheEntries` | 64 | Programs the host keeps compiled by their exact source and includes, so many copies of one chip compile once |
| `ChunkChars` | 15000 | Characters in one upload or copy chunk. The host shares its value (and `ChunksPerSecond` and the chunk count) with each player's tool, so clients cut and pace uploads to the host's limits |
| `ChunksPerSecond` | 24 | Upload chunks and copies (secondary fire) per player per second; more spoil the upload, or refuse the copy |
| `MaxIncludes` | 16 | Compile error |
| `MaxStringLength` | 16384 | The chip halts |
| `MaxCollectionItems` | 4096 | Arrays and tables stop growing; extra items are dropped without an error |
| `MaxChipMemoryCells` | 131072 | Data the chip keeps between runs (globals, `$X` and `changed()` values): one cell per array or table entry, one per string plus one per 16 characters (an array or table stored many times counts once; a string counts each time it is stored, because scripts can't tell one string object from an equal copy). Over it the chip halts with "Memory quota exceeded" |
| `MaxTimers` | 32 | The chip halts |
| `MaxChipsPerPlayer` | 32 | Upload refused; pasted chips over it don't start |
| `MaxHologramsPerChip` / `MaxHologramsPerPlayer` / `MaxHologramsTotal` | 64 / 128 / 4096 | `holoCreate` makes nothing (the total is for every chip on the server) |
| `HologramCreatesPerTick` | 10 | `holoCreate` makes nothing until next tick |
| `HologramModelLoadsPerTick` | 4 | Models a chip hasn't used before load at most this many a tick; others are refused until next tick (built-in shapes are free) |
| `HologramModelLoadsPerPlayerPerTick` | 8 | The same, for all of one player's chips together |
| `HologramModelLoadsServerPerTick` | 32 | The same, for every chip on the server |
| `AllowAnyHologramModel` | true | When false only cube, sphere and plane work |
| `HideOthersChat` | false | When false `hideChat` only hides the chip owner's own lines |
| `ChatRunsPerSpeakerPerSecond` | 2 | Chat lines from one player that reach chips per second; later lines reach no chip |
| `MaxHologramScale` / `MaxHologramDistance` | 50 / 8192 | Clamped |
| `MaxAcceleration` | 10000 | Forces are capped at this × mass |
| `MaxFindRange` / `MaxFindResults` / `FindsPerSecond` | 4096 / 64 / 10 | Clamped / cut / empty result. `findInSphere` and `findInBox` also count against the owner's and server's physics queries per tick (`PhysicsQueriesPerOwnerPerTick`, `PhysicsQueriesPerTick` in `CircuitPolicy`); over them they return an empty array and `findCanQuery()` reads 0. A find costs one op per 16 objects it touched, plus one per result |
| `SoundsPerSecond`, `PrintsPerSecond` | 4, 4 | Extra calls do nothing. `soundPlay` also shares the owner's and server's sound windows with sound emitters (`SoundsPerPlayerPerSecond`, `SoundsPerSecondTotal`) |
| `MaxPrintLength` | 256 | Text is cut |

Building data costs ops in proportion to its size, on top of the call's own cost: array and
table `clone`, array `reverse` and `add`, table `keys` and writing past an array's end cost one
op per 16 entries; joining strings with `+`, `concat`, `repeat`, `replace`, `format`, `explode`
and the string functions that return a new string (`upper`, `lower`, `sub`, `left`, `right`,
`trim*`, `reverse`) cost one op per 64 characters. A string that would be longer than
`MaxStringLength` is refused before it is built.

A chip that halts shows its error in red above it and stops running until it is reset or
reprogrammed; other chips and the server keep running. Programs are also limited in how deeply
expressions and blocks may nest (the host's own call depth), which only matters for very
unusual code: "The program is nested too deeply".

A chip with nothing to do (no interval, timer, `runOnTick` or tick event, nothing spent lately)
costs the host nothing per tick until an input, a chat line or a reset wakes it. Wire
shows a chip's ops and CPU time for its last tick at the start of its readout.

## Samples

The editor's sample list has three programs (also used by the tests), plus **Voice Controls** on a
server with the voice adapter. The three:

- **Counter** - `Up`, `Down` and `Reset` inputs, a `Count` output. Wire buttons to it.
- **Hologram Spinner** - a hologram above the chip spinning at `Speed` degrees per second.
- **Chat Command** - its owner types `!on`, `!off` or `!say text` in chat; the command is
  hidden and sets the `Light` and `Said` outputs.

## Function reference

`type name(params)` is a function, `type receiver:name(params)` a method called as
`Value:name(...)`. `...` takes any number of values of any type. Functions that act on the
world only affect things the chip's owner may change.

### core

| Function | What it does |
| --- | --- |
| `number first()` | 1 on the chip's first run (placed, pasted, reset or reprogrammed) |
| `number duped()` | 1 on the first run of a chip that was pasted or loaded from a save |
| `number inputClk()` | 1 when this run happened because an input changed |
| `void exit()` | Ends this run at once (the chip keeps running) |
| `void error(string)` | Halts the chip with "Error: message" |
| `void reset()` | Restarts the chip from scratch on the next tick |
| `number ops()` | Ops spent so far this tick |
| `number opsLeft()` | Ops left before the hard per-tick quota |
| `number maxOps()` | The hard per-tick ops quota |
| `number softOps()` | The soft (average) per-tick ops quota |
| `number cpuUsage()` | CPU time used this tick, in microseconds |
| `number perf()` | 1 while the chip is comfortably inside its quotas |
| `string toString(number)` | The value as text |
| `string toString(string)` | The value as text |
| `string toString(vector)` | The value as text |
| `string toString(angle)` | The value as text |
| `string toString(entity)` | The value as text |
| `string number:toString()` | The value as text |
| `string vector:toString()` | The value as text |
| `string angle:toString()` | The value as text |
| `string entity:toString()` | The value as text |

### number

| Function | What it does |
| --- | --- |
| `number abs(number)` | Absolute value |
| `number ceil(number)` | Round up |
| `number floor(number)` | Round down |
| `number round(number)` | Round half away from zero (optionally to N decimals) |
| `number round(number, number)` | Round half away from zero (optionally to N decimals) |
| `number int(number)` | Drop the fraction (towards zero) |
| `number frac(number)` | The fraction part |
| `number sqrt(number)` | Square root |
| `number cbrt(number)` | Cube root |
| `number exp(number)` | e to the power |
| `number ln(number)` | Natural log |
| `number log2(number)` | Log base 2 |
| `number log10(number)` | Log base 10 |
| `number log(number, number)` | Log in any base: log(X, Base) |
| `number mod(number, number)` | Remainder with the divisor's sign |
| `number min(number, number)` | The smaller of two or three |
| `number min(number, number, number)` | The smaller of two or three |
| `number max(number, number)` | The larger of two or three |
| `number max(number, number, number)` | The larger of two or three |
| `number clamp(number, number, number)` | Value kept between Min and Max (per component for vectors) |
| `number inrange(number, number, number)` | 1 when Min <= Value <= Max |
| `number sign(number)` | -1, 0 or 1 |
| `number lerp(number, number, number)` | Linear blend: lerp(From, To, Fraction) |
| `number isnan(number)` | 1 for NaN |
| `number isinf(number)` | 1 for an infinity |
| `number pi()` | 3.14159... |
| `number e()` | 2.71828... |
| `number inf()` | Infinity |
| `number toRad(number)` | Degrees to radians |
| `number toDeg(number)` | Radians to degrees |
| `number sin(number)` | Sine (degrees) |
| `number cos(number)` | Cosine (degrees) |
| `number tan(number)` | Tangent (degrees) |
| `number asin(number)` | Arc sine, in degrees |
| `number acos(number)` | Arc cosine, in degrees |
| `number atan(number)` | Arc tangent, in degrees; atan(Y, X) uses both signs |
| `number atan(number, number)` | Arc tangent, in degrees; atan(Y, X) uses both signs |
| `number sinr(number)` | Sine (radians) |
| `number cosr(number)` | Cosine (radians) |
| `number tanr(number)` | Tangent (radians) |
| `number asinr(number)` | Arc sine, in radians |
| `number acosr(number)` | Arc cosine, in radians |
| `number atanr(number)` | Arc tangent, in radians; atanr(Y, X) uses both signs |
| `number atanr(number, number)` | Arc tangent, in radians; atanr(Y, X) uses both signs |
| `number sinh(number)` | Hyperbolic sine |
| `number cosh(number)` | Hyperbolic cosine |
| `number tanh(number)` | Hyperbolic tangent |
| `number random()` | Random in [0, 1), [0, Max) or [Min, Max) |
| `number random(number)` | Random in [0, 1), [0, Max) or [Min, Max) |
| `number random(number, number)` | Random in [0, 1), [0, Max) or [Min, Max) |
| `number randint(number)` | Random whole number in 1..Max or Min..Max |
| `number randint(number, number)` | Random whole number in 1..Max or Min..Max |
| `number bAnd(number, number)` | Bitwise and (whole numbers) |
| `number bOr(number, number)` | Bitwise or |
| `number bXor(number, number)` | Bitwise exclusive or |
| `number bNot(number)` | Bitwise not |
| `number bShl(number, number)` | Shift left |
| `number bShr(number, number)` | Shift right |

### string

| Function | What it does |
| --- | --- |
| `number string:length()` | Number of characters |
| `string string:upper()` | Upper case |
| `string string:lower()` | Lower case |
| `string string:sub(number)` | Characters Start..End (1-based, inclusive; negative counts from the end) |
| `string string:sub(number, number)` | Characters Start..End (1-based, inclusive; negative counts from the end) |
| `string string:left(number)` | The first N characters |
| `string string:right(number)` | The last N characters |
| `string string:index(number)` | The character at a position ("" outside) |
| `number string:find(string)` | Position of the first match (from Start), 0 when none |
| `number string:find(string, number)` | Position of the first match (from Start), 0 when none |
| `string string:replace(string, string)` | Every match replaced |
| `string string:trim()` | Spaces removed from both ends |
| `string string:trimLeft()` | Spaces removed from the start |
| `string string:trimRight()` | Spaces removed from the end |
| `string string:reverse()` | Reversed |
| `string string:repeat(number)` | Repeated N times |
| `array string:explode(string)` | Split by a separator into an array of strings |
| `number string:startsWith(string)` | 1 when it starts with the text |
| `number string:endsWith(string)` | 1 when it ends with the text |
| `number string:toNumber()` | Parsed as a number (optionally in a base 2..36), 0 when it isn't one |
| `number string:toNumber(number)` | Parsed as a number (optionally in a base 2..36), 0 when it isn't one |
| `number string:toByte()` | The character code at a position (-1 when outside) |
| `number string:toByte(number)` | The character code at a position (-1 when outside) |
| `number toNumber(string)` | Parsed as a number (optionally in a base 2..36), 0 when it isn't one |
| `string toChar(number)` | The character with this code |
| `number toByte(string)` | The character code at a position (-1 when outside) |
| `string format(string, ...)` | printf-style: %s %d %i %f %x %X %g %%, with - 0 width .precision |

### vector

| Function | What it does |
| --- | --- |
| `vector vec()` | A vector: vec(), vec(N), vec(X, Y, Z), vec(Angle) (copies pitch, yaw, roll) |
| `vector vec(number)` | A vector: vec(), vec(N), vec(X, Y, Z), vec(Angle) (copies pitch, yaw, roll) |
| `vector vec(number, number, number)` | A vector: vec(), vec(N), vec(X, Y, Z), vec(Angle) (copies pitch, yaw, roll) |
| `vector vec(angle)` | A vector: vec(), vec(N), vec(X, Y, Z), vec(Angle) (copies pitch, yaw, roll) |
| `number vector:x()` | X component |
| `number vector:y()` | Y component |
| `number vector:z()` | Z component |
| `vector vector:setX(number)` | Copy with X changed |
| `vector vector:setY(number)` | Copy with Y changed |
| `vector vector:setZ(number)` | Copy with Z changed |
| `number vector:length()` | Length of the vector |
| `number vector:length2()` | Squared length |
| `number vector:distance(vector)` | Distance to another vector |
| `number vector:distance2(vector)` | Squared distance |
| `vector vector:normalized()` | Unit vector (zero stays zero) |
| `number vector:dot(vector)` | Dot product |
| `vector vector:cross(vector)` | Cross product |
| `vector vector:rotate(angle)` | Rotated by an angle |
| `angle vector:toAngle()` | The direction as an angle |
| `vector vector:round()` | Round half away from zero (optionally to N decimals) |
| `vector vector:round(number)` | Round half away from zero (optionally to N decimals) |
| `vector round(vector)` | Round half away from zero (optionally to N decimals) |
| `vector clamp(vector, vector, vector)` | Value kept between Min and Max (per component for vectors) |
| `vector lerp(vector, vector, number)` | Linear blend: lerp(From, To, Fraction) |

### angle

| Function | What it does |
| --- | --- |
| `angle ang()` | An angle: ang(), ang(N), ang(Pitch, Yaw, Roll), ang(Vector) (copies x, y, z) |
| `angle ang(number)` | An angle: ang(), ang(N), ang(Pitch, Yaw, Roll), ang(Vector) (copies x, y, z) |
| `angle ang(number, number, number)` | An angle: ang(), ang(N), ang(Pitch, Yaw, Roll), ang(Vector) (copies x, y, z) |
| `angle ang(vector)` | An angle: ang(), ang(N), ang(Pitch, Yaw, Roll), ang(Vector) (copies x, y, z) |
| `number angle:pitch()` | Pitch |
| `number angle:yaw()` | Yaw |
| `number angle:roll()` | Roll |
| `angle angle:setPitch(number)` | Copy with pitch changed |
| `angle angle:setYaw(number)` | Copy with yaw changed |
| `angle angle:setRoll(number)` | Copy with roll changed |
| `vector angle:forward()` | Forward direction |
| `vector angle:right()` | Right direction |
| `vector angle:up()` | Up direction |
| `angle angle:rotate(angle)` | Rotated by an angle |
| `angle angle:round()` | Round half away from zero (optionally to N decimals) |
| `vector angle:toVector()` | Pitch, yaw, roll as a vector |
| `angle angnorm(angle)` | Normalised to -180..180 |
| `number angnorm(number)` | Normalised to -180..180 |

### array

| Function | What it does |
| --- | --- |
| `array array(...)` | A new array of the given values |
| `void array:pushNumber(number)` | Add to the end (pushNumber, pushString, ...) |
| `number array:popNumber()` | Remove and return the last item (popNumber, ...) |
| `number array:number(number)` | Read the item at an index or key as that type (the default when it holds another type) |
| `void array:setNumber(number, number)` | Set the item at an index, growing the array (setNumber, ...) |
| `void array:insertNumber(number, number)` | Insert at an index (insertNumber, ...) |
| `number array:removeNumber(number)` | Remove the item at an index or key |
| `void array:pushString(string)` | Add to the end (pushNumber, pushString, ...) |
| `string array:popString()` | Remove and return the last item (popNumber, ...) |
| `string array:string(number)` | Read the item at an index or key as that type (the default when it holds another type) |
| `void array:setString(number, string)` | Set the item at an index, growing the array (setNumber, ...) |
| `void array:insertString(number, string)` | Insert at an index (insertNumber, ...) |
| `string array:removeString(number)` | Remove the item at an index or key |
| `void array:pushVector(vector)` | Add to the end (pushNumber, pushString, ...) |
| `vector array:popVector()` | Remove and return the last item (popNumber, ...) |
| `vector array:vector(number)` | Read the item at an index or key as that type (the default when it holds another type) |
| `void array:setVector(number, vector)` | Set the item at an index, growing the array (setNumber, ...) |
| `void array:insertVector(number, vector)` | Insert at an index (insertNumber, ...) |
| `vector array:removeVector(number)` | Remove the item at an index or key |
| `void array:pushAngle(angle)` | Add to the end (pushNumber, pushString, ...) |
| `angle array:popAngle()` | Remove and return the last item (popNumber, ...) |
| `angle array:angle(number)` | Read the item at an index or key as that type (the default when it holds another type) |
| `void array:setAngle(number, angle)` | Set the item at an index, growing the array (setNumber, ...) |
| `void array:insertAngle(number, angle)` | Insert at an index (insertNumber, ...) |
| `angle array:removeAngle(number)` | Remove the item at an index or key |
| `void array:pushEntity(entity)` | Add to the end (pushNumber, pushString, ...) |
| `entity array:popEntity()` | Remove and return the last item (popNumber, ...) |
| `entity array:entity(number)` | Read the item at an index or key as that type (the default when it holds another type) |
| `void array:setEntity(number, entity)` | Set the item at an index, growing the array (setNumber, ...) |
| `void array:insertEntity(number, entity)` | Insert at an index (insertNumber, ...) |
| `entity array:removeEntity(number)` | Remove the item at an index or key |
| `number array:count()` | Number of items |
| `void array:clear()` | Remove every item |
| `number array:exists(number)` | 1 when the index or key holds a value |
| `void array:remove(number)` | Remove the item at an index or key |
| `array array:clone()` | An independent copy (one level) |
| `array array:add(array)` | A new array: this followed by another |
| `array array:reverse()` | Reversed |
| `string array:concat()` | Items joined as text (with an optional separator) |
| `string array:concat(string)` | Items joined as text (with an optional separator) |
| `number array:sum()` | Sum of the number items |
| `number array:min()` | The smallest number item (0 when there are none) |
| `number array:max()` | The largest number item (0 when there are none) |

### table

| Function | What it does |
| --- | --- |
| `table table()` | A new empty table |
| `number table:number(string)` | Read the item at an index or key as that type (the default when it holds another type) |
| `void table:setNumber(string, number)` | Set the item at an index, growing the array (setNumber, ...) |
| `number table:number(number)` | Read the item at an index or key as that type (the default when it holds another type) |
| `void table:setNumber(number, number)` | Set the item at an index, growing the array (setNumber, ...) |
| `string table:string(string)` | Read the item at an index or key as that type (the default when it holds another type) |
| `void table:setString(string, string)` | Set the item at an index, growing the array (setNumber, ...) |
| `string table:string(number)` | Read the item at an index or key as that type (the default when it holds another type) |
| `void table:setString(number, string)` | Set the item at an index, growing the array (setNumber, ...) |
| `vector table:vector(string)` | Read the item at an index or key as that type (the default when it holds another type) |
| `void table:setVector(string, vector)` | Set the item at an index, growing the array (setNumber, ...) |
| `vector table:vector(number)` | Read the item at an index or key as that type (the default when it holds another type) |
| `void table:setVector(number, vector)` | Set the item at an index, growing the array (setNumber, ...) |
| `angle table:angle(string)` | Read the item at an index or key as that type (the default when it holds another type) |
| `void table:setAngle(string, angle)` | Set the item at an index, growing the array (setNumber, ...) |
| `angle table:angle(number)` | Read the item at an index or key as that type (the default when it holds another type) |
| `void table:setAngle(number, angle)` | Set the item at an index, growing the array (setNumber, ...) |
| `entity table:entity(string)` | Read the item at an index or key as that type (the default when it holds another type) |
| `void table:setEntity(string, entity)` | Set the item at an index, growing the array (setNumber, ...) |
| `entity table:entity(number)` | Read the item at an index or key as that type (the default when it holds another type) |
| `void table:setEntity(number, entity)` | Set the item at an index, growing the array (setNumber, ...) |
| `array table:array(string)` | Read the item at an index or key as that type (the default when it holds another type) |
| `void table:setArray(string, array)` | Set the item at an index, growing the array (setNumber, ...) |
| `array table:array(number)` | Read the item at an index or key as that type (the default when it holds another type) |
| `void table:setArray(number, array)` | Set the item at an index, growing the array (setNumber, ...) |
| `table table:table(string)` | Read the item at an index or key as that type (the default when it holds another type) |
| `void table:setTable(string, table)` | Set the item at an index, growing the array (setNumber, ...) |
| `table table:table(number)` | Read the item at an index or key as that type (the default when it holds another type) |
| `void table:setTable(number, table)` | Set the item at an index, growing the array (setNumber, ...) |
| `number table:count()` | Number of items |
| `void table:clear()` | Remove every item |
| `number table:exists(string)` | 1 when the index or key holds a value |
| `number table:exists(number)` | 1 when the index or key holds a value |
| `void table:remove(string)` | Remove the item at an index or key |
| `void table:remove(number)` | Remove the item at an index or key |
| `array table:keys()` | The keys as an array of strings |
| `table table:clone()` | An independent copy (one level) |

### timer

| Function | What it does |
| --- | --- |
| `void interval(number)` | Run the main body once after N ms (renew it each time for a loop) |
| `number clk()` | 1 when the interval (or the named timer) caused this run |
| `number clk(string)` | 1 when the interval (or the named timer) caused this run |
| `string clkName()` | The name of the timer that caused this run ("" otherwise) |
| `void timer(string, number)` | Run the main body once after N ms with clk(Name) true |
| `void stoptimer(string)` | Cancel a named timer |
| `void stopAllTimers()` | Cancel every timer and the interval |
| `number timerRunning(string)` | 1 when the named timer is waiting |
| `void runOnTick(number)` | 1: run the main body every tick (tickClk() is true then) |
| `number tickClk()` | 1 when this is a runOnTick run |
| `number curtime()` | Game time in seconds |
| `number realtime()` | Real time in seconds |
| `number tickInterval()` | Length of the current tick in seconds |

### entity

| Function | What it does |
| --- | --- |
| `entity entity()` | The chip itself |
| `entity owner()` | The owner's player |
| `entity noentity()` | No entity |
| `number entity:isValid()` | 1 when the entity exists |
| `vector entity:pos()` | World position |
| `angle entity:ang()` | World rotation |
| `vector entity:forward()` | Forward direction |
| `vector entity:right()` | Right direction |
| `vector entity:up()` | Up direction |
| `vector entity:vel()` | Velocity (needs a physics body) |
| `vector entity:angVel()` | Angular velocity |
| `number entity:mass()` | Mass in kg |
| `string entity:name()` | Object name |
| `string entity:wireName()` | Wire label on this entity’s Circuit device, or `""` if unset or missing. Independent of the object name and Chip `@name`. |
| `number entity:voiceCommand()` | The command number a Circuit Microphone on the entity last matched, during its match pulse (0 otherwise). Microphones need the voice adapter |
| `number entity:voiceMatched()` | 1 while that Microphone reports a matched command |
| `number entity:voiceMatched(number)` | 1 when the matched command is that number |
| `string entity:wireUUID()` | UUID of this Circuit device’s game object, or `""` for a missing entity or ordinary prop. Renaming a device keeps its UUID. |
| `number entity:isPlayer()` | 1 for players |
| `entity entity:owner()` | The owner's player |
| `vector entity:toWorld(vector)` | Local position to world |
| `vector entity:toLocal(vector)` | World position to local |
| `string entity:model()` | Model path |
| `void entity:applyForce(vector)` | Push (needs access; capped at MaxAcceleration x mass) |
| `void entity:applyOffsetForce(vector, vector)` | Push at a world position (same caps) |
| `void entity:applyTorque(vector)` | Twist (same caps) |
| `entity chassis()` | The prop the chip is welded to, else the chip |
| `vector entity:velL()` | Velocity in the object's own directions (forward, left, up) |
| `vector entity:angVelL()` | Angular velocity in its own directions |
| `vector entity:dirToWorld(vector)` | Turns a direction of the object's into the world's |
| `vector entity:dirToLocal(vector)` | Turns a world direction into the object's |

### chat

| Function | What it does |
| --- | --- |
| `void print(...)` | Print to the owner's chat (limited per second, cut to MaxPrintLength) |
| `void hint(string, number)` | A notice on the owner's screen for N seconds (0.5..10) |
| `void runOnChat(number)` | 1: run the main body for every chat message (chatClk() is true then) |
| `number chatClk()` | 1 when a chat message caused this run |
| `string lastSaid()` | The last chat message |
| `entity lastSpoke()` | Who said it |
| `void hideChat(number)` | 1 during a chat run or chat event: hide the message (only the chip owner's own messages, unless the server allows more) |

### hologram

| Function | What it does |
| --- | --- |
| `entity holoCreate(number)` | Create (or replace) hologram N: position, scale, angle, colour (0..255), model |
| `entity holoCreate(number, vector)` | Create (or replace) hologram N: position, scale, angle, colour (0..255), model |
| `entity holoCreate(number, vector, vector)` | Create (or replace) hologram N: position, scale, angle, colour (0..255), model |
| `entity holoCreate(number, vector, vector, angle)` | Create (or replace) hologram N: position, scale, angle, colour (0..255), model |
| `entity holoCreate(number, vector, vector, angle, vector)` | Create (or replace) hologram N: position, scale, angle, colour (0..255), model |
| `entity holoCreate(number, vector, vector, angle, vector, string)` | Create (or replace) hologram N: position, scale, angle, colour (0..255), model |
| `void holoPos(number, vector)` | Move hologram N (kept within MaxHologramDistance of the chip) |
| `void holoAng(number, angle)` | Rotate hologram N |
| `void holoScale(number, vector)` | Scale hologram N (each axis within MaxHologramScale) / read its scale |
| `vector holoScale(number)` | Scale hologram N (each axis within MaxHologramScale) / read its scale |
| `void holoModel(number, string)` | Model: cube, sphere, plane or a relative .vmdl path (letters, digits, `_ - . /`, no `..`; when the server allows any model; new models load a few per tick) |
| `void holoColor(number, vector)` | Tint (0..255 per channel), optionally with alpha |
| `void holoColor(number, vector, number)` | Tint (0..255 per channel), optionally with alpha |
| `void holoAlpha(number, number)` | Alpha 0..255 |
| `void holoParent(number, entity)` | Attach to another hologram or an entity you can change |
| `void holoParent(number, number)` | Attach to another hologram or an entity you can change |
| `void holoUnparent(number)` | Detach |
| `entity holoEntity(number)` | Hologram N as an entity |
| `void holoDelete(number)` | Remove hologram N |
| `void holoDeleteAll()` | Remove every hologram of this chip |
| `number holoCanCreate()` | 1 when holoCreate would make a new hologram now |
| `number holoRemainingSpawns()` | How many more holograms this chip may make (chip and player caps) |
| `number holoCount()` | How many holograms this chip has |

### find

| Function | What it does |
| --- | --- |
| `array findInSphere(vector, number)` | Objects within a radius, nearest first (capped range and count) |
| `array findInBox(vector, vector)` | Objects within a box, nearest to its centre first |
| `array findPlayers()` | Every player |
| `number findCanQuery()` | 1 when a find is allowed now (finds are limited per second) |

### sound

| Function | What it does |
| --- | --- |
| `number soundPlay(string)` | Play a .sound file at the chip (optionally with a volume 0..1); 1 when it played |
| `number soundPlay(string, number)` | Play a .sound file at the chip (optionally with a volume 0..1); 1 when it played |
| `number soundCanPlay()` | 1 when a sound is allowed now (limited per second) |

### web (Sandbox Extender only)

In Sandbox Extender a chip can read web pages. The server owner chooses the sites, by typing
`extender_web_allow "circuit example.com"` in the server console; with nothing allowed every request fails and
`httpError()` says what to type. By default only a chip that the host owns and whose program the host uploaded may
ask; `extender_set "circuit.web_anyone 1"` lets every player's chips ask. Without the Extender these functions do not exist and a chip using them does not compile.

| Function | What it does |
| --- | --- |
| `number httpRequest(string)` | Ask for a page; 1 when the request was sent. One at a time per chip, 6 a minute per player, 30 a minute for all chips |
| `number httpCanRequest()` | 1 when this chip may send one now |
| `number httpPending()` | 1 while the answer is on its way |
| `number httpStatus()` | The answer's status code, 0 when refused or failed |
| `string httpBody()` | The answer's text, cut to the longest string a chip may hold |
| `string httpError()` | Why it failed, empty otherwise |

When the answer arrives the chip runs with `clk("http")`:

```
@persist Text:string
if (first()) { httpRequest("https://example.com/") }
if (clk("http")) { Text = httpBody() }
```

## Differences from Expression 2

- Only the libraries above exist; there are no `owner():...` player-input functions, no
  `entity:setPos`, no wirelinks, no `#ifdef`, no lambdas, no `try`/`catch`.
- Angles and vectors use s&box's conventions: `vec(Angle)` / `ang(Vector)` copy components,
  `entity():right()` points right.
- `cpuUsage()` is in microseconds of host time; the quotas are smaller than Expression 2's
  because s&box scripts run interpreted (about 150-200 ops per millisecond).
- Holograms are plain objects with a cube, sphere or plane model (or any `.vmdl` the server
  allows); there are no clip planes, bones or materials.
- `print` goes to the owner's chat only; `hint` shows a notice.

## Script reloads

A game can reload its scripts while chips run, for example when a scripted Workshop item arrives. Running chips
are then compiled again from their saved source, one a tick and within the owner's compile rate, with no action
from the player. Variables including `@persist`, timers, holograms, wires and the owner are kept. A chip waits
while it is queued: ticks and chat lines in that time are skipped, and input changes are handled once it resumes.
If the reload changed the compiler so that the program's variables no longer line up, the chip starts again and
keeps only `@persist` values with the same name and type. A program that no longer compiles stops and shows the
compile error.
