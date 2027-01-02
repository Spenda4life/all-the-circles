import csv,sys,collections
R=[r for r in csv.DictReader(open(sys.argv[1]))]
def grp(rs,name,key,bins):
    print('  '+name)
    for lo,hi in zip(bins,bins[1:]):
        q=[r for r in rs if lo<=key(r)<hi]
        if len(q)>=8: print(f"    {lo:>6}-{hi:<6} n {len(q):4} kill {100*sum(r['end']=='kill' for r in q)/len(q):3.0f}%  flares used {sum(int(r['used']) for r in q)/len(q):4.1f} time {sum(float(r['time']) for r in q)/len(q):.1f}")
for side,j,t in (('0','1','0'),('1','0','1')):
    rs=[r for r in R if r['side']==side and r['jet']==j and r['tjet']==t]
    f=len({r['fight'] for r in rs}); print(f"{'radius' if j=='1' else 'rate'} shooting: {len(rs)} shots in {f} fights, kills {sum(r['end']=='kill' for r in rs)}",dict(collections.Counter(r['end'] for r in rs)))
    g=lambda k:(lambda r:float(r[k]))
    grp(rs,'distance',g('d'),[0,300,500,700,900,1200,1600,2200,9999])
    grp(rs,'lock',g('lock'),[35,45,60,80,100,151])
    grp(rs,'off their tail',g('tail'),[0,30,60,90,120,181])
    grp(rs,'off our nose',g('nose'),[0,5,10,20,36])
    grp(rs,'target flares',g('flares'),[0,10,20,40,60,80,100,121])
    grp(rs,'target speed',g('tspeed'),[0,100,130,160,200,250,400])
    grp(rs,'heat',g('heat'),[1,1.5,2,2.5,2.9,3.1])
    grp(rs,'shot no',g('n'),[1,2,3,4,5])
