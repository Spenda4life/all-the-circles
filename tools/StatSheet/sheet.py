#!/usr/bin/env python3
"""Stat sheets of the two jets, as pictures, measured on any version of the game.

    python3 tools/StatSheet/sheet.py OUTDIR "0.9.2=v0.9.2"                                     one version: overview.png (balance, both jets, EM diagram), a sheet a jet, and both side by side
    python3 tools/StatSheet/sheet.py OUTDIR "0.9.2=v0.9.2" "Heavier radius jet=origin/main"    the same for the last one, and before and after for each jet that changed

A version is the name on the sheet, then = and a git tag, branch or commit, or . for the files as they are here. From 0.9.2 on.
Needs dotnet, Chrome or Chromium, and Pillow. The numbers come from Program.cs next to this, compiled with that version's sim/;
numbers.json in OUTDIR has them all. Balance is fights, not measured here: balance.json has the newest counts. The real jets' column is real.json, made once from the real-jets trial:
    python3 tools/StatSheet/sheet.py --real origin/hold-best-turn
"""
import hashlib, json, os, re, shutil, subprocess, sys, tempfile
from html import escape
from pathlib import Path
from PIL import Image, ImageChops

HERE = Path(__file__).resolve().parent; ROOT = HERE.parents[1]
NAME = {'rate': 'Rate jet', 'radius': 'Radius jet'}; REAL = {'rate': 'Real F-16C', 'radius': 'Real F/A-18C'}
WHAT = {'rate': 'Fastest turn it can hold, on a wide circle', 'radius': 'Tightest circle it can hold, at low speed'}
COLOR = {'rate': '#4db8ff', 'radius': '#ff9f43'}; GREY = '#9fb0c3'


# ---------------------------------------------------------------- numbers
def measure(ref, args=(), env=None):
    with tempfile.TemporaryDirectory() as d:
        src = ROOT
        if ref != '.':
            src = Path(d) / 'src'; src.mkdir()
            tar = subprocess.run(['git', '-C', ROOT, 'archive', ref, 'sim'], check=True, capture_output=True).stdout
            subprocess.run(['tar', '-x', '-C', src], input=tar, check=True)
        b = subprocess.run(['dotnet', 'build', '-c', 'Release', HERE / 'StatSheet.csproj', f'-p:SimDir={src}/sim', f'-p:IntermediateOutputPath={d}/obj/', '-o', f'{d}/out', '-v', 'q', '--nologo'], capture_output=True, text=True)
        if b.returncode: sys.exit(f'{ref} does not build:\n{b.stdout[-3000:]}')
        out = json.loads(subprocess.run(['dotnet', f'{d}/out/StatSheet.dll', *args], check=True, capture_output=True, text=True, env={**os.environ, **(env or {})}).stdout)
        hard = src / 'sim/bots/HardNumbers.cs'
        text = hard.read_text(encoding='utf-8').replace('\r\n', '\n') if hard.exists() else ''
        out['bots'] = hashlib.sha256(text[text.rfind('\n', 0, text.find('@"')) + 1:].encode()).hexdigest()[:12]
        return out


# ---------------------------------------------------------------- what is on the sheet
def n(x, places=0): return f'{x:,.{places}f}'
def ten(x): return n(round(x / 10) * 10)
def turn(t): return (f'{n(t["rate"], 1)}<i>°/s</i>', f'{ten(t["ft"])} ft, {n(t["kt"])} kt', t['rate'])
def circle(t): return (f'{ten(t["ft"])}<i>ft</i>', f'{n(t["rate"], 1)}°/s, {n(t["kt"])} kt', t['ft'])
def one(x, unit, places=0): return (f'{n(x, places)}<i>{unit}</i>', '', x)
def fast(t): return (f'{n(t["kt"])}<i>kt</i>', f'Mach {t["mach"]:.2f}', t['kt'])
def climb(t): return (f'{n(round(t["fpm"], -2))}<i>ft/min</i>', f'at {n(t["kt"])} kt', t['fpm'])
def over(j): return j['gOff'] > j['gOn'] + 0.1
NONE = ('none', '', None); DASH = ('–', '', None)

