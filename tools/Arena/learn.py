#!/usr/bin/env python3
"""Teaches a bot how good a position is for its jet (gens/P9/Net.cs), from fights flown with `Arena record`.

learn.py ID TAU SAM FILE.bin ...   writes tools/Arena/nets/ID/{RR,RX,XR,XX}.txt
The odds it learns shrink toward even with the time left (TAU s), so winning soon is worth more than winning late, and a fight a SAM
or the ground ended counts SAM (0 to 1) as much. It prints how well it tells winners from losers on fights it has not seen.
"""
import sys, os, numpy as np
id_, tau, sam = sys.argv[1], float(sys.argv[2]), float(sys.argv[3])
rows = np.concatenate([np.fromfile(f, 'f4').reshape(-1, 32) for f in sys.argv[4:]])
rng = np.random.default_rng(1)
SIZES = [28, 32, 16, 1]
os.makedirs(f'tools/Arena/nets/{id_}', exist_ok=True)

def forward(p, x):
    acts = [x]
    for l, (w, b) in enumerate(p):
        x = x @ w + b
        if l < len(p) - 1: x = np.maximum(x, 0.05 * x)
        acts.append(x)
    return acts

def train(x, y, steps=6000, batch=2048, lr=3e-3):
    p = [[rng.normal(0, np.sqrt(2 / a), (a, b)).astype('f4'), np.zeros(b, 'f4')] for a, b in zip(SIZES, SIZES[1:])]
    p[-1][0] *= 0.1
    m = [[np.zeros_like(q) for q in l] for l in p]; v = [[np.zeros_like(q) for q in l] for l in p]
    for t in range(1, steps + 1):
        i = rng.integers(0, len(x), batch)
        a = forward(p, x[i])
        d = (1 / (1 + np.exp(-a[-1])) - y[i, None]) / batch
        rate = lr * 0.5 * (1 + np.cos(np.pi * t / steps))
        for l in range(len(p) - 1, -1, -1):
            g = [a[l].T @ d + 1e-6 * p[l][0], d.sum(0)]
            if l: d = (d @ p[l][0].T) * np.where(a[l] > 0, 1, 0.05).astype('f4')
            for k in range(2):
                m[l][k] = 0.9 * m[l][k] + 0.1 * g[k]; v[l][k] = 0.999 * v[l][k] + 0.001 * g[k] ** 2
                p[l][k] -= (rate * (m[l][k] / (1 - 0.9 ** t)) / (np.sqrt(v[l][k] / (1 - 0.999 ** t)) + 1e-8)).astype('f4')
    return p

for k, name in enumerate(['RR', 'RX', 'XR', 'XX']):
    r = rows[rows[:, 0] == k]
    x, won, left, cheap = r[:, 1:29], r[:, 29], r[:, 30], r[:, 31]
    y = (0.5 + (won - 0.5) * np.where(cheap > 0, sam, 1) * np.exp(-left / tau)).astype('f4')
    cut = int(len(r) * 0.9) # fights are written whole, so the last tenth are other fights
    mean, std = x.mean(0), np.maximum(x.std(0), 0.02)
    z = (x - mean) / std
    p = train(z[:cut], y[:cut])
    o = forward(p, z[cut:])[-1][:, 0]; yt = y[cut:]
    bce = lambda q: -(yt * np.log(q) + (1 - yt) * np.log(1 - q)).mean()
    near = left[cut:] < 30
    says = lambda s: ((o[s] > 0) == (won[cut:][s] > 0.5)).mean()
    base = np.full_like(yt, y[:cut].mean())
    print(f'{name}: {len(r)} moments, loss {bce(1 / (1 + np.exp(-o))):.4f} (knowing nothing {bce(base):.4f}); picks the winner {100 * says(np.ones(len(o), bool)):.0f}%, in the last 30 s {100 * says(near):.0f}%', flush=True)
    w, b = p[0]; p[0] = [w / std[:, None], b - (mean / std) @ w] # takes the raw numbers
    with open(f'tools/Arena/nets/{id_}/{name}.txt', 'w') as f:
        f.write(f'{len(p)} ' + ' '.join(map(str, SIZES)) + '\n')
        for w, b in p:
            f.write(' '.join(f'{q:.5g}' for q in w.T.ravel()) + '\n' + ' '.join(f'{q:.5g}' for q in b) + '\n')
