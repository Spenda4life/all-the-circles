"""build.py BASE FROM OUT "RX XR" team(0/1): BASE flying FROM's effective team numbers in those pairings"""
import sys
rd=lambda p: dict((x.strip() for x in l.split('#')[0].split('=',1)) for l in open(p) if '=' in l.split('#')[0])
g,t=rd(sys.argv[1]),rd(sys.argv[2])
D={'PassMin':'0','PassClose':'200','GroundSpareSpeed':'0.5','GroundSpare':'0','Radius.PointNose':'180','Rate.PointNose':'180','GroundHold':'15','GroundRollBy':'0'}
PR=tuple(a+p+'.' for a in('','T') for p in('RR','RX','XR','XX'))
def eff(d,p,n): return d.get(f'T{p}.{n}') or d.get(f'{p}.{n}') or d.get(n) or D.get(n)
o=dict(g)
for p in sys.argv[4].split():
    ns={k.split('.',1)[1] for d in(g,t) for k in d if k.startswith((p+'.','T'+p+'.'))}|{k for d in(g,t) for k in d if not k.startswith(PR) and not k.startswith(('Team','Own'))}
    for n in sorted(ns):
        v,w=eff(t,p,n),eff(g,p,n)
        if v is None: print('no value',p,n,w); continue
        if v!=w: o[f'T{p}.{n}']=v
if sys.argv[5]=='1': o.update({k:v for k,v in t.items() if k.startswith('Team')})
open(sys.argv[3],'w').write('\n'.join(f'{k}={v}' for k,v in o.items())+'\n')
