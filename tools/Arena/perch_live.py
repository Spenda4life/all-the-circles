#!/usr/bin/env python3
"""live.py --jets X --seeds N VARIANT: alive after 15 s and wins inside 25 s by band, then whole-fight wins; foes V1,G17,S9,G13n"""
import subprocess,sys,os,re
a=sys.argv[1:]
def opt(n,d):
    if '--'+n in a: i=a.index('--'+n); v=a[i+1]; del a[i:i+2]; return v
    return d
T=os.path.join(os.path.dirname(os.path.abspath(__file__)),'tuned',''); seeds,full,frm,base,dll,jets=opt('seeds','60'),opt('full','30'),opt('from','111000'),opt('base',T+'D2.txt'),opt('dll','/tmp/arena/Arena.dll'),opt('jets','X')
foes=opt('foes','V1,G17,G13n,S9').split(','); p=dict(RR='RR',XX='XX',R='RX',X='XR')[jets]
def run(e,f,n,env):
    o=subprocess.run(['dotnet',dll,'perch',e,'P12@'+T+f+'.txt','--jets',jets,'--seeds',n,'--from',frm],capture_output=True,text=True,env={**os.environ,**env}).stdout.split('\n')[2:6]
    return [(float(m[1]),float(m[2])) for m in (re.search(r'\s\d+\s+([\d.]+) ±[\d.]+\s+(\d+)',l[23:]) for l in o)]
m=lambda l:sum(l)/len(l)
print('alive after 15 s: all (close/middle/far) | wins of whole fights: all (c/m/f), by foe '+' '.join(foes))
for v in a or ['']:
    e='P12@'+(base if not v.startswith('@') else v[1:].split(':')[0]); w=v.split(':',1)[1] if v.startswith('@') and ':' in v else '' if v.startswith('@') else v
    if w: e+=':'+w.replace('P.',p+'.')
    s=[run(e,f,seeds,{'ARENA_LONGEST':'15.2'}) for f in foes]; g=[run(e,f,full,{}) for f in foes] if full!='0' else None
    al=[m([x[k][1] for x in s]) for k in range(4)]
    print(f"{al[0]:5.1f} ({'/'.join(f'{x:.0f}' for x in al[1:])})"+(f" | {m([x[0][0] for x in g]):5.1f} ({'/'.join(f'{m([x[k][0] for x in g]):.0f}' for k in (1,2,3))})  {' '.join(f'{x[0][0]:.0f}' for x in g)}" if g else '')+f" | {v}",flush=True)
