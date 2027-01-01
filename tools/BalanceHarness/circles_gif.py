#!/usr/bin/env python3
"""The two jets in a classic one-circle and two-circle fight, as a GIF: or its last picture: one jet version, or two side by side.

    python3 tools/BalanceHarness/circles_gif.py OUT.gif "Today" ["Rate jet 9 g|rate.MaxG=9,rate.BurnerThrust*1.1"] [ft=13000] [over=0] [kt=450]

    python3 tools/BalanceHarness/circles_gif.py OUT.png "Today" fly=all      both fights flown two ways by both jets: full pull with burner, and max

OUT.png gives only the last picture, the final paths. fly=dry, burner or max flies one of the three ways, also for two versions.

A version is a name, then after | the settings TRIAL takes (sim/Trial.cs). REAL_JETS=1 among them is passed on as an environment
variable, and a .json file is a fight saved earlier by `-- circlefight FILE.json`, such as from another branch.
Each jet passes at its own preferred speed, worked out from that version's numbers; kt= passes both at one speed instead.
The flying and its rules are in CircleFight.cs. Needs dotnet, ffmpeg and Pillow. Prints who gets the nose on first in each fight.
"""
import json, math, os, re, subprocess, sys, tempfile
from multiprocessing import Pool
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.dirname(os.path.dirname(HERE))
LEAD_IN, HOLD = 2, 4  # s of the fight flown straight before the pass; s the last picture stays
SPEEDUP, FPS = 2, 20
WAYS = (('dry', 'Full pull, no burner'), ('burner', 'Full pull and burner'), ('radius', 'Full pull and burner, override tapped at the pass'), ('max', 'Max: burner and override'))
ALL = WAYS[1:]        # fly=all: nobody fights a circle without burner (Michael)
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

def fly(dll, version, options):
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
        subprocess.run(['dotnet', dll, 'circlefight', f'{d}/f.json', *options], check=True, env=env, stdout=subprocess.DEVNULL)
        return name, json.load(open(f'{d}/f.json'))

class Fight:
    def __init__(self, kind, samples, kt):
        self.kind, self.s, self.kt = kind, samples, kt
        # Over the moment one nose sweeps across the other jet, seen from above; the last sample is moved to it exactly.
        def side(q, o):
            a = math.degrees(math.atan2(o[0] - q[0], o[1] - q[1]) - math.atan2(q[2], q[3]))
            return (a + 180) % 360 - 180
        self.on, self.end = False, len(samples) - 1
        for i in range(2, len(samples)):
            cross = []
            for j in (0, 1):
                u, w = side(samples[i - 1][j], samples[i - 1][1 - j]), side(samples[i][j], samples[i][1 - j])
                if u * w <= 0 and abs(u) < 45 and abs(w) < 45: cross.append((abs(u) / (abs(u) + abs(w) or 1), j))
            if cross:
                k = min(cross)[0]
                samples[i] = [[x + (y - x) * k for x, y in zip(p, q)] for p, q in zip(samples[i - 1], samples[i])]
                for j in (0, 1): samples[i][j][7] = abs(side(samples[i][j], samples[i][1 - j]))
                del samples[i + 1:]
                self.on, self.end = True, i; break
        a, b = samples[self.end]
        self.first = 0 if a[7] < b[7] else 1
        self.lead = abs(round(a[7]) - round(b[7]))
        # Screen: the rate jet comes in from the left. Straight in at the pass speed.
        step = [v / 1.94384 / 20 for v in kt]
        self.path = [[((-1 if j == 0 else 1) * step[j] * k, 0) for k in range(LEAD_IN * 20, 0, -1)] + [(q[j][1], q[j][0]) for q in samples] for j in (0, 1)]
        self.stall = [next((i for i, q in enumerate(samples) if q[j][10] >= 1), None) for j in (0, 1)]
    def result(self):
        if not self.on: return 'Nobody gets the nose on'
        if self.lead < 2: return 'Dead even'
        return f'{NAME[self.first]} {self.lead:.0f}° ahead'
    def box(self):
        p = [q for j in (0, 1) for q in self.path[j]]
        return min(x for x, _ in p), min(y for _, y in p), max(x for x, _ in p), max(y for _, y in p)

