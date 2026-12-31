# can a pilot who never shoots head on answer the head-on gun by coming in wide? G19 v it, 80 fights a cell, G19's share
import subprocess,re,os,sys
os.chdir('/home/user/bots/tools/Arena')
def go(me,foe,j,r='Lock.FireFloor=35',n='40'):
    x=subprocess.run(['dotnet','/tmp/k/bin/Arena.dll','vs',me,foe,'--jets',j,'--seeds',n,'--from','20900000'],env={**os.environ,'ARENA_RULES':r},capture_output=True,text=True).stdout
    return f"{float(re.search(r'1v1:\s+([\d.]+)',x)[1]):3.0f} (gun {re.search(r'gun (\d+:\d+)',x)[1]} msl {re.search(r'missile (\d+:\d+)',x)[1]})"
G='P12@tuned/G19.txt'
for j,p in (('X','RX'),('R','XR')): # foe flies p
    for a,f,t in ((0,3500,1000),(30,3950,700),(45,3500,1000),(60,3500,1000),(75,2850,720)):
        print('foe',p,'comes in',a,'deg wide:',go(G,f'{G}:{p}.BotNoHeadOn=60,{p}.PassMin=0,{p}.PassAngle={a},{p}.PassFrom={f},{p}.PassTo={t}',j),flush=True)
