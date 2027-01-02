#!/usr/bin/env python3
"""Tactics side by side: ideas.py IDEAS SEEDS FROM OUT.tsv [JETS] [FOE] [BASE], from the repository's root.
IDEAS: a line an idea, 'name | setting,setting' (- for none). Each flies the same 2 x SEEDS fights in 2v2; draws and SAM endings are left out.
OUT gets a line a run; ideas.py --sum OUT pools them by name. An idea already in OUT at that FROM and FOE is skipped."""
import os,re,subprocess,sys,math,collections
def summary(out):
    t=collections.OrderedDict()
    for l in open(out):
        n,foe,fr,w,k,left,kf,ka,off,de,med,s=l.rstrip('\n').split('\t')
        a=t.setdefault(n,[0]*9+[set()]); k=int(k)
        for i,v in enumerate([float(w)*k/100,k,int(left),int(kf),int(ka),float(off)*k,float(de)*k,float(med)*k]): a[i]+=v
        a[9].add(foe)
    for n,a in sorted(t.items(),key=lambda x:-x[1][0]/max(x[1][1],1)):
        p,k=a[0]/max(a[1],1),max(a[1],1)
        print(f"{n:22} {100*p:5.1f} ±{196*math.sqrt(p*(1-p)/k):4.1f} of {a[1]:4}  left out {a[2]:3}  kills {a[3]}:{a[4]} ({a[3]/max(a[3]+a[4],1)*100:.0f})  behind:chased {a[5]/k:.0f}:{a[6]/k:.0f}  median {a[7]/k:.0f} s  v {'+'.join(sorted(a[9]))}")
if sys.argv[1]=='--sum': summary(sys.argv[2]); sys.exit()
ideas,seeds,fr,out=sys.argv[1:5]; jets=sys.argv[5] if len(sys.argv)>5 else 'R'
C='tools/Arena/circle/'; foe=sys.argv[6] if len(sys.argv)>6 else C+'radius-best.txt'; base=sys.argv[7] if len(sys.argv)>7 else C+'rate-best.txt'
env=dict(os.environ,BOT_GATES='1',ARENA_CLEAN='1',DOTNET_ROOT=os.environ.get('DOTNET_ROOT','/usr/lib/dotnet'))
done={tuple(l.split('\t')[:3]) for l in open(out)} if os.path.exists(out) else set()
short=os.path.basename(foe).replace('.txt','')
for l in open(ideas):
    l=l.strip()
    if not l or l[0]=='#': continue
    name,_,s=[x.strip() for x in l.partition('|')]
    if (name,short,fr) in done: continue
    b=base
    if s.startswith('@'): b,_,s=s[1:].partition(':')
    a='P12@'+b+('' if s in('','-') else ':'+s)
    o=subprocess.run(['dotnet',os.environ.get('DLL','/tmp/bin/Arena.dll'),'vs',a,'P12@'+foe,'--jets',jets,'--size','2','--seeds',seeds,'--from',fr],capture_output=True,text=True,env=env); o=o.stdout+o.stderr
    try:
        w,k=re.search(r'v2:\s+([\d.]+) ±\s*[\d.]+\s*% of (\d+)',o).groups(); left=re.search(r'left out (\d+)',o)[1]
        g=re.search(r'gun (\d+):(\d+)\s+missile (\d+):(\d+)',o).groups(); of,de=re.search(r'defensive (\d+):(\d+)',o).groups(); med=re.search(r'median (\d+)',o)[1]
    except (TypeError,AttributeError): print('FAILED',name,o[:300],flush=True); continue
    r='\t'.join([name,short,fr,w,k,left,str(int(g[0])+int(g[2])),str(int(g[1])+int(g[3])),of,de,med,s])
    open(out,'a').write(r+'\n'); print(r[:150],flush=True)
