#!/usr/bin/env python3
"""Freeze a copy of the game's bot as a generation: tools/Arena/freeze.py Gen1

Copies sim/BotBrain.cs, BotAirfield.cs, Matchup.cs and the Autopilot out of Pilots.cs into gens/<Name>/ under a namespace
of its own, with every SimConfig number the bot reads turned into a field of that generation's Cfg, so later changes to
sim/ never move a frozen generation and each bot in a match can carry its own numbers.
Run it from anywhere; `freeze.py Name --from OtherGen` starts a new generation from an existing one.
"""
import re, sys, pathlib, shutil
root = pathlib.Path(__file__).resolve().parents[2]
gens = root / 'tools/Arena/gens'
name = sys.argv[1]
out = gens / name
if out.exists(): sys.exit(f'{out} is there already')
if '--from' in sys.argv:
    src = sys.argv[sys.argv.index('--from') + 1]
    shutil.copytree(gens / src, out)
    for f in out.glob('*.cs'):
        t = f.read_text(); f.write_text(re.sub(rf'\bGens\.{src}\b', f'Gens.{name}', t))
    sys.exit(0)
out.mkdir(parents=True)
defs = (root / 'sim/Definitions.cs').read_text()
cfg = defs[defs.index('public static class SimConfig'):]
fields = {}
for m in re.finditer(r'public (?:static|const) (float|bool|int) ([^;]+);', cfg):
    for part in re.split(r',\s*(?=[A-Z]\w+\s*=)', m.group(2)):
        n, _, v = part.partition('=')
        fields[n.strip()] = (m.group(1), v.strip())
keep = lambda n: n.startswith(('Bot', 'Extend', 'Slow', 'Escape')) or n in ('MergeRange', 'MinClearance', 'RoomTime', 'SilentUntil')
used = set()
def convert(t):
    t = t.replace('namespace AllTheCircles.Sim\n', f'namespace AllTheCircles.Gens.{name}\n')
    t = t.replace('using System.Numerics;', 'using System.Numerics;\nusing AllTheCircles.Sim;', 1) if 'using System.Numerics;' in t else t.replace('using System;', 'using System;\nusing AllTheCircles.Sim;', 1)
    def sub(m):
        n = m.group(1)
        line = t[t.rfind('\n', 0, m.start()) + 1:t.find('\n', m.end())]
        if n in fields and keep(n) and ' const ' not in line and not (' static ' in line and '(' in line and '= SimConfig' in line): used.add(n); return f'Cfg.Now.{n}'
        return m.group(0)
    t = re.sub(r'(?<!cref=")\bSimConfig\.(\w+)', sub, t)
    return t.replace('Net.MatchStart', 'AllTheCircles.Sim.Net.MatchStart').replace('Terrain.Cell', 'AllTheCircles.Sim.Flight.Terrain.Cell')
for f in ('BotBrain.cs', 'BotAirfield.cs', 'Matchup.cs'):
    (out / f).write_text(convert((root / 'sim' / f).read_text()))
p = (root / 'sim/Pilots.cs').read_text()
end = p.index('    /// <summary>\n    /// The local player\'s pilot.')
p = convert(p[:end].rstrip() + '\n}\n').replace('new SamPushAnswer', 'new AllTheCircles.Sim.Autopilot.SamPushAnswer').replace('new RoomAnswer', 'new AllTheCircles.Sim.Autopilot.RoomAnswer')
(out / 'Autopilot.cs').write_text(p)
b = (out / 'BotBrain.cs').read_text()
b = b.replace('public sealed partial class BotBrain : IPilot', 'public sealed partial class BotBrain : IPilot, AllTheCircles.Arena.IBot')
b = b.replace('        public void Think(World w, Aircraft me, float dt, ref ControlInput input)\n        {\n',
 '        /// <summary>This bot\'s own numbers.</summary>\n        public Cfg Cfg = new Cfg();\n\n        public void Think(World w, Aircraft me, float dt, ref ControlInput input)\n        {\n            Cfg.Now = Cfg;\n')
b = b.replace('        public BotBrain(int seed)\n        {\n', '        public BotBrain(int seed) : this(seed, new Cfg()) { }\n\n        public BotBrain(int seed, Cfg cfg)\n        {\n            Cfg = Cfg.Now = cfg;\n            Level = cfg.Level;\n')
b = b.replace('public Role Role;', 'public Role Role { get; set; }')
(out / 'BotBrain.cs').write_text(b)
lines = ''.join(f'        public {fields[n][0]} {n} = {fields[n][1]};\n' for n in fields if n in used)
(out / 'Cfg.cs').write_text(f'''using System;
using AllTheCircles.Sim;

namespace AllTheCircles.Gens.{name}
{{
    /// <summary>This generation's numbers: one set for each bot. <see cref="Now"/> is the set of the bot that is thinking.</summary>
    public sealed class Cfg
    {{
        [ThreadStatic] public static Cfg Now;
        /// <summary>The Hard bot of the day it was frozen.</summary>
        public BotLevel Level = new BotLevel {{ Name = "Hard", Skill = 1f, GunCone = 3f, AimAhead = 0.6f, PressOn = 15f, DefendsEarly = true }};

{lines}    }}

    public static class Entry
    {{
        public static AllTheCircles.Arena.IBot Make(int seed, AllTheCircles.Arena.Settings s) => new BotBrain(seed, s.Fill(new Cfg()));
    }}
}}
''')
hard = re.search(r'BotLevel Hard = new BotLevel \{ (.*?) \}', defs).group(1)
c = (out / 'Cfg.cs').read_text()
(out / 'Cfg.cs').write_text(re.sub(r'new BotLevel \{ .*? \}', f'new BotLevel {{ {hard} }}', c))
print(f'{name}: {len(used)} numbers')
