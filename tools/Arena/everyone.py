#!/usr/bin/env python3
"""Every earlier generation against one or more sets of numbers, on the same fresh seeds: what must hold before a promotion.

everyone.py ARENA_DLL SEEDS FROM NEW.txt [OLD.txt ...]   wins of 100 for each, in all and by pairing (RR XX RX XR), 6 x SEEDS fights a foe
"""
import subprocess, sys, re, os
dll, seeds, at, sets = sys.argv[1], sys.argv[2], int(sys.argv[3]), sys.argv[4:]
here = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'tuned')
GENS = 'P3 S3 S4 S5 S6 S7 S8 S9 S10 G11 G12 G13n G14 G15 G16 G17 G18 G19 G20 G21 R22'.split()
print('foe'.ljust(6), *(os.path.basename(s)[:-4].ljust(28) for s in sets), flush=True)
for i, g in enumerate(['Gen1', *GENS]):
    row = []
    for s in sets:
        o = subprocess.run(['dotnet', dll, 'vs', 'P12@' + s, g if g == 'Gen1' else f'P12@{here}/{g}.txt', '--seeds', seeds, '--from', str(at + 1000 * i)], capture_output=True, text=True).stdout
        a = re.search(r'1v1:\s+([\d.]+)', o)[1]; p = re.findall(r'^   (?:rate|radius) v (?:rate|radius)\s+([\d.]+)', o, re.M)
        row.append(f'{float(a):5.1f} ({" ".join(f"{float(x):3.0f}" for x in p)})'.ljust(28))
    print(g.ljust(6), *row, flush=True)
