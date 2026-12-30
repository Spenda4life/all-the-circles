import csv,sys,collections
for f in sys.argv[1:]:
    d=collections.defaultdict(list)
    for r in csv.reader(open(f)):
        win,kt,t,ps,ft,ho,sw,ow=r[-8:]; l=r[0]; win=int(win); t=float(t); ps=float(ps); ft=int(ft)
        ph='no pass' if ps<0 else 'within 6s of pass' if t-ps<6 else 'later'
        d[l,'1 '+ph].append((win,t,kt)); d[l,'2 turn %+d'%ft].append((win,t,kt)); d[l,'3 all'].append((win,t,kt))
        if ph=='later': d[l,'4 later, turn %+d'%ft].append((win,t,kt))
    print(f)
    for k in sorted(d):
        v=d[k]; w=[x for x in v if x[0]>=0]; n=len(w); p=sum(x[0]==0 for x in w)/max(n,1)
        print(f"{k[0]:28}{k[1]:22} n {len(v):4} decided {n:4} rate {100*p:4.0f} ±{196*(p*(1-p)/max(n,1))**.5:3.0f} med {sorted(x[1] for x in v)[len(v)//2]:4.0f}s", dict(collections.Counter(x[2] for x in v)))
