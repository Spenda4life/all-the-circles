#!/usr/bin/env python3
"""setnum.py IN OUT "first comment line" k=v,k=v: a set with some numbers changed or added."""
import sys
i, o, note, kv = sys.argv[1:5]
new = dict(x.split('=') for x in kv.split(','))
L = [l for l in open(i).read().split('\n') if l.split('=')[0] not in new]
open(o, 'w').write('# ' + note + '\n' + '\n'.join(L).rstrip() + '\n' + ''.join(f'{k}={v}\n' for k, v in new.items()))
