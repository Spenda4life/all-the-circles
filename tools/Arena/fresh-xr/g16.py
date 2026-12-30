exec(open('/home/user/w/starts5.py').read().split("put('g15',{})")[0].replace('G15.txt','G16.txt'))
k4=mine('K4.txt'); fix={'Radius.LooseLock':73.55993,'Radius.InFlight':1.1188558}
print({k:(round(v,3),round(k4.get(k,-9),3)) for k,v in gx.items() if v!=k4.get(k)})
f=lambda p,q,t:{**gx,**mix({**gx,**p},{**gx,**q},t)}
put('g16',{}); put('J1',k4); put('J2',{**k4,**fix}); put('J3',{**f(k4,gx,.5),**fix}); put('J4',{**f(mine('H.txt'),gx,.33),**fix}); put('J5',{**f(mine('G.txt'),gx,.33),**fix})