def panel(d, at, size, fight, title, scale, center, frame, ghost=None):
    (x0, y0), (w, h) = at, size
    P = lambda q: ((x0 + w / 2 + (q[0] - center[0]) * scale) * S, (y0 + 44 + (h - 44 - 104) / 2 + (q[1] - center[1]) * scale) * S)
    d.rounded_rectangle([x0 * S, y0 * S, (x0 + w) * S, (y0 + h) * S], 10 * S, fill=PANEL)
    d.text(((x0 + 14) * S, (y0 + 11) * S), title, TEXT, font(22, True))
    n = LEAD_IN * 20; i = min(frame, n + fight.end); done = i == n + fight.end
    if ghost:
        for j in (0, 1): dashes(d, [P(q) for q in ghost.path[j][n:]], '#56657a')
    if done:  # only a jet that stalled before the end
        for j in (0, 1):
            if fight.stall[j] is not None:
                c = P(fight.path[j][n + fight.stall[j]]); z = 7 * S
                for e in (-1, 1): d.line([c[0] - z, c[1] - z * e, c[0] + z, c[1] + z * e], TEXT, 3 * S)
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
        d.text(((x0 + 14) * S, yy), NAME[j], COLOR[j], font(17, True))
        turn = f'{q[4] / 1.94384 / math.radians(q[5]) * 3.28084:,.0f} ft' if q[5] > 1 else '-'  # radius: speed over turn rate
        for right, t in ((.42, f'{q[4]:.0f} kt'), (.57, f'{q[5]:.0f}°/s'), (.78, turn), (1, f'{q[7]:.0f}° off')):
            d.text(((x0 + 8 + (w - 22) * right) * S, yy), t, TEXT, font(17), anchor='ra')

def line(d, pts, color, width):
    # Every third sample, closer points make a bumpy line.
    d.line(pts[:-1:3] + pts[-1:], color, width, 'curve')

def dashes(d, pts, color):
    for a in range(0, len(pts) - 1, 8): d.line(pts[a:a + 5], color, int(1.5 * S))

def mix(c, k):
    a, b = (tuple(int(h[i:i + 2], 16) for i in (1, 3, 5)) for h in (c, PANEL))
    return tuple(int(x * k + y * (1 - k)) for x, y in zip(a, b))

def draw(job):
    frame, path = job; title, note, rows, scale, size = CTX
    im = Image.new('RGB', (W * S, size * S), BG); d = ImageDraw.Draw(im)
    w = (W - 3 * M) // 2
    d.text((M * S, 12 * S), title, TEXT, font(27, True))
    d.text((M * S, 47 * S), note, DIM, font(20))
    y = 82
    for heads, h, cells in rows:
        if heads:
            for k, t in enumerate(heads): d.text(((M + k * (w + M)) * S, y * S), fit(d, t, w) if len(heads) > 1 else t, TEXT, font(23, True))
            y += 36
        for k, (fight, name, center, ghost) in enumerate(cells): panel(d, (M + k * (w + M), y), (w, h), fight, name, scale, center, frame, ghost)
        y += h + M
    b = 1000 / 3.28084 * scale
    d.line([(M * S, (y + 14) * S), ((M + b) * S, (y + 14) * S)], TEXT, 3 * S)
    d.text(((M + b + 10) * S, y * S), '1,000 ft', TEXT, font(20))
    d.text(((W - M) * S, y * S), 'ft: turn radius. Off: how far the nose is from the enemy', DIM, font(20), anchor='ra')
    if any(c[0].stall[j] is not None for _, _, cells in rows for c in cells for j in (0, 1)):
        d.text((M * S, (y + 30) * S), 'Cross: stalled there', DIM, font(20))
    im.resize((W, size), Image.LANCZOS).save(path)

def fit(d, t, w):
    while d.textlength(t, font(23, True)) > w * S: t = t[:-2].rstrip() + '…'
    return t

