# ARENA_DLL=... every-gen.py PAIR SEEDS_EACH FROM SEEDS_NEWEST SET...: share v every generation, same seeds for each set; last columns: mean of all, MIX-weighted mean
import subprocess,sys,re,os
os.chdir(os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','..')); U='tools/Arena/tuned/'
pair,n,at,nn,sets=sys.argv[1],int(sys.argv[2]),int(sys.argv[3]),int(sys.argv[4]),sys.argv[5:]
G='Gen1 P3 S3 S4 S5 S6 S7 S8 S9 S10 G11 G12 G13n G14 G15 G16 G17 G18 G19'.split()
print('set'.ljust(14),*(g.rjust(5) for g in G),'  mean   mix  | v G19: mid-air ground off:def',flush=True)
for s in sets:
    r=[]
    for i,g in enumerate(G):
        o=subprocess.run(['dotnet',os.environ['ARENA_DLL'],'vs',f'P12@{s}',g if g=='Gen1' else f'P12@{U}{g}.txt','--jets',pair[0],'--seeds',str(nn if g=='G19' else n),'--from',str(at+1000*i)],capture_output=True,text=True).stdout
        r.append(float(re.search(r'1v1:\s+([\d.]+)',o)[1]))
    w=[1]*16+[2,2,4]; f=lambda p:(re.search(p,o) or [0,'?'])[1]
    print(os.path.basename(s)[:-4].ljust(14),*(f'{x:5.1f}' for x in r),f'{sum(r)/len(r):6.1f}{sum(a*b for a,b in zip(w,r))/sum(w):6.1f}  |',f(r'mid-air ([0-9:]+)'),f(r'to ground ([0-9:]+)'),f(r'offensive:defensive ([0-9:]+)'),flush=True)
