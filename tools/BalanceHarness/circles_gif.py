#!/usr/bin/env python3
"""The two jets in a classic one-circle and two-circle fight, as a GIF: one jet version, or two side by side.

    python3 tools/BalanceHarness/circles_gif.py OUT.gif "Today" ["Rate jet 9 g|rate.MaxG=9,rate.BurnerThrust*1.1"] [ft=13000] [over=0] [kt=450]

    python3 tools/BalanceHarness/circles_gif.py OUT.png "Today" ["Step 1|..."]      each jet's circle flown three ways, as a picture

A version is a name, then after | the settings TRIAL takes (sim/Trial.cs). REAL_JETS=1 among them is passed on as an environment
variable, and a .json file is a fight saved earlier by `-- circlefight FILE.json`, such as from another branch.
Each jet passes at its own preferred speed, worked out from that version's numbers; kt= passes both at one speed instead.
The flying and its rules are in CircleFight.cs. Needs dotnet, ffmpeg and Pillow. Prints who gets the nose on first in each fight.
"""
import json, os, re, subprocess, sys, tempfile
from multiprocessing import Pool
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.dirname(os.path.dirname(HERE))
NOSE_ON = 10          # degrees: the nose is on the other jet
LEAD_IN, HOLD = 2, 4  # s of the fight flown straight before the pass; s the last picture stays
SPEEDUP, FPS = 2, 20
S = 3                 # drawn this much larger, then shrunk, for smooth lines
W, M = 800, 12
BG, PANEL, TEXT, DIM = '#0b0f15', '#121a25', '#f1f5fa', '#93a4b8'
COLOR = ('#4db8ff', '#ff9f43'); NAME = ('Rate jet', 'Radius jet')

def font(size, bold=False):
    for f in (('/usr/share/fonts/opentype/inter/Inter-SemiBold.otf', 'DejaVuSans-Bold.ttf', 'arialbd.ttf') if bold else
              ('/usr/share/fonts/opentype/inter/Inter-Regular.otf', 'DejaVuSans.ttf', 'arial.ttf')):
        try: return ImageFont.truetype(f, size * S)
        except OSError: pass
    return ImageFont.load_default(size * S)

def fly(dll, version, options, mode=()):
    """One version's two fights, each a list of 20 samples a second of (x, z, nose x, nose z, kt, deg/s, degrees round, degrees off, ft, g) per jet."""
    name, _, settings = version.partition('|')
    env, trial = dict(os.environ), []
    env.pop('TRIAL', None)
    for t in filter(None, (t.strip() for t in settings.split(','))):
        if t.endswith('.json'): return name, json.load(open(t))
        if re.match(r'[A-Z_]+=', t): env.update([t.split('=', 1)])
        else: trial.append(t)
    # Without these files the settings would be ignored, and both pictures be the same jets.
    if trial and not os.path.exists(f'{ROOT}/sim/Trial.cs'): sys.exit('this branch has no sim/Trial.cs, so it cannot take settings')
    if 'REAL_JETS=' in settings and not os.path.exists(f'{ROOT}/sim/flight/RealJets.cs'): sys.exit('this branch has no real jets')
    if trial: env['TRIAL'] = ','.join(trial)
    with tempfile.TemporaryDirectory() as d:
        subprocess.run(['dotnet', dll, 'circlefight', *mode, f'{d}/f.json', *options], check=True, env=env, stdout=subprocess.DEVNULL)
        return name, json.load(open(f'{d}/f.json'))

class Fight:
    def __init__(self, kind, samples, kt):
        self.kind, self.s, self.kt = kind, samples, kt
        self.end = next((i for i, (a, b) in enumerate(samples) if min(a[7], b[7]) < NOSE_ON), None)
        self.on = self.end is not None
        if not self.on: self.end = len(samples) - 1
        a, b = samples[self.end]
        self.first = 0 if a[7] < b[7] else 1
        self.lead = abs(round(a[7]) - round(b[7]))
        # Screen: the rate jet comes in from the left. Straight in at the pass speed.
        step = [v / 1.94384 / 20 for v in kt]
        self.path = [[((-1 if j == 0 else 1) * step[j] * k, 0) for k in range(LEAD_IN * 20, 0, -1)] + [(q[j][1], q[j][0]) for q in samples] for j in (0, 1)]
        self.full = [next((i for i, q in enumerate(samples) if q[j][6] >= 360), len(samples) - 1) for j in (0, 1)]
    def result(self):
        if not self.on: return 'Nobody gets the nose on'
        if self.lead < 2: return 'Dead even'
        return f'{NAME[self.first]} {self.lead:.0f}° ahead'
    def box(self):
        p = [q for j in (0, 1) for q in self.path[j][:LEAD_IN * 20 + max(self.full[j], self.end) + 1]]
        return min(x for x, _ in p), min(y for _, y in p), max(x for x, _ in p), max(y for _, y in p)

