#!/usr/bin/env python3
"""ladder.sh's result as one table a generation a line: ladder_table.py OUT.txt"""
import re, sys
rows, order, cur = {}, [], None
for l in open(sys.argv[1]):
    m = re.match(r'(\S+) v (\S+), (\d)v\d: +([\d.]+) ±([\d.]+) % of (\d+)', l)
    if m:
        cur = (m[1], 'first' if m[2] == 'Gen1' else 'prev', m[3]); rows[cur] = {'all': f'{m[4]} ±{m[5]}', 'v': m[2], 'n': m[6]}
        if m[1] not in order: order.append(m[1])
        continue
    m = re.match(r' +(rate|radius) v (rate|radius) +([\d.]+)', l)
    if m and cur: rows[cur][{'rate': 'R', 'radius': 'X'}[m[1]] + {'rate': 'R', 'radius': 'X'}[m[2]]] = m[3]; continue
    m = re.search(r'ground (\d+):(\d+) +SAM (\d+):(\d+) +mid-air (\d+):(\d+)', l)
    if m and cur: rows[cur]['lost'] = f'{m[1]}:{m[2]} / {m[3]}:{m[4]} / {m[5]}'; continue
    m = re.match(r'(\S+)(?: \S+)?: the rate jet wins +([\d.]+) ±([\d.]+)', l)
    if m: rows[m[1], 'balance'] = f'{m[2]} ±{m[3]}'; (m[1] in order) or order.append(m[1])
for key, title in (('prev', 'Against the one before'), ('first', 'Against Gen1')):
    print(f'\n{title}\n| Bot | v | 1v1 | RR | XX | RX | XR | lost to ground / SAM / collisions | 2v2 |\n|---|---|---|---|---|---|---|---|---|')
    for b in reversed(order):
        a, t = rows.get((b, key, '1')), rows.get((b, key, '2'))
        if a: print(f"| {b} | {a['v']} | {a['all']} | " + ' | '.join(a.get(c, '') for c in ('RR', 'XX', 'RX', 'XR')) + f" | {a.get('lost', '')} of {a['n']} | {t['all'] if t else ''} |")
print("\nThe rate jet's share v the radius jet, the same bot in both: " + ', '.join(f"{b} {rows[b, 'balance']}" for b in reversed(order) if (b, 'balance') in rows))
