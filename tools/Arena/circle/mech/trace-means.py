# tr.py TRACE: means by seconds after the pass
import sys,re,collections as C
for f in sys.argv[1:]:
    fights=[];cur=None
    for l in open(f):
        if l.startswith('seed'): cur=[];fights.append(cur);continue
        m=re.match(r'\s+(\d+\.\d)\s+(\d+)\s+(-?\d+)\s+(-?\d+)\s+(-?\d+) \|\s+([\d.]+)\s+(-?\d+)\s+(\d+)\s+(-?[\d.]+)\s+(\d+)\s+([\d.]+) (\d+)\s+(\d+)\s+(-?\d+) \|\s+([\d.]+)\s+(-?\d+)\s+(\d+)\s+(-?[\d.]+)\s+(\d+)\s+([\d.]+) (\d+)\s+(\d+)\s+(-?\d+)',l)
        if m and cur is not None: cur.append([float(x) for x in m.groups()])
    S=C.defaultdict(list)
    for F in fights:
        p=next((i for i in range(1,len(F)-1) if F[i][1]<1500 and F[i+1][1]>F[i][1]),None)
        if p is None: continue
        for k in range(-3,24,3):
            if 0<=p+k<len(F): S[k].append(F[p+k])
    print(f.split('/')[-1],len(fights),'fights\n  s  n dHeight dEnergy | rate: spd off g lock hp | radius: spd off g lock hp')
    for k in sorted(S):
        r=S[k];a=lambda i:sum(x[i] for x in r)/len(r)
        print(f"{k*2:4} {len(r):3} {a(3):6.0f} {a(4):6.0f} | {a(5):.2f} {a(7):4.0f} {a(8):4.1f} {a(9):4.0f} {a(13):4.0f} | {a(14):.2f} {a(16):4.0f} {a(17):4.1f} {a(18):4.0f} {a(22):4.0f}")
