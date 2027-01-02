# swap.py SET OLDER [RX|XR|TRX|TXR]: the numbers in which two sets differ, in groups, one line each: name, tab, settings of OLDER
import re,sys
P = (sys.argv[3] if len(sys.argv) > 3 else "RX") + "."
def rd(f): return dict(l.split('#')[0].strip().split('=',1) for l in open(f) if '=' in l.split('#')[0])
a,b=rd(sys.argv[1]),rd(sys.argv[2])
G=[('sub-sets',P.replace('.','\\.')+r'(Fast|Ahead|Tail|Low|Two|Bare)\.'),('missile',P.replace('.','\\.')+r'(Rate|Radius)\.'),('plan',P.replace('.','\\.')+r'(Plan|Then|Foe)'),('merge',P.replace('.','\\.')+r'(Merge|Pass)'),('weights',P.replace('.','\\.')+r'W[A-Z]'),('stance',P.replace('.','\\.')+r'(Def|Off|Pull|Pursue|Up|Speed)'),('safety',P.replace('.','\\.')+r'(Dodge|Ground|Over|Unload|Slow|Hot|Burn)'),('rest',P.replace('.','\\.')+r'')]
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
