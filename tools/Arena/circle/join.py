# join.py OUT CSV...: "grad" files with different numbers in them made alike (OUT-0.csv ...) for one slope.py fit; a number that a file did not move counts as in the middle.
import csv,sys
fs=[list(csv.reader(open(f))) for f in sys.argv[2:]]; names=[]
for r in fs: names+= [n for n in r[0][8:] if n not in names]
for i,r in enumerate(fs):
    ix={n:j for j,n in enumerate(r[0])}; w=csv.writer(open(f'{sys.argv[1]}-{i}.csv','w'),lineterminator='\n')
    w.writerow(r[0][:8]+names); at=[r[1][ix[n]] if n in ix else '0.5' for n in names]; w.writerow(r[1][:8]+at)
    for q in r[2:]: w.writerow(q[:8]+[q[ix[n]] if n in ix else '0.5' for n in names])
print(len(names),[len(r)-2 for r in fs],[len(r[0])-8 for r in fs])
