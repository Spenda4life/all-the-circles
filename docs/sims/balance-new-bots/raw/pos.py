import sys
def load(f):
    out=[]
    for l in open(f):
        h,_,b=l.rstrip('\n').partition('|'); w,k=h.split(',')
        out.append((int(w),k,[tuple(map(float,x.split(','))) for x in b.split(';') if x]))
    return out
def kinds(S):
    # kind each sample: 1 same way (two-circle), -1 opposite, 0 one not turning (>4 deg/s); short flips (<1 s) take the kind before
    K=[ (1 if (s[4]>0)==(s[5]>0) else -1) if abs(s[4])>4 and abs(s[5])>4 else 0 for s in S]
    out=[];cur=0;run=0;last=0
    for k in K:
        if k==last: run+=1
        else: last=k;run=1
        if k and run>=4: cur=k
        out.append(cur)
    return out,K
def events(S,T,hold=4,far=3000,nose=90):
    """gains: (jet,i_start_of_rise,i,kind of the rise,from: 0 neutral,1 from defensive, kind when it was last behind)"""
    cur,K=kinds(S); st=0;last=None;cnt=0;ev=[];cand=0;lastkind=0
    for i,s in enumerate(S):
        p=s[2]-s[1]; near=s[3]<far
        z=0
        if near and p>=T and s[1]<=nose: z=1
        elif near and p<=-T and s[2]<=nose: z=-1
        if z and z==cand: cnt+=1
        else: cand=z;cnt=1 if z else 0
        if z and cnt>=hold and z!=st:
            j=i-cnt+1
            a=j
            while a>0 and (S[a][2]-S[a][1])*z>0: a-=1   # back to where neither was ahead
            seg=[k for k in K[a:j+1] if k]
            t=sum(seg); kind=0 if len(seg)<2 or t==0 else (1 if t>0 else -1)
            ev.append((0 if z>0 else 1,a,j,kind,1 if last==-z else 0,lastkind))
            st=z;last=z
        if st and (p*st<T/2): st=0
        if st: lastkind=cur[i]
    return ev
def show(name,F,T,**kw):
    n=len(F);E=[(f[0],e) for f in F for e in events(f[2],T,**kw)]
    print(f'== {name} T{T} {kw} fights {n}, gains {len(E)}, fights with one {sum(1 for f in F if events(f[2],T,**kw))}')
    for lab,sel in (('all',lambda e:True),('overturn',lambda e:e[4]==1)):
        for k,kn in ((1,'two'),(-1,'one'),(0,'none')):
            X=[(w,e) for w,e in E if e[3]==k and sel(e)]
            if len(X)<20: print(f'  {lab:8} {kn:4} n {len(X)}');continue
            r=sum(e[0]==0 for w,e in X)
            def pw(j):
                Y=[w for w,e in X if e[0]==j and w>=0]; return f'{100*sum(w==0 for w in Y)/max(1,len(Y)):.0f}({len(Y)})'
            print(f'  {lab:8} {kn:4} n {len(X):5} by rate {100*r/len(X):.0f}% | rate wins if rate gained {pw(0)}, if radius gained {pw(1)}')
if __name__=='__main__':
    for n in sys.argv[1:]:
        F=load(f'p-{n}.csv.pos')
        for T in (30,60,90): show(n,F,T)
