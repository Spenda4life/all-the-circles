#!/usr/bin/env python3
"""Screens starting points for radius v radius that nobody evolved from: other pairings' numbers, older generations' XX lines, and random ones.
fresh.py ARENA_DLL OUTDIR FOE [SEEDS] [FROM]. Every start keeps FOE's lines for dodging and the ground, which are safety, not style."""
import math, os, random, re, subprocess, sys
dll, out, foe = sys.argv[1:4]
seeds = int(sys.argv[4]) if len(sys.argv) > 4 else 40; at = sys.argv[5] if len(sys.argv) > 5 else '3000'
here = os.path.dirname(os.path.abspath(__file__)) + '/tuned/'
os.makedirs(out, exist_ok=True)
SAFE = {'BotAvoidMiss','BotAvoidTime','DodgeMiss','DodgeEarly','DodgeOver','GroundLead','GroundMiss','PlanFloor','PlanReserve','RoomTime','OverRoom'}
def read(f): return dict(l.strip().split('=') for l in open(f) if '=' in l and l[0] != '#')
base = read(foe.split('@')[1])
axes = []
for f in ('plan', 'hands'):
    for l in open(here + f + '.axes'):
        p = l.split()
        if p and p[0] not in SAFE: axes.append((p[0], float(p[1]), float(p[2]), len(p) > 3))
def at_u(a, u): u = min(max(u, 0), 1); return a[1] * (a[2] / a[1]) ** u if a[3] else a[1] + (a[2] - a[1]) * u
def to_u(a, v): return (math.log(max(v, a[1]) / a[1]) / math.log(a[2] / a[1])) if a[3] else (v - a[1]) / (a[2] - a[1])
starts = {}
def put(name, lines): d = dict(base); d.update({f'XX.{k}': v for k, v in lines.items() if k not in SAFE}); starts[name] = d
for p in ('RR', 'RX', 'XR'): put('g11-' + p.lower(), {k[3:]: v for k, v in base.items() if k.startswith(p + '.')})
for f in ('S4', 'S5', 'S6', 'S7', 'S8', 'S9', 'beat10-xx', 'xx-a1', 'bots-evolve-rr', 'S12-xr4', 'xr-from-rx', 'xr-plan-q', 'beat10-rr'):
    n = read(here + f + '.txt')
    for p in ('XX', 'XR', 'RR'): put(f'{f}-{p.lower()}', {k[3:]: v for k, v in n.items() if k.startswith(p + '.')})
rng = random.Random(77)
for i in range(40): put(f'random{i}', {a[0]: f'{at_u(a, rng.random()):.6g}' for a in axes})
now = {a[0]: to_u(a, float(base.get('XX.' + a[0], base.get(a[0], a[1])))) for a in axes}
for i in range(40): put(f'far{i}', {a[0]: f'{at_u(a, now[a[0]] + rng.gauss(0, 0.3)):.6g}' for a in axes})
seen, rows = set(), []
for name, d in starts.items():
    key = tuple(sorted(d.items()))
    if key in seen: continue
    seen.add(key); path = f'{out}/{name}.txt'
    open(path, 'w').write(''.join(f'{k}={v}\n' for k, v in d.items()))
    t = subprocess.run(['dotnet', dll, 'vs', 'P12@' + path, foe, '--jets', 'XX', '--seeds', str(seeds), '--from', at], capture_output=True, text=True).stdout
    try: rows.append((float(re.search(r'1v1:\s+([\d.]+)', t).group(1)), name))
    except Exception: print('failed', name, t[:200]); continue
    print(f'{rows[-1][0]:5.1f} {name}', flush=True)
print('\n'.join(f'{a:5.1f} {b}' for a, b in sorted(rows, reverse=True)[:25]))
