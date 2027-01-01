import subprocess,os,re,sys
from concurrent.futures import ThreadPoolExecutor
def run(line):
    name,_,t=line.partition('|'); e=dict(os.environ,TRIAL=t)
    def go(*a): return subprocess.run(['dotnet','/tmp/lab/BalanceHarness.dll',*a],env=e,capture_output=True,text=True).stdout
    f=go('feel'); out=[]
    for fly in('burner','max'):
        s=go('circlefight',f'/tmp/w/{abs(hash(line))}{fly}.json',f'fly={fly}')
        for blk in re.split(r'(?=(?:one|two)-circle, pass)',s)[1:]:
            lead='-'
            prev=None
            for m in re.finditer(r'^\s*([\d.]+) s.*?(\d+) off.*?\|.*?(\d+) off',blk,re.M):
                T,a,b=float(m[1]),int(m[2]),int(m[3])
                if prev and (a<10 or b<10 or a>prev[0]+3 and prev[0]<35 or b>prev[1]+3 and prev[1]<35):
                    if a<10 or b<10: lead=f'{b-a:+d}@{T:.0f}'
                    else: lead=f'{prev[1]-prev[0]:+d}@{T-2:.0f}'
                    break
                prev=(a,b)
            out.append(f'{fly[0]}{blk[:3]} {lead}')
    g=re.search(r'GAP held turn (.*?) deg.*tightest circle (.*?) ft.*held circle (.*?) ft',f)
    return f'{name:34} held {g[1]:12} tight {g[2]:12} heldtight {g[3]:12} | '+'  '.join(f'{x:13}' for x in out) if g else name+f
L=[l.rstrip('\n') for l in open(sys.argv[1]) if l.strip()]
with ThreadPoolExecutor(4) as p:
    for r in p.map(run,L): print(r,flush=True)
