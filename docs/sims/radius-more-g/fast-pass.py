import json
from PIL import Image,ImageDraw,ImageFont
D=json.load(open('/tmp/pass/p.json')); S=2
def pick(n,kt=600,over=False): return next(r for r in D if r['name']==n and r['ft']==13000 and r['over']==over and r['thr']==1 and r['kt']==kt)
import glob,subprocess
f=subprocess.run(['fc-match','-f','%{file}','Inter:bold'],capture_output=True,text=True).stdout; g=subprocess.run(['fc-match','-f','%{file}','Inter'],capture_output=True,text=True).stdout
F=lambda s,b=False: ImageFont.truetype(f if b else g,s)
W,H=1080,1500; im=Image.new('RGB',(W,H),'#0a0f16'); d=ImageDraw.Draw(im)
INK,MUT='#f2f6fa','#9fb0c3'
d.text((50,40),'Full pull after a 600 kt pass',font=F(50,1),fill=INK)
d.text((50,106),'Full burner, 13,000 ft, seen from above. 10 seconds of turn.',font=F(27),fill=MUT)
sets=[('rate','Rate jet today','#4db8ff',6),('today','Radius jet today, 6.5 g','#9fb0c3',6),('new','Radius jet at 7.5 g','#ff9f43',9)]
box=(50,170,W-50,1010); d.rounded_rectangle(box,24,fill='#121a25')
P={n:[(p[0],p[1]) for p in pick(n)['path'][:201]] for n,*_ in sets}
xs=[p[0] for v in P.values() for p in v]; ys=[p[1] for v in P.values() for p in v]
sgn=1 if max(xs)>-min(xs) else -1
xs=[x*sgn for x in xs]
sc=min(760/(max(xs)-min(xs)),690/(max(ys)-min(ys)))
ox=box[0]+80-min(xs)*sc; oy=box[3]-70+min(ys)*sc
X=lambda p:(ox+p[0]*sgn*sc,oy-p[1]*sc)
for n,l,c,w in sets:
    pts=[X(p) for p in P[n]]; d.line(pts,fill=c,width=w,joint='curve')
    for i in (100,200):
        x,y=pts[i]; r=11; d.ellipse((x-r-3,y-r-3,x+r+3,y+r+3),fill='#121a25'); d.ellipse((x-r,y-r,x+r,y+r),fill=c)
x,y=X((0,0)); d.text((x+18,y-20),'start',font=F(24),fill=MUT)
k=1000*sc; d.line((box[2]-50-k,box[3]-40,box[2]-50,box[3]-40),fill=MUT,width=3); d.text((box[2]-50-k/2,box[3]-56),'1,000 ft',font=F(24),fill=MUT,anchor='mb')
d.text((box[0]+430,box[3]-60),'Dots: 5 and 10 seconds',font=F(24),fill=MUT)
y=1040; cols=[50,560,800,1030]
for x,t in zip(cols[1:],['Turned in 10 s','Speed left','Half turn takes']): d.text((x+0,y),t,font=F(25),fill=MUT,anchor='ra')
def t180(r):
    for i,p in enumerate(r['path']):
        if p[3]>=180: return i/20
y+=50
for n,l,c,w in sets:
    r=pick(n); d.line((50,y,W-50,y),fill='#233044',width=2); y+=24
    d.rounded_rectangle((50,y+12,80,y+22),5,fill=c); d.text((94,y),l,font=F(27,n=='new'),fill=INK)
    for x,t in zip(cols[1:],[f"{r['s10']['turned']:.0f}°",f"{r['s10']['kt']:.0f} kt",f"{t180(r):.1f} s"]): d.text((x,y-4),t,font=F(34,1),fill=INK,anchor='ra')
    y+=62
y+=14; d.line((50,y,W-50,y),fill='#233044',width=2); y+=22
a,b=pick('today',600,True),pick('new',600,True)
d.text((50,y),f"With Override: {a['s10']['turned']:.0f}° today, {b['s10']['turned']:.0f}° at 10 g, with {a['s10']['kt']:.0f} and {b['s10']['kt']:.0f} kt left.",font=F(27),fill=INK)
d.text((50,y+42),"Measured on the game's own flight code. Speeds are true airspeed.",font=F(23),fill=MUT)
im.save('/tmp/pass/fast-pass.png')