def panel(d, at, size, fight, title, scale, center, frame, ghost=None):
    (x0, y0), (w, h) = at, size
    P = lambda q: ((x0 + w / 2 + (q[0] - center[0]) * scale) * S, (y0 + 44 + (h - 44 - 104) / 2 + (q[1] - center[1]) * scale) * S)
    d.rounded_rectangle([x0 * S, y0 * S, (x0 + w) * S, (y0 + h) * S], 10 * S, fill=PANEL)
    d.text(((x0 + 14) * S, (y0 + 11) * S), title, TEXT, font(22, True))
    n = LEAD_IN * 20; i = min(frame, n + fight.end); done = i == n + fight.end
    if ghost:
        for j in (0, 1): dashes(d, [P(q) for q in ghost.path[j][n:n + ghost.full[j] + 1]], '#56657a')
    if done:  # the rest of each circle, so its size shows
        for j in (0, 1):
            if fight.full[j] > fight.end: line(d, [P(q) for q in fight.path[j][i:n + fight.full[j] + 1]], mix(COLOR[j], .45), 2 * S)
    for j in (0, 1): line(d, [P(q) for q in fight.path[j][:i + 1]] if i else [P(fight.path[j][0])] * 2, COLOR[j], 4 * S)
    k = max(i - n, 0)
    for j in (0, 1):
        q = fight.s[k][j]; p = P(fight.path[j][i]); fx, fy = q[3], q[2]
        r = (fx * fx + fy * fy) ** .5; fx, fy = fx / r, fy / r
        reach = 330 * scale * S
        d.line([p, (p[0] + fx * reach, p[1] + fy * reach)], TEXT if done and j == fight.first and fight.on else mix(COLOR[j], .75), int(1.5 * S))
        z = 10 * S
        d.polygon([(p[0] + (fx * a - fy * b) * z, p[1] + (fy * a + fx * b) * z) for a, b in ((1.5, 0), (-.9, .9), (-.4, 0), (-.9, -.9))], COLOR[j], TEXT, S)
    y = y0 + h - 100
    if done: d.text(((x0 + 14) * S, y * S), fight.result(), COLOR[fight.first] if fight.on and fight.lead >= 2 else TEXT, font(24, True))
    else: d.text(((x0 + 14) * S, (y + 3) * S), f'{max(i - n, 0) / 20:.0f} s', DIM, font(20))
    d.text(((x0 + w - 14) * S, (y0 + 14) * S), f'{fight.kt[1]:.0f} kt', COLOR[1], font(19, True), anchor='ra')
    x = (x0 + w - 14) * S - d.textlength(f'{fight.kt[1]:.0f} kt', font(19, True))
    d.text((x, (y0 + 14) * S), ' v ', DIM, font(19), anchor='ra')
    d.text((x - d.textlength(' v ', font(19)), (y0 + 14) * S), f'{fight.kt[0]:.0f}', COLOR[0], font(19, True), anchor='ra')
    d.text((x - d.textlength(f' v {fight.kt[0]:.0f}', font(19, True)), (y0 + 14) * S), 'In at ', DIM, font(19), anchor='ra')
    for j in (0, 1):
        q = fight.s[k][j]; yy = (y + 36 + 29 * j) * S
        d.text(((x0 + 14) * S, yy), NAME[j], COLOR[j], font(19, True))
        for right, t in ((.56, f'{q[4]:.0f} kt'), (.77, f'{q[5]:.0f}°/s'), (1, f'{q[7]:.0f}° off')):
            d.text(((x0 + 8 + (w - 22) * right) * S, yy), t, TEXT, font(19), anchor='ra')

