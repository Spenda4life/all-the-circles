import math,random
R='tools/Arena/tuned/';W='/home/user/w/'
def rd(f): return dict((k,float(v)) for k,v in (l.strip().split('=') for l in open(R+f) if '=' in l and l[0]!='#'))
ax={}
for f in ('plan','hands','rules','arms','newguns'):
  for l in open(R+f+'.axes'):
    p=l.split('#')[0].split()
    if p: ax[p[0].replace('@','Radius')]=(float(p[1]),float(p[2]),len(p)>3)
G=rd('G13.txt')
pre=lambda d,p:{k[3:]:v for k,v in d.items() if k.startswith(p+'.')}
def common(d): return {k:v for k,v in d.items() if not(len(k)>2 and k[2]=='.') and not k.startswith('T')}
def put(name,x,keep=True):
  d=dict(G)
  if not keep: d={k:v for k,v in d.items() if not k.startswith('XR.')}
  for k,v in x.items(): d['XR.'+k]=v
  open(W+name+'.txt','w').write(''.join(f'{k}={v!r}\n' for k,v in sorted(d.items())))

import re
gx=pre(G,'XR')
def mix(a,b,t):
  return {k:(math.exp((1-t)*math.log(a[k])+t*math.log(b[k])) if ax.get(k,(0,0,0))[2] and min(a[k],b[k])>0 else (1-t)*a[k]+t*b[k]) for k in a if k in b}
def mine(f): return pre(dict((k,float(v)) for k,v in (l.strip().split('=') for l in open(W+f) if '=' in l and l[0]!='#')),'XR')
put('g13',{})
put('nA',mine('A.txt')); put('nB',mine('B.txt'))
put('nrr',pre(G,'RR')); put('nrx',{k:v for k,v in pre(G,'RX').items() if not k.startswith('Rate.')})
put('nxx',pre(G,'XX')); put('nmixed',pre(rd('beat-mixed-xr5.txt'),'XR'))
s5=rd('S5.txt'); put('ns5',{k:v for k,v in {**common(s5),**pre(s5,'XR')}.items() if k in ax and k in ''.join(open(R+'plan.axes')).split()})
