# mech.py FILE...: what "Arena mech" wrote. Fights with a SAM kill or no winner are left out (Michael, 2027-01-02) but counted.
import sys,math,collections as C
def pc(k,n): p=k/max(n,1); return f"{100*p:.1f} ±{196*math.sqrt(p*(1-p)/max(n,1)):.1f} ({n})"
def load(f):
    L=C.defaultdict(list); E={}
    for l in open(f):
        v=l.strip().split(',')
        if v[0]=='L': L[(v[1],v[2])].append(v)
        elif v[0]=='E': E[(v[1],v[2])]=v
    return L,E
def show(f,hist=True):
    L,E=load(f); sam=[k for k in E if any(v[5]=='sam' for v in L[k])]; sams=C.Counter(v[4] for k in sam for v in L[k] if v[5]=='sam')
    ok=[k for k in E if k not in sam and E[k][3]!='-1']
    if not ok: ok=[k for k in E if k not in sam and L[k]]
    w=sum(E[k][3]=='0' for k in ok); first=[L[k][0] for k in ok if L[k]]; r=[v for v in first if v[4]=='1']
    med=lambda x: sorted(x)[len(x)//2] if x else 0
    print(f"== {f.split('/')[-1]}: rate wins {pc(w,len(ok))} | first loss is a radius jet {pc(len(r),len(first))} | left out {len(E)-len(ok)} (SAM fights {len(sam)}: rate jets down {sams['0']}, radius {sams['1']}) | median end {med([float(E[k][4]) for k in ok]):.0f} s, first loss {med([float(v[6]) for v in first]):.0f} s")
    if not hist: return
    for s,nm in(('0','rate'),('1','radius')):
        v=[x for x in first if x[4]==s]; h=C.Counter(x[5] for x in v); own=[x for x in v if x[8] in '01' and x[8]!='-1']
        print(f"   first lost {nm}: {len(v)}; {dict(h)}; to one it was not fighting {pc(sum(x[8]=='0' for x in own),len(own))}; 5 s before: own {med([float(x[9]) for x in v])*1.944:.0f} kt, killer {med([float(x[11]) for x in own])*1.944:.0f} kt, height {med([float(x[10]) for x in v]):.0f} v {med([float(x[12]) for x in own]):.0f} m, flares left {med([float(x[13]) for x in v]):.0f}, angle off tail {med([float(x[15]) for x in own]):.0f}")
    edges=[20,40,60,90,150,300,1e9]; lo=0; out=[]
    for hi in edges:
        v=[x for x in first if lo<=float(x[6])-float(x[7])<hi]; n=sum(x[4]=='1' for x in v); out.append(f"{'to '+str(int(hi)) if hi<1e9 else 'later'} s {n}:{len(v)-n}"); lo=hi
    print("   first loss by time since the pass, radius:rate lost  "+', '.join(out))
    for s,nm,o in((0,'rate',5+1),(1,'radius',5+5)):
        a=[E[k] for k in ok]; t=sum(float(x[o]) for x in a); f2=lambda c: sum(float(x[o])*float(x[o+c]) for x in a)/max(t,1)
        print(f"   {nm}: {f2(1)*1.944:.0f} kt, {f2(2):.0f} m, enemy behind {f2(3):.0f}% of the time")
if __name__=='__main__':
    for f in sys.argv[1:]: show(f)
