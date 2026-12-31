# value of the head-on missile under each rule: G19 with it fired from several distances, v the bot without it; 100 fights a cell
import subprocess,re,os,sys
os.chdir('/home/user/bots/tools/Arena'); N='P12@tuned/G19-nopb.txt'
n=sys.argv[2] if len(sys.argv)>2 else '50'
for r in sys.argv[1].split(';'):
    out=[]
    for j,p,t in [('R','RX','Rate'),('X','XR','Radius'),('RR','RR','Rate')]:
        c=[]
        for pb in (900,1300,1800,2500):
            a=f'P12@tuned/G19.txt:{p}.{t}.PointBlank={pb},{p}.{t}.PointLock=1,{p}.{t}.PointNose=45'
            x=subprocess.run(['dotnet','/tmp/k/bin/Arena.dll','vs',a,N,'--jets',j,'--seeds',n,'--from','20500000'],env={**os.environ,'ARENA_RULES':r},capture_output=True,text=True).stdout
            c.append(f"{float(re.search(r'1v1:\s+([\d.]+)',x)[1]):3.0f}(m{re.search(r'missile (\d+)',x)[1]})")
        out.append(p+' '+' '.join(c))
    print(f'{r:30}',' | '.join(out),flush=True)
