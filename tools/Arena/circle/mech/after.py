# after.py FILE...: who wins once one side has lost the first jet, SAM fights and all
import sys,collections as C
from mech import load,pc
for f in sys.argv[1:]:
    L,E=load(f); o=[]
    for s in '01':
        K=[k for k in E if L[k] and L[k][0][4]==s]; w=[k for k in K if E[k][3]==s]; o.append(f"{'rate' if s=='0' else 'radius'} pair first down {len(K)}, still wins {100*len(w)/max(len(K),1):.0f}%")
    print(f"{f.split('/')[-1]:16}"+'; '.join(o)+f"; rate wins all {pc(sum(E[k][3]=='0' for k in E),sum(E[k][3]!='-1' for k in E))}; longest tenth over {sorted(float(E[k][4]) for k in E)[int(len(E)*.9)]:.0f} s")
