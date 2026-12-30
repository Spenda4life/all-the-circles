import csv,glob,statistics as S
for f in ['free','held','firstonly','nohook','held-rate','held-radius','med-held']:
    R=[r for r in csv.reader(open(f'/home/user/r/v-{f}.csv'))]
    X=[]
    for r in R:
        i=next(k for k in range(1,4) if r[k] in('0','1','-1') and r[k+1].isalpha()); X.append(r[i:])
    one=[x for x in X if x[4]=='-1']; w=[x for x in one if x[0]!='-1']; p=sum(x[0]=='0' for x in w)/len(w)
    P=[list(map(float,x[8:])) for x in one if len(x)>8]; m=lambda k:S.median(q[k] for q in P)
    g=[x for x in one if x[1]=='gun']; ho=sum(x[5]=='1' for x in g)/len(g)
    after=S.median(float(x[2])-float(x[3]) for x in one)
    print(f"{f:12} one-circle {len(one)} rate {100*p:.0f} ±{196*(p*(1-p)/len(w))**.5:.0f} | gun {len(g)} head-on {100*ho:.0f}% | kill {after:.0f}s after pass | come round {m(0):.0f}s, nose off rate {m(1):.0f} radius {m(2):.0f} deg, speed {m(3):.0f}/{m(4):.0f} from {m(5):.0f}/{m(6):.0f}, radius above by {m(7):.0f} | all {len(X)}")
