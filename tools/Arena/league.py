#!/usr/bin/env python3
"""Evolves one candidate's numbers pairing by pairing against a pool, for as long as asked.

league.py ARENA_DLL GEN CURRENT.txt MINUTES_A_PHASE TOTAL_MINUTES "FOE FOE ..." AXES [PAIRINGS]
"MIX" in the pool is every generation so far (GENS below), the newest four times, the two before it twice, all others once (Michael,
2026-12-30: train against a mix of all previous generations). "SELF" is the candidate as it stands. After each phase the new numbers must beat the old ones on seeds neither has
seen, by what they score against the pool, or they are dropped. CURRENT.txt always holds the best so far; CURRENT.log says what happened.
AXES are files of "name lo hi [log]" lines, comma between; each phase draws one. A name is used under its pairing's prefix, and @ in
it is the jet flown (Rate or Radius). The pairing ALL is all four at once, for numbers that go with no pairing.
LEAGUE_SIZE=4 evolves in matches of teams, all jets: the pairings are then TRR TRX TXR TXX (gens/P12/Cfg.cs) or ALL, and AXES may be
given per pairing, "TRX=a.axes,ALL=team.axes".
"""
import subprocess, sys, re, time, shutil, random, os
dll, gen, cur, phase, total, pool, axes = sys.argv[1:8]
pairs = (sys.argv[8] if len(sys.argv) > 8 else 'RX XR RR XX').split()
jets = {'RR': 'RR', 'XX': 'XX', 'RX': 'R', 'XR': 'X', 'ALL': None}
base = cur[:-4]
size = int(os.environ.get('LEAGUE_SIZE', '1'))
if size > 1: jets = dict.fromkeys(['TRR', 'TRX', 'TXR', 'TXX', 'ALL'])
here = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'tuned')
GENS = 'P3 S3 S4 S5 S6 S7 S8 S9 S10 G11 G12 G13n G14 G15 G16 G17 G18 G19'.split()  # oldest first; add each new one
def mix():
    all_ = [f'P12@{here}/{g}.txt' for g in GENS]
    return ['Gen1', *all_[:-3], *all_[-3:-1] * 2, *all_[-1:] * 4]
pool = ' '.join(x for f in pool.split() for x in (mix() if f == 'MIX' else [f]))
log = open(base + '.log', 'a', buffering=1)
end = time.time() + 60 * float(total)
seed = int(time.time()) % 80000 * 100 + 20_000_000
rnd = 0
plain = {k: v for k, v in os.environ.items() if not k.startswith('ARENA_')} # decided on wins alone
def seeds(pair, foes): return (3 if foes < 8 else 1) if size > 1 else max(4 if foes < 8 else 1, 28 // foes // (6 if pair == 'ALL' else 2))
def share(me, foe, pair, seeds, at):
    out = subprocess.run(['dotnet', dll, 'vs', me, foe, *(['--jets', jets[pair]] if jets[pair] else []), '--seeds', str(seeds), '--from', str(at), '--size', str(size)], capture_output=True, text=True, env=plain).stdout
    return float(re.search(r'\dv\d:\s+([\d.]+)', out).group(1))
while time.time() < end:
    for pair in pairs:
        if time.time() > end: break
        rnd += 1; seed += 10000
        old = base + '.old.txt'; shutil.copy(cur, old)
        new = base + '.new.txt'
        foes = [f if f != 'SELF' else f'{gen}@{old}' for f in pool.split()]
        lines = [f'gen {gen}', f'start {old}', 'against ' + ' '.join(foes), f'jets {jets[pair]}' if jets[pair] else '', 'people 16', f'size {size}', f'seeds {seeds(pair, len(foes))}', f'seed0 {seed}',
                 f'minutes {phase}', f'step {os.environ.get("LEAGUE_STEP") or random.choice([0.08, 0.11, 0.14])}', f'out {new}']
        ax = random.choice([x.split('=')[-1] for x in axes.split(',') if '=' not in x or x.split('=')[0] == pair])
        lines += ['x ' + ('' if pair == 'ALL' else pair + '.') + l.strip().replace('@', 'Rate' if pair[-2] == 'R' else 'Radius') for l in open(ax) if l.strip() and l[0] != '#']
        spec = base + '.spec'; open(spec, 'w').write('\n'.join(lines))
        t = subprocess.run(['dotnet', dll, 'tune', spec], capture_output=True, text=True)
        if t.returncode: log.write(t.stderr); sys.exit(1)
        n = max(12, 300 // len(foes)) // (2 if pair == 'ALL' and size == 1 else 1)
        a = [share(f'{gen}@{new}', f, pair, n, seed + 5000 + 1000 * i) for i, f in enumerate(foes)]
        b = [share(f'{gen}@{old}', f, pair, n, seed + 5000 + 1000 * i) for i, f in enumerate(foes)]
        better = sum(a) / len(a) > sum(b) / len(b)
        if better: shutil.copy(new, cur)
        log.write(f'{time.strftime("%H:%M")} {pair} {"kept" if better else "dropped"}: {[round(x) for x in b]} -> {[round(x) for x in a]} against {len(foes)} foes ({os.path.basename(ax)})\n')
