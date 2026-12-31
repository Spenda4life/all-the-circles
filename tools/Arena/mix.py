"""mix.py BASE OUT FILE:PREFIX[+PREFIX] ... : takes pairings from files; team layers keep BASE's values."""
import sys
DEF={'BotNoHeadOn':'0','PassAngle':'0','PassFrom':'3500','PassTo':'1000','PassUp':'0','PassSpeed':'1.2'}
DEF.update({'Rate.DrawLock': '200', 'Rate.FireLock': '35', 'Rate.AlertLock': '1000', 'Rate.QuickTime': '0', 'Rate.FlareMargin': '2.5', 'Rate.FlareFirst': '2', 'Rate.BreakTime': '8', 'Rate.FlareOver': '2', 'Rate.LateNose': '0.7', 'Rate.BreakRange': '4000', 'Rate.LateTime': '1.3', 'Rate.BreakNose': '0', 'Rate.FlareOverSpeed': '0.6', 'Rate.PointNose': '180', 'Rate.PointBlank': '0', 'Rate.PointLock': '20', 'Rate.FightOn': '0', 'Rate.DefendTime': '3', 'Rate.BreakSpeed': '0.9', 'Rate.BreakUp': '-0.12', 'Rate.SnapCone': '2', 'Rate.FireFar': '20000', 'Rate.FireAspect': '180', 'Rate.InFlight': '1', 'Rate.SalvoGap': '1', 'Rate.LooseLock': '35', 'Rate.LooseAfter': '100000', 'Rate.Reserve': '4', 'Rate.PreLock': '1000', 'Rate.PreRange': '1200', 'Rate.PreKeep': '4', 'Rate.FlareSooner': '1.5', 'Radius.DrawLock': '200', 'Radius.FireLock': '35', 'Radius.AlertLock': '1000', 'Radius.QuickTime': '0', 'Radius.FlareMargin': '2.5', 'Radius.FlareFirst': '2', 'Radius.BreakTime': '8', 'Radius.FlareOver': '2', 'Radius.LateNose': '0.7', 'Radius.BreakRange': '4000', 'Radius.LateTime': '1.3', 'Radius.BreakNose': '0', 'Radius.FlareOverSpeed': '0.6', 'Radius.PointNose': '180', 'Radius.PointBlank': '0', 'Radius.PointLock': '20', 'Radius.FightOn': '0', 'Radius.DefendTime': '3', 'Radius.BreakSpeed': '0.9', 'Radius.BreakUp': '-0.12', 'Radius.SnapCone': '2', 'Radius.FireFar': '20000', 'Radius.FireAspect': '180', 'Radius.InFlight': '1', 'Radius.SalvoGap': '1', 'Radius.LooseLock': '35', 'Radius.LooseAfter': '100000', 'Radius.Reserve': '4', 'Radius.PreLock': '1000', 'Radius.PreRange': '1200', 'Radius.PreKeep': '4', 'Radius.FlareSooner': '1.5', 'GroundSpare': '0', 'GroundSpareSpeed': '0.5', 'GroundRollBy': '0', 'GroundHold': '15', 'GroundRoll': '0', 'PassMin': '0', 'PassClose': '200', 'PassFast': '0'})
DEF.update({'PlanTrail':'0','TrailBack':'600','TrailUp':'300','PlanBehind':'0','WZone':'0','ZoneAt':'500','ZoneWide':'500','WPast':'0','PastTime':'4','OffRange':'1','OffGun':'1','OffSpeed':'1','OffAngle':'1','OffThreat':'1','OffEnergy':'1','ThreatFace':'0','GunFace':'0'})
DROP={'PlanNoHeadOn'}
def rd(p):
    d={}
    for l in open(p):
        l=l.strip()
        if l and l[0]!='#' and '=' in l: k,v=l.split('=',1); d[k.strip()]=v.strip()
    return d
def get(d,pre,n): return d.get(f'{pre}.{n}', d.get(n))
base=rd(sys.argv[1]); o=dict(base)
for a in sys.argv[3:]:
    f,ps=a.rsplit(':',1); s=rd(f)
    for p in ps.split('+'):
        names={k[len(p)+1:] for d in (base,s) for k in d if k.startswith(p+'.')}
        for n in names-DROP:
            v=get(s,p,n); b=get(base,p,n)
            if v is None: v=DEF.get(n) # the file flies the code's default
            if v is None or v==b: continue
            o[f'{p}.{n}']=v
            if len(p)==2 and f'T{p}.{n}' not in base:
                if b is None: b=DEF.get(n)
                if b is None: print('no base value for',p,n)
                else: o[f'T{p}.{n}']=b
open(sys.argv[2],'w').write('\n'.join(f'{k}={v}' for k,v in o.items())+'\n')
