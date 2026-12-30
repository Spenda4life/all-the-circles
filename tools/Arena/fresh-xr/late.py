import sys; sys.argv=['x']
src=open('/home/user/w/starts5.py').read().split("put('g15',{})")[0]; exec(src)
def L(name,base,over,at,extra={}):
  d={**base,**extra}; d['LateAt']=at
  put(name,d)
  open(W+name+'.txt','a').write(''.join(f'LXR.{k}={v!r}\n' for k,v in over.items()))
b=mine('G.txt'); g11=pre(rd('G11.txt'),'XR'); g12=pre(rd('G12.txt'),'XR')
nog=lambda d:{k:v for k,v in d.items() if not k.startswith('Radius.') and k in ax}
L('L11',b,nog(g11),150); L('L12',b,nog(g12),150); L('LG15',b,nog(gx),150)
L('Lk',b,{'Radius.LooseAfter':620,'Radius.Reserve':3},1,{'Radius.LooseAfter':620.,'Radius.Reserve':3.})
