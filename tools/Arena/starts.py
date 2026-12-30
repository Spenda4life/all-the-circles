"""starts.py HANDS.txt PAIRING OUTDIR [AXES]: that bot with its pairing's plan numbers (plan.axes) taken from older bots, from its other pairings, or drawn at random."""
import sys, os, random
T = 'tools/Arena/tuned/'; base, pair, out = sys.argv[1:4]; os.makedirs(out, exist_ok=True)
read = lambda f: dict(l.strip().split('=', 1) for l in open(f) if '=' in l and l[0] != '#')
axes = [l.split() for l in open(sys.argv[4] if len(sys.argv) > 4 else T + 'plan.axes') if l.strip() and l[0] != '#']
names = [a[0] for a in axes]; own = read(base)
def write(name, plan):
    s = dict(own)
    for n in names:
        if n in plan: s[f'{pair}.{n}'] = plan[n]
    open(f'{out}/{name}.txt', 'w').writelines(f'{k}={v}\n' for k, v in sorted(s.items()))
def lines(f, p):  # a pairing's own number, else the common one
    d = read(f); return {n: d.get(f'{p}.{n}', d.get(n)) for n in names if f'{p}.{n}' in d or n in d}
for f in 'S3 S5 S6 S9 P3 fresh-rr1 fresh-rr-from-RX fresh-rr-rand-10 beat10-rr'.split(): write('old-' + f, lines(T + f + '.txt', pair))
for p in ('RX', 'XX', 'XR'): write('from-' + p, lines(base, p))
rng = random.Random(4711)
for i in range(0):
    d = {}
    for a in axes:
        lo, hi, u = float(a[1]), float(a[2]), rng.uniform(.1, .9)
        d[a[0]] = lo * (hi / lo) ** u if len(a) > 3 else lo + (hi - lo) * u
    write(f'rand-{i:02}', d)
