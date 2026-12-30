# swap.py BASE OUT PAIR=FILE[:own] ...   the T layer of PAIR becomes FILE's numbers for it (with FILE's own T lines on top unless :own); TEAM=FILE takes its Own/Team lines
import sys
rd=lambda f:[l.strip() for l in open(f) if '=' in l and not l.startswith('#')]
base=rd(sys.argv[1])
for a in sys.argv[3:]:
    p,f=a.split('=',1); own=f.endswith(':own'); f=f[:-4] if own else f; src=rd(f)
    if p=='TEAM':
        ok=lambda l:l.startswith(('Own','Team')); base=[l for l in base if not ok(l)]+[l for l in src if ok(l)]; continue
    d={}
    for pre in (p+'.',)+(() if own else ('T'+p+'.',)):
        for l in src:
            if l.startswith(pre): k,v=l.split('=',1); d[k[len(pre):]]=v
    base=[l for l in base if not l.startswith('T'+p+'.')]+[f'T{p}.{k}={v}' for k,v in d.items()]
open(sys.argv[2],'w').write('\n'.join(base)+'\n')
