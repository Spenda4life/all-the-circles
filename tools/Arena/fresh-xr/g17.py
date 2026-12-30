exec(open('/home/user/w/starts5.py').read().split("put('g15',{})")[0].replace('G15.txt','G17.txt'))
f=lambda p,q,t:{**gx,**mix({**gx,**p},{**gx,**q},t)}
m,n,j=mine('M.txt'),mine('N.txt'),mine('J1.txt')
put('g17',{}); put('m17',m); put('n17',n); put('j17',j); put('mn17',f(m,n,.5)); put('mg17',f(m,gx,.33))
