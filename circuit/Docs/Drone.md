# Coding a drone

One [Expression Chip](Chip.md) can run a whole drone or vehicle: it reads the frame it's welded
to, takes the pilot's keys through a Pod Controller and drives Vector Thrusters, a Hoverball and
wheels over ordinary wires.

## What the chip reads and commands

| Need | How |
| --- | --- |
| The vehicle | `chassis()`: the prop the chip is welded to |
| Position, orientation | `chassis():pos()`, `:ang()`, `:forward()`, `:up()` |
| Velocity | `chassis():vel()`, `:angVel()`; in its own directions `:velL()`, `:angVelL()` |
| Turning directions between spaces | `chassis():dirToWorld(V)`, `:dirToLocal(V)` |
| Sensors | Wire a Ranger, GPS, Gyroscope, Speedometer or Target Finder into `@inputs` |
| Pilot | Wire a Pod Controller's `Forward`, `Backward`, `Left`, `Right`, `Jump`, `Duck` into `@inputs` |
| Thrusters | Output a vector per thruster into its `Force` |
| Hoverball | Outputs into its `On` and `ZVelocity` |
| Wheels | Outputs into `Throttle`, `Brake` and `Steer` |

A part faces out of the surface it sits on, so a Gyroscope or the chip itself on top of a frame
reads as pitched up. Read `chassis()` for the vehicle's own angles.

## Building one

1. Spawn a prop for the frame and leave it unfrozen.
2. Weld a chair to its top.
3. Place the Pod Controller and the Expression Chip on the frame.
4. **Flying and hovering:** place four Vector Thrusters on top, one near each corner. In each,
   turn off **Local** (the program gives world directions) and turn on **Push at mount point**.
   **Hovering** also needs a Hoverball under the frame.
   **Driving:** place four wheels on the left and right sides instead.
5. Put the program below in the chip and wire ports of the same name. `F1` to `F4` go to the
   front left, front right, rear left and rear right thrusters. On the rover, wire `Steer` to the
   front wheels only.
6. Sit in the chair.

The programs are also in `Assets/circuit/Shared/CircuitDroneSamples.csx`.

## Flying

W/S fly, A/D turn, Jump climbs, Duck sinks. It holds its height and stays level on its own.
`I` is the thrust it has learned it needs to carry its weight, so adding parts needs no retuning.

```
@name Flight Drone
@inputs Forward Backward Left Right Jump Duck
@outputs F1:vector F2:vector F3:vector F4:vector Height Target
@persist Z I T

runOnTick(1)
B = chassis()
if (first() | duped()) { Z = B:pos():z()  T = curtime()  I = 900 }
D = min(curtime() - T, 0.1)
T = curtime()
P = B:pos():z()

# pilot
Z += (Jump - Duck) * 150 * D
Want = (Forward - Backward) * 250
Turn = (Left - Right) * 1.5

# height: a spring with memory, so it carries any weight
I = clamp(I + (Z - P) * 10 * D, 0, 4000)
A = (I + (Z - P) * 12 - B:vel():z() * 7) / 4

# stay level: turn the frame's up back towards the world's
U = B:dirToLocal(vec(0, 0, 1))
W = B:angVelL()
Tx = -U:y() * 85 - W:x() * 42
Ty = U:x() * 85 - W:y() * 42
S = (Turn - W:z()) * 60

V = B:velL()
Fx = (Want - V:x()) / 4
Fy = -V:y() / 4

F1 = B:dirToWorld(vec(Fx - S, Fy + S, A + Tx - Ty))
F2 = B:dirToWorld(vec(Fx + S, Fy + S, A - Tx - Ty))
F3 = B:dirToWorld(vec(Fx - S, Fy - S, A + Tx + Ty))
F4 = B:dirToWorld(vec(Fx + S, Fy - S, A - Tx + Ty))
Height = P
Target = Z
```

## Hovering

The Hoverball carries the weight; the thrusters only level, drive and turn.

```
@name Hover Drone
@inputs Forward Backward Left Right Jump Duck
@outputs F1:vector F2:vector F3:vector F4:vector On Climb

runOnTick(1)
B = chassis()

# the hoverball holds the height; Jump and Duck move it
On = 1
Climb = (Jump - Duck) * 120

U = B:dirToLocal(vec(0, 0, 1))
W = B:angVelL()
Tx = -U:y() * 85 - W:x() * 42
Ty = U:x() * 85 - W:y() * 42
S = ((Left - Right) * 1.5 - W:z()) * 60

V = B:velL()
Fx = ((Forward - Backward) * 250 - V:x()) / 4
Fy = -V:y() / 4

F1 = B:dirToWorld(vec(Fx - S, Fy + S, Tx - Ty))
F2 = B:dirToWorld(vec(Fx + S, Fy + S, -Tx - Ty))
F3 = B:dirToWorld(vec(Fx - S, Fy - S, Tx + Ty))
F4 = B:dirToWorld(vec(Fx + S, Fy - S, -Tx + Ty))
```

## Driving

W/S drive, A/D steer (gentler at speed), Jump brakes.

```
@name Rover
@inputs Forward Backward Left Right Jump
@outputs Throttle Steer Brake Speed
@persist Last

runOnTick(1)
Speed = chassis():velL():x()
# ease the motors in, or the sudden torque flips a light vehicle
Step = min(curtime() - Last, 0.1) * 0.8
Last = curtime()
Throttle = Throttle + clamp(Forward - Backward - Throttle, -Step, Step)
Steer = (Right - Left) * (abs(Speed) > 250 ? 0.5 : 1)
Brake = Jump
```

## Tuning

- A heavier or wider frame turns more slowly: raise `85` and `60`, keeping the damping (`42`)
  at about half the level gain.
- On a light vehicle, set each wheel's **Torque limit** to about 40000 and **Top speed** to 300. The
  default torque lifts the nose and flips it.
- `250` is the flying and hovering top speed in units per second.
- The chip shares a small time budget per player. When it's over, thrusters and wheels keep the
  last command, so a busy drone reacts late rather than falling.

## Checking it

`circuit/Tests/CircuitDroneProof.ps1` builds all three in Buildkit Play, sits the player on each,
holds real keys and checks the motion. `-Fault level`, `-Fault centre` and `-Fault deaf` each
break one thing and must fail.
