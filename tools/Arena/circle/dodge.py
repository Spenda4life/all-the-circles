# dodge.py DLL START FOE JETS PREFIX MINUTES OUT: evolves the numbers of living through a missile on the drill "shotat" (SHOT_HARD=1): score = lives - 0.1 x the share of 120 flares + 0.03 x speed kept.
import subprocess,sys,re,os,time,random,math
dll,start,foe,jets,pre,mins,out=sys.argv[1:8]
A=pre+('.Rate.' if jets=='R' else '.Radius.')
D=dict(AlertLock=(60,10,300),FlareFirst=(.5,0,4),FlareMargin=(2.5,.5,15),FlareFar=(2500,500,6000),FlareOver=(2.5,0,6),FlareOverSpeed=(.6,0,1.2),PreLock=(100,15,400),PreRange=(1600,300,3000),PreKeep=(3.5,0,10),
 BreakTime=(4.3,1,10),BreakRange=(4300,300,6000),DefendTime=(2.1,1,8),FightOn=(.8,0,2),BreakSpeed=(.97,.4,1.8),BreakNose=(-.3,-1.5,1.5),LateTime=(2.3,0,5),LateNose=(1,-1.5,2),BreakUp=(-.4,-1.5,1.5),QuickTime=(.5,0,4),PreCone=(35,5,60),FlareClose=(0,0,1600))
for l in open(start):
    l=l.split('#')[0].strip()
    if l.startswith(A) and l.split('=')[0][len(A):] in D:
        k,v=l.split('='); k=k[len(A):]; D[k]=(float(v),)+D[k][1:]
ON=os.environ.get('SHOT_ON')
if ON: # the 15 s after the launch count too: early break, guns defence and the Tail numbers as well; score = the share, 0 to 100
    X={'@EarlyLock':(60,20,200),'@EarlyRange':(1100,300,3000),'@EarlyInto':(1,-1,1),'@EarlyUp':(0,-1,1),'@EarlyOver':(1,-1,1),'@EarlyGive':(8,0,30),'Tail.SpeedWant':(.8,.3,1.8),'Tail.WThreat':(3,0,20),'Tail.WEnergy':(.2,0,2),'Tail.WSpeed':(3,0,15),'Tail.WAngle':(4,0,12),
     'Tail.WLocked':(1.1,0,12),'Tail.PlanAhead':(5,2,9),'Tail.PlanBrake':(.6,0,1.2),'Tail.PlanWary':(.5,0,1),'Tail.DarkMost':(.5,0,1),'TailAt':(.45,.1,.9),'TailRange':(2500,600,5000),'GunsDRange':(870,0,1800),'GunsDCone':(7,0,25),'GunsDHold':(.5,.2,1.5),'GunsDPlan':(0,-1,1),'GunsDRoll':(85,0,170)}
    have=dict(l.split('#')[0].strip().split('=') for l in open(start) if '=' in l.split('#')[0])
    for k,(v,lo,hi) in X.items():
        n=A+k[1:] if k[0]=='@' else pre+'.'+k; v=have.get(n,have.get(n.replace('.Tail.','.'),v)); D[k]=(min(hi,max(lo,float(v))),lo,hi)
def full(k): return A+k[1:] if k[0]=='@' else A+k if k not in (X if ON else {}) else pre+'.'+k
K=list(D); env=dict(os.environ,BOT_GATES='1',SHOT_HARD=os.environ.get('SHOT_HARD','1'),DOTNET_ROOT='/usr/lib/dotnet')
def text(x): return ','.join(f'{full(k)}={lo+(hi-lo)*v:.5g}' for k,v in zip(K,x) for _,lo,hi in [D[k]])
def score(xs,fr,n):
    r=subprocess.run(['dotnet',dll,'shotat','P12@'+foe]+[f'P12@{start}:{text(x)}' for x in xs]+['--jets',jets,'--seeds',str(n),'--from',str(fr)],capture_output=True,text=True,env=env).stdout
    o=[]
    for l in r.splitlines():
        m=re.match(r' *([\d.]+) ±.*flares (\d+), speed kept ([\d.]+), edge (-?\d+)',l)
        q=re.match(r' *([\d.]+) share, it dies ([\d.]+), +([\d.]+)',l)
        if q: o.append(tuple(float(q[i]) for i in (1,2,3)))
        elif m: o.append((float(m[1])-10*float(m[2])/120+3*float(m[3]),float(m[1]),int(m[2]),float(m[3]),int(m[4])))
    assert len(o)==len(xs),r[-500:]
    return o
mean=[(D[k][0]-D[k][1])/(D[k][2]-D[k][1]) for k in K]; base=list(mean); sd=[.12]*len(K); t0=time.time(); g=0
while time.time()-t0<60*float(mins):
    g+=1; xs=[mean]+[[min(1,max(0,m+random.gauss(0,s))) for m,s in zip(mean,sd)] for _ in range(23)]
    o=score(xs,1000000+10000*g,int(os.environ.get('SHOTS','500'))); ix=sorted(range(len(xs)),key=lambda i:-o[i][0])[:7]
    w=[math.log(7.5)-math.log(i+1) for i in range(7)]; W=sum(w)
    new=[sum(w[j]*xs[i][k] for j,i in enumerate(ix))/W for k in range(len(K))]
    sd=[max(.02,.7*s+.3*math.sqrt(sum(w[j]*(xs[i][k]-mean[k])**2 for j,i in enumerate(ix))/W)) for k,s in enumerate(sd)]
    mean=new; print(g,f'{time.time()-t0:.0f} s mean',o[0],'best',o[ix[0]],flush=True)
o=score([base,mean],77000000,int(os.environ.get('LAST','4000'))); print('start',o[0],'evolved',o[1]); print(text(mean)); open(out,'w').write(text(mean).replace(',','\n')+'\n')
