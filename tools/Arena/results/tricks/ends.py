import csv,sys,collections,statistics as st
for name in sys.argv[1:]:
    print('##',name)
    for part in ['1v1-RR','1v1-XX','1v1-RX','2v2','pairs']:
        try: R=list(csv.DictReader(open(f'/tmp/k/e-{name}-{part}.csv')))
        except FileNotFoundError: continue
        K=[r for r in R if r['row']=='kill'];F=[r for r in R if r['row']=='fight'];n=len(K);c=collections.Counter()
        for r in K:
            t=float(r['tail']);h=r['how'];c[h+(' head-on' if t>120 else ' side' if t>=60 else ' behind') if h in('gun','missile') else h]+=1
        rw=''
        if part in('1v1-RX','pairs'):
            w=[1 if (r['line'][0]=='R')==(r['winner']=='0') else 0 for r in F if r['winner']!='-1']; rw=f' rate jet {100*st.mean(w):.0f}'
        print(f"  {part:7} median {st.median(float(r['t']) for r in F):4.0f}s{rw} | "+', '.join(f'{k} {100*v/n:.0f}' for k,v in c.most_common())+f" | behind-time share {100*st.mean(float(r['def_share']) for r in F):.0f}")
