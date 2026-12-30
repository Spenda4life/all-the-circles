import math,random
R='tools/Arena/tuned/';W='/home/user/w/'
def rd(f): return dict((k,float(v)) for k,v in (l.strip().split('=') for l in open(R+f) if '=' in l and l[0]!='#'))
ax={}
for f in ('plan','hands','rules','arms','newguns','newguns-shot'):
  for l in open(R+f+'.axes'):
    p=l.split('#')[0].split()
    if p: ax[p[0].replace('@','Radius')]=(float(p[1]),float(p[2]),len(p)>3)
G=rd('G15.txt')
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

RXg=pre(G,'RX'); shot={k:v for k,v in RXg.items() if 'Shot' in k and not k.startswith('Bot')}
print('shot',shot)
put('g15',{})

put('mrx',{k:v for k,v in RXg.items() if not k.startswith('Rate.')})
P=[l.split()[0].replace('@','Radius') for l in open(R+'pass.axes') if l.strip() and l[0]!='#']
G4=pre(rd('G14.txt'),'XR'); new={k:v for k,v in gx.items() if G4.get(k)!=v}; print('new in G15 XR',new)
mis={k:v for k,v in gx.items() if 'Tone' in k or 'Mis' in k or k.startswith('Radius.')}
for f in 'EF':
  put('r'+f,{**mine(f+'.txt'),**mis}); put('r'+f+'n',{**mine(f+'.txt'),**mis,**new})
