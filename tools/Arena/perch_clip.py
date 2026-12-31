#!/usr/bin/env python3
"""A clip or picture of one training set from "Arena perchtrace ... 0.1": perch_clip.py TRACE.csv OUT.mp4|OUT.png "title" [TRACE2.csv "title2"]
Seen from above (north up) and from the side; blue is the attacker, orange the defender, the line is the last 6 seconds."""
import csv, sys, math, subprocess, tempfile, os
import matplotlib; matplotlib.use('Agg')
import matplotlib.pyplot as plt
out = sys.argv[2]; sets = [(sys.argv[1], sys.argv[3])] + ([(sys.argv[4], sys.argv[5])] if len(sys.argv) > 5 else [])
A, B, INK, GRID = '#2a78d6', '#eb6834', '#0b0b0b', '#e1e0d9'
plt.rcParams.update({'font.size': 13, 'font.family': 'DejaVu Sans', 'text.color': INK})
def read(f):
    rows, end = [], ''
    for l in open(f):
        if l.startswith('end'): end = l.split(); continue
        rows.append(l.strip())
    return [{k: v if k == 'move' else float(v) for k, v in r.items()} for r in csv.DictReader(rows)], end
data = [(read(f), t) for f, t in sets]
def jet(ax, x, y, dx, dy, size, c):
    n = math.hypot(dx, dy) or 1; dx, dy = dx / n * size, dy / n * size
    ax.fill([x + dx, x - dx * .6 - dy * .6, x - dx * .3, x - dx * .6 + dy * .6], [y + dy, y - dy * .6 + dx * .6, y - dy * .3, y - dy * .6 - dx * .6], color=c, zorder=5, lw=0)
def draw(ax, rows, i, title, whole, end):
    ax.clear(); xs = [r[k] for r in rows for k in ('ax', 'bx')]; zs = [r[k] for r in rows for k in ('az', 'bz')]
    span = max(max(xs) - min(xs), max(zs) - min(zs)) * .56 + 100; cx, cz = (max(xs) + min(xs)) / 2, (max(zs) + min(zs)) / 2
    r = rows[i]; j = max(1, i)
    for k, c in (('a', A), ('b', B)):
        s = 0 if whole else max(0, i - 60)
        ax.plot([q[k + 'x'] for q in rows[s:i + 1]], [q[k + 'z'] for q in rows[s:i + 1]], color=c, lw=2, solid_capstyle='round')
        marks = range(0, i + 1, 30) if whole else [i]
        for m in list(marks) + [i]:
            m1 = max(1, m); jet(ax, rows[m][k + 'x'], rows[m][k + 'z'], rows[m1][k + 'x'] - rows[m1 - 1][k + 'x'], rows[m1][k + 'z'] - rows[m1 - 1][k + 'z'], span * (.05 if not whole or m == i else .03), c)
    if whole:
        for m in range(0, i + 1, 30): ax.plot([rows[m]['ax'], rows[m]['bx']], [rows[m]['az'], rows[m]['bz']], color='#898781', lw=.6, zorder=1)
    ax.set_xlim(cx - span, cx + span); ax.set_ylim(cz - span, cz + span); ax.set_aspect('equal'); ax.set_xticks([]); ax.set_yticks([])
    for s in ax.spines.values(): s.set_color(GRID)
    ax.plot([cx - span * .92, cx - span * .92 + 304.8], [cz - span * .92] * 2, color=INK, lw=2); ax.text(cx - span * .92, cz - span * .87, '1,000 ft', fontsize=11)
    ax.set_title(title, loc='left', fontsize=15, fontweight='bold')
    note = f"{r['t']:.0f} s   {r['d'] * 3.28084:,.0f} ft apart   attacker {(r['yA'] - r['yB']) * 3.28084:+,.0f} ft"
    if end and i == len(rows) - 1: note += {'1': '   enemy shot down', '-1': '   attacker shot down', '0': '   no kill'}[end[1]]
    ax.text(.02, .97, note, transform=ax.transAxes, va='top', fontsize=12)
YO = {'HighYoYo': 'high yo-yo', 'TrailHigh': 'high yo-yo', 'LowYoYo': 'low yo-yo', 'TrailLow': 'low yo-yo'}
def side(ax, rows, i):
    """Height by time, both jets, the yo-yos shaded."""
    ax.clear(); t = [r['t'] for r in rows]; F = 3.28084; base = min(min(r['yA'], r['yB']) for r in rows)
    for k, c in (('yA', A), ('yB', B)): ax.plot(t[:i + 1], [(r[k] - base) * F for r in rows[:i + 1]], color=c, lw=2)
    s = None
    for m in range(i + 2):
        now = YO.get(rows[m].get('move')) if m <= i else None
        if s and s[1] != now:
            if t[m - 1] - t[s[0]] > .35:
                ax.axvspan(t[s[0]], t[m - 1], color='#e1e0d9', lw=0, zorder=0); ax.text(t[s[0]], (max(max(r['yA'], r['yB']) for r in rows) - base) * F * 1.04, s[1], fontsize=12, fontweight='bold')
            s = None
        if now and not s: s = (m, now)
    ax.set_xlim(0, t[-1]); ax.set_ylim(-60, (max(max(r['yA'], r['yB']) for r in rows) - base) * F * 1.16)
    ax.spines[['top', 'right']].set_visible(False); ax.set_xlabel('seconds'); ax.set_ylabel('height, ft'); ax.tick_params(labelsize=11)
n = len(data); fig, axs = plt.subplots(2, n, figsize=(7.2 * n, 10.4), dpi=100, squeeze=False, gridspec_kw={'height_ratios': [3, 1]}); fig.patch.set_facecolor('#fcfcfb'); fig.subplots_adjust(left=.13 / n, right=.98, top=.95, bottom=.11, wspace=.12, hspace=.07)
def frame(i, whole):
    for q, ((rows, end), t) in enumerate(data): m = min(i, len(rows) - 1); draw(axs[0][q], rows, m, t, whole, end); side(axs[1][q], rows, m)
for x, txt, c in ((.13, 'Top: seen from above', INK), (.48, 'Attacker', A), (.66, 'Defender', B)): fig.text(x / n, .02, txt, color=c, fontsize=13, fontweight='bold' if c != INK else 'normal')
last = max(len(x[0][0]) for x in data)
if out.endswith('.png'): frame(last, True); fig.savefig(out); sys.exit()
with tempfile.TemporaryDirectory() as d:
    for k, f in enumerate(list(range(0, last, 2)) + [last - 1] * 15): frame(f, False); fig.savefig(f'{d}/{k:05}.png')
    subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-framerate', '8', '-i', f'{d}/%05d.png', '-pix_fmt', 'yuv420p', '-vf', 'pad=ceil(iw/2)*2:ceil(ih/2)*2', out], check=True)
