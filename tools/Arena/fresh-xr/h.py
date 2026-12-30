exec(open('/home/user/w/starts5.py').read().split("put('g15',{})")[0].replace('G15.txt','H0.txt'))
r=mine('R.txt'); q=mine('Q.txt'); k4=mine('K4.txt')
keep={k:gx[k] for k in ('BotNoHeadOn','PointBlank','PointLock','DefAngle','Radius.PreLock','Radius.PreRange','Radius.PreKeep') if k in gx}; print(keep)
f=lambda p,q,t:{**gx,**mix({**gx,**p},{**gx,**q},t),**keep}
put('h0',{}); put('hr',{**r,**keep}); put('hq',{**q,**keep}); put('hk',{**k4,**keep}); put('hm',f(r,gx,.5)); 
e={**mine('E.txt'),**keep}; put('he',e)
