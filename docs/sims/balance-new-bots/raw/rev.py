import sys
from pos import *
def flips(S):
    cur,K=kinds(S); o=[]
    for i in range(1,len(S)):
        if cur[i] and cur[i-1] and cur[i]!=cur[i-1] and S[i][3]<3000:
            # who turned the other way: compare each jet's turn 2.5 s before with now
            b=max(0,i-10); f=[(S[b][4+j]>0)!=(S[i][4+j]>0) for j in (0,1)]
            if f[0]!=f[1]: o.append((i,0 if f[0] else 1,cur[i]))
    return o
for n in sys.argv[1:]:
    F=load(f'p-{n}.csv.pos'); T=60; R=[]; ov=[]
    for w,k,S in F:
        E=events(S,T)
        for e in E:
            if e[4]==1: ov.append((e[0],e[3],e[5],w))
        for i,j,k2 in flips(S):
            p0=S[i][2]-S[i][1]; st='behind' if (p0 if j==0 else -p0)<-30 else 'ahead' if (p0 if j==0 else -p0)>30 else 'even'
            nx=next((e[0] for e in E if i<=e[2]+0 and e[2]<=i+60),None); R.append((j,k2,st,nx,w))
    print('==',n,'reversals',len(R),'a fight',round(len(R)/len(F),1))
    for j,jn in ((0,'rate'),(1,'radius')):
        for k2,kn in ((1,'into two'),(-1,'into one')):
            for st in ('behind','even','ahead'):
                X=[r for r in R if r[0]==j and r[1]==k2 and r[2]==st]; Y=[r for r in X if r[3] is not None]
                if len(X)>=30: print(f'  {jn:6} {kn} {st:6} n {len(X):5} gain within 15 s: own {100*sum(r[3]==j for r in Y)/len(X):.0f}% other {100*sum(r[3]==1-j for r in Y)/len(X):.0f}% | rate wins {100*sum(r[4]==0 for r in X)/len(X):.0f}%')
    for j,jn in ((0,'rate'),(1,'radius')):
        X=[o for o in ov if o[0]==j]
        print(f'  overturns by {jn}: {len(X)}, of them changed one->two {sum(o[2]==-1 and o[1]==1 for o in X)}, two->one {sum(o[2]==1 and o[1]==-1 for o in X)}, stayed two {sum(o[2]==1 and o[1]==1 for o in X)}, stayed one {sum(o[2]==-1 and o[1]==-1 for o in X)}')
