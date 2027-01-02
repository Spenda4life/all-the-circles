# ideas: give rate-g4 one group of rx-5b's RX numbers
import re,sys
def rd(f): return dict(l.split('#')[0].strip().split('=',1) for l in open(f) if '=' in l.split('#')[0])
a,b=rd(sys.argv[1]),rd(sys.argv[2])
G=[('sub-sets',r'RX\.(Fast|Ahead|Tail|Low|Two|Bare)\.'),('missile',r'RX\.Rate\.'),('plan',r'RX\.(Plan|Then|Foe)'),('merge',r'RX\.(Merge|Pass)'),('weights',r'RX\.W[A-Z]'),('stance',r'RX\.(Def|Off|Pull|Pursue|Up|Speed)'),('safety',r'RX\.(Dodge|Ground|Over|Unload|Slow|Hot|Burn)'),('rest',r'RX\.')]
out={n:[] for n,_ in G}
for k in sorted(set(a)|set(b)):
    if a.get(k)==b.get(k): continue
    for n,r in G:
        if re.match(r,k):
            if k in b: out[n].append(f'{k}={b[k]}')
            else: print('only in first',n,k,a[k],file=sys.stderr)
            break
for n in out:
    if out[n]: print(n+'\t'+' '.join(out[n]))