def main():
    args = sys.argv[1:]
    options = [a for a in args if re.fullmatch(r'(kt|ft|over|secs)=[\d.]+|fly=\w+', a)]
    out, *versions = [a for a in args if a not in options]
    if not 1 <= len(versions) <= 2: sys.exit(__doc__)
    build = os.path.join(tempfile.gettempdir(), 'circlefight-' + re.sub(r'\W', '_', ROOT))
    r = subprocess.run(['dotnet', 'build', '-c', 'Release', HERE, '-o', build, '-v', 'q', '--nologo'], capture_output=True, text=True)
    if r.returncode: sys.exit(r.stdout[-3000:])
    every = 'fly=all' in options
    if every:
        if len(versions) > 1: sys.exit('fly=all takes one version at a time')
        options.remove('fly=all')
        flown = [fly(f'{build}/BalanceHarness.dll', versions[0], options + [f'fly={k}']) for k, _ in ALL]
    else: flown = [fly(f'{build}/BalanceHarness.dll', v, options) for v in versions]
    if len({(f['asked'], f['ft'], f['over'], *([] if every else [f['fly']])) for _, f in flown}) > 1: sys.exit('the two versions were not flown from the same start')
    asked, ft, over, way = (flown[0][1][k] for k in ('asked', 'ft', 'over', 'fly'))
    v = [(n, {k: Fight(k, s, f['kt']) for k, s in f['fights'].items()}) for n, f in flown]
    for (n, f), (_, raw) in zip(v, flown):
        print(f"{n}{raw['fly'] and ', ' + raw['fly']}: in at {f['one'].kt[0]:.0f} v {f['one'].kt[1]:.0f} kt")
        for k in ('one', 'two'):
            g = f[k]; a, b = g.s[g.end]
            print(f"  {k}-circle: {g.result()} after {g.end / 20:.1f} s, at {a[4]:.0f} v {b[4]:.0f} kt" + ''.join(f'; {NAME[j]} stalls at {g.stall[j] / 20:.1f} s' for j in (0, 1) if g.stall[j] is not None))
    # One scale for every panel, so circles compare between fights and versions.
    w = (W - 3 * M) // 2; join = lambda bs: (min(b[0] for b in bs), min(b[1] for b in bs), max(b[2] for b in bs), max(b[3] for b in bs))
    box = {k: join([f[k].box() for _, f in v]) for k in ('one', 'two')}
    tall = 330 if every else 660
    scale = min(min((w - 44) / (b[2] - b[0]) for b in box.values()), tall / (box['two'][3] - box['two'][1]))
    center = {k: ((b[0] + b[2]) / 2, (b[1] + b[3]) / 2) for k, b in box.items()}
    height = {k: int((box[k][3] - box[k][1]) * scale) + 44 + 104 + 44 for k in ('one', 'two')}
    names = {'one': 'One circle', 'two': 'Two circles'}
    cell = lambda f, k, ghost=None: (f[k], names[k], center[k], ghost and ghost[k])
    if every: rows = [([t], height['two'], [cell(f, 'one'), cell(f, 'two')]) for (_, t), (_, f) in zip(ALL, v)]
    elif len(v) == 2: rows = [([n for n, _ in v] if k == 'one' else None, height[k], [cell(v[0][1], k), cell(v[1][1], k, v[0][1])]) for k in ('one', 'two')]
    else: rows = [(None, height['two'], [cell(v[0][1], 'one'), cell(v[0][1], 'two')])]
    still = out.endswith('.png')
    title = v[0][0] + (': both jets flown three ways' if every else '') if every or len(v) == 1 else 'Two versions of the jets'
    note = (f'Both pass at {asked:.0f} kt' if asked else 'Each passes at its best speed') + f', {ft:,.0f} ft.'
    if way and not every: note += ' ' + dict(WAYS)[way] + '.'
    elif over: note += f' Override for {over:g} s.'
    if not still: note += f' Shown at {SPEEDUP}x.'
    if len(v) == 2 and not every: note += f' Dashes: {v[0][0]}.'
    size = 82 + sum(h + M + (36 if heads else 0) for heads, h, _ in rows) + 38 + (30 if any(x is not None for _, f in v for k in f for x in f[k].stall) else 0)
    global CTX
    CTX = (title, note, rows, scale, size + size % 2)
    last = LEAD_IN * 20 + max(f[k].end for _, f in v for k in f)
    if still: draw((last, out)); return print(out)
    frames = list(range(0, last, SPEEDUP * 20 // FPS)) + [last]
    with tempfile.TemporaryDirectory() as t:
        jobs = [(f, f'{t}/{i:04}.png') for i, f in enumerate(frames)]
        with Pool(initializer=share, initargs=(CTX,)) as p: p.map(draw, jobs)
        subprocess.run(['ffmpeg', '-loglevel', 'error', '-y', '-framerate', str(FPS), '-i', f'{t}/%04d.png', '-filter_complex',
                        f'tpad=stop_mode=clone:stop_duration={HOLD},split[a][b];[a]palettegen=max_colors=128[p];[b][p]paletteuse=dither=none:diff_mode=rectangle', '-loop', '0', out], check=True)
    print(f'{out}: {os.path.getsize(out) / 1e6:.1f} MB, {len(frames) / FPS + HOLD:.0f} s')

def share(c):
    global CTX
    CTX = c

if __name__ == '__main__': main()
