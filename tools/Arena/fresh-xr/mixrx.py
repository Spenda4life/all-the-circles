import subprocess,sys,re
T='/home/user/all-the-circles/tools/Arena/tuned/'
G='Gen1 P3 S3 S4 S5 S6 S7 S8 S9 S10 G11 G12 G13n G14 G15 G16 G17 G18 N0 L2-nose M5'.split()
b=sys.argv[1]; o=[]
for i,g in enumerate(G):
  t=subprocess.run(['dotnet','/home/user/arena/Arena.dll','vs',f'P12@/home/user/w/{b}.txt',g if g=='Gen1' else f'P12@{T}{g}.txt','--jets','R','--seeds',sys.argv[3],'--from',str(int(sys.argv[2])+1000*i),'--threads','2'],capture_output=True,text=True).stdout
  o.append(float(re.search(r'1v1:\s+([\d.]+)',t)[1]))
print(b,'mean %.1f'%(sum(o)/len(o)),' '.join(f'{g} {x:.0f}' for g,x in zip(G,o)))
