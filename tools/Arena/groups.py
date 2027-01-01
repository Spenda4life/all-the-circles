import re
L=[l.strip() for l in open('Y22.txt') if '=' in l and not l.startswith('#')]
def g(p): 
    d={}
    for l in L:
        k,v=l.split('=',1)
        if k.startswith(p+'.'): d[k[len(p)+1:]]=v
    return d
base=open('Y22.txt').read().rstrip('\n')+'\n'
skip=re.compile(r'(Dodge|BotDodge|BotAvoid|HandSpeed|EyesDelay|NoseToNose)')
W=re.compile(r'^(W[A-Z]|Off[A-Z]|Def[A-Z]|SpeedWant|FoeThinks)')
P=re.compile(r'^(W[A-Z]|Off[A-Z]|Def[A-Z]|SpeedWant|FoeThinks|Plan|Speed(Off|Even|Def)|Pull|Pursue|Up|Burn|Threat|Zone|Turn|Close|Cut)')
def out(n,src,dst,f):
    d=g(src); open(n+'.txt','w').write(base+''.join(f'{dst}.{k}={v}\n' for k,v in d.items() if f(k) and not skip.search(k)))
out('ra','RX','TRX',lambda k:k in('WEnergy','WThreat','SpeedWant'))
out('rb','RX','TRX',lambda k:W.match(k))
out('rp','RX','TRX',lambda k:P.match(k))
out('rc','RX','TRX',lambda k:True)
out('xb','XR','TXR',lambda k:W.match(k))
out('xp','XR','TXR',lambda k:P.match(k))
out('xc','XR','TXR',lambda k:True)

F=re.compile(r'^(Plan|Think|Then)'); S=re.compile(r'^(Gun|Shot|ManShot|BotShot|Level|Snap|Lag|YoYo|Fire)'); Me=re.compile(r'^(Merge|Pass|Over|Cut|Close)'); Mi=re.compile(r'^Rate\.'); Sp=re.compile(r'^(Speed(Off|Even|Def)|Pull|Pursue|Up|Burn|Turn|Roll|Bot(Rate|Circle|Patience)|Unload|Slow)')
for n,r in (('gW',W),('gF',F),('gS',S),('gM',Me),('gR',Mi),('gP',Sp)):
    out(n,'RX','TRX',lambda k,r=r:bool(r.match(k)) and not (r is S and W.match(k)))
    out(n+'_','RX','TRX',lambda k,r=r:not (r.match(k)))
