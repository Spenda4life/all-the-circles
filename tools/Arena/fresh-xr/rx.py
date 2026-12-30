src=open('/home/user/w/ln.py').read().split("print({k:gx")[0].replace('L2-nose.txt','M1.txt'); exec(src)
rx=pre(G,'RX')
def putr(name,x):
  d={k:v for k,v in G.items()}
  for k in list(d):
    if k.startswith('RX.') and k[3:] not in x: d[k]=pre(rd('M1.txt'),'RX')[k[3:]]
  d.update({'RX.'+k:v for k,v in x.items()})
  open(W+name+'.txt','w').write(''.join(f'{k}={v!r}\n' for k,v in sorted(d.items())))
n0=rd('N0.txt'); nr=pre(n0,'RX')
putr('rM1',{}); putr('rN0',{**{k:n0.get(k) for k in rx if k not in nr and n0.get(k) is not None},**nr})
xx=pre(G,'XR'); putr('rXR',{k:v for k,v in xx.items() if not k.startswith('Radius.')})
putr('rRR',{k:v for k,v in pre(G,'RR').items()})
putr('rmix',{**mix({**rx,**nr},rx,.5)})
