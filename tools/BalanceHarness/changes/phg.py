import subprocess,os,re,sys
from concurrent.futures import ThreadPoolExecutor
def lead(txt):
    prev=None
    R=[(float(m[1]),int(m[2]),int(m[3])) for m in re.finditer(r'^\s*([\d.]+) s.*?(\d+) off.*?\|.*?(\d+) off',txt,re.M)]
    for i in range(1,len(R)-1):
        T,a,b=R[i]
        if T>=4 and (min(a,b)<12 or (a<R[i-1][1] and a<=R[i+1][1] and a<60 and a<=b) or (b<R[i-1][2] and b<=R[i+1][2] and b<60 and b<=a)): return f'{b-a:+d}@{T:.0f}'
    return '?'
def run(line):
    n,_,t=line.partition('|'); out=[]; g=''
    for a,b,ft in((600,450,8000),(700,510,8000),(550,350,8000)):
        s=subprocess.run(['dotnet','/tmp/labg/BalanceHarness.dll','circlefight','fly=burner',f'ft={ft}',f'kt0={a}',f'kt1={b}'],env=dict(os.environ,TRIAL=t),capture_output=True,text=True).stdout
        g=' '.join(re.sub(r'.*Rate (\d+) kt ([\d.]+) deg/s (\d+) ft.*switch (-?\d+), Radius (\d+) kt ([\d.]+) deg/s (\d+) ft',r'[\1kt \2 \3ft | sw \4 | \5kt \6 \7ft]',l) for l in s.split('\n') if 'GATES' in l)
        P=re.split(r'(?=(?:one|two)-circle, pass)',s)[1:]
        out.append(f'{a}/{b}: one {lead(P[0]):8} two {lead(P[1]):8}')
    return f'{n:26} '+'  '.join(out)+'  '+g
L=[l.strip() for l in open(sys.argv[1]) if l.strip()]
with ThreadPoolExecutor(2) as p:
    for r in p.map(run,L): print(r)
