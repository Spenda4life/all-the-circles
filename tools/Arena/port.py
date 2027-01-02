#!/usr/bin/env python3
"""Put a generation into the game: tools/Arena/port.py P12 RATESET RADIUSSET /path/to/checkout

The reverse of freeze.py. Writes the generation's code over sim/BotBrain.cs, BotAirfield.cs, Matchup.cs and the Autopilot in
Pilots.cs, its other files into sim/bots/, and its numbers into sim/bots/HardNumbers.cs. The bot reads all its numbers from
BotNumbers.Now: Easy and Medium get SimConfig's (as before, the look ahead off), Hard the tuned ones on top.
"""
import re, sys, pathlib
root = pathlib.Path(__file__).resolve().parents[2]
gen, tuned, to = sys.argv[1], [pathlib.Path(f) for f in sys.argv[2:4]], pathlib.Path(sys.argv[4])
src = root / 'tools/Arena/gens' / gen
gen1 = (root / 'tools/Arena/gens/Gen1/Cfg.cs').read_text()
bots = to / 'sim/bots'; bots.mkdir(exist_ok=True)
def convert(t):
    t = t.replace(f'namespace AllTheCircles.Gens.{gen}', 'namespace AllTheCircles.Sim')
    t = re.sub(r'^using AllTheCircles\.Sim;\n', '', t, flags=re.M)
    t = t.replace(', AllTheCircles.Arena.IBot', '').replace('AllTheCircles.Sim.Net.', 'Net.').replace('AllTheCircles.Sim.Flight.', 'Flight.').replace('AllTheCircles.Sim.Autopilot.', '')
    t = re.sub(r'\bCfg\b', 'BotNumbers', t)
    return t
def write(p, t): p.write_text(t.replace('\r\n', '\n'))
for f in ('BotAirfield.cs', 'Matchup.cs'): write(to / 'sim' / f, convert((src / f).read_text()))
for f in sorted(p.name for p in src.glob('*.cs') if p.name not in ('Cfg.cs', 'BotBrain.cs', 'Autopilot.cs', 'Team.cs', 'BotAirfield.cs', 'Matchup.cs', 'Arrive.cs', 'Point.cs')): write(bots / f, convert((src / f).read_text()).replace(', _dodgeSide = 1f', ''))
# No unsafe code in the game: the tables read one lane at a time instead of gathered, the same numbers.
e = (bots / 'Eight.cs').read_text()
e = e.replace('static unsafe class', 'static class').replace('unsafe struct', 'struct').replace('float* t', 'float[] t').replace('b = Get(t + 1, i)', 'b = Get(t, i + Vector256<int>.One)')
e = re.sub(r'            if \(Avx2.IsSupported\) return Avx2.Gather[^\n]*\n', '', e)
e = re.sub(r'unsafe ', '', e).replace('private float* ', 'private float[] ')
e = re.sub(r'^.*(Pinned\(float|float\* At\().*\n', '', e, flags=re.M)
e = re.sub(r'^.*(private void Pin\(|private float\[\] _clP|private float\[\] _cdT).*\n', '', e, flags=re.M)
e = re.sub(r'E\.Table\(At\((\w+)\)', r'E.Table(\1', e).replace('_cdP', '_cd').replace('_alphaP', '_alphaFor')
write(bots / 'Eight.cs', e)
write(bots / 'Foresight.cs', (bots / 'Foresight.cs').read_text().replace('            Pin();\n', ''))
def mine(t): # the other parts of BotBrain
    t = re.sub(r'(_against(?: \?\? BotNumbers\.Now)? \?\? )BotNumbers;', r'\1_numbers;', t)
    return t.replace('BotNumbers.ForTeam', '_numbers.ForTeam')
write(bots / 'Team.cs', mine(re.sub(r'(?<![.\w])Level\.', '_level.', convert((src / 'Team.cs').read_text()))))
for f in sorted(p.name for p in bots.glob('*.cs') if p.name not in ('Team.cs', 'BotNumbers.cs', 'HardNumbers.cs')): write(bots / f, mine((bots / f).read_text()))
b = convert((src / 'BotBrain.cs').read_text()).replace('public Role Role { get; set; }', 'public Role Role;')
def swap(t, old, new):
    assert t.count(old) == 1, (t.count(old), old)
    return t.replace(old, new)
