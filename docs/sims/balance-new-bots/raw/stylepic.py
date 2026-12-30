from sty import load
import statistics as S, matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
B='#247fe0';O='#f5722f'; rt=lambda r:[t for t,tm in r['j'] if tm==r['win']][0]
D={n:load(f'/home/user/r/s-{n}-1v1.txt') for n in ('17','18','med')}
for n,R in D.items():
    for t in (10,30):
        for j in (0,1):
            v=[(e[0][0]-e[t][0])/e[0][0] for r in R for (ty,_),e in zip(r['j'],r['e']) if ty==j and len(e)>t]; print(n,t,j,round(100*S.median(v)))
fig,ax=plt.subplots(1,2,figsize=(13,6.4))
a=ax[0]; R=[r for r in D['17'] if all(len(e)>30 for e in r['e'])]; print(len(R))
for j,c,l in ((0,B,'Rate jet'),(1,O,'Radius jet')):
    y=[S.median(e[t][0] for r in R for (ty,_),e in zip(r['j'],r['e']) if ty==j)/1000 for t in range(31)]
    print(l,[round(q,1) for q in y[::5]]); a.plot(range(31),y,color=c,lw=3.5); a.text(30.5,y[-1],l,color=c,fontsize=13,fontweight='bold',va='center')
    a.text(0.4,y[0]+(.35),f'{y[0]:.1f} km',color=c,fontsize=12)
a.set_ylim(0,10);a.set_xlim(0,37);a.set_xticks([0,10,20,30]);a.set_yticks([0,5,10]);a.set_xlabel('Seconds after the first pass',fontsize=12)
a.set_title('Both jets spend fast, the rate jet most of all',loc='left',fontsize=14.5,fontweight='bold',pad=32)
a.text(0,1.025,'Energy in hand (height plus speed, in km), Hard bots, generation 17',transform=a.transAxes,fontsize=11.5,color='#444')
a=ax[1]; bins=((15,30),(30,60),(60,1e9))
for n,c,l,off in (('17','#222','Hard now (generation 17)',4),('med','#8a8a8a','Medium',-7)):
    P=[r for r in D[n] if r['win']>=0 and r['ps']>=0]; y=[]
    for lo,hi in bins:
        X=[r for r in P if lo<=r['T']-r['ps']<hi]; y.append(100*sum(rt(r)==0 for r in X)/len(X)); print(n,lo,len(X),round(y[-1]))
    a.plot(range(3),y,'o-',color=c,lw=3,ms=9)
    for i,q in enumerate(y): a.text(i,q+(4 if (n=='17') else -8),f'{q:.0f}%',ha='center',fontsize=12.5,color=c)
    a.text(0.08 if n=='17' else .1,y[0]+(11 if n=='17' else -15),l,color=c,fontsize=13,fontweight='bold')
a.axhline(50,color='#ccc',lw=1,zorder=0);a.set_ylim(0,105);a.set_yticks([0,50,100]);a.set_yticklabels(['0%','50%','100%']);a.set_xlim(-.3,2.4)
a.set_xticks(range(3));a.set_xticklabels(['15 to 30 s','30 to 60 s','over 60 s'],fontsize=12);a.set_xlabel('How long after the pass the fight ended',fontsize=12)
a.set_title('Only Medium has the styles you described',loc='left',fontsize=14.5,fontweight='bold',pad=32)
a.text(0,1.025,'Share of fights the rate jet wins. Long-game rate jet: the line should climb.',transform=a.transAxes,fontsize=11.5,color='#444')
for a in ax:
    for s in ('top','right'): a.spines[s].set_visible(False)
fig.subplots_adjust(left=.05,right=.98,top=.85,bottom=.11,wspace=.13); fig.savefig('style.png',dpi=150)
