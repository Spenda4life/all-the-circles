#!/usr/bin/env python3
"""Put a generation into the game: tools/Arena/port.py P12 tuned/G11.txt /path/to/checkout

The reverse of freeze.py. Writes the generation's code over sim/BotBrain.cs, BotAirfield.cs, Matchup.cs and the Autopilot in
Pilots.cs, its other files into sim/bots/, and its numbers into sim/bots/HardNumbers.cs. The bot reads all its numbers from
BotNumbers.Now: Easy and Medium get SimConfig's (as before, the look ahead off), Hard the tuned ones on top.
"""
import re, sys, pathlib
root = pathlib.Path(__file__).resolve().parents[2]
gen, tuned, to = sys.argv[1], pathlib.Path(sys.argv[2]), pathlib.Path(sys.argv[3])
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
for f in ('Foresight.cs', 'Eight.cs', 'GroundWatch.cs', 'Maneuvers.cs', 'Shot.cs', 'Eyes.cs', 'MergePlan.cs', 'CutAcross.cs', 'Arrive.cs', 'Point.cs', 'Reattack.cs', 'ReadFoe.cs'): write(bots / f, convert((src / f).read_text()).replace(', _dodgeSide = 1f', ''))
# No unsafe code in the game: the tables read one lane at a time instead of gathered, the same numbers.
e = (bots / 'Eight.cs').read_text()
e = e.replace('static unsafe class', 'static class').replace('unsafe struct', 'struct').replace('float* t', 'float[] t').replace('b = Get(t + 1, i)', 'b = Get(t, i + Vector256<int>.One)')
e = re.sub(r'            if \(Avx2.IsSupported\) return Avx2.Gather[^\n]*\n', '', e)
e = re.sub(r'unsafe ', '', e).replace('private float* ', 'private float[] ')
e = re.sub(r'^.*(Pinned\(float|float\* At\().*\n', '', e, flags=re.M)
e = re.sub(r'^.*(private void Pin\(|private float\[\] _clP|private float\[\] _cdT).*\n', '', e, flags=re.M)
e = re.sub(r'E\.Table\(At\((\w+)\)', r'E.Table(\1', e).replace('_cdP', '_cd').replace('_cdFastP', '_cdFast').replace('_alphaP', '_alphaFor')
write(bots / 'Eight.cs', e)
write(bots / 'Foresight.cs', (bots / 'Foresight.cs').read_text().replace('            Pin();\n', ''))
write(bots / 'Team.cs', re.sub(r'(?<![.\w])Level\.', '_level.', convert((src / 'Team.cs').read_text())))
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
            BotNumbers.Now = null; // the plain ones, until it thinks
''')
b = swap(b, '''        /// <summary>This bot's own numbers.</summary>
        public BotNumbers BotNumbers = new BotNumbers();
        private BotNumbers _against; // the numbers for the jet it last fought
''', '''        private BotNumbers _numbers, _against; // for its level, and of those the ones for the jet it last fought
        private BotLevel _level = BotLevels.All[BotLevels.Default]; // Level, or the one those numbers carry
