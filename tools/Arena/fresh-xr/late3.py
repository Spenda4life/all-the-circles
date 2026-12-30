exec(open('/home/user/w/late.py').read().split("L('L11'")[0])
rate={k.replace('Rate.','Radius.'):v for k,v in {**common(G),**pre(G,'RX')}.items() if k.startswith('Rate.')}
print(len(rate),{k:(round(v,2),round(b.get(k,-1),2)) for k,v in rate.items()})
L('Q1',b,rate,400)
L('Q2',b,{'Radius.FlareMargin':1.3},400)
L('Q3',b,{'Radius.FlareMargin':2.,'Radius.FlareFar':1500.},400)
L('Q4',b,{'Radius.LooseAfter':900.,'Radius.Reserve':4.},1)
L('Q5',b,{'SpeedWant':1.6,'WSpeed':4.,'BurnBelow':2.5},400)
