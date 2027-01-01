#!/usr/bin/env python3
"""A clip and a still of one fight from `Arena perchpaths --csv`: the jet in front (blue) and the one that started behind it (red), as ribbons in 3D.

perch_clip.py PATH.csv OUT_PREFIX T0 T1 "t:caption" "t:caption" ...      captions hold from their time on
"""
import csv, sys, os, subprocess, tempfile
import numpy as np
import matplotlib; matplotlib.use('Agg')
import matplotlib.pyplot as plt
from mpl_toolkits.mplot3d.art3d import Poly3DCollection, Line3DCollection
path, out, t0, t1 = sys.argv[1], sys.argv[2], float(sys.argv[3]), float(sys.argv[4])
caps = [(float(c.split(':', 1)[0]), c.split(':', 1)[1]) for c in sys.argv[5:]]
R = [[r for r in csv.DictReader(open(path)) if r['who'] == k] for k in '01']
def arr(r, a, b, c): return np.array([[float(x[a]), float(x[c]), float(x[b])] for x in r])  # x, z, height
P = [arr(r, 'x', 'y', 'z') for r in R]; U = [arr(r, 'ux', 'uy', 'uz') for r in R]; F = [arr(r, 'fx', 'fy', 'fz') for r in R]
T = np.array([float(x['t']) for x in R[0]]); sel = np.where((T >= t0) & (T <= t1))[0]
C = ['#4db2ff', '#ff6450']; BG = '#0d1626'; S = 55  # jets drawn bigger than life, m
mid = [np.concatenate([p[sel] for p in P])]; lo, hi = mid[0].min(0), mid[0].max(0); c = (lo + hi) / 2; half = max(hi - lo) / 2 * 0.92
def ribbon(k, i0, i1):
    side = np.cross(F[k], U[k]) * S * 0.45
    a, b = P[k] - side, P[k] + side
    return [np.array([a[i], b[i], b[i + 1], a[i + 1]]) for i in range(i0, i1)]
def jet(k, i):
    f, u = F[k][i], U[k][i]; r = np.cross(f, u); p = P[k][i]
    return [np.array([p + f * S * 1.6, p - f * S + r * S * 1.2, p - f * S * 0.5]), np.array([p + f * S * 1.6, p - f * S - r * S * 1.2, p - f * S * 0.5]), np.array([p - f * S * 0.2, p - f * S, p - f * S + u * S * 0.8])]
fig = plt.figure(figsize=(7.2, 9), dpi=120, facecolor=BG)
def draw(i, turn, still=False):
    fig.clf(); ax = fig.add_axes([-0.12, 0.10, 1.24, 0.84], projection='3d', facecolor=BG); ax.set_axis_off(); ax.view_init(24, 40 + turn)
    ax.set_xlim(c[0] - half, c[0] + half); ax.set_ylim(c[1] - half, c[1] + half); ax.set_zlim(c[2] - half, c[2] + half); ax.set_box_aspect((1, 1, 1), zoom=1.25)
    floor = lo[2] - half * 0.06
    g = np.linspace(-half, half, 9)
    ax.add_collection3d(Line3DCollection([[(c[0] + x, c[1] - half, floor), (c[0] + x, c[1] + half, floor)] for x in g] + [[(c[0] - half, c[1] + x, floor), (c[0] + half, c[1] + x, floor)] for x in g], colors='#24344f', linewidths=0.7))
    for k in (0, 1):
        i0 = sel[0]
        q = P[k][i0:i + 1]
        ax.plot(q[:, 0], q[:, 1], np.full(len(q), floor), color=C[k], alpha=0.25, lw=1)
        if i > i0: ax.add_collection3d(Poly3DCollection(ribbon(k, i0, i), facecolors=C[k], alpha=0.33, linewidths=0))
        ax.add_collection3d(Poly3DCollection(jet(k, i), facecolors=C[k], edgecolors='white', linewidths=0.5))
        if R[k][i]['gun'] == '1':
            e = P[k][i] + F[k][i] * min(900, np.linalg.norm(P[1 - k][i] - P[k][i])); ax.plot(*zip(P[k][i], e), color='#ffe08a', lw=1.6)
    if still:
        for n, (ct, _) in enumerate(caps):
            j = int(np.argmin(abs(T - ct)))
            for k in (0, 1): ax.text(*(P[k][j] + np.array([0, 0, S * 2.4])), str(n + 1), color='white', fontsize=13, weight='bold', ha='center', bbox=dict(boxstyle='circle,pad=0.2', fc=C[k], ec='none', alpha=0.9))
    d = np.linalg.norm(P[0][i] - P[1][i])
    fig.text(0.05, 0.955, 'Blue defends', color=C[0], fontsize=17, weight='bold'); fig.text(0.40, 0.955, 'Red started behind it', color=C[1], fontsize=17, weight='bold')
    if still:
        for n, (_, text) in enumerate(caps): fig.text(0.05, 0.035 + 0.032 * (len(caps) - 1 - n), f'{n + 1}  {text}', color='white', fontsize=14)
    else:
        now = [x for ct, x in caps if ct <= T[i] + 1e-6]
        fig.text(0.05, 0.905, now[-1] if now else '', color='white', fontsize=19)
        kt = [float(R[k][i]['speed']) * 1.944 for k in (0, 1)]
        fig.text(0.05, 0.03, f'{T[i] - t0:4.0f} s    {d * 3.281:,.0f} ft apart', color='#c8d4e6', fontsize=15)
        fig.text(0.95, 0.03, f'{kt[0]:.0f} kt', color=C[0], fontsize=15, ha='right'); fig.text(0.80, 0.03, f'{kt[1]:.0f} kt', color=C[1], fontsize=15, ha='right')
draw(sel[-1], 10, True); fig.savefig(out + '.png', facecolor=BG)
if os.environ.get('STILL') != '1':
    tmp = tempfile.mkdtemp()
    for n, i in enumerate(sel): draw(i, 25.0 * n / len(sel)); fig.savefig(f'{tmp}/{n:04}.png', facecolor=BG)
    subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-framerate', '10', '-i', f'{tmp}/%04d.png', '-vf', 'tpad=stop_mode=clone:stop_duration=2,scale=864:1080', '-r', '30', '-c:v', 'libx264', '-pix_fmt', 'yuv420p', '-movflags', '+faststart', out + '.mp4'], check=True)
