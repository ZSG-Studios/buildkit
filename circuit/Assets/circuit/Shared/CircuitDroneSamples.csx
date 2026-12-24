/// <summary>
/// The three drone programs in Docs/Drone.md. Each takes the Pod Controller's keys as inputs.
/// The flying and hovering programs drive four thrusters on the frame's corners (front left,
/// front right, rear left, rear right) set to push at their mounts in world directions.
/// </summary>
public static class CircuitDroneSamples
{
	/// <summary>
	/// Flies on four thrusters: holds height and level, Jump/Duck climb, W/S fly, A/D turn.
	/// </summary>
	public const string Flight = @"@name Flight Drone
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
";

	/// <summary>
	/// Hovers on a Hoverball and steers on four thrusters.
	/// </summary>
	public const string Hover = @"@name Hover Drone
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
";

	/// <summary>
	/// Drives four wheels: W/S throttle, A/D steer (gentler at speed), Jump brakes.
	/// </summary>
	public const string Rover = @"@name Rover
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
";
}

