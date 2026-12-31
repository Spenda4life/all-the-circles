# what shooting the gun head on is worth: G19 v itself holding fire nose to nose (60 deg), by rule. 80 fights a cell, by jet. Even = the head-on gun no longer pays
import subprocess,re,os,sys
os.chdir('/home/user/bots/tools/Arena')
off=','.join(f'{p}.BotNoHeadOn=60' for p in('RR','XX','RX','XR'))
for r in sys.argv[1].split(';'):
    out=[]
    for j in ('R','X','RR','XX'):
        x=subprocess.run(['dotnet','/tmp/k/bin/Arena.dll','vs','P12@tuned/G19.txt','P12@tuned/G19.txt:'+off,'--jets',j,'--seeds','40','--from','20800000'],env={**os.environ,'ARENA_RULES':r},capture_output=True,text=True).stdout
        out.append(f"{j} {float(re.search(r'1v1:\s+([\d.]+)',x)[1]):3.0f} (gun {re.search(r'gun (\d+:\d+)',x)[1]} mid {re.search(r'mid-air (\S+)',x)[1]})")
    print(f'{r:52}',' | '.join(out),flush=True)
