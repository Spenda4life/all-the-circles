"""slope.py START OUT STEP CSV [CSV ...] (same axes and step): fits a slope for every number to "grad" runs, shrinks each by how much luck is in it, and writes
START with the numbers moved along it, the largest by STEP of its range. Needs the SPEC's bounds: SPEC=file in the environment."""
import sys, os, csv, math
import numpy as np
start, out, step, files = sys.argv[1], sys.argv[2], float(sys.argv[3]), sys.argv[4:]
ax = {}
for l in open(os.environ['SPEC']):
    p = l.split('#')[0].split()
    if p and p[0] == 'x': ax[p[1]] = (float(p[2]), float(p[3]), len(p) > 4)
X, Y, foe = [], [], []
for f in files:
    r = list(csv.reader(open(f))); names = r[0][8:]; at = np.array([float(v) for v in r[1][8:]])
    d = np.array([[float(v) for v in q] for q in r[2:]])
    u = d[:, 8:] - at
    # win, kills ahead, and gun hits ahead (the least luck, the least to the point)
    # ARENA_GAIN set for the flights too: columns 3 and 4 hold two-circle gains, not gun hits; their share takes the hits' weight
    third = (d[:, 3] - d[:, 4]) / (d[:, 3] + d[:, 4] + 2) if float(os.environ.get('ARENA_GAIN', '0')) > 0 else np.tanh((d[:, 3] - d[:, 4]) / 40.0)
    y = np.stack([d[:, 1], d[:, 2], third], 1)
    # both seats of a seed are one draw
    # a draw or a SAM loss is left out (nan)
    # LEAD=1 (2027-01-02): a fight a SAM site ended goes three quarters to the side that had lost fewer jets to the enemy by then; the rate jets run with one left until the sites decide,
    # and leaving those out hides the lead that was won. SIZE: jets a side.
    void = np.isnan(d[:, 1])
    if os.environ.get('LEAD', '1') == '1':
        lead = np.round(d[:, 2] * int(os.environ.get('SIZE', '1')) - d[:, 6]); some = void & (lead != 0) & (d[:, 6] != 0)
        y[some, 0] = np.where(lead[some] > 0, .75, .25); y[some, 1] = lead[some] / int(os.environ.get('SIZE', '1')); void &= ~some; d[some, 1] = y[some, 0]
        print(f'{int(some.sum())} SAM endings given to the side ahead, {100 * (lead[some] > 0).mean():.0f}% ours')
    y[void] = np.nan; print(f'left out {int(np.isnan(d[:, 1]).sum())} of {len(d)} fights')
    ok = ~np.isnan(d[:, 1]).reshape(-1, 2).all(1); Y.append(np.nanmean(np.stack([y[0::2], y[1::2]])[:, ok], 0)); X.append(((u[0::2] + u[1::2]) / 2)[ok]); foe += list(d[0::2, 0][ok])
# HOLD=A,B: numbers with a cliff near where they are: their part is taken out file by file, and they stay where they are
held = [names.index(h) for h in os.environ.get('HOLD', '').split(',') if h in names]
rows = np.repeat(np.arange(len(X)), [len(x) for x in X]); extra = [np.where(rows == k, np.vstack(X)[:, h], 0.) for h in held for k in range(len(X))] + [(rows == k).astype(float) for k in range(1, len(X))]
X, Y, foe = np.vstack(X), np.vstack(Y), np.array(foe)
X[:, held] = 0
print(f"{len(X)} seeds; wins {100*Y[:,0].mean():.1f}, left {Y[:,1].mean():+.3f}, hits {Y[:,2].mean():+.3f}")
w = [float(v) for v in os.environ.get('WEIGHTS', '0.5,0.35,0.15').split(',')]
def fit(y):
    F = np.column_stack([X] + [(foe == k).astype(float) for k in np.unique(foe)] + extra)
    C = np.linalg.pinv(F.T @ F); b = C @ F.T @ y; e = y - F @ b
    return b[:X.shape[1]], np.sqrt(np.diag(C)[:X.shape[1]] * (e @ e) / (len(y) - F.shape[1]))
y = w[0] * Y[:, 0] + w[1] * (Y[:, 1] + 1) / 2 + w[2] * (Y[:, 2] + 1) / 2
b, s = fit(y); bw, sw = fit(Y[:, 0])
free = np.setdiff1d(np.arange(len(b)), held); b[held] = 0; s[held] = np.median(s[free]); t2 = max(1e-9, np.mean(b[free]**2 - s[free]**2)); g = b * t2 / (t2 + s**2)
print(f"true spread of the slopes {math.sqrt(t2):.3f}, luck {s.mean():.3f}")
move = step * g / np.abs(g).max()
base = {}
lines = [l.strip() for l in open(start) if '=' in l and not l.startswith('#')]
for l in lines: k, v = l.split('='); base[k] = v
for i in np.argsort(-np.abs(b / s)):
    lo, hi, lg = ax[names[i]]; to = lambda u: lo * (hi / lo)**u if lg else lo + (hi - lo) * u
    new = min(1, max(0, at[i] + move[i])); base[names[i]] = f"{to(new):.6g}"
    print(f"{names[i]:26} {b[i]/s[i]:+5.1f} sd  win slope {100*bw[i]*0.18:+5.1f} ±{196*sw[i]*0.18:.1f} a step  {to(at[i]):9.4g} -> {to(new):.4g}")
open(out, 'w').write(''.join(f"{k}={v}\n" for k, v in base.items()))
print(f"expected gain {100*(move*g).sum():.1f} points of the mixed score")
