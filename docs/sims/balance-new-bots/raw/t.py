import csv,sys,statistics as S,os
for f in ['hard','hard17','held','held17']:
    p=f'/home/user/r/t-{f}.csv.turns'
    if not os.path.exists(p): continue
    T=[r for r in csv.reader(open(p))]; seen=set()
    print('==',f,len(T),'turns')
    for sel in ('first','all'):
        seen=set(); 
        rows=[]
        for r in T:
            if sel=='first':
                if r[0] in seen: continue
                seen.add(r[0])
            rows.append(r)
        for k,n in (('-1','one-circle'),('1','two-circle'),('0','no clear')):
            X=[r for r in rows if r[2]==k]
            if not X: continue
            for cut in (15,30,45):
                a=sum(r[4]=='0' and float(r[6])>=cut for r in X); b=sum(r[4]=='1' and float(r[6])>=cut for r in X); 
                win=lambda jet:[r for r in X if r[4]==str(jet) and float(r[6])>=cut and r[1]!='-1']
                w=win(0)+win(1); adv=sum(r[1]==r[4] for r in w)/max(1,len(w))
                print(f"{sel:5} {n:10} n {len(X):5} cut {cut}: rate ahead {100*a/len(X):.0f}% radius ahead {100*b/len(X):.0f}% even {100*(1-(a+b)/len(X)):.0f}% | rate's share of leads {100*a/max(1,a+b):.0f}±{196*((a/max(1,a+b))*(b/max(1,a+b))/max(1,a+b))**.5:.0f} | leader wins fight {100*adv:.0f}% | time {S.median(float(r[5]) for r in X):.0f}s | rate jet wins fight {100*sum(r[1]=='0' for r in X)/len(X):.0f}%")
