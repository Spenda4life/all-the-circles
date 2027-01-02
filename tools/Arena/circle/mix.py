#!/usr/bin/env python3
"""mix.py BASE OTHER TEAM SHARE OUT [RX]: BASE's 1v1 radius numbers, OTHER's for SHARE of the bots (Mix.XR.), TEAM's pair numbers (TXR.). RX: the same for the rate jet."""
import re, sys, pathlib
def rd(f): return dict((l.split('#')[0].strip().split('=', 1)) for l in open(f) if '=' in l.split('#')[0])
P = (sys.argv[6] if len(sys.argv) > 6 else 'XR') + '.'; T = 'T' + P
b, m, t = map(rd, sys.argv[1:4]); src = (pathlib.Path(__file__).resolve().parents[1] / 'gens/P12/Cfg.cs').read_text()
g = {k: v for k, v in b.items() if not k.startswith((T, 'Mix'))}; g.update({k: v for k, v in t.items() if k.startswith(T)})
d = {k: v for k, v in m.items() if k.startswith(P) and g.get(k) != v}
for k in [k for k in g if k.startswith(P) and k not in m]: # unset there: the code's own
    r = re.search(rf'\b{k.split(".")[-1]} = (-?[\d.]+)f?', src); d[k] = r[1] if r else '0'
g['MixShare'] = sys.argv[4]; g.update({'Mix.' + k: v for k, v in d.items()})
open(sys.argv[5], 'w').write('\n'.join(f'{k}={v}' for k, v in g.items()) + '\n')
