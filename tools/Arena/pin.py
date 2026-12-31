# pin.py NEW BASE OUT: NEW with TXX. lines that keep the team fights at BASE's XX numbers
import sys
rd=lambda f:dict(l.strip().split('=') for l in open(f) if '=' in l and l[0]!='#')
D={'GroundSpare':'0','GroundSpareSpeed':'0.5','PointNose':'180','DrawLock':'200','FlareOver':'2','FlareOverSpeed':'0.6'}  # the code's own values
n,b=rd(sys.argv[1]),rd(sys.argv[2])
for k in {k for k in n if k.startswith('XX.')}|{k for k in b if k.startswith('XX.')}:
    if n.get(k)!=b.get(k) and 'T'+k not in b:
        if k in b: n['T'+k]=b[k]
        elif k[3:] in b: n['T'+k]=b[k[3:]]
        elif k.split('.')[-1] in D: n['T'+k]=D[k.split('.')[-1]]
        else: print('no value in base for',k)
open(sys.argv[3],'w').write(''.join(f'{k}={v}\n' for k,v in sorted(n.items())))
