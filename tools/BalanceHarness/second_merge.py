#!/usr/bin/env python3
"""The two jets on max (burner and override) from the merge to the second merge, one circle and two circles, as one picture.

    dotnet run -c Release --project tools/BalanceHarness -- circlefight /tmp/m.json fly=merge kt2=300
    python3 tools/BalanceHarness/second_merge.py /tmp/m.json OUT.png

The flying and its rules are in CircleFight.cs; the look is circles_gif.py's.
"""
import json, math, sys
from PIL import Image, ImageDraw
from circles_gif import S, W, M, BG, PANEL, TEXT, DIM, COLOR, NAME, font, line, mix

src, out = sys.argv[1:]
f = json.load(open(src)); fights = f['fights']; kt = f['kt']
BEFORE = 20  # samples: the numbers at the second merge are read 1 s before it, while the angles still mean something
LEAD = 30
off = lambda q, o: (math.degrees(math.atan2(o[0] - q[0], o[1] - q[1]) - math.atan2(q[2], q[3])) + 180) % 360 - 180
def nose_on(s):
    for i in range(41, len(s)):
        for j in (0, 1):
            u, w = off(s[i - 1][j], s[i - 1][1 - j]), off(s[i][j], s[i][1 - j])
            if u * w <= 0 and abs(u) < 45 and abs(w) < 45: return i, j
    sys.exit('nobody gets the nose on')
def path(s, j):
    step = kt[j] / 1.94384 / 20
    return [((-1 if j == 0 else 1) * step * k, 0) for k in range(LEAD, 0, -1)] + [(q[j][1], q[j][0]) for q in s]

paths = {k: [path(s, j) for j in (0, 1)] for k, s in fights.items()}
box = {k: (min(x for p in ps for x, _ in p), min(y for p in ps for _, y in p), max(x for p in ps for x, _ in p), max(y for p in ps for _, y in p)) for k, ps in paths.items()}
w = (W - 3 * M) // 2; DRAW = 480; FOOT = 206; h = 50 + DRAW + FOOT; top = 84; H = top + h + 44
scale = min(min((w - 56) / (b[2] - b[0]), (DRAW - 50) / (b[3] - b[1])) for b in box.values())
im = Image.new('RGB', (W * S, H * S), BG); d = ImageDraw.Draw(im)
T = lambda x, y, t, c=TEXT, z=17, b=False, a='la': d.text((x * S, y * S), t, c, font(z, b), anchor=a)
T(M, 12, 'Max turns, all the way to the second merge', z=27, b=True)
T(M, 48, f'Burner and override held. In at {kt[0]:.0f} v {kt[1]:.0f} kt, {f["ft"]:,.0f} ft.', DIM, 20)

def jet(p, q, j, z=10, hollow=False):
    r = math.hypot(q[2], q[3]); fx, fy = q[3] / r, q[2] / r; z *= S
    d.polygon([(p[0] + (fx * a - fy * b) * z, p[1] + (fy * a + fx * b) * z) for a, b in ((1.5, 0), (-.9, .9), (-.4, 0), (-.9, -.9))], PANEL if hollow else COLOR[j], COLOR[j] if hollow else TEXT, int((2 if hollow else 1) * S))

for n, (k, title) in enumerate((('one', 'One circle'), ('two', 'Two circles'))):
    s, b, x0 = fights[k], box[k], M + n * (w + M)
    P = lambda q: ((x0 + w / 2 + (q[0] - (b[0] + b[2]) / 2) * scale) * S, (top + 50 + DRAW / 2 + (q[1] - (b[1] + b[3]) / 2) * scale) * S)
    d.rounded_rectangle([x0 * S, top * S, (x0 + w) * S, (top + h) * S], 10 * S, fill=PANEL)
    T(x0 + 14, top + 11, title, z=22, b=True)
    on, who = nose_on(s)
    for j in (0, 1): line(d, [P(q) for q in paths[k][j]], COLOR[j], 4 * S)
    a, c = (P(paths[k][j][LEAD + on]) for j in (0, 1))
    steps = 24  # the line of sight at the moment the first nose came on
    for i in range(0, steps, 2): d.line([tuple(u + (v - u) * t / steps for u, v in zip(a, c)) for t in (i, i + 1)], mix(TEXT, .6), int(1.5 * S))
    for j in (0, 1): jet((a, c)[j], s[on][j], j, 13, True)
    for j in (0, 1): jet(P(paths[k][j][-1]), s[-1][j], j)
    y = top + 50 + DRAW
    def table(y, head, at, color):
        T(x0 + 14, y, head, color, 19, True)
        for j in (0, 1):
            q, yy = s[at][j], y + 29 + 25 * j
            T(x0 + 14, yy, NAME[j], COLOR[j], 17, True)
            turn = f'{q[4] / 1.94384 / math.radians(max(q[5], .1)) * 3.28084:,.0f} ft'
            for right, t in ((.42, f'{q[4]:.0f} kt'), (.57, f'{q[5]:.0f}°/s'), (.78, turn), (1, f'{abs(off(q, s[at][1 - j])):.0f}° off')): T(x0 + 8 + (w - 22) * right, yy, t, a='ra')
    table(y + 6, f'{on / 20:.0f} s: {NAME[who].lower()} nose on first', on, COLOR[who])
    e = len(s) - 1 - BEFORE; o = [abs(off(s[e][j], s[e][1 - j])) for j in (0, 1)]; best = 0 if o[0] < o[1] else 1
    table(y + 112, f'{(len(s) - 1) / 20:.0f} s: second merge, {round(o[1 - best]) - round(o[best])}° ahead', e, COLOR[best])
    print(k, 'nose on', on / 20, NAME[who], [round(x) for x in (abs(off(s[on][0], s[on][1])), abs(off(s[on][1], s[on][0])))], 'merge', (len(s) - 1) / 20, [round(x) for x in o], 'stall', any(q[j][10] for q in s for j in (0, 1)))
y = top + h + 12; bar = 1000 / 3.28084 * scale
d.line([(M * S, (y + 11) * S), ((M + bar) * S, (y + 11) * S)], TEXT, 3 * S); T(M + bar + 10, y, '1,000 ft', z=18)
T(W - M, y + 1, 'Outlines: first nose on. Second merge numbers: 1 s before it', DIM, 17, a='ra')
im.resize((W * 2, H * 2), Image.LANCZOS).save(out)
