import math,random
R='tools/Arena/tuned/';W='/home/user/w/'
def rd(f): return dict((k,float(v)) for k,v in (l.strip().split('=') for l in open(R+f) if '=' in l and l[0]!='#'))
ax={}
for f in ('plan','hands','rules','arms'):
  for l in open(R+f+'.axes'):
    p=l.split('#')[0].split()
    if p: ax[p[0].replace('@','Radius')]=(float(p[1]),float(p[2]),len(p)>3)
G=rd('G11.txt')
pre=lambda d,p:{k[3:]:v for k,v in d.items() if k.startswith(p+'.')}
def common(d): return {k:v for k,v in d.items() if not(len(k)>2 and k[2]=='.') and not k.startswith('T')}
def put(name,x,keep=True):
  d=dict(G)
  if not keep: d={k:v for k,v in d.items() if not k.startswith('XR.')}
  for k,v in x.items(): d['XR.'+k]=v
  open(W+name+'.txt','w').write(''.join(f'{k}={v!r}\n' for k,v in sorted(d.items())))
gx=pre(G,'XR'); mx=pre(rd('beat-mixed-xr5.txt'),'XR')
def mix(a,b,t):
  o={}
  for k in a:
    if k not in b: continue
    if a[k]>0 and b[k]>0 and ax.get(k,(0,0,0))[2]: o[k]=math.exp((1-t)*math.log(a[k])+t*math.log(b[k]))
    else: o[k]=(1-t)*a[k]+t*b[k]
  return o
put('g11',{}); put('mixed5',mx)
put('rr',pre(G,'RR'))
put('mid',mix(gx,mx,.5))
put('s6',{k:v for k,v in {**common(rd('S6.txt')),**pre(rd('S6.txt'),'XR')}.items() if k in gx and k not in('GroundLead','GroundMiss','DodgeMiss')})
s8=rd('S8.txt'); put('s8',{k:v for k,v in {**common(s8),**pre(s8,'XR')}.items() if k in gx and k not in('GroundLead','GroundMiss','DodgeMiss')})
put('s6rr',mix({**gx,**pre(rd('S6.txt'),'XR')},{**gx,**pre(G,'RR')},.5))
put('xx',pre(rd('S10.txt'),'XX'))
