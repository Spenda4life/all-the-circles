# judge.py FROM SEEDS SET... : each set's rate pair v six radius pairs, same seeds; wins and two-circle gains pooled
import subprocess,sys,re,os,math
from concurrent.futures import ThreadPoolExecutor
os.chdir('/home/user/all-the-circles')
T='P12@tools/Arena/'
FO=os.environ.get("FOES","circle/radius-best circle/foe-low tuned/R22 tuned/G20 tuned/G17 tuned/G15").split()
fr,n=sys.argv[1:3]; sets=sys.argv[3:]
env=dict(os.environ,BOT_GATES='1',ARENA_CLEAN='1',DOTNET_ROOT='/usr/lib/dotnet')
def run(a):
    s,f=a
    p=s if '@' in s else 'P12@'+s
    fo=T+f+'.txt' if '@' not in f else f
    o=subprocess.run(['dotnet',os.environ.get('DLL','/tmp/bin8/Arena.dll'),'style',p,fo,'--size','2','--seeds',n,'--from',fr],capture_output=True,text=True,env=env).stdout
    m=re.search(r'wins ([\d.]+) .*\((\d+) fights',o)
    if not m: return s,f,None,o,0
    g=re.findall(r'two-circle (\d+) ±\d+ of 100 \((\d+)\)',o); c=re.findall(r'one-circle (\d+) ±\d+ of 100 \((\d+)\)',o)
    left=int(re.search(r'left out (\d+)',o)[1])
    return s,f,[(float(m[1]),int(m[2]))]+[(int(a),int(b)) for a,b in g+c],re.search(r'gun kills.*',o)[0]+re.search(r'over 60 s.*',o)[0],left
jobs=[(s,f) for s in sets for f in FO]
with ThreadPoolExecutor(2) as ex: R=list(ex.map(run,jobs))
def pool(x):
    k=sum(b for a,b in x); p=sum(a*b for a,b in x)/max(k,1); return f"{p:5.1f} ±{196*math.sqrt(p/100*(1-p/100)/max(k,1)):.1f} ({k})"
for s in sets:
    r=[x for x in R if x[0]==s]
    for x in r: print('  ',os.path.basename(x[1]), x[2] and ' '.join(f'{a:g}' for a,b in x[2]), 'left out',x[4],x[3][:130])
    ok=[x[2] for x in r if x[2]]
    print(os.path.basename(s),'| wins',pool([x[0] for x in ok]),'| two-circle',pool([x[1] for x in ok]),'held',pool([x[2] for x in ok]),'| one-circle',pool([x[3] for x in ok]),'held',pool([x[4] for x in ok]),'| left out',sum(x[4] for x in r),flush=True)
