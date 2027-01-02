# left.py FILE...: what the fights look like that a SAM kill leaves out of the count
import sys,collections as C
from mech import load,pc
for f in sys.argv[1:]:
    L,E=load(f); S=[k for k in E if any(v[5]=='sam' for v in L[k])]; N=[k for k in E if k not in S]
    w=lambda K: C.Counter(E[k][3] for k in K)
    fl=lambda K: C.Counter(('sam ' if L[k][0][5]=='sam' else '')+('rate' if L[k][0][4]=='0' else 'radius')+' lost first' for k in K if L[k])
    print(f, 'ALL wins rate',pc(sum(E[k][3]=='0' for k in E),sum(E[k][3]!='-1' for k in E)),'draws',sum(E[k][3]=='-1' for k in E)); print('  SAM fights',len(S),'winner (0 rate)',dict(w(S)),dict(fl(S)))
    j=C.Counter((('sam' if L[k][0][5]=='sam' else 'shot')+' '+('rate' if L[k][0][4]=='0' else 'radius')+' first','winner '+{'0':'rate','1':'radius','-1':'none'}[E[k][3]]) for k in S); print('  ',j.most_common()); print('  other fights',len(N),dict(w(N)),dict(fl(N)))
