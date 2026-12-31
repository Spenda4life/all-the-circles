import subprocess,sys,re
T='/home/user/all-the-circles/tools/Arena/tuned/'
P={'S4':'P12@'+T+'S4.txt','C1':'P12@'+T+'C1.txt','G13n':'P12@'+T+'G13n.txt','M3':'P12@'+T+'M3.txt','BXR':'P12@/home/user/w/BXR.txt','OA':'P12@/home/user/w/OA.txt','OB':'P12@/home/user/w/OB.txt','M1':'P12@'+T+'M1.txt','EXR':'P12@/home/user/w/EXR.txt','L2n':'P12@'+T+'L2-nose.txt','N0':'P12@'+T+'N0.txt','S3':'P12@'+T+'S3.txt','S6n':'P12@'+T+'S6.txt','G18':'P12@'+T+'G18.txt','P3':'P12@'+T+'P3.txt','G17f':'P12@/home/user/w/G17flare.txt','G17':'P12@'+T+'G17.txt','G16':'P12@'+T+'G16.txt','G15':'P12@'+T+'G15.txt','G14':'P12@'+T+'G14.txt','G13':'P12@'+T+'G13.txt','S9':'P12@'+T+'S9.txt','new':'P12@'+T+'newguns.txt','G11':'P12@'+T+'G11.txt','S10':'P12@'+T+'S10.txt','S8':'P10@'+T+'S8.txt','S6':'P10@'+T+'S6.txt','Gen1':'Gen1'}
import os
TH=os.environ.get('TH','4')
n,at,foes=sys.argv[1],int(sys.argv[2]),sys.argv[3].split(',')
print('%-10s'%'',*('%-24s'%f for f in foes))
for b in sys.argv[4:]:
  o=[];tot=0
  for f in foes:
    t=subprocess.run(['dotnet','/home/user/arena/Arena.dll','vs',f'P12@/home/user/w/{b}.txt',P[f],'--threads',TH,'--jets',os.environ.get('J','X'),'--seeds',n,'--from',str(at)],capture_output=True,text=True).stdout
    w=float(re.search(r'1v1:\s+([\d.]+)',t)[1]); e=re.search(r'±([\d.]+)',t)[1]
    s=re.search(r'ground (\S+)\s+SAM (\S+)\s+mid-air (\S+)',t); p=re.search(r'defensive ([\d:]+)',t)[1]
    tot+=w; o.append('%-24s'%f'{w:.0f}±{float(e):.0f} g{s[1].split(":")[0]} s{s[2]} m{s[3].split(":")[0]} {p}')
  print('%-10s'%b,*o,'%.1f'%(tot/len(foes)),flush=True)
