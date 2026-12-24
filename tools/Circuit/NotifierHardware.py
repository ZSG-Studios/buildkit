"""Generate only the Remote Notifier fittings with Blender in background mode, from the Buildkit root.
Reuses the voice fittings' casing builder so the four cabinets match the other devices.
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


class Notifier(Casting):
    def arc(self, cx, cy, r, a0, a1, d, width, t, slot, n):
        # One continuous chamfered band: butted bar segments would share coplanar faces and flicker.
        b = min(.042, t*.36, width*.15)
        rows = []
        for depth, inset in ((d, 0), (d+t-b, 0), (d+t, b)):
            first, last, half = a0+inset/r, a1-inset/r, width/2-inset
            row = []
            for radius in (r+half, r-half):
                for i in range(n+1):
                    a = first+(last-first)*i/n
                    row.append(len(self.xyz))
                    self.xyz.append((cx+radius*cos(a), -depth, cy+radius*sin(a)))
            rows.append((row[:n+1], row[n+1:]))
        rings = [outer+inner[::-1] for outer, inner in rows]
        for low, high in zip(rings, rings[1:]):
            for i in range(len(low)):
                self.face((low[i-1], low[i], high[i], high[i-1]), slot)
        for (outer, inner), front in ((rows[0], False), (rows[-1], True)):
            for i in range(n):
                quad = (outer[i], outer[i+1], inner[i+1], inner[i])
                self.face(quad if front else quad[::-1], slot)

    def label(self, word, y, d, height):
        # The converted text keeps separate vertices along its edges; weld them so each letter is closed.
        start, faces = len(self.xyz), len(self.faces)
        super().label(word, y, d, height)
        seen, remap, kept = {}, {}, []
        for i in range(start, len(self.xyz)):
            key = tuple(round(v, 5) for v in self.xyz[i])
            if key not in seen:
                seen[key] = start+len(kept)
                kept.append(self.xyz[i])
            remap[i] = seen[key]
        self.xyz[start:] = kept
        self.faces[faces:] = [tuple(remap[i] for i in f) for f in self.faces[faces:]]

    def notifier(self):
        self.cabinet(7, 9, -1.3, .14)
        cy = 1.15
        # Gong: rubber seat, chamfered bezel, brass dome and centre boss.
        self.lathe(0, cy, [(1.93,.10,1),(1.93,.34,1),(1.84,.43,4),(1.70,.43,4),
            (1.62,.33,1),(1.56,.33,1),(1.52,.47,13),(1.44,.68,13),(1.24,.91,13),
            (.95,1.08,13),(.60,1.19,13),(.34,1.22,13),(.34,1.31,4),(.24,1.39,4),(.10,1.41,4)], 40)
        # Signal waves either side of the gong.
        for side in (0, pi):
            self.arc(0, cy, 2.26, side-.56, side+.56, .12, .15, .12, 11, 14)
            self.arc(0, cy, 2.72, side-.40, side+.40, .12, .13, .09, 2, 12)
        # Status lens above the gong.
        self.lathe(0, 3.72, [(.46,.10,1),(.46,.34,4),(.38,.40,4),(.30,.34,1),(.29,.50,11),
            (.23,.66,11),(.13,.74,11),(.05,.76,11)], 24)
        # Flat recessed label screen, 5.5 x 1.65, centred 2.02 below the middle.
        self.bar(0, -2.02, .12, 6.0, 2.10, .30, 1, .18)
        self.bar(0, -2.02, .40, 5.5, 1.65, .05, 9, .08)
        self.label('NOTIFY', -3.72, .135, .42)


for index in range(4):
    fitting = Notifier(index)
    fitting.notifier()
    xs, ys, zs = zip(*fitting.xyz)
    mid = (min(ys)+max(ys))/2
    fitting.xyz = [(x, y-mid, z) for x, y, z in fitting.xyz]
    print('mid', round(mid, 4), 'depth', round(max(ys)-min(ys), 4))
    fitting.save('notifier', (max(xs)-min(xs), max(ys)-min(ys), max(zs)-min(zs)))
