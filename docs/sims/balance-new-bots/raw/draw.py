import csv,sys,matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
B='#247fe0';O='#f5722f'
plt.rcParams['font.family']='DejaVu Sans'
def load(p):
    A=[];H=[];E=None
    for r in csv.reader(open(p)):
        if r[0]=='at':A.append(list(map(float,r[1:])))
        elif r[0]=='hit':H.append((float(r[1]),int(r[2])))
        else:E=r
    return A,H,E
seed=sys.argv[1]
fig,ax=plt.subplots(1,2,figsize=(13,6.6)); 
for a,(k,t) in zip(ax,(('one','Restricted: held to one circle'),('free','Unrestricted: the bots choose (also one circle)'))):
    A,H,E=load(f'tr/{k}-{seed}.csv'); ps=float(E[4]); A=[r for r in A if ps-3<=r[0]]
    for j,c in ((0,B),(1,O)):
        x=[r[2+6*j] for r in A]; z=[r[4+6*j] for r in A]
        a.plot(x,z,color=c,lw=2.4,solid_capstyle='round')
        for i in range(4,len(A)-1,8):
            a.annotate('',(x[i+1],z[i+1]),(x[i],z[i]),arrowprops=dict(arrowstyle='-|>',color=c,lw=0,mutation_scale=17,fc=c))
        for s in (5,10,15):
            i=min(range(len(A)),key=lambda i:abs(A[i][0]-ps-s))
            if abs(A[i][0]-ps-s)<.3: a.plot(x[i],z[i],'o',color='white',mec=c,ms=17,mew=1.6,zorder=5); a.text(x[i],z[i],str(s),ha='center',va='center',fontsize=9,zorder=6)
        a.plot(x[0],z[0],'s',color=c,ms=8)
    for h,w in H:
        if h<ps: continue
        i=min(range(len(A)),key=lambda i:abs(A[i][0]-h)); a.plot(A[i][2+6*(1-w)],A[i][4+6*(1-w)],'x',color='black',ms=8,mew=1.8,zorder=7)
    w='Rate jet' if E[2]=='0' else 'Radius jet'
    n=[sum(1 for h,q in H if h>=ps and q==j) for j in (0,1)]
    a.set_title(f'{t}\n{w} wins, {float(E[1])-ps:.0f} s after the pass',fontsize=13,loc='left')
    a.text(0,-0.03,f'Gun hits after the pass: rate jet {n[0]}, radius jet {n[1]}',transform=a.transAxes,fontsize=10.5,color='#444',va='top')
    a.set_aspect('equal'); a.set_xticks([]); a.set_yticks([]); [s.set_visible(False) for s in a.spines.values()]; a.margins(.08)
X=[a.get_xlim() for a in ax];Y=[a.get_ylim() for a in ax]; W=max(b-a for a,b in X);Hh=max(b-a for a,b in Y)
for a,x,y in zip(ax,X,Y):
    cx=sum(x)/2;cy=sum(y)/2;a.set_xlim(cx-W/2,cx+W/2);a.set_ylim(cy-Hh/2,cy+Hh/2)
    a.plot([cx-W/2+.02*W,cx-W/2+.02*W+500],[cy-Hh/2+.03*Hh]*2,color='#444',lw=2);a.text(cx-W/2+.02*W,cy-Hh/2+.045*Hh,'500 m',fontsize=9,color='#444')
h=[plt.Line2D([],[],color=B,lw=3,label='Rate jet'),plt.Line2D([],[],color=O,lw=3,label='Radius jet'),plt.Line2D([],[],marker='s',ls='',color='#666',label='3 s before the pass'),plt.Line2D([],[],marker='o',ls='',mfc='white',mec='#666',ms=11,label='seconds after the pass'),plt.Line2D([],[],marker='x',ls='',color='black',label='hit by the gun here')]
fig.legend(handles=h,loc='upper center',ncol=5,frameon=False,fontsize=11,bbox_to_anchor=(.5,.93))
fig.suptitle('The same fight from above, restricted and unrestricted (generation 15)',fontsize=16,fontweight='bold',x=.5,y=.985)
fig.subplots_adjust(left=.02,right=.98,top=.80,bottom=.05,wspace=.05); fig.savefig(f'draw-{seed}.png',dpi=150)
