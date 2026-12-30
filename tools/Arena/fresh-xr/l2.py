exec(open('/home/user/w/starts5.py').read().split("put('g15',{})")[0].replace('G15.txt','L2.txt'))
print({k:v for k,v in gx.items() if k.startswith('Radius.')}, gx.get('BotNoHeadOn'))
n=pre(rd('N0.txt'),'XR'); com=common(rd('N0.txt'))
d={k:(gx.get(k),n.get(k)) for k in {**gx,**n} if gx.get(k)!=n.get(k)}
print(len(d),{k:tuple(None if x is None else round(x,2) for x in v) for k,v in sorted(d.items())})
G1=lambda t:{k:n[k] for k in d if k in n and t(k)}
arms=lambda k:k.startswith('Radius.')
speed=lambda k:'Speed' in k or k in('BurnBelow','WEnergy','DefEnergy','OffEnergy','PlanBrake')
plan=lambda k:k.startswith('Plan') or k in('FoeThinks','ThenKeep','DarkMost')
put('L',{}); put('Ls',{'SpeedWant':1.2,'WSpeed':8.}); put('N',{k:v for k,v in n.items()})
put('Larm',G1(arms)); put('Lspd',G1(speed)); put('Lplan',G1(plan)); put('Lrest',G1(lambda k:not(arms(k) or speed(k) or plan(k))))