def line(d, pts, color, width):
    # Every third sample, closer points make a bumpy line.
    d.line(pts[:-1:3] + pts[-1:], color, width, 'curve')

def dashes(d, pts, color):
    for a in range(0, len(pts) - 1, 8): d.line(pts[a:a + 5], color, int(1.5 * S))

def mix(c, k):
    a, b = (tuple(int(h[i:i + 2], 16) for i in (1, 3, 5)) for h in (c, PANEL))
    return tuple(int(x * k + y * (1 - k)) for x, y in zip(a, b))

def draw(job):
    frame, path = job; v, asked, ft, scale, size, over = CTX
    im = Image.new('RGB', (W * S, size * S), BG); d = ImageDraw.Draw(im)
    w = (W - 3 * M) // 2; two = len(v) == 2
    d.text((M * S, 12 * S), ('Two versions of the jets' if two else v[0][0]), TEXT, font(27, True))
    d.text((M * S, 47 * S), (f'Both pass at {asked:.0f} kt' if asked else 'Each passes at its best speed') + f', {ft:,.0f} ft.' + (f' Override for {over:g} s.' if over else '') + f' Shown at {SPEEDUP}x.' + (f' Dashes: {v[0][0]}.' if two else ''), DIM, font(20))
    y = 82
    if two:
        for k, (name, _) in enumerate(v): d.text(((M + k * (w + M)) * S, y * S), fit(d, name, w), TEXT, font(23, True))
        y += 36
        for kind, h, title in (('one', HEIGHTS[0], 'One circle'), ('two', HEIGHTS[1], 'Two circles')):
            for k, (_, f) in enumerate(v): panel(d, (M + k * (w + M), y), (w, h), f[kind], title, scale, CENTER[kind], frame, v[0][1][kind] if k else None)
            y += h + M
    else:
        for k, (kind, title) in enumerate((('one', 'One circle'), ('two', 'Two circles'))):
            panel(d, (M + k * (w + M), y), (w, HEIGHTS[1]), v[0][1][kind], title, scale, CENTER[kind], frame)
        y += HEIGHTS[1] + M
    b = 1000 / 3.28084 * scale
    d.line([(M * S, (y + 14) * S), ((M + b) * S, (y + 14) * S)], TEXT, 3 * S)
    d.text(((M + b + 10) * S, y * S), '1,000 ft', TEXT, font(20))
    d.text(((W - M) * S, y * S), 'Off: how far the nose is from the enemy', DIM, font(20), anchor='ra')
    im.resize((W, size), Image.LANCZOS).save(path)

WAYS = (('Normal', '#c3cedb'), ('+ AB', '#ffd166'), ('Max', '#ff5d73'))

