# one.py RATEFILE RADIUSFILE OUT: the radius pair's team flying (TXR, the way in v rate jets) of one set put into another, with what its TXR takes from its own XR and the common lines written out
import sys
def rd(f):
    d={}
    for l in open(f):
        l=l.split('#')[0].strip()
        if '=' in l: k,v=l.split('=',1); d[k]=v
    return d
a,b=rd(sys.argv[1]),rd(sys.argv[2]); pre=('RR.','RX.','XR.','XX.','TRR.','TRX.','TXR.','TXX.')
txr={}
for k,v in b.items():
    if k.startswith('XR.'): txr[k[3:]]=v
for k in [k for k in txr if k.startswith('Fast.')]: del txr[k] # teams get no Fast. from XR
for k,v in b.items():
    if k.startswith('TXR.'): txr[k[4:]]=v
common=lambda d:{k:v for k,v in d.items() if not k.startswith(pre)}
ca,cb=common(a),common(b)
team=[k for k in set(ca)|set(cb) if ca.get(k)!=cb.get(k)]
print('common lines that differ:',sorted((k,ca.get(k),cb.get(k)) for k in team),file=sys.stderr)
out={k:v for k,v in a.items() if not k.startswith('TXR.')}
for k in cb:
    if 'VRate' in k or k in('TeamShots','TeamMissile'): out[k]=cb[k]
    elif ca.get(k)!=cb[k] and not k.startswith(('Team','Own')): txr.setdefault(k,cb[k])
for k,v in a.items(): # what the other set's XR would add that this one never had
    if k.startswith('XR.') and not k.startswith('XR.Fast.') and k[3:] not in txr: print('from the other XR:',k,v,file=sys.stderr)
for k,v in txr.items(): out['TXR.'+k]=v
open(sys.argv[3],'w').write('# '+' '.join(sys.argv[1:3])+'\n'+''.join(f'{k}={v}\n' for k,v in out.items()))