ROWS = [
    ('Build', '', [
        ('Weight', lambda j: one(j['weight'], 'lb')),
        ('Wing area', lambda j: one(j['wing'], 'sq ft')),
        ('Wing loading', lambda j: one(j['loading'], 'lb/sq ft', 1)),
        ('Thrust to weight, burner', lambda j: one(j['burnerRatio'], '', 2)),
        ('Thrust to weight, no burner', lambda j: one(j['dryRatio'], '', 2)),
        ('G limit', lambda j: (f'{j["gOn"]:g}<i>g</i>', '', j['gOn'])),
        ('G limit, limiter off', lambda j: (f'{round(j["gOff"], 2):g}<i>g</i>', '', j['gOff']) if over(j) else NONE),
        ('Critical angle', lambda j: (f'{n(j["critical"])}°', '', j['critical'])),
    ]),
    ('Turning', '13,000 ft, full burner, circles by radius', [
        ('Best held turn', lambda j: turn(j['held']['fastest'])),
        ('Tightest held circle', lambda j: circle(j['held']['tightest'])),
        ('Full pull, Rate gate', lambda j: turn(j['settles']['rate']) if 'settles' in j else DASH),
        ('Full pull, Radius gate', lambda j: circle(j['settles']['radius']) if 'settles' in j else DASH),
        ('Rate gate, no burner', lambda j: turn(j['settlesDry']['rate']) if 'settlesDry' in j else DASH),
        ('Radius gate, no burner', lambda j: circle(j['settlesDry']['radius']) if 'settlesDry' in j else DASH),
        ('Hardest turn, limiter on', lambda j: turn(j['on'])),
        ('Hardest turn, limiter off', lambda j: turn(j['off']) if over(j) else NONE),
    ]),
    ('Speed', '', [
        ('Top speed, 13,000 ft', lambda j: fast(j['top'])),
        ('Top speed, 30,000 ft', lambda j: fast(j['heights'][2]['top'])),
        ('250 to 400 kt, burner', lambda j: one(j['speedUp'], 's', 1)),
        ('250 to 400 kt, no burner', lambda j: one(j['speedUpDry'], 's', 1)),
        ('Best climb, sea level', lambda j: climb(j['climb'])),
        ('Best climb, no burner', lambda j: climb(j['climbDry'])),
        ('Roll rate at 350 kt', lambda j: one(j['roll'], '°/s')),
    ]),
]
HERO = [('Best held turn', lambda j: turn(j['held']['fastest'])), ('Tightest held circle', lambda j: circle(j['held']['tightest'])),
        ('Hardest turn, limiter off', lambda j: turn(j['off'])), ('Top speed', lambda j: fast(j['top']))]


def table(cols, change=False):
    """cols: (heading, numbers, color, main?). With change, a last column says how far the second is from the first."""
    grid = f'grid-template-columns: 1fr {" ".join("%dpx" % (190 if len(cols) + change > 2 else 250) for _ in cols)}{" 130px" if change else ""}'
    out = [f'<div class="row head" style="{grid}"><div></div>' + ''.join(f'<div style="color:{c}">{escape(h)}</div>' for h, _, c, _ in cols) + ('<div>Change</div>' if change else '') + '</div>']
    for title, note, rows in ROWS:
        out.append(f'<div class="group"><b>{title}</b><span>{note}</span></div>')
        for label, get in rows:
            cells, vals = [], [get(j) for _, j, _, _ in cols]
            for (main, sub, _), (_, _, _, strong) in zip(vals, cols):
                cells.append(f'<div class="{"v" if strong else "v weak"}">{main}{f"<small>{sub}</small>" if sub else ""}</div>')
            moved = ''
            if change:
                a, b = vals[0][2], vals[1][2]
                p = None if a is None or b is None else round((b / a - 1) * 100)
                moved = f'<div class="v delta{"" if p else " same"}">{"same" if not p else f"{p:+d}%".replace("-", "−")}</div>'
            out.append(f'<div class="row" style="{grid}"><div class="l">{label}</div>{"".join(cells)}{moved}</div>')
    return '<section class="card table">' + ''.join(out) + '</section>'


