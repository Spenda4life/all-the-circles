# line.py NAME 2v2FILE 1v1FILE: one line: the rate jet's share of wins, SAM fights left out and with all counted, share of first losses that are radius jets, kills by weapon and side
import sys,math,collections as C
from mech import load
def one(f):
    L,E=load(f); S={k for k in E if any(v[5]=='sam' for v in L[k])}
    def sh(K): n=sum(E[k][3]!='-1' for k in K); p=sum(E[k][3]=='0' for k in K)/max(n,1); return f"{100*p:.0f}±{196*math.sqrt(p*(1-p)/max(n,1)):.0f}"
    fl=[L[k][0] for k in E if L[k] and L[k][0][5]!='sam']; x=sum(v[4]=='1' for v in fl)/max(len(fl),1)
    h=C.Counter((v[5],v[4]) for k in E for v in L[k]); al=sum(h.values()); t=sorted(float(E[k][4]) for k in E)
    return f"wins {sh([k for k in E if k not in S])} (all {sh(E)}), first loss radius {100*x:.0f}, missile {100*(h['missile','0']+h['missile','1'])/al:.0f}% of losses (on rate {h['missile','0']}, on radius {h['missile','1']}), gun {h['gun','0']}:{h['gun','1']}, SAM {len(S)}/{len(E)}, median {t[len(t)//2]:.0f} s"
print(f"{sys.argv[1]:22} 2v2 {one(sys.argv[2])}\n{'':22} 1v1 {one(sys.argv[3])}")
