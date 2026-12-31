#!/usr/bin/env python3
"""One change of the game scored over many pilots: every rate jet pilot against every radius jet pilot (bots/rA-xB.txt).
pilots.py LAB_DLL LINES.txt OUT.tsv FIGHTS_A_PAIR [SEED] ["G17 G19 ..."]   LINES: name|trial a line. One core a process."""
import sys, os, subprocess, concurrent.futures as cf, math
dll, lines, out, n = sys.argv[1:5]; n = int(n); seed = int(sys.argv[5]) if len(sys.argv) > 5 else 500001
P = (sys.argv[6] if len(sys.argv) > 6 else 'G15 G17 G18 G19 G20 Y22').split()
here = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'bots')
pairs = [(a, b) for a in P for b in P]
def one(trial, k):
    a, b = pairs[k]; env = dict(os.environ, TRIAL=trial, TRIAL_BOTS=a if a == b else f'r{a}-x{b}', TRIAL_DIR=here, DOTNET_PROCESSOR_COUNT='1', DOTNET_gcServer='0')
    r = subprocess.run(['dotnet', dll, 'lab', str(n), f'seed={seed + 1000 * k}', 'raw'], env=env, capture_output=True, text=True)
    x = [l for l in r.stdout.splitlines() if l.startswith('RAW')]
    if not x: raise RuntimeError(r.stderr[-800:])
    return [int(v) for v in x[0].split()[1:]]
new = not os.path.exists(out)
def put(s):  # opened anew each time: the project folder saves a file only when it is closed
    with open(out, 'a') as f: f.write(s)
with cf.ThreadPoolExecutor(os.cpu_count()) as ex:
    if new: put('name\ttrial\tfights\tseed\twins\ttwo\tone\tmiss\ttwo3\tone3\tmiss3\tlength\tguns\n')
    for l in open(lines):
        if '|' not in l: continue
        name, trial = l.strip().split('|', 1)
        S = [sum(v) for v in zip(*ex.map(lambda k: one(trial, k), range(len(pairs))))]
        p = lambda i: 100 * S[i] / max(S[i + 1], 1); w, t, o, t3, o3 = (p(i) for i in (0, 2, 4, 6, 8)); N = n * len(pairs)
        miss = lambda a, b: math.sqrt(((w - 50) ** 2 + (a - 70) ** 2 + (b - 30) ** 2) / 3)
        put(f'{name}\t{trial}\t{N}\t{seed}\t{w:.1f}\t{t:.1f}\t{o:.1f}\t{miss(t, o):.1f}\t{t3:.1f}\t{o3:.1f}\t{miss(t3, o3):.1f}\t{S[10] / N:.0f}\t{100 * S[11] / max(S[12], 1):.0f}\n')
        print(f'{name}: {w:.0f} / {t:.0f} / {o:.0f}  miss {miss(t, o):.1f} | held {t3:.0f} / {o3:.0f} miss {miss(t3, o3):.1f}', flush=True)
