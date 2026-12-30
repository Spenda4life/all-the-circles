from pos import *
import random
for n in ('f15','f17','fmed'):
    F=load(f'p-{n}.csv.pos'); G=[(f[0],events(f[2],60)) for f in F]; random.seed(1)
    def stat(g,k,ov):
        X=[(w,e) for w,E in g for e in E if e[3]==k and (not ov or e[4])]; return len(X),sum(e[0]==0 for w,e in X)
    print('==',n,'fights',len(F),'rate wins',round(100*sum(f[0]==0 for f in F)/sum(f[0]>=0 for f in F)),'with a gain',round(100*sum(bool(E) for w,E in G)/len(G)),'% gains a fight',round(sum(len(E) for w,E in G)/len(G),2))
    for k,kn in ((1,'two'),(-1,'one')):
        for ov in (0,1):
            c,r=stat(G,k,ov); B=[]
            if not c: continue
            for _ in range(200):
                g=random.choices(G,k=len(G)); c2,r2=stat(g,k,ov); B.append(100*r2/max(1,c2))
            B.sort(); print(f'  {kn} overturn={ov} n {c} by rate {100*r/c:.0f}% ({B[5]:.0f}-{B[194]:.0f})')
    # does the last gain go with the win
    for j in (0,1):
        Y=[w for w,E in G if E and E[-1][0]==j and w>=0]; print('  last gain by',('rate','radius')[j],len(Y),'rate wins',round(100*sum(w==0 for w in Y)/max(1,len(Y))))
    Y=[w for w,E in G if not E and w>=0]; print('  no gain',len(Y),'rate wins',round(100*sum(w==0 for w in Y)/max(1,len(Y))))
    pas=[w for (w,k,S) in F if S and w>=0]; print('  past the pass',len(pas),'rate',round(100*sum(w==0 for w in pas)/len(pas)))
    # time offensive, per circle flown
    d={}
    for w,k,S in F:
        c,K=kinds(S)
        for s,kk in zip(S,c):
            if s[3]<3000 and kk:
                p=s[2]-s[1]; d.setdefault(kk,[0,0,0]); d[kk][1 if p>=60 and s[1]<=90 else 2 if p<=-60 and s[2]<=90 else 0]+=1
    print('  time share even/rate offensive/radius offensive', {('two' if k==1 else 'one'):[round(100*x/sum(v)) for x in v] for k,v in d.items()})