# The level is set from outside and picks the numbers; a pairing's numbers may carry a level of their own.
b = re.sub(r'(?<![.\w])Level\.', '_level.', b)
b = swap(b, 'Level = BotNumbers.Now.Level;', '_level = BotNumbers.Now.Level;')
b = swap(b, '''        public BotBrain(int seed) : this(seed, new BotNumbers()) { }

        public BotBrain(int seed, BotNumbers cfg)
        {
            BotNumbers = BotNumbers.Now = cfg;
            Level = cfg.Level;
''', '''        public BotBrain(int seed)
        {
            _seed = seed;
            BotNumbers.Now = null; // the plain ones, until it thinks
''')
b = swap(b, '''        /// <summary>This bot's own numbers.</summary>
        public BotNumbers BotNumbers = new BotNumbers();
        private BotNumbers _against; // the numbers for the jet it last fought
''', '''        private BotNumbers _numbers, _against; // for its level, and of those the ones for the jet it last fought
        private readonly int _seed;
        private BotLevel _level = BotLevels.All[BotLevels.Default]; // Level, or the one those numbers carry
''')
b = swap(b, '            BotNumbers.Now = BotNumbers; ', '            if (_numbers?.Of != Level) { _numbers = BotNumbers.For(Level, me.Def.Type, _seed); _against = null; _other = _numbers.Other; } // a bot keeps its jet\n            BotNumbers.Now = _numbers;\n            _level = _numbers.Level;\n            ')
b = re.sub(r'\bBotNumbers\.(ForTeam|For)(?=\b(?!\())', lambda m: '_numbers.ForTeam' if m.group(1) == 'ForTeam' else '_numbers.ForDuel', b)
b = re.sub(r'(?<![.\w])Other != null && !_team', '_other != null && !_team', b)
b = b.replace('_against ?? BotNumbers)', '_against ?? _numbers)').replace('_against ?? BotNumbers;', '_against ?? _numbers;')
# Trained on a player's gates: Hard bots fly them, the plain numbers of Easy and Medium the fixed limit they were made for.
b, n = re.subn(r'        /// <summary>BOT_GATES=1: .*\n        public static readonly bool Gates = .*\n', '', b); assert n == 1
b = re.sub(r'(?<![.\w])Gates\b', 'BotNumbers.Now.Gates', b)
b = swap(b, '_patience * BotNumbers.Now.BotPatience', 'SimMath.Lerp(BotNumbers.Now.BotPatience * 0.7f, BotNumbers.Now.BotPatience * 1.3f, _patience)')
b = swap(b, '_patience = _rng.Range(0.7f, 1.3f);', '_patience = _rng.Value();')
b = b.replace('// share of BotNumbers.BotPatience', '// 0 to 1, from the least to the most BotPatience')
# The player's own autopilot asks for BotNumbers.Now too: a bot must not leave its numbers behind for it.
b = re.sub(r'\bBotNumbers(?=\.(?:EyesPip|EyesDodge|AimHelpOff|DarkPays|DarkStop|HandSpeed|HandHold|StoresSecret|ShotBlur|ShotHidden|ShotLate)\b)', '_numbers', b) # the bot's own
b = re.sub(r'(Eyes\.On\(|_dark, |_eyes\.Fought\(a, |input, dt, )BotNumbers\)', r'\1_numbers)', b)
b = re.sub(r'(_eyes\.Update\(w, me, _dark, )BotNumbers,', r'\1_numbers,', b)
b = b.replace('Superhuman ? 0f : _level.Reaction', 'Superhuman ? 0f : Level.Reaction')
# What only the arena asks for.
b = re.sub(r'^.*(Flown = mv|public Foresight\.Move Flown|public float FlownAt|The move flown and when|c\.PlanForce).*\n', '', b, flags=re.M)
last = '''                if (cold && !power && me.Body.Burner) input.Throttle = Math.Min(input.Throttle, 0f);
            }
'''
b = swap(b, last, last + "            BotNumbers.Now = null; // the player's own autopilot flies by the plain numbers, not the last bot's\n")
# Tried and left out: slowing before the pass (Arrive.cs), nose pointing (Point.cs).
b = swap(b, ' || !_diving && me.Incoming == null && Arriving(me, target)', '')
b = re.sub(r'^.*if \(_pointing && .*\n', '', b, flags=re.M)
b = re.sub(r'^            if \(BotNumbers\.Now\.PointFrom > 0f.*\n            \{\n(?:                .*\n)+            \}\n', '', b, flags=re.M)
write(to / 'sim/BotBrain.cs', b)
p = (to / 'sim/Pilots.cs').read_text()
end = p.index("    /// <summary>\n    /// The local player's pilot.")
a = convert((src / 'Autopilot.cs').read_text()).rstrip(); assert a.endswith('}')
write(to / 'sim/Pilots.cs', a[:-1].rstrip() + '\n\n' + p[end:])
f = (bots / 'Foresight.cs').read_text()
f = f.replace('BotBrain.Gates', 'BotNumbers.Now.Gates').replace(' || Banned((Move)i, (int)c.PlanNoYoYo)', ''); f = re.sub(r'^.*static bool Banned\(.*\n', '', f, flags=re.M)
write(bots / 'Foresight.cs', f)
r = (bots / 'ReadRun.cs').read_text()
r = swap(r, 'public BotNumbers Other;', 'private BotNumbers _other;').replace('RunFrom = 5400f, RunAt = 3300f, RunGain = 0.1f; // the gain in x its best turn speed', 'RunFrom = 5400f, RunAt = 3300f;')
r = swap(r, 'public float RunFrom', 'private const float RunFrom')
r = swap(r, '> RunGain) { BotNumbers = BotNumbers.Now = Other; _against = null; }', '> _numbers.RunGain) { _numbers = BotNumbers.Now = _other; _against = null; }')
r = swap(r, '            Other = null;', '            _other = null;')
write(bots / 'ReadRun.cs', r)
# The Arena's switches for trial jets.
m = (to / 'sim/Matchup.cs').read_text()
m = re.sub(r'        // MATCH_TODAY=1:.*?(?=        private static Flight.FlightBody Read\()', '', m, flags=re.S)
m = re.sub(r'^        private static Flight.FlightBody Read\(.*\n', '', m, flags=re.M)
m = re.sub(r'^            if \(Hold\(a\) is .*\n', '', m, flags=re.M).replace('Hold(a)?.MaxG ?? ', '').replace('Read(a)', 'a.Body')
write(to / 'sim/Matchup.cs', m)
# The numbers.
c = convert((src / 'Cfg.cs').read_text())
c = re.sub(r'^.*(PlanNoYoYo|PlanForce) = .*\n', '', c, flags=re.M)
c = c[:c.index('    public static class Entry')].rstrip() + '\n}\n'
shared = {m.group(2): m.group(1) for m in re.finditer(r'public (float|bool|int) (\w+) = [^;]+;', gen1[gen1.index('public BotLevel Level'):])}
def own(m):
    n = m.group(2)
    return f'public {m.group(1)} {n} = SimConfig.{n};' if n in shared else m.group(0)
