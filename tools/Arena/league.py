#!/usr/bin/env python3
"""Evolves one candidate's numbers pairing by pairing against a pool, for as long as asked.

league.py ARENA_DLL GEN CURRENT.txt MINUTES_A_PHASE TOTAL_MINUTES "FOE FOE ..." AXES [PAIRINGS]
"SELF" in the pool is the candidate as it stands. After each phase the new numbers must beat the old ones on seeds neither has
seen, by what they score against the pool, or they are dropped. CURRENT.txt always holds the best so far; CURRENT.log says what happened.
AXES are files of "name lo hi [log]" lines, comma between; each phase draws one. A name is used under its pairing's prefix, and @ in
it is the jet flown (Rate or Radius). The pairing ALL is all four at once, for numbers that go with no pairing.
"""
import subprocess, sys, re, time, shutil, random, os
dll, gen, cur, phase, total, pool, axes = sys.argv[1:8]
pairs = (sys.argv[8] if len(sys.argv) > 8 else 'RX XR RR XX').split()
jets = {'RR': 'RR', 'XX': 'XX', 'RX': 'R', 'XR': 'X', 'ALL': None}
base = cur[:-4]
log = open(base + '.log', 'a', buffering=1)
end = time.time() + 60 * float(total)
seed = int(time.time()) % 80000 * 100 + 20_000_000
rnd = 0
PLAIN = {k: v for k, v in os.environ.items() if not k.startswith('ARENA_')}  # kept or dropped goes by plain wins
def share(me, foe, pair, seeds, at):
    out = subprocess.run(['dotnet', dll, 'vs', me, foe, *(['--jets', jets[pair]] if jets[pair] else []), '--seeds', str(seeds), '--from', str(at)], capture_output=True, text=True, env=PLAIN).stdout
    return float(re.search(r'1v1:\s+([\d.]+)', out).group(1))
while time.time() < end:
    for pair in pairs:
        if time.time() > end: break
        rnd += 1; seed += 10000
        old = base + '.old.txt'; shutil.copy(cur, old)
        new = base + '.new.txt'
        foes = [f if f != 'SELF' else f'{gen}@{old}' for f in pool.split()]
        lines = [f'gen {gen}', f'start {old}', 'against ' + ' '.join(foes), f'jets {jets[pair]}' if jets[pair] else '', 'people 16', f'seeds {max(4, 28 // len(foes) // (6 if pair == 'ALL' else 2))}', f'seed0 {seed}',
                 f'minutes {phase}', f'step {os.environ.get("LEAGUE_STEP") or random.choice([0.08, 0.11, 0.14])}', f'out {new}']
        ax = random.choice(axes.split(','))
        lines += ['x ' + ('' if pair == 'ALL' else pair + '.') + l.strip().replace('@', 'Rate' if pair[0] == 'R' else 'Radius') for l in open(ax) if l.strip() and l[0] != '#']
        spec = base + '.spec'; open(spec, 'w').write('\n'.join(lines))
        t = subprocess.run(['dotnet', dll, 'tune', spec], capture_output=True, text=True)
        if t.returncode: log.write(t.stderr); sys.exit(1)
        n = 300 // len(foes) // (2 if pair == 'ALL' else 1)
        a = [share(f'{gen}@{new}', f, pair, n, seed + 5000 + 1000 * i) for i, f in enumerate(foes)]
        b = [share(f'{gen}@{old}', f, pair, n, seed + 5000 + 1000 * i) for i, f in enumerate(foes)]
        better = sum(a) / len(a) > sum(b) / len(b)
        if better: shutil.copy(new, cur)
        log.write(f'{time.strftime("%H:%M")} {pair} {"kept" if better else "dropped"}: {[round(x) for x in b]} -> {[round(x) for x in a]} against {pool} ({os.path.basename(ax)})\n')