def ways(out, v):
    """Each jet's own full circle: normal pull without and with the burner, and burner with override. A column a jet, a row a version, one scale."""
    w, pad = (W - 3 * M) // 2, 18
    pts = lambda way: [(q[1], q[0]) for q in way['path']]  # in from the left, turning right, seen from above
    def done(way):  # how far it got before the wing let go
        k = next((i for i, q in enumerate(way['path']) if 0 <= way['stall'] <= q[2]), len(way['path']) - 1)
        return k, way['path'][k]
    # The picture stops where the wing lets go; what follows is a tumble, not a turn.
    cut = lambda way: pts(way)[:done(way)[0] + 1]
    everything = [q for _, f in v for jet in f['ways'] for way in jet[:3] for q in cut(way)]
    x0, x1, y0, y1 = min(q[0] for q in everything), max(q[0] for q in everything), min(q[1] for q in everything), max(q[1] for q in everything)
    lead = 180
    x0 = min(x0, -lead)
    scale = (w - 2 * pad) / (x1 - x0); h = int((y1 - y0) * scale) + 2 * pad
    top, row = 92, 44 + h + 158
    size = top + len(v) * (row + M + (34 if len(v) > 1 else 0)) + 134
    im = Image.new('RGB', (W * S, size * S), BG); d = ImageDraw.Draw(im)
    T = lambda x, y, t, c=TEXT, f=19, b=False, a='la': d.text((x * S, y * S), t, c, font(f, b), anchor=a)
    T(M, 12, f'{v[0][0]}: each circle three ways' if len(v) == 1 else 'Each circle three ways', f=27, b=True)
    T(M, 50, f"Full pull from each jet's best speed, {v[0][1]['ft']:,.0f} ft, from above", DIM, 20)
    y = top
    for name, f in v:
        if len(v) > 1: T(M, y, name, f=23, b=True); y += 34
        for j in (0, 1):
            px = M + j * (w + M)
            d.rounded_rectangle([px * S, y * S, (px + w) * S, (y + row) * S], 10 * S, fill=PANEL)
            T(px + 14, y + 11, NAME[j], COLOR[j], 22, True); T(px + w - 14, y + 14, f"In at {f['kt'][j]:.0f} kt", DIM, a='ra')
            P = lambda q: ((px + pad + (q[0] - x0) * scale) * S, (y + 44 + pad + (q[1] - y0) * scale) * S)
            line(d, [P((-lead, 0)), P((0, 0))], DIM, 3 * S)
            for k in (0, 1, 2):
                way = f['ways'][j][k]; p = [P(q) for q in cut(way)]
                line(d, p, WAYS[k][1], 4 * S)
                a, b = p[-3], p[-1]; n = ((b[0] - a[0]) ** 2 + (b[1] - a[1]) ** 2) ** .5 or 1; fx, fy = (b[0] - a[0]) / n, (b[1] - a[1]) / n
                d.polygon([(b[0] + (fx * g - fy * e) * 9 * S, b[1] + (fy * g + fx * e) * 9 * S) for g, e in ((1.5, 0), (-.9, .9), (-.4, 0), (-.9, -.9))], WAYS[k][1], TEXT, S)
            held = f['ways'][j][3]
            if held['stall'] >= 0:
                c = P(cut(held)[-1]); z = 9 * S
                for e in (-1, 1): d.line([c[0] - z, c[1] - z * e, c[0] + z, c[1] + z * e], TEXT, 4 * S)
            ty = y + 44 + h + 4
            cols = (.45, .64, .81, 1)
            for c, t in zip(cols, ('Width', 'Half', 'Full', 'End')): T(px + 8 + (w - 22) * c, ty, t, DIM, 18, a='ra')
            for k in (0, 1, 2):
                way = f['ways'][j][k]; yy = ty + 29 * (k + 1); at = done(way)[1]
                T(px + 14, yy, WAYS[k][0], WAYS[k][1], 19, True)
                half = [q for q in way['path'] if q[4] <= 180]
                cells = (f'{(max(q[0] for q in half) - min(q[0] for q in half)) * 3.28084:,.0f} ft', f'{half[-1][2]:.1f} s',
                         f'{at[2]:.1f} s' if at[4] >= 359.5 else 'stall' if way['stall'] >= 0 else '40+ s', f'{at[3]:.0f} kt')
                for c, t in zip(cols, cells): T(px + 8 + (w - 22) * c, yy, t, a='ra')
            if held['stall'] >= 0:
                cx, cy = px + 21, ty + 29 * 4 + 14
                for e in (-1, 1): d.line([(cx - 6) * S, (cy - 6 * e) * S, (cx + 6) * S, (cy + 6 * e) * S], TEXT, 3 * S)
            T(px + (36 if held['stall'] >= 0 else 14), ty + 29 * 4 + 2, f"Held hard back: stalls at {held['stall']:.1f} s" if held['stall'] >= 0 else 'Held hard back: no stall', DIM, 18)
        y += row + M
    for k, t in enumerate(('full normal pull, all the engine without afterburner', 'the same pull with afterburner', 'afterburner and override, eased to stay just short of the stall')):
        T(M, y + 4 + 29 * k, WAYS[k][0], WAYS[k][1], 19, True); T(M + 84, y + 4 + 29 * k, t)
    yy = y + 4 + 29 * 3 + 6; b = 1000 / 3.28084 * scale
    d.line([(M * S, (yy + 12) * S), ((M + b) * S, (yy + 12) * S)], TEXT, 3 * S); T(M + b + 10, yy, '1,000 ft')
    T(W - M, yy, 'Width, Half: the first 180°. Full: 360°', DIM, a='ra')
    im.resize((W, size), Image.LANCZOS).save(out)
    for name, f in v:
        for j in (0, 1):
            for k, n in enumerate(('dry', 'burner', 'max', 'held')):
                way = f['ways'][j][k]; at = way['path'][-1]
                print(f"{name}, {NAME[j]}, {n}: {at[4]:.0f} degrees in {at[2]:.1f} s, ends at {at[3]:.0f} kt, most {way['g']} g, stall {way['stall']}, blackout {way['black']}, lowest {min(q[5] for q in way['path'])} ft")
    print(out)