c = re.sub(r'public (float|bool|int) (\w+) = ([^;]+);', own, c)
c = swap(c, '[ThreadStatic] public static BotNumbers Now;', '''[ThreadStatic] private static BotNumbers _now;
        /// <summary>The numbers of the bot that is thinking; outside a bot, SimConfig's.</summary>
        public static BotNumbers Now { get => _now ??= new BotNumbers(); set => _now = value; }''')
c = re.sub(r'public BotNumbers\[\] For;', 'public BotNumbers[] ForDuel;', c).replace('cref="For"', 'cref="ForDuel"').replace('<see cref="Entry.Pairings"/>', 'RR, RX, XR, XX')
c = re.sub(r'public BotLevel Level = new BotLevel \{.*?\};', 'public BotLevel Level = BotLevels.All[BotLevels.Default];\n        /// <summary>Full pulls are caught at the PullGate of the player too, in the look ahead as well, and the limiter comes off for a shot by the Cash numbers.</summary>\n        public bool Gates;\n        /// <summary>The level these were made for.</summary>\n        public BotLevel Of;', c)
c = c.replace('The Hard bot of the day it was frozen.', 'How good a pilot; the evolved numbers may set parts of it for one pairing.')
for n, v in (('PlanRange', '0f'), ('ManRange', '0f')): c = re.sub(rf'(public float {n} = )[^;]+;', rf'\g<1>{v};', c)
c = swap(c, '''    /// <summary>One jet's missile and defence numbers. As they stand: Gen1's.</summary>''', '''    public sealed partial class BotNumbers
    {
        private static readonly Rows ForRate = Rows.Read(HardNumbers.Rate), ForRadius = Rows.Read(HardNumbers.Radius);

        /// <summary>The numbers a bot of this level flies by. Made anew for each bot, so the dev menu's changes count from the next one made.</summary>
        public static BotNumbers For(BotLevel level, AircraftType jet = AircraftType.RateJet, int seed = 0)
        {
            if (level != BotLevels.Hard) return new BotNumbers { Level = level, Of = level };
            var s = jet == AircraftType.RadiusJet ? ForRadius : ForRate;
            if (!s.Values.TryGetValue("MixRead", out float gain)) return All(Mixed(s, seed), level);
            var plain = Pick(s, k => k != "MixShare" && k != "MixRead" && !k.StartsWith("Mix.", StringComparison.Ordinal));
            var all = All(plain, level);
            all.Other = All(Both(plain, Under(s, "Mix.")), level); all.RunGain = gain;
            return all;
        }

        /// <summary>The other way to fight in 1v1 and what it takes to change to it (ReadRun.cs); null: there is one way only.</summary>
        public BotNumbers Other;
        public float RunGain;

        private static BotNumbers All(Rows s, BotLevel level)
        {
            var all = new BotNumbers { Level = level, Of = level, Gates = true };
            Own(s.Part(null)).Fill(all);
ENTRY        }

        /// <summary>Numbers by name ("Radius.FireLock" reaches into a field).</summary>
        private sealed class Rows
        {
ROWS
            public static Rows Read(string text)
            {
                var s = new Rows();
                foreach (var line in text.Split('\\n'))
                {
                    int at = line.IndexOf('=');
                    if (at > 0) s.Values[line[..at].Trim()] = float.Parse(line[(at + 1)..], System.Globalization.CultureInfo.InvariantCulture);
                }
                return s;
            }
        }
    }

    /// <summary>One jet's missile and defence numbers.</summary>''')
