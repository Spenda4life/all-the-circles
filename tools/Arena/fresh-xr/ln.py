exec(open('/home/user/w/starts5.py').read().split("put('g15',{})")[0].replace('G15.txt','L2-nose.txt'))
print({k:v for k,v in gx.items() if k.startswith('Radius.')}, gx.get('BotNoHeadOn'))
print({k:gx.get(k) for k in('WSpeed','SpeedWant','WEnergy','PlanRange','DefAngle','OffAngle')})
put('nose',{}); put('ns1',{'SpeedWant':1.2,'WSpeed':8.}); put('ns2',{'SpeedWant':1.1,'WSpeed':8.}); put('ns3',{'SpeedWant':1.3,'WSpeed':8.})