# ---------------------------------------------------------------- drawings
def outline(jet, color, size):
    """The jet from above, from the menu's own outlines."""
    text = (ROOT / 'game/JetOutlines.cs').read_text()
    block = text[text.index(' F16 =' if jet == 'rate' else ' SuperHornet ='):]
    loops = [[int(x) for x in m.split(',')] for m in re.findall(r'\{ ([-\d, ]+) \}', block[:block.index('};')])]
    path = lambda l: 'M' + 'L'.join(f'{x},{y}' for x, y in zip(l[::2], l[1::2])) + 'Z'
    ys = loops[0][1::2]; mid = (min(ys) + max(ys)) / 2
    return (f'<svg width="{size}" height="{size}" viewBox="-960 -960 1920 1920"><g transform="translate(0 {-mid})" stroke="{color}" stroke-linejoin="round">'
            f'<path d="{path(loops[0])}" fill="{color}" fill-opacity=".16" stroke-width="16"/>' + ''.join(f'<path d="{path(l)}" fill="{color}" fill-opacity=".25" stroke-width="9"/>' for l in loops[1:]) + '</g></svg>')


def line(points):
    points = sorted(points); keep = []
    for p in points:
        if not keep or p[0] - keep[-1][0] > 4: keep.append(p)
    return keep


