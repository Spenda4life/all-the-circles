"""mix.py BASE OUT FILE:PREFIX[+PREFIX] ... : takes pairings from files; team layers keep BASE's values."""
import sys
DEF={'BotNoHeadOn':'0','PassAngle':'0','PassFrom':'3500','PassTo':'1000','PassUp':'0','PassSpeed':'1.2'}
DROP={'PlanNoHeadOn'}
def rd(p):
    d={}
    for l in open(p):
        l=l.strip()
        if l and l[0]!='#' and '=' in l: k,v=l.split('=',1); d[k.strip()]=v.strip()
    return d
def get(d,pre,n): return d.get(f'{pre}.{n}', d.get(n))
base=rd(sys.argv[1]); o=dict(base)
for a in sys.argv[3:]:
    f,ps=a.rsplit(':',1); s=rd(f)
    for p in ps.split('+'):
        names={k[len(p)+1:] for d in (base,s) for k in d if k.startswith(p+'.')}
        for n in names-DROP:
            v=get(s,p,n); b=get(base,p,n)
            if v is None or v==b: continue
            o[f'{p}.{n}']=v
            if len(p)==2 and f'T{p}.{n}' not in base:
                if b is None: b=DEF.get(n)
                if b is None: print('no base value for',p,n)
                else: o[f'T{p}.{n}']=b
open(sys.argv[2],'w').write('\n'.join(f'{k}={v}' for k,v in o.items())+'\n')
