"""Ways to fight, each against each: one bot, its numbers changed to fight differently.
  ways.py make GEN TUNED PREFIX   writes tuned/PREFIX-<way>.txt from TUNED and prints the entrants for `Arena matrix`
  ways.py table RR.csv XX.csv R.csv X.csv   the matrix runs' --csv files (one per --jets) as tables"""
import collections, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
NAMES = {'': 'Newest bot as it is', 'Gen1': "Gen 1 (today's bot)", 'rules-only': 'By the rules only', 'energy-first': 'Energy first', 'angles-first': 'Angles first',
         'vertical': 'Yo-yos (up and down)', 'one-circle': 'One circle', 'two-circle': 'Two circles', 'limiter-on': 'Limiter always on',
         'missiles-away': 'Missiles thrown away', 'high-start': 'High way in'}

def make(gen, tuned, prefix):
    S = dict(l.strip().split('=', 1) for l in open(tuned) if '=' in l and not l.startswith('#'))
    def way(f):
        o = dict(S)
        for p in ('RR', 'RX', 'XR', 'XX'):
            was = lambda k, v: float(S.get(p + '.' + k, S.get(k, v)))
            for k, v in f(was).items(): o[p + '.' + k] = v
        return o
    W = {
        'rules-only': way(lambda w: {'PlanEdge': 1}),
        'energy-first': way(lambda w: {'WEnergy': max(6, w('WEnergy', .2) * 3), 'OffEnergy': 1, 'DefEnergy': 1, 'SpeedWant': max(1.2, w('SpeedWant', .8)),
                                       'WSpeed': max(5, w('WSpeed', .5) * 2), 'OffSpeed': 1, 'DefSpeed': 1, 'DarkMost': 0, 'PlanBrake': 0}),
        'angles-first': way(lambda w: {'WAngle': w('WAngle', 1) * 2, 'WEnergy': 0, 'WSpeed': 0, 'OffAngle': max(1, w('OffAngle', 1)), 'PlanEdge': -1}),
        'vertical': way(lambda w: {'WVertical': 20}),
        'one-circle': way(lambda w: {'WCircle': -3}), 'two-circle': way(lambda w: {'WCircle': 3}),
        'limiter-on': way(lambda w: {'DarkMost': 0, 'Level.LimiterOff': 0}),
        'missiles-away': way(lambda w: {j + k: v for j in ('Rate.', 'Radius.') for k, v in (('LateAfter', 1), ('LateLock', 4))}),
        'high-start': {**S, 'OwnHighRate': 5000, 'OwnHighRadius': 5000},
    }
    out = [f'{gen}@{tuned}', 'Gen1']
    for n, o in W.items():
        path = f'{os.path.dirname(tuned)}/{prefix}-{n}.txt'
        open(path, 'w', newline='\n').write(''.join(f'{k}={v}\n' for k, v in sorted(o.items())))
        out.append(f'{gen}@{path}')
    print(' '.join(out))

def table(files):
    order, C = [], {k: collections.defaultdict(lambda: [0.] * 5) for k in ('RR', 'XX', 'RX', 'XR')}
    rows = [(j, l.strip().split(',')) for j, f in zip(('RR', 'XX', 'R', 'X'), files) if os.path.exists(f) for l in open(f)]
    for _, r in rows:
        if r[0] not in order: order.append(r[0])
    n = len(order)
    def name(o): return NAMES['Gen1'] if o == 'Gen1' else next((v for k, v in NAMES.items() if k and o.endswith('-' + k)), NAMES[''])
    for j, (a, b, _, _, m, v, near, off, de) in rows:
        i, k = order.index(a), order.index(b)
        key = j if len(j) == 2 else 'RX' if (j == 'R') == (i < k) else 'XR'  # in R the one listed first flies the rate jet
        for q, x in enumerate((int(m), int(m) * float(v), float(near), float(off), float(de))): C[key][i, k][q] += x
    for title, keys in (('All four jet pairings', ('RR', 'XX', 'RX', 'XR')), ('Rate jet v rate jet', ('RR',)), ('Radius jet v radius jet', ('XX',)),
                        ('Row in the rate jet v column in the radius jet', ('RX',)), ('Row in the radius jet v column in the rate jet', ('XR',))):
        s = lambda i, k: [sum(C[q][i, k][x] for q in keys) for x in range(5)]
        print(f"{title}, {s(0, 1)[0]:.0f} fights a pairing (row's share, %; then % of its time within 3 km offensive and defensive)")
        print(' ' * 24 + ''.join(f'{k + 1:5}' for k in range(n)) + '   mean  off  def')
        for i in range(n):
            r = [s(i, k) for k in range(n) if k != i]
            near = sum(x[2] for x in r) or 1
            print(f'{i + 1:2} {name(order[i]):21}' + ''.join('    -' if k == i else f'{s(i, k)[1] / s(i, k)[0]:5.0f}' for k in range(n))
                  + f"  {sum(x[1] / x[0] for x in r) / len(r):5.1f} {100 * sum(x[3] for x in r) / near:4.0f} {100 * sum(x[4] for x in r) / near:4.0f}")
        print()

{'make': lambda a: make(*a), 'table': table}[sys.argv[1]](sys.argv[2:])
