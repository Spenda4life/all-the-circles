#!/usr/bin/env python3
"""Give a generation team play: tools/Arena/team.py NewName --from P3

Copies the generation, adds team/Team.cs.in (everything about teammates, with its numbers) and ties it into Think, PickTarget,
the missile trigger and, if it looks ahead, Foresight. With every number as written, and in any 1v1, it flies as its parent.
"""
import re, sys, pathlib, subprocess
here = pathlib.Path(__file__).resolve().parent
name, src = sys.argv[1], sys.argv[sys.argv.index('--from') + 1]
subprocess.run([sys.executable, str(here / 'freeze.py'), name, '--from', src], check=True)
out = here / 'gens' / name
def patch(file, pairs):
    t = (out / file).read_text()
    for a, b in pairs:
        if t.count(a) < 1: sys.exit(f'{file}: not found: {a}')
        t = t.replace(a, b, 1)
    (out / file).write_text(t)
team = (here / 'team/Team.cs.in').read_text().replace('Gens.TEAM', f'Gens.{name}')
ahead = (out / 'Foresight.cs').exists()
team = re.sub(r'^//(AHEAD|END)\n', '', team, flags=re.M) if ahead else re.sub(r'^//AHEAD\n.*?^//END\n', '', team, flags=re.M | re.S)
(out / 'Team.cs').write_text(team)
patch('Cfg.cs', [('public sealed class Cfg', 'public sealed partial class Cfg')])
patch('BotBrain.cs', [
 ('            var target = PickTarget(w, me) ?? Tally(w);', '            TeamStart(w, me);\n            var target = PickTarget(w, me) ?? Tally(w);\n            _onto = target?.Id ?? -1;'),
 ('                if (score < bestScore) { bestScore = score; best = t; }', '                if (_team) score *= Worth(w, me, t);\n                if (score < bestScore) { bestScore = score; best = t; }'),
 ('target != null && LiningUp(target, me))', '(target != null && LiningUp(target, me) || _team && Cfg.Now.TeamCool && AnyLiningUp(w, me)))'),
 ('            else if (target != null && Vector3.Distance(me.Position, target.Position) < commit', '            else if (_team && w.Airfield == null && Leaves(w, me, target, out Vector3 toHelp)) { desired = toHelp; speed = 1000f; burner = true; maxG = 7f; }\n            else if (target != null && Vector3.Distance(me.Position, target.Position) < commit'),
 ('MissilesOn(w, me, locked) < (edge.Ripple ? 2 : 1))', 'MissilesOn(w, me, locked) < (edge.Ripple ? 2 : 1) && !(_team && TeamMissilesOn(w, me, locked) >= Cfg.Now.TeamShots))'),
])
if ahead:
    patch('BotBrain.cs', [('            var mv = _ahead.Pick(', '            SeeOthers(w, me, target);\n            var mv = _ahead.Pick(')])
    patch('Foresight.cs', [
     ('            for (int i = 0; i < n; i++) { ghost.Fly(ghost.Load, false, c.PlanStep); _path[i] = ghost; }', '            for (int i = 0; i < n; i++) { ghost.Fly(ghost.Load, false, c.PlanStep); _path[i] = ghost; }\n            FlyOthers(n, c.PlanStep);'),
     ('                sum += fade * Judge(me, foe, c);', '                sum += fade * (Judge(me, foe, c) + (Others > 0 ? JudgeOthers(me, i, c) : 0f));'),
     ('    public sealed class Foresight', '    public sealed partial class Foresight'),
    ])