''')
b = swap(b, '            BotNumbers.Now = BotNumbers; ', '            if (_numbers?.Of != Level) { _numbers = BotNumbers.For(Level); _against = null; }\n            BotNumbers.Now = _numbers;\n            _level = _numbers.Level;\n            ')
b = swap(b, 'if (BotNumbers.For != null && target != null) _against = (_team ? BotNumbers.ForTeam : BotNumbers.For)[', 'if (_numbers.ForDuel != null && target != null) _against = (_team ? _numbers.ForTeam : _numbers.ForDuel)[')
b = swap(b, 'BotNumbers.Now = _against ?? BotNumbers;', 'BotNumbers.Now = _against ?? _numbers;')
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
last = '''                if (_evading && !power && me.Body.Burner) input.Throttle = Math.Min(input.Throttle, 0f);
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
f = f.replace(' || Banned((Move)i, (int)c.PlanNoYoYo)', ''); f = re.sub(r'^.*static bool Banned\(.*\n', '', f, flags=re.M)
write(bots / 'Foresight.cs', f)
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
c = re.sub(r'public BotLevel Level = new BotLevel \{.*?\};', 'public BotLevel Level = BotLevels.All[BotLevels.Default];\n        /// <summary>The level these were made for.</summary>\n        public BotLevel Of;', c)
c = c.replace('The Hard bot of the day it was frozen.', 'How good a pilot; the evolved numbers may set parts of it for one pairing.')
for n, v in (('PlanRange', '0f'), ('ManRange', '0f')): c = re.sub(rf'(public float {n} = )[^;]+;', rf'\g<1>{v};', c)
c = swap(c, '''    /// <summary>One jet's missile and defence numbers. As they stand: Gen1's.</summary>''', '''    public sealed partial class BotNumbers
    {
        private static readonly string[] Pairings = { "RR", "RX", "XR", "XX" };
        private static readonly (string Name, float Value)[] Evolved = Read(HardNumbers.Text);

        /// <summary>The numbers a bot of this level flies by. Made anew for each bot, so the dev menu's changes count from the next one made.</summary>
        public static BotNumbers For(BotLevel level)
        {
            var all = new BotNumbers { Level = level, Of = level };
            if (level != BotLevels.Hard) return all;
            all.Set(null);
            all.ForDuel = new BotNumbers[4]; all.ForTeam = new BotNumbers[4];
            for (int i = 0; i < 4; i++)
            {
                string own = Pairings[i];
                (all.ForDuel[i] = all.Copy()).Set(own);
                (all.ForTeam[i] = all.ForDuel[i].Copy()).Set("T" + own);
                all.ForDuel[i].Tail = all.ForDuel[i].With(OnTail, own);
                all.ForTeam[i].Tail = all.ForTeam[i].With(OnTail, own, "T" + own);
                all.ForDuel[i].Fast = all.ForDuel[i].With(FastFoe, own);
                all.ForTeam[i].Fast = all.ForTeam[i].With(FastFoe, "T" + own);
            }
            return all;
        }

        private static (string, float)[] Read(string text)
        {
            var rows = new System.Collections.Generic.List<(string, float)>();
            foreach (var line in text.Split('\\n'))
            {
                int at = line.IndexOf('=');
                if (at > 0) rows.Add((line[..at].Trim(), float.Parse(line[(at + 1)..], System.Globalization.CultureInfo.InvariantCulture)));
            }
            return rows.ToArray();
        }

        private const string OnTail = "Tail.", FastFoe = "Fast.";
        /// <summary>This set with the numbers for this case (<see cref="OnTail"/>, <see cref="FastFoe"/>) under these prefixes on top; null: there are none.</summary>
        private BotNumbers With(string which, params string[] prefixes)
        {
            var t = Copy(); t.Tail = null; bool any = false;
            foreach (var p in prefixes) any |= t.Set(p, which);
            return any ? t : null;
        }

        /// <summary>Sets the evolved numbers under this prefix (null: those with none), or those of them for one case; false: there are none.</summary>
        private bool Set(string prefix, string which = null)
        {
            bool any = false;
            foreach (var (name, value) in Evolved)
            {
                int dot = name.IndexOf('.');
                string own = dot > 0 && (Array.IndexOf(Pairings, name[..dot]) >= 0 || name[0] == 'T' && Array.IndexOf(Pairings, name[1..dot]) >= 0) ? name[..dot] : null;
                if (own != prefix) continue;
                string rest = own == null ? name : name[(dot + 1)..];
                string of = rest.StartsWith(OnTail, StringComparison.Ordinal) ? OnTail : rest.StartsWith(FastFoe, StringComparison.Ordinal) ? FastFoe : null;
                if (of != which) continue;
                any = true;
                object at = this;
                var parts = (of == null ? rest : rest[of.Length..]).Split('.');
                for (int i = 0; i < parts.Length; i++)
                {
                    var f = at.GetType().GetField(parts[i]) ?? throw new ArgumentException($"no bot number {name}");
                    if (i < parts.Length - 1) { at = f.GetValue(at); continue; }
                    var t = Nullable.GetUnderlyingType(f.FieldType) ?? f.FieldType;
                    f.SetValue(at, t == typeof(bool) ? value > 0.5f : t == typeof(int) ? (int)MathF.Round(value) : (object)value);
                }
            }
            return any;
        }
    }

    /// <summary>One jet's missile and defence numbers.</summary>''')
write(bots / 'BotNumbers.cs', c)
rows = [l.strip() for l in open(tuned) if '=' in l and l[0] != '#']
rows = [k + '=' + v for k, v in dict(r.split('=', 1) for r in rows).items()] # a number set twice: the last one counts, and sorting must not change that
# Off for Easy and Medium above; Hard keeps the generation's own unless its file says otherwise.
for n in ('PlanRange', 'ManRange'):
    if not any(r.startswith(n + '=') for r in rows): rows.append(n + '=' + re.search(rf'public float {n} = ([\d.]+)f', (src / 'Cfg.cs').read_text()).group(1))
# The modes the arena doesn't fly.
for l in open(root / 'tools/Arena/tuned/modes.txt'):
    if '=' in l and l[0] != '#' and not any(r.startswith(l.split('=')[0] + '=') for r in rows): rows.append(l.strip())
rows.sort()
write(bots / 'HardNumbers.cs', '''namespace AllTheCircles.Sim
{
    /// <summary>
    /// What makes a Hard bot: the numbers evolved over the bot campaign, on top of <see cref="BotNumbers"/>. RR. is for a rate jet
    /// against a rate jet, RX. rate against radius, XR. and XX. the same for a radius jet; T in front: in a match of teams, on top of those.
    /// Written by tools/Arena/port.py on branch bot-generations, not by hand.
    /// </summary>
    static class HardNumbers
    {
        public const string Text = @"
''' + '\n'.join(rows) + '\n";\n    }\n}\n')
print('ported')
