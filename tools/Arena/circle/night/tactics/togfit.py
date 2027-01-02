import csv,sys,numpy as np
r=list(csv.reader(open(sys.argv[1]))); names=r[0][8:]; at=np.array(list(map(float,r[1][8:]))); d=np.array([[float(v) for v in q] for q in r[2:]])
ok=~np.isnan(d[:,1]); u=(d[:,8:]-at); print(f"left out {(~ok).sum()} of {len(d)}; wins {100*d[ok,1].mean():.1f}")
F=np.column_stack([u[ok],np.ones(ok.sum())]); C=np.linalg.inv(F.T@F)
def fit(y): b=C@F.T@y; e=y-F@b; return b,np.sqrt(np.diag(C)*(e@e)/(len(y)-F.shape[1]))
b,s=fit(d[ok,1]); k,ks=fit(d[ok,2])
for i in np.argsort(-b[:-1]): print(f"{names[i]:24} wins {100*b[i]:+5.1f} ±{196*s[i]:.1f}   kills ahead {100*k[i]/2:+5.1f} ±{98*ks[i]:.1f}")