def chart(jets):
    """Turn rate against speed: what it can hold, and the hardest turn there is. jets: (name, numbers, color)."""
    W, H, L, B, T = 612, 430, 52, 52, 20
    lone = len(jets) == 1
    top = max(j['off']['rate'] for _, j, _ in jets); top = 10 * (int(top // 10) + 1)
    X = lambda v: L + v / 900 * (W - L - 14); Y = lambda r: H - B - r / top * (H - B - T)
    s = [f'<svg width="{W}" height="{H}" viewBox="0 0 {W} {H}">']
    for r in range(0, top + 1, 10): s.append(f'<line x1="{L}" x2="{W - 14}" y1="{Y(r)}" y2="{Y(r)}" class="gridline"/><text x="{L - 10}" y="{Y(r) + 7}" class="tick" text-anchor="end">{r}</text>')
    for v in range(0, 901, 300): s.append(f'<text x="{X(v)}" y="{H - B + 28}" class="tick" text-anchor="{"end" if v == 900 else "middle"}">{v}{" kt" if v == 900 else ""}</text>')
    def draw(points, color, width, extra=''):
        pts = [(X(v), Y(r)) for v, r in line(points) if v <= 900]
        s.append(f'<polyline points="{" ".join(f"{x:.1f},{y:.1f}" for x, y in pts)}" fill="none" stroke="{color}" stroke-width="{width}" stroke-linejoin="round" stroke-linecap="round" {extra}/>')
    for _, j, c in jets:
        draw(j['curves']['off'], c, 3, 'stroke-dasharray="3 8"')
        if lone: draw(j['curves']['on'], c, 3, 'stroke-opacity=".55"')
        draw(j['curves']['held'], c, 5)
    for _, j, c in jets:
        for t in (j['held']['fastest'], j['held']['tightest']): s.append(f'<circle cx="{X(t["kt"])}" cy="{Y(t["rate"])}" r="7" fill="{c}" stroke="#121a25" stroke-width="3"/>')
    c = jets[0][2] if lone else '#c9d4e0'
    key = [('Held', f'stroke="{c}" stroke-width="5"')] + ([('Full pull', f'stroke="{c}" stroke-width="3" stroke-opacity=".55"')] if lone else []) + [('Limiter off', f'stroke="{c}" stroke-width="3" stroke-dasharray="3 8"')]
    keys = ''.join(f'<span><svg width="34" height="10"><line x1="3" x2="31" y1="5" y2="5" stroke-linecap="round" {st}/></svg>{k}</span>' for k, st in key)
    return f'<div class="panel"><h3>Turn rate by speed, °/s</h3><div class="key">{keys}</div>' + ''.join(s) + '</svg></div>'


def circles(jets):
    """The circles to scale, all leaving from one point."""
    W, H = 340, 430
    lone = len(jets) == 1
    if lone:
        _, j, c = jets[0]
        rings = [('Best held turn', j['held']['fastest']['ft'], c, ''), ('Tightest held', j['held']['tightest']['ft'], c, ''), ('Limiter off', j['off']['ft'], c, 'stroke-dasharray="3 8"')]
    else:
        rings = [(k, j['held']['tightest']['ft'], c, '') for k, j, c in jets] + [(k, j['off']['ft'], c, 'stroke-dasharray="3 8"') for k, j, c in jets]
    most = max(r[1] for r in rings); R = (W - 16) / 2
    s = [f'<svg width="{W}" height="{H}" viewBox="0 0 {W} {H}">']
    for _, ft, c, st in rings:
        r = ft / most * R
        s.append(f'<circle cx="{W / 2}" cy="{2 * R + 10 - r}" r="{r:.1f}" fill="{c if lone else "none"}" fill-opacity=".05" stroke="{c}" stroke-width="3.5" stroke-linecap="round" {st}/>')
    unit = 1000 / most * R
    s.append(f'<line x1="{W / 2 - unit / 2}" x2="{W / 2 + unit / 2}" y1="{2 * R + 46}" y2="{2 * R + 46}" stroke="#f1f5fa" stroke-width="3"/><text x="{W / 2}" y="{2 * R + 78}" class="tick" text-anchor="middle">1,000 ft</text></svg>')
    title, key = ('Turn circles', ['Best held', 'tightest', 'limiter off']) if lone else ('Tightest circles', ['Held', 'limiter off (dotted)'])
    return f'<div class="panel"><h3>{title}, to scale</h3><div class="key">{", ".join(key)}</div>' + ''.join(s) + '</div>'


# ---------------------------------------------------------------- the page
CSS = '''
*{box-sizing:border-box;margin:0} body{width:1080px;background:#0b0f15;color:#f1f5fa;font:400 27px/1.25 Inter,"DejaVu Sans",Arial,sans-serif;padding:36px;font-variant-numeric:tabular-nums}
header{display:flex;align-items:center;gap:20px;margin-bottom:22px} header>div{flex:1} h1{font-size:64px;line-height:1.05;letter-spacing:-.02em;font-weight:800} header small{font-size:22px} header p{color:#93a4b8;font-size:28px;margin-top:10px}
.pill{display:inline-block;font-size:26px;font-weight:600;border:2px solid;border-radius:99px;padding:4px 18px;margin-bottom:14px}
.card,.panel{background:#121a25;border-radius:18px} .heroes{display:grid;grid-template-columns:repeat(4,1fr);gap:14px;margin-bottom:14px}
.hero{background:#121a25;border-radius:18px;padding:18px 16px 16px} .hero h3{font-size:21px;font-weight:500;color:#93a4b8;height:54px} .hero b{font-size:52px;line-height:1.1;letter-spacing:-.03em;font-weight:800;white-space:nowrap} .hero b i{font-size:25px;letter-spacing:0;margin-left:5px} .hero small{display:block;font-size:21px;color:#c9d4e0;margin-top:4px}
i{font-style:normal;color:#93a4b8;font-weight:400;font-size:.72em;margin-left:5px}
.panels{display:grid;grid-template-columns:626px 368px;gap:14px;margin-bottom:14px} .panel{padding:18px 6px 6px} .panel h3{font-size:25px;font-weight:600;padding:0 14px} .key{font-size:20px;color:#93a4b8;padding:4px 14px 0;height:34px;white-space:nowrap} .key span{margin-right:18px} .key svg{margin-right:8px;vertical-align:middle} .panel>svg{display:block;margin:0 auto}
.tick{fill:#93a4b8;font-size:20px} .gridline{stroke:#243142;stroke-width:1.5}
.table{padding:14px 24px 16px} .row{display:grid;align-items:center;min-height:50px;border-top:1.5px solid #1e2937;column-gap:8px} .row.head{border:0;min-height:44px;font-size:24px;font-weight:700;text-align:right} .row>div:not(:first-child){text-align:right}
.group{padding:22px 0 8px;font-size:22px} .group b{color:#f1f5fa;font-size:25px;margin-right:14px} .group span{color:#93a4b8} .head+.group{padding-top:0;margin-top:-36px}
.l{color:#c9d4e0;font-size:26px} .v{font-weight:700;font-size:29px;padding:6px 0;white-space:nowrap} .v small{display:block;font-weight:400;font-size:19.5px;color:#93a4b8;letter-spacing:-.01em} .weak{font-weight:500;color:#b3c0ce} .delta{font-size:26px} .same{color:#5f7186;font-weight:400}
.bot{display:flex;gap:30px;align-items:center;padding:20px 24px;margin-bottom:14px} .bot b{font-size:40px;font-weight:800;white-space:nowrap} .bot .k{color:#93a4b8;font-size:21px} .bot p{font-size:24px;color:#c9d4e0} .bots{display:grid;grid-template-columns:1fr 1fr;gap:14px} .bots .bot{display:block}
footer{color:#93a4b8;font-size:20px;line-height:1.45;margin-top:18px}
.pad{padding:22px 24px} .card h3{font-size:32px;font-weight:700} .card h3 span{font-size:23px;font-weight:400;color:#93a4b8;margin-left:12px} .in{padding:0 24px} .legend{font-size:23px;color:#c9d4e0;margin:8px 0 6px} .legend span{margin-right:30px} .legend svg{vertical-align:middle;margin-right:10px} s{display:inline-block;width:20px;height:20px;border-radius:5px;margin-right:10px;vertical-align:-2px}
.bar{display:grid;grid-template-columns:180px 1fr;align-items:start;margin-top:10px} .bar>b{font-size:27px;font-weight:500;line-height:50px} .size{font-size:21px;color:#93a4b8;margin-top:20px} .size b{font-size:34px;color:#f1f5fa;margin-right:14px} .track{position:relative;display:flex;gap:3px;height:50px;margin-bottom:30px;color:#0b0f15;font-weight:800;font-size:31px;line-height:50px} .track .a{background:#4db8ff;border-radius:8px 0 0 8px;padding-left:14px} .track .b{flex:1;background:#ff9f43;border-radius:0 8px 8px 0;text-align:right;padding-right:14px}
.track u{position:absolute;top:-7px;width:7px;height:64px;margin-left:-3.5px;background:#fff;border:1.5px solid #121a25;border-radius:3px} .track em{position:absolute;top:56px;transform:translateX(-50%);font:400 20px/1.2 Inter,sans-serif;color:#c9d4e0;white-space:nowrap} .foot{font-size:21px;color:#93a4b8;margin-top:8px}
.jets{display:grid;grid-template-columns:1fr 1fr;text-align:center;margin-bottom:12px} .jet svg{display:block;margin:-14px auto -12px} .jet h2{font-size:46px;letter-spacing:-.02em;font-weight:800} .jet p{font-size:23px;color:#93a4b8}
.tape{display:grid;grid-template-columns:1fr 330px 1fr;align-items:center;text-align:center;border-top:1.5px solid #1e2937;min-height:58px} .tape .v{font-size:36px;padding:7px 0} .tape .l{font-size:23px;color:#93a4b8} .tape .v small{font-size:21px} .tape .v small:empty{display:none}
.faint{fill:#71849b;font-size:18px} .gate{fill:#f1f5fa;font-size:22px;font-weight:600;paint-order:stroke;stroke:#121a25;stroke-width:6px}
'''


def bot(jet, d):
    """Which Hard bot flies it, and how far this jet is from the one it learned on."""
    known = json.loads((HERE / 'bots.json').read_text()).get(d['bots'])
    if not known: return 'Not named yet', 'This version\'s Hard bot numbers are not in tools/StatSheet/bots.json.'
    b = known[jet]; off = round((d[jet]['kg'] / b['trained_kg'] - 1) * 100)
    was = f'{n(b["trained_kg"] * 2.204623)} lb'
    return b['name'], f'Trained on this jet\'s weight, {was}.' if not off else f'Trained when the jet weighed {was}. It is {abs(off)}% {"heavier" if off > 0 else "lighter"} now.'


def bot_card(jet, d, color, short=False):
    name, text = bot(jet, d)
    return f'<div class="card bot"><div><div class="k">Hard bot{" in the " + NAME[jet].lower() if short else ""}</div><b style="color:{color}">{name}</b></div><p>{text}</p></div>'


def shoot(path, body):
    chrome = next((c for c in ('google-chrome', 'chromium', 'chromium-browser', 'chrome', r'C:\Program Files\Google\Chrome\Application\chrome.exe') if shutil.which(c)), None) or sys.exit('needs Chrome or Chromium')
    with tempfile.TemporaryDirectory() as d:
        (Path(d) / 'p.html').write_text(f'<!DOCTYPE html><meta charset="utf-8"><style>{CSS}</style><body>{body}', encoding='utf-8')
        r = subprocess.run([chrome, '--headless=new', '--no-sandbox', '--disable-gpu', '--hide-scrollbars', f'--user-data-dir={d}/c', '--force-device-scale-factor=1.5', '--window-size=1080,3400', f'--screenshot={d}/p.png', (Path(d) / 'p.html').as_uri()], capture_output=True, text=True)
        if not (Path(d) / 'p.png').exists(): sys.exit(r.stderr[-2000:])
        im = Image.open(f'{d}/p.png').convert('RGB')
        end = ImageChops.difference(im, Image.new('RGB', im.size, im.getpixel((0, 0)))).getbbox()[3]
        im.crop((0, 0, im.width, min(end + 54, im.height))).save(path, optimize=True)
    print(path)


HOW = ('Speeds are true airspeed. Held: full burner, no speed or height lost. Gates: what a full pull settles at, started near its speed. Full pull line: the first moments of a pull begun at that speed, so it jumps where the gate changes. Limiter off: stick eased to stay just short of the stall. Thrust to weight is the sea level rating. Measured on the game\'s own flight code.')
REAL_NOTE = ' Real jet: our flight model set to wind tunnel, NASA and Navy figures, 60% fuel, four missiles, so its turns and speeds are estimates.'


def head(title, sub, pill, color, art):
    return f'<header><div><span class="pill" style="color:{color}">{escape(pill)}</span><h1>{title}</h1><p>{sub}</p></div>{art}</header>'


def sheet(path, jet, name, d, real):
    j, c = d[jet], COLOR[jet]
    heroes = ''.join(f'<div class="hero"><h3>{k}</h3><b>{g(j)[0]}</b><small>{g(j)[1]}</small></div>' for k, g in HERO)
    shoot(path, head(NAME[jet], WHAT[jet] + '<br><small>Numbers at 13,000 ft on full burner unless they say otherwise</small>', name, c, outline(jet, c, 230)) + f'<div class="heroes">{heroes}</div>' + bot_card(jet, d, c)
          + f'<div class="panels">{chart([(name, j, c)])}{circles([(name, j, c)])}</div>' + table([('In the game', j, c, True), (REAL[jet], real[jet], GREY, False)]) + f'<footer>Turns, speed and roll at 13,000 ft unless it says so. {HOW}{REAL_NOTE}</footer>')


def compare(path, jet, before, after):
    (a, da), (b, db) = before, after; c = COLOR[jet]
    jets = [(a, da[jet], GREY), (b, db[jet], c)]
    shoot(path, head(NAME[jet], f'<span style="color:{GREY}">{escape(a)}</span> against <span style="color:{c}">{escape(b)}</span>', 'Before and after', c, outline(jet, c, 230))
          + f'<div class="panels">{chart(jets)}{circles(jets)}</div>' + bot_card(jet, db, c)
          + table([('Before', da[jet], GREY, False), ('After', db[jet], c, True)], True) + f'<footer>Turns, speed and roll at 13,000 ft unless it says so. {HOW}</footer>')


def both(path, name, d):
    jets = [(NAME[k], d[k], COLOR[k]) for k in NAME]
    shoot(path, head(f'<span style="color:{COLOR["rate"]}">Rate jet</span> v <span style="color:{COLOR["radius"]}">radius jet</span>', 'The same numbers side by side', name, '#c9d4e0', outline('rate', COLOR['rate'], 165) + outline('radius', COLOR['radius'], 165))
          + f'<div class="panels">{chart(jets)}{circles(jets)}</div><div class="bots">{"".join(bot_card(k, d, COLOR[k], True) for k in NAME)}</div>'
          + table([(NAME[k], d[k], COLOR[k], True) for k in NAME]) + f'<footer>Turns, speed and roll at 13,000 ft unless it says so. {HOW}</footer>')

# ---------------------------------------------------------------- the one page: balance, both jets, EM diagram
def em(d):
    """Both jets' energy-maneuverability diagram on one chart: g and radius lines, what each holds, its hardest turn, and its two gates."""
    W, H, L, B, T, V, top = 1008, 600, 56, 48, 14, 900, 32
    X = lambda v: L + v / V * (W - L - 16); Y = lambda r: H - B - r / top * (H - B - T)
    s = [f'<svg width="{W}" height="{H}" viewBox="0 0 {W} {H}"><clipPath id="in"><rect x="{L}" y="{T}" width="{W - L - 16}" height="{H - B - T}"/></clipPath>']
    for r in range(0, top, 10): s.append(f'<line x1="{L}" x2="{W - 16}" y1="{Y(r)}" y2="{Y(r)}" class="gridline"/><text x="{L - 10}" y="{Y(r) + 7}" class="tick" text-anchor="end">{r}</text>')
    for v in range(0, V + 1, 100 * (V // 900)): s.append(f'<text x="{X(v)}" y="{H - B + 30}" class="tick" text-anchor="{"end" if v == V else "middle"}">{v}{" kt" if v == V else ""}</text>' if v % 200 == 0 or v == V else '')
    poly = lambda pts, st: s.append(f'<polyline clip-path="url(#in)" points="{" ".join(f"{X(v):.1f},{Y(r):.1f}" for v, r in pts)}" fill="none" stroke-linejoin="round" stroke-linecap="round" {st}/>')
    rate = lambda g, kt: 57.2958 * 9.81 * (g * g - 1) ** .5 / (kt / 1.943844)
    for g in (2, 4, 6, 8, 10, 14):
        poly([(v, rate(g, v)) for v in range(60, V + 1, 10)], 'stroke="#3a4b60" stroke-width="1.5"')
        s.append(f'<text x="{W - 22}" y="{Y(rate(g, V)) - 5}" class="faint" text-anchor="end">{g} g</text>')
    for ft in (1000, 2000, 4000):
        k = 57.2958 / (ft / 3.28084) / 1.943844  # deg/s a knot
        poly([(0, 0), (V, k * V)], 'stroke="#3a4b60" stroke-width="1.5" stroke-dasharray="7 7"')
        v = min(V * .93, (top - 1.6) / k)
        s.append(f'<text x="{X(v) - 10}" y="{Y(k * v) + 4}" class="faint" text-anchor="end">{ft:,} ft</text>')
    for k in NAME: poly([p for p in line(d[k]['curves']['off']) if p[0] <= V], f'stroke="{COLOR[k]}" stroke-width="3.5" stroke-dasharray="2 9"')
    for k in NAME: poly([p for p in line(d[k]['curves']['held']) if p[0] <= V], f'stroke="{COLOR[k]}" stroke-width="6"')
    for k in NAME:
        for gate, t in d[k]['settles'].items():
            x, y = X(t['kt']), Y(t['rate'])
            s.append(f'<circle cx="{x}" cy="{y}" r="10" fill="{COLOR[k]}" stroke="#121a25" stroke-width="4"/><text x="{x}" y="{y + (36 if k == "radius" else -20)}" class="gate" text-anchor="middle">{gate.capitalize()}</text>')
    return ''.join(s) + '</svg>'


TAPE = [
    ('Best held turn', lambda j: turn(j['held']['fastest'])), ('Tightest held circle', lambda j: circle(j['held']['tightest'])),
    ('Hardest turn, limiter off', lambda j: turn(j['off'])), ('Top speed', lambda j: fast(j['top'])),
    ('Full pull, Rate gate', lambda j: (f'{n(j["settles"]["rate"]["kt"])}<i>kt</i>', '', 0)), ('Full pull, Radius gate', lambda j: (f'{n(j["settles"]["radius"]["kt"])}<i>kt</i>', '', 0)),
    ('G limit / limiter off', lambda j: (f'{j["gOn"]:g} / {round(j["gOff"], 2):g}<i>g</i>', '', 0)),
    ('Thrust to weight, burner / dry', lambda j: (f'{j["burnerRatio"]:.2f} / {j["dryRatio"]:.2f}', '', 0)),
    ('Weight', lambda j: one(j['weight'], 'lb')), ('Roll rate', lambda j: one(j['roll'], '°/s')),
]


def overview(path, name, d, ref):
    b = json.loads((HERE / 'balance.json').read_text())
    bars = []
    for g in b['groups']:
        out = f'{g["left_out"]} draws and SAM endings left out' if g.get('left_out') is not None else 'draws and SAM endings left out'
        bars.append(f'<div class="size"><b>{g["name"]}</b>{n(g["fights"])} fights, {out}</div>')
        for r in g['rows']:
            goal = f'goal {r["goal"]}{"" if r["goal"] == 50 else "+" if r["goal"] > 50 else " or less"}'
            bars.append(f'<div class="bar"><b>{r["name"]}</b><div class="track"><div class="a" style="width:calc({r["share"]}% - 1.5px)">{r["share"]}</div><div class="b">{100 - r["share"]}</div>'
                        f'<u style="left:{r["goal"]}%"></u><em style="left:{r["goal"]}%">{goal}</em></div></div>')
    last = subprocess.run(['git', '-C', ROOT, 'diff', '--quiet', b['jets'], ref, '--', 'sim/flight'], capture_output=True).returncode if ref != '.' else 0
    note = f'Best bots so far ({b["bots"]["rate"]} v {b["bots"]["radius"]}), {b["date"]}. {b["note"]} Wins are within about {max(g["error"] for g in b["groups"])} either way.' + (' The jets have changed since these fights.' if last else '')
    key = ''.join(f'<span><s style="background:{COLOR[k]}"></s>{NAME[k]}</span>' for k in NAME)
    jets = ''.join(f'<div class="jet">{outline(k, COLOR[k], 250)}<h2 style="color:{COLOR[k]}">{NAME[k]}</h2><p>{WHAT[k].split(",")[0]}</p></div>' for k in NAME)
    tape = ''.join('<div class="tape">' + '<div class="v">{0}<small>{1}</small></div><div class="l">{4}</div><div class="v">{2}<small>{3}</small></div></div>'.format(*get(d['rate'])[:2], *get(d['radius'])[:2], label) for label, get in TAPE)
    shoot(path, f'<header><div><h1>Jets and balance</h1><p>{escape(name)}</p></div></header>'
          f'<section class="card pad"><h3>Balance <span>rate jet\'s share of 100</span></h3><div class="legend">{key}</div>{"".join(bars)}<p class="foot">{escape(note)}</p></section>'
          f'<section class="card pad" style="margin-top:14px"><div class="jets">{jets}</div>{tape}</section>'
          f'<section class="card" style="margin-top:14px;padding:22px 0 8px"><h3 class="in">EM diagram <span>turn rate (°/s) by speed</span></h3><div class="legend in"><span><svg width="44" height="10"><line x1="4" x2="40" y1="5" y2="5" stroke="#c9d4e0" stroke-width="6" stroke-linecap="round"/></svg>held</span><span><svg width="44" height="10"><line x1="4" x2="40" y1="5" y2="5" stroke="#c9d4e0" stroke-width="3.5" stroke-linecap="round" stroke-dasharray="2 9"/></svg>limiter off</span><span><svg width="26" height="20"><circle cx="11" cy="10" r="8" fill="#c9d4e0"/></svg>full pull gate</span></div>{em(d)}</section>'
          f'<footer>Turns, speed and roll at 13,000 ft on full burner, true airspeed, circles by radius. Roll at 350 kt. Two-circle and one-circle: who gains position in those turns.</footer>')


def main():
    if len(sys.argv) == 3 and sys.argv[1] == '--real':
        (HERE / 'real.json').write_text(json.dumps({k: {a: b for a, b in v.items() if a not in ('curves', 'settles', 'settlesDry')} for k, v in measure(sys.argv[2], ['fixed'], {'REAL_JETS': '1'}).items() if k in NAME}, indent=1) + '\n')
        return
    if len(sys.argv) not in (3, 4) or any('=' not in v for v in sys.argv[2:]): sys.exit(__doc__)
    out = Path(sys.argv[1]); out.mkdir(parents=True, exist_ok=True)
    real = json.loads((HERE / 'real.json').read_text())
    versions = [(v.rpartition('=')[0], measure(v.rpartition('=')[2])) for v in sys.argv[2:]]
    (out / 'numbers.json').write_text(json.dumps(dict(versions), indent=1))
    name, d = versions[-1]
    for jet in NAME: sheet(out / f'{jet}-jet.png', jet, name, d, real)
    both(out / 'both-jets.png', name, d)
    overview(out / 'overview.png', name, d, sys.argv[-1].rpartition('=')[2])
    if len(versions) == 2:
        for jet in NAME:
            moved = [(get(versions[0][1][jet])[2], get(d[jet])[2]) for _, _, rows in ROWS for _, get in rows]
            same = all(x == y or (x and y and abs(y / x - 1) < 0.005) for x, y in moved)
            if same: print(f'{NAME[jet]}: no change')
            else: compare(out / f'{jet}-jet-before-and-after.png', jet, versions[0], versions[1])


if __name__ == '__main__': main()
