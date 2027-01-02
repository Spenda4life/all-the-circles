"""tog.py BASE NAME JETS FOE  < lines 'number lo hi' -> start file at the middles and a grad spec with step .5: every number at lo or hi"""
import sys
base,name,jets,*foes=sys.argv[1:]
ax=[l.split() for l in sys.stdin if l.strip()]
open(f'/tmp/w/{name}.txt','w').write(open(base).read()+''.join(f"{a}={(float(l)+float(h))/2:g}\n" for a,l,h in ax))
open(f'/tmp/w/{name}.spec','w').write(f"gen P12\nstart /tmp/w/{name}.txt\nagainst {' '.join('P12@'+f for f in foes)}\njets {jets}\nsize 1\nstep 0.5\n"+''.join(f"x {a} {l} {h}\n" for a,l,h in ax))
