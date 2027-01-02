"""mean.py SPEC OUT FILE...: the mean of several machines' answers to one spec, each number on its own scale."""
import sys, math
spec, out, files = sys.argv[1], sys.argv[2], sys.argv[3:]
D = lambda f: dict(l.rstrip('\n').split('=', 1) for l in open(f) if '=' in l and l[0] != '#')
S = [D(f) for f in files]; r = dict(S[0])
for l in open(spec):
    p = l.split()
    if not p or p[0] != 'x': continue
    v = [float(s[p[1]]) for s in S]; log = p[-1] == 'log'
    m = math.exp(sum(map(math.log, v)) / len(v)) if log else sum(v) / len(v)
    print(f"{p[1]:28s} {' '.join(f'{x:9.3g}' for x in v)}  -> {m:.4g}"); r[p[1]] = f"{m:.6g}"
open(out, 'w').write(f"# mean of {' '.join(files)}\n" + ''.join(f"{k}={v}\n" for k, v in r.items()))
