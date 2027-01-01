#!/usr/bin/env python3
"""scan2.py --base SET --jets RR --seeds N --from S --foes V1,G15,S9 VARIANT...  win% by distance band, mean over foes"""
import subprocess,sys,os,tempfile
a=sys.argv[1:]
def opt(n,d):
    if '--'+n in a: i=a.index('--'+n); v=a[i+1]; del a[i:i+2]; return v
    return d
T=os.path.join(os.path.dirname(os.path.abspath(__file__)),'tuned','')
seeds,frm,jets,foes,base,dll=opt('seeds','45'),opt('from','31000'),opt('jets','RR'),opt('foes','V1,G15,S9').split(','),opt('base',T+'D0.txt'),opt('dll','/tmp/arena/Arena.dll')
p=dict(RR='RR',XX='XX',R='RX',X='XR')[jets]
print(f"{p}: mean wins (close/middle/far) | by foe "+' '.join(foes)+" | alive 30 s, gets out, gets behind")
for v in a or ['']:
    e='P12@'+base+(':'+v.replace('P.',p+'.') if v else ''); tot=[];c=[];x=[]
    for f in foes:
        t=tempfile.mktemp(); subprocess.run(['dotnet',dll,'perch',e,'P12@'+T+f+'.txt' if f!='Gen1' else f,'--jets',jets,'--seeds',seeds,'--from',frm,'--csv',t],capture_output=True)
        r=[l.split(',') for l in open(t)]; os.remove(t); tot.append(float(r[0][5])); c.append([float(q[5]) for q in r[1:4]]); x.append([float(q) for q in r[0][6:9]])
    m=lambda l:sum(l)/len(l)
    print(f"{m(tot):5.1f} ({'/'.join(f'{m(z):.0f}' for z in zip(*c))}) | {' '.join(f'{t:3.0f}' for t in tot)} | {' '.join(f'{m(z):3.0f}' for z in zip(*x))} | {v}",flush=True)