def fit(d, t, w):
    while d.textlength(t, font(23, True)) > w * S: t = t[:-2].rstrip() + '…'
    return t

def main():
    args = sys.argv[1:]
    options = [a for a in args if re.fullmatch(r'(kt|ft|over|secs)=[\d.]+', a)]
    out, *versions = [a for a in args if a not in options]
    if not 1 <= len(versions) <= 2: sys.exit(__doc__)
    build = os.path.join(tempfile.gettempdir(), 'circlefight-' + re.sub(r'\W', '_', ROOT))
    r = subprocess.run(['dotnet', 'build', '-c', 'Release', HERE, '-o', build, '-v', 'q', '--nologo'], capture_output=True, text=True)
    if r.returncode: sys.exit(r.stdout[-3000:])
    if out.endswith('.png'): return ways(out, [fly(f'{build}/BalanceHarness.dll', v, options, ['ways']) for v in versions])
    flown = [fly(f'{build}/BalanceHarness.dll', v, options) for v in versions]
    if len({(f['asked'], f['ft'], f['over']) for _, f in flown}) > 1: sys.exit('the two versions were not flown from the same start')
    asked, ft, over = (flown[0][1][k] for k in ('asked', 'ft', 'over'))
    v = [(n, {k: Fight(k, s, f['kt']) for k, s in f['fights'].items()}) for n, f in flown]
    for n, f in v:
        print(f"{n}: in at {f['one'].kt[0]:.0f} v {f['one'].kt[1]:.0f} kt")
        for k in ('one', 'two'): print(f"{n}: {k}-circle: {f[k].result()} after {f[k].end / 20:.1f} s")
    # One scale for every panel, so circles compare between fights and versions.
    w = (W - 3 * M) // 2; box = {}
    for k in ('one', 'two'):
        b = [f[k].box() for _, f in v]; box[k] = (min(x[0] for x in b), min(x[1] for x in b), max(x[2] for x in b), max(x[3] for x in b))
    scale = min(min((w - 44) / (b[2] - b[0]) for b in box.values()), 660 / (box['two'][3] - box['two'][1]))
    global CTX, CENTER, HEIGHTS
    CENTER = {k: ((b[0] + b[2]) / 2, (b[1] + b[3]) / 2) for k, b in box.items()}
    HEIGHTS = [int((box[k][3] - box[k][1]) * scale) + 44 + 104 + 44 for k in ('one', 'two')]
    size = 82 + (36 + HEIGHTS[0] + M if len(v) == 2 else 0) + HEIGHTS[1] + M + 38
    CTX = (v, asked, ft, scale, size + size % 2, over)
    last = LEAD_IN * 20 + max(f[k].end for _, f in v for k in f)
    frames = list(range(0, last, SPEEDUP * 20 // FPS)) + [last]
    with tempfile.TemporaryDirectory() as t:
        jobs = [(f, f'{t}/{i:04}.png') for i, f in enumerate(frames)]
        with Pool(initializer=share, initargs=(CTX, CENTER, HEIGHTS)) as p: p.map(draw, jobs)
        subprocess.run(['ffmpeg', '-loglevel', 'error', '-y', '-framerate', str(FPS), '-i', f'{t}/%04d.png', '-filter_complex',
                        f'tpad=stop_mode=clone:stop_duration={HOLD},split[a][b];[a]palettegen=max_colors=128[p];[b][p]paletteuse=dither=none:diff_mode=rectangle', '-loop', '0', out], check=True)
    print(f'{out}: {os.path.getsize(out) / 1e6:.1f} MB, {len(frames) / FPS + HOLD:.0f} s')

def share(*c):
    global CTX, CENTER, HEIGHTS
    CTX, CENTER, HEIGHTS = c

if __name__ == '__main__': main()