full = convert((src / 'Cfg.cs').read_text())
entry = full[full.index('        public static readonly string[] Pairings'):].rstrip()
entry = entry[:entry.rindex('}')].rstrip(); entry = entry[:entry.rindex('}')].rstrip() # the class's and the namespace's ends
i = entry.index('        private static BotNumbers All('); j = entry.index('            return all;\n        }\n', i)
make, rest = entry[i:j] + '            return all;\n', entry[j + len('            return all;\n        }\n'):]
make = make[make.index('            all.For = new'):].replace('all.For', 'all.ForDuel').replace('ForDuelTeam', 'ForTeam')
rest = rest.replace('AllTheCircles.Arena.Settings', 'Rows').replace('System.StringComparison', 'StringComparison').replace('System.Func', 'Func')
core = (root / 'tools/Arena/Core.cs').read_text()
core = core[core.index('        public readonly SortedDictionary<string, float> Values'):core.index('    /// <summary>A named contender')].rstrip()
core = core[:core.rindex('}')].rstrip().replace('SortedDictionary', 'System.Collections.Generic.SortedDictionary').replace('Settings', 'Rows')
c = swap(c, 'ENTRY', make); c = swap(c, '        /// <summary>Numbers by name (', '        private static readonly string[] Pairings = { "RR", "RX", "XR", "XX" };\n' + rest.rstrip('\n') + '\n\n        /// <summary>Numbers by name (')
c = swap(c, 'ROWS', '\n'.join('    ' + l if l else l for l in core.split('\n')))
write(bots / 'BotNumbers.cs', c)
def numbers(f, jet):
    rows = {}
    for l in open(f):
        l = l.split('#')[0].strip()
        if '=' in l: k, v = l.split('=', 1); rows[k.strip()] = v.strip() # set twice: the last one counts
    # Off for Easy and Medium above; Hard keeps the generation's own unless its file says otherwise.
    for n in ('PlanRange', 'ManRange'): rows.setdefault(n, re.search(rf'public float {n} = ([\d.]+)f', (src / 'Cfg.cs').read_text()).group(1))
    for l in open(root / 'tools/Arena/tuned/modes.txt'): # the modes the arena doesn't fly
        if '=' in l and l[0] != '#': k, v = l.strip().split('=', 1); rows.setdefault(k, v)
    other = 'X' if jet == 'R' else 'R'
    return '\n'.join(f'{k}={v}' for k, v in sorted(rows.items()) if not re.match(rf'(Mix\.)?T?{other}[RX]\.', k)) # the other jet's own stay out
write(bots / 'HardNumbers.cs', '''namespace AllTheCircles.Sim
{
    /// <summary>
    /// What makes a Hard bot: the numbers evolved over the bot campaign, on top of <see cref="BotNumbers"/>, a set for each jet. RR. is for a rate jet
    /// against a rate jet, RX. rate against radius, XR. and XX. the same for a radius jet; T in front: in a match of teams, on top of those.
    /// Written by tools/Arena/port.py on the training branch, not by hand.
    /// </summary>
    static class HardNumbers
    {
        public const string Rate = @"
''' + numbers(tuned[0], 'R') + '''
";
        public const string Radius = @"
''' + numbers(tuned[1], 'X') + '\n";\n    }\n}\n')
print('ported')
