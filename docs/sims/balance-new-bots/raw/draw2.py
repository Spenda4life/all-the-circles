import csv,matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt, math
B='#247fe0';O='#f5722f'
A=[list(map(float,r[1:])) for r in csv.reader(open('ex.csv')) if r[0]=='at']; ps=52.2
fig,ax=plt.subplots(1,2,figsize=(13,7))
for a,(t0,t1,title,sub) in zip(ax,((0.25,8,'1. Two-circle turn: the rate jet gains position','Both turn the same way round. After 8 s the rate jet is most of\nthe way back round, while the radius jet still points away.'),(17,23.5,'2. One-circle turn: the radius jet takes it back','They turn opposite ways after the next pass. The radius jet\nturns tighter and gets its nose on first: an overturn.'))):
    R=[r for r in A if ps+t0<=r[0]<=ps+t1]
    for j,c in ((0,B),(1,O)):
        x=[r[2+6*j] for r in R];z=[r[4+6*j] for r in R]; a.plot(x,z,color=c,lw=3,solid_capstyle='round')
        a.plot(x[0],z[0],'s',color=c,ms=9)
        for i in range(5,len(R)-2,6): a.annotate('',(x[i+1],z[i+1]),(x[i],z[i]),arrowprops=dict(arrowstyle='-|>',color=c,lw=0,mutation_scale=19,fc=c))
        dx,dz=x[-1]-x[-2],z[-1]-z[-2]; n=math.hypot(dx,dz); L=260
        a.annotate('',(x[-1]+dx/n*L,z[-1]+dz/n*L),(x[-1],z[-1]),arrowprops=dict(arrowstyle='-|>',color=c,lw=2.5,ls=(0,(2,1.5)),mutation_scale=22))
    a.plot([R[-1][2],R[-1][8]],[R[-1][4],R[-1][10]],color='#999',lw=1.2,ls=':',zorder=0)
    a.set_title(title,loc='left',fontsize=14.5,fontweight='bold',pad=48); a.text(0,1.02,sub,transform=a.transAxes,fontsize=11.5,color='#444',va='bottom')
    a.set_aspect('equal','datalim'); a.set_xticks([]);a.set_yticks([]);[s.set_visible(False) for s in a.spines.values()];a.margins(.08)
h=[plt.Line2D([],[],color=B,lw=3,label='Rate jet'),plt.Line2D([],[],color=O,lw=3,label='Radius jet'),plt.Line2D([],[],marker='s',ls='',color='#666',label='just after the pass'),plt.Line2D([],[],color='#444',lw=2,ls='--',label='where the nose points at the end'),plt.Line2D([],[],color='#999',ls=':',label='line between the jets')]
fig.legend(handles=h,loc='lower center',ncol=5,frameon=False,fontsize=11)
fig.subplots_adjust(left=.03,right=.98,top=.84,bottom=.09,wspace=.08); fig.savefig('gain.png',dpi=150)
