import sys,statistics as S,random
def load(f):
    R=[]
    for l in open(f):
        seed,win,ps,T,j,k,g,e=l.rstrip('\n').split('|')
        R.append(dict(win=int(win),ps=float(ps),T=float(T),j=[(int(x[0]),int(x[1])) for x in j.split(',')],
          k=[(float(a),int(b),int(c),d,int(m)) for a,b,c,d,m in (x.split(':') for x in k.split(',') if x)],
          g=[(float(a),int(b),int(c),int(d),int(m)) for a,b,c,d,m in (x.split(':') for x in g.split(',') if x)],
          e=[[tuple(map(int,p.split(':'))) for p in x.split()] for x in e.split(',')]))
    return R
pc=lambda a,b:f'{100*a/b:.0f}%({b})' if b else '-'
N=('rate','radius')
def show(n):
  for m in ('1v1','pairs','mixed'):
    R=load(f"/home/user/r/s-{n}-{m}.txt")
    print(f'==== {n} {m} fights {len(R)}')
    if m!='mixed':
        W=[r for r in R if r['win']>=0]; rt=lambda r:[t for t,tm in r['j'] if tm==r['win']][0]
        print('  wins rate',pc(sum(rt(r)==0 for r in W),len(W)),'before pass',pc(sum(r['ps']<0 for r in W),len(W)))
        for j in (0,1): print('  ',N[j],'wins: median length of match',round(S.median(r['T'] for r in W if rt(r)==j)),'after pass',round(S.median(r['T']-r['ps'] for r in W if rt(r)==j and r['ps']>=0)),'won within 15 s of pass',pc(sum(r['T']-r['ps']<15 for r in W if rt(r)==j and r['ps']>=0),sum(rt(r)==j and r['ps']>=0 for r in W)))
        P=[r for r in W if r['ps']>=0]
        for lo,hi in ((0,15),(15,30),(30,60),(60,1e9)):
            X=[r for r in P if lo<=r['T']-r['ps']<hi]; print(f'   ends {lo}-{hi:.0f}s after pass: rate wins',pc(sum(rt(r)==0 for r in X),len(X)))
    K=[(r['j'][k[1]][0],r['j'][k[2]][0],k) for r in R for k in r['k'] if k[1]>=0]; X=[k for k in K if k[0]!=k[1]]
    print('  rate-radius kills by rate',pc(sum(k[0]==0 for k in X),len(X)),'gun head-on',pc(sum(k[2][3]=='gun' and k[2][4]<60 for k in X),sum(k[2][3]=='gun' for k in X)),'| deaths of rate jets',pc(sum(k[1]==0 for k in K),len(K)))
    G=[(r['j'][g[1]][0],r['j'][g[2]][0],g) for r in R for g in r['g']]; G=[g for g in G if g[0]!=g[1]]
    for k,kn in ((1,'two'),(-1,'one')):
        x=[g for g in G if g[2][3]==k]; print(f'  gains {kn}: by rate',pc(sum(g[0]==0 for g in x),len(x)),'overturns',pc(sum(g[0]==0 for g in x if g[2][4]),sum(g[2][4] for g in x)))
    for t in (0,10,20,30,60):
        o=[]
        for j in (0,1):
            v=[(e[0][0],e[t][0],e[t][1]) for r in R for (ty,tm),e in zip(r['j'],r['e']) if ty==j and len(e)>t]
            if len(v)>20: o.append(f'{N[j]}: spent {S.median(a-b for a,b,c in v):.0f} m of {S.median(a for a,b,c in v):.0f}, has {S.median(b for a,b,c in v):.0f}, speed {S.median(c for a,b,c in v):.0f} n{len(v)}')
        print(f'  t+{t}',' | '.join(o))
    for t in (5,10,15,20,30):
        for j in (0,1):
            v=[]
            for r in R:
                if r['win']<0: continue
                for tm in (0,1):
                    own=[(e[0][0]-e[t][0],e[t][0]) for (ty,q),e in zip(r['j'],r['e']) if ty==j and q==tm and len(e)>t]
                    ot=[(e[0][0]-e[t][0],e[t][0]) for (ty,q),e in zip(r['j'],r['e']) if q!=tm and len(e)>t]
                    nn=len(r['j'])//2
                    if own and len(ot)==nn and (m=='mixed' or len(own)==nn): v.append((sum(a for a,b in own)/len(own),r['win']==tm))
            if len(v)<100: continue
            v.sort(); h=len(v)//3
            print(f'  t+{t} {N[j]:6} n{len(v)} wins: spent least third {pc(sum(w for a,w in v[:h]),h)} mid {pc(sum(w for a,w in v[h:2*h]),h)} most {pc(sum(w for a,w in v[-h:]),h)}  (cuts {v[h][0]:.0f},{v[-h][0]:.0f})')
if __name__=='__main__':
    for n in sys.argv[1:]: show(n)
