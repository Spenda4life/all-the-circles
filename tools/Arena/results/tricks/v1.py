import subprocess,re,os,sys
os.chdir('/home/user/bots/tools/Arena'); V='P12@tuned/V1.txt'
T=V+':NoseToNose=0'
for r in sys.argv[1].split(';'):
    out=[]
    for j,p,t in (('R','RX','Rate'),('X','XR','Radius'),('RR','RR','Rate'),('XX','XX','Radius')):
        c=[]
        for pb in (900,1400):
            a=f'{V}:NoseToNose=0,{p}.NoseToNose=0,{p}.{t}.PointBlank={pb},{p}.{t}.PointLock=1,{p}.{t}.PointNose=45'
            x=subprocess.run(['dotnet','/tmp/k/bin2/Arena.dll','vs',a,V,'--jets',j,'--seeds','30','--from','22000000'],env={**os.environ,'ARENA_RULES':r},capture_output=True,text=True).stdout
            c.append(f"{float(re.search(r'1v1:\s+([\d.]+)',x)[1]):3.0f}(m{re.search(r'missile (\d+)',x)[1]})")
        out.append(p+' '+' '.join(c))
    print(f'{r or "today":24}',' | '.join(out),flush=True)
