#!/usr/bin/env python3
"""mixshare.py ARENA_DLL JETS SEEDS FROM SET.txt [SET.txt ...]: wins of 100 against every generation, one pairing, the same fresh seeds for each set.
JETS as in vs: RR, XX, R or X. Fights a foe: 2 x SEEDS."""
import subprocess, sys, re, os
dll, jets, seeds, at, sets = sys.argv[1], sys.argv[2], sys.argv[3], int(sys.argv[4]), sys.argv[5:]
here = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'tuned')
GENS = 'P3 S3 S4 S5 S6 S7 S8 S9 S10 G11 G12 G13n G14 G15 G16 G17 G18'.split()
env = {k: v for k, v in os.environ.items() if not k.startswith('ARENA_')}
tot = {s: [] for s in sets}
for i, g in enumerate(['Gen1', *GENS]):
    for s in sets:
        o = subprocess.run(['dotnet', dll, 'vs', 'P12@' + s, g if g == 'Gen1' else f'P12@{here}/{g}.txt', '--jets', jets, '--seeds', seeds, '--from', str(at + 1000 * i)], capture_output=True, text=True, env=env).stdout
        tot[s].append(float(re.search(r'1v1:\s+([\d.]+)', o)[1]))
print('foe  ', ' '.join(f'{g:>5}' for g in ['Gen1', *GENS]))
for s in sets:
    n = 2 * int(seeds) * len(tot[s]); m = sum(tot[s]) / len(tot[s])
    print(os.path.basename(s)[:-4], ' '.join(f'{x:5.0f}' for x in tot[s]), f'  mean {m:.1f} of {n}, last six {sum(tot[s][-6:]) / 6:.1f}')
