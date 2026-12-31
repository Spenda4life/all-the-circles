import csv,sys,collections,math,numpy as np,matplotlib; matplotlib.use('Agg')
import matplotlib.pyplot as plt, imageio_ffmpeg
from matplotlib.collections import LineCollection
# clip.py CSV OUT.mp4 SECONDS SPEED TITLE
src,out,secs,speed,title=sys.argv[1],sys.argv[2],float(sys.argv[3]),float(sys.argv[4]),sys.argv[5]
F=collections.OrderedDict()
for r in csv.DictReader(open(src)): F.setdefault(float(r['t']),[]).append(r)
T=list(F); end=T[-1]; T=[t for t in T if t>=end-secs]
COL={'0':'#3987e5','1':'#e66767'}; NAME={'RateJet':'rate jet','RadiusJet':'radius jet'}
plt.rcParams.update({'font.size':15,'text.color':'#fff','font.family':'DejaVu Sans'})
fig=plt.figure(figsize=(7.2,9),dpi=100,facecolor='#1a1a19'); ax=fig.add_axes([0,.16,1,.76]); ax.set_facecolor('#232322'); ax.set_xticks([]);ax.set_yticks([])
for s in ax.spines.values(): s.set_visible(False)
w=imageio_ffmpeg.write_frames(out,(720,900),fps=20,codec='libx264',output_params=['-crf','23','-movflags','+faststart'],macro_block_size=None); w.send(None)
trail=collections.defaultdict(list); cx=cz=h=None; f=lambda r,k:float(r[k])
def frame(rows,t,final):
    global cx,cz,h
    J=[r for r in rows if r['kind']=='jet']; M=[r for r in rows if r['kind']=='missile']; L=[r for r in rows if r['kind']=='flare']
    live=[r for r in J if r['alive']=='1'] or J
    P=np.array([[f(r,'x'),f(r,'z')] for r in (J if final else live)]); lo,hi=P.min(0),P.max(0); c=(lo+hi)/2; want=max((hi-lo).max()*.75,500)
    if cx is None: cx,cz=c; h=want
    k=.12; cx+=k*(c[0]-cx); cz+=k*(c[1]-cz); h+=k*(want-h)
    ax.cla(); ax.set_xticks([]);ax.set_yticks([]); ax.set_xlim(cx-h,cx+h); a=6.84/7.2; ax.set_ylim(cz-h*a,cz+h*a)
    for r in J:
        q=trail[r['id']]
        if r['alive']=='1': q.append((f(r,'x'),f(r,'z')))
        p=np.array(q[-90:])
        if len(p)>1: ax.add_collection(LineCollection(np.stack([p[:-1],p[1:]],1),colors=[matplotlib.colors.to_rgba(COL[r['team']],.1+.7*i/len(p)) for i in range(len(p)-1)],linewidths=2.5))
    for r in L: ax.plot(f(r,'x'),f(r,'z'),'.',color='#fab219',ms=4)
    for r in M:
        q=trail['m'+r['id']]; q.append((f(r,'x'),f(r,'z'))); p=np.array(q[-12:]); g=r['alive']=='1'
        ax.plot(p[:,0],p[:,1],color='#fff' if g else '#777',lw=2); ax.plot(*p[-1],'o',color='#fff' if g else '#777',ms=6 if g else 3)
    for r in J:
        x,z=f(r,'x'),f(r,'z'); n=math.hypot(f(r,'fx'),f(r,'fz')) or 1; ux,uz=f(r,'fx')/n,f(r,'fz')/n; s=h*.045
        if r['alive']=='1' :
            ax.fill([x+ux*s*1.4,x-ux*s-uz*s*.8,x-ux*s*.5,x-ux*s+uz*s*.8],[z+uz*s*1.4,z-uz*s+ux*s*.8,z-uz*s*.5,z-uz*s-ux*s*.8],color=COL[r['team']],zorder=5)
            if r['gun']=='1': ax.plot([x+ux*s*1.5,x+ux*600],[z+uz*s*1.5,z+uz*600],color='#fab219',lw=2,ls=(0,(2,2)))
        else: ax.plot(x,z,'X',color=COL[r['team']],ms=20,mec='#fff',zorder=6)
        ax.annotate(NAME[r['jet']] if r['alive']=='1' else 'down',(x,z),(0,-34),textcoords='offset points',ha='center',fontsize=13,color='#fff',zorder=7)
    bar=next(b for b in (2,1,.5,.25,.1) if b*1852<h*.8) if h>250 else .1
    ax.plot([cx-h*.92,cx-h*.92+bar*1852],[cz-h*a*.94]*2,color='#c3c2b7',lw=3); ax.text(cx-h*.92,cz-h*a*.91,f'{bar:g} NM',fontsize=13,color='#c3c2b7')
    for t_ in list(fig.texts): t_.remove()
    fig.text(.03,.945,title,fontsize=18,weight='bold')
    y=.115
    for r in J:
        fig.text(.03,y,'●',color=COL[r['team']]); fig.text(.08,y,NAME[r['jet']]+(f"   {f(r,'speed')*1.944:.0f} kt   {f(r,'y')*3.281/1000:.1f}k ft   health {f(r,'health'):.0f}" if r['alive']=='1' else '   down'),fontsize=14,color='#fff' if r['alive']=='1' else '#898781'); y-=.032 if len(J)>2 else .045
    fig.text(.97,.945,f'{t:.0f} s',ha='right',fontsize=14,color='#c3c2b7')
    fig.canvas.draw(); return np.asarray(fig.canvas.buffer_rgba())[:,:,:3].copy()
step=max(1,int(round(speed/2))); n=max(1,int(round(2/speed)))
for i,t in enumerate(T):
    final=t==T[-1]
    if i%step and not final: 
        for r in F[t]:
            if r['kind']=='jet' and r['alive']=='1': trail[r['id']].append((f(r,'x'),f(r,'z')))
        continue
    im=frame(F[t],t,final)
    for _ in range(40 if final else n): w.send(im.tobytes())
w.close(); plt.imsave(out[:-4]+'.png',im)
