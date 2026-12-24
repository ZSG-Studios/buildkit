"""Generate only the Circuit wheels with Blender in background mode, from the Buildkit root.
Reuses the voice fittings' casing builder so the four wheels match the other devices. The axle runs
along the face normal; the wheel is 20 across and 6 wide, which CircuitWheel reads as its radius.
"""
import ast
from math import cos, sin, pi
from pathlib import Path

# VoiceHardware writes its own models at import, so take only its imports and its Casting class.
here = Path(__file__).resolve()
voice = ast.parse((here.parent/'VoiceHardware.py').read_text())
voice.body = [n for n in voice.body[1:] if isinstance(n, (ast.Import, ast.ImportFrom, ast.ClassDef))
    or (isinstance(n, ast.Assign) and n.targets[0].id in ('field', 'material', 'styles'))
    or (isinstance(n, ast.Expr) and 'read_factory_settings' in ast.dump(n))]
exec(compile(voice, 'VoiceHardware.py', 'exec'))


class Wheel(Casting):
    def wheel(self):
        # Tyre with a sunk rim on the outward side and a mounting boss behind.
        self.lathe(0, 0, [(1.9,-3.0,4),(2.6,-2.9,4),(2.7,-2.45,14),(7.0,-2.3,14),(7.2,-2.6,1),
            (8.9,-2.6,1),(9.6,-2.1,1),(9.7,-1.6,1),(9.7,1.6,1),(9.6,2.1,1),(8.9,2.6,1),
            (7.3,2.6,1),(7.05,2.35,4),(6.6,2.55,4),(6.15,1.7,0),(5.6,1.25,0),(2.2,1.25,0)], 48)
        # Tread blocks. Twenty four, so the outline is exactly 20 both ways.
        for i in range(24):
            a = i*pi/12
            self.bar(9.55*cos(a), 9.55*sin(a), -1.9, .9, 1.3 if self.style != 1 else 1.7, 3.8, 1, .12, a)
        # Spokes differ by district: pressed steel, wooden, split alloy, riveted bars.
        count = (6, 8, 5, 4)[self.style]
        width, slot = ((1.25, 0), (.8, 13), (.62, 4), (1.9, 6))[self.style]
        for i in range(count):
            a = pi/2 + i*2*pi/count
            offsets = (-.55, .55) if self.style == 2 else (0,)
            for o in offsets:
                self.bar(4.1*cos(a)-o*sin(a), 4.1*sin(a)+o*cos(a), 1.2, 4.6, width, 1.0, slot, .12, a)
            self.fastener(6.45*cos(a), 6.45*sin(a), 2.5)
        # Hub, lug nuts and cap.
        self.lathe(0, 0, [(2.5,1.2,1),(2.5,2.25,14),(2.2,2.5,4),(1.35,2.5,4),
            (1.2,2.75,13),(.8,2.95,13),(.3,3.0,13)], 24)
        for i in range(5):
            a = pi/2 + i*2*pi/5
            self.fastener(1.8*cos(a), 1.8*sin(a), 2.47)
        # A painted valve mark, so the spin reads from a distance.
        self.bar(7.9*cos(.26), 7.9*sin(.26), 2.55, .9, .45, .2, 2, .1, .26)


for index in range(4):
    casting = Wheel(index)
    casting.wheel()
    casting.save('wheel', (20, 6, 20))
