#!/usr/bin/env python3
"""teamcopy.py SET JET TEAMFROM OUT: the 1v1 numbers of SET (JET R: RX, X: XR) copied into its team set, with what only TEAMFROM's team set has (TeamAssign, Ahead., Tail.) kept."""
import sys
def rd(f): return dict((l.split('#')[0].strip().split('=', 1)) for l in open(f) if '=' in l.split('#')[0])
d, t = rd(sys.argv[1]), rd(sys.argv[3]); own = 'RX.' if sys.argv[2] == 'R' else 'XR.'
o = {k: v for k, v in d.items() if not k.startswith('T' + own)}
o.update({k: v for k, v in t.items() if k.startswith('T' + own) and (k[1:] not in d or k.endswith(('.LockNow', '.TeamAssign')))})
o.update({'T' + k: v for k, v in d.items() if k.startswith(own) and 'T' + k not in o})
open(sys.argv[4], 'w').write('\n'.join(f'{k}={v}' for k, v in sorted(o.items())) + '\n')
