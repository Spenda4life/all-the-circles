exec(open('/home/user/w/starts5.py').read().split("put('g15',{})")[0].replace('G15.txt','G17.txt'))
f=lambda p,q,t:{**gx,**mix({**gx,**p},{**gx,**q},t)}
m,n,j=mine('M.txt'),mine('N.txt'),mine('J1.txt')
put('Q0',f(n,mine('K4.txt'),.5));put('Q1',f(n,gx,.5))
