exec(open('/home/user/w/rx.py').read().split("n0=rd(")[0].replace('M1.txt','M3.txt'))
a=pre(dict((k,float(v)) for k,v in (l.strip().split('=') for l in open(W+'RA.txt') if '=' in l and l[0]!='#')),'RX')
putr('sC',a); m=mix({**rx,**a},rx,.33); m['PassAngle']=0.; putr('sD',{**a,**m})
