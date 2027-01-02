#!/usr/bin/env python3
"""all.py START PREFIX SIZE JETS STEP FOE [FOE ...] > SPEC: a "grad" spec that moves every number of one pairing (PREFIX TXR, TRX, XR, RX) at once, each up or down
by STEP of its range (a third to three times its value; for numbers of either sign, one either side). Switches, whole numbers and the ones that are traps stay put."""
import sys, re
start, pre, size, jets, step, foes = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4], sys.argv[5], sys.argv[6:]
src = open('tools/Arena/gens/P12/Cfg.cs').read()
fixed = set()
for m in re.finditer(r'public (?:bool|int) ([^;]*);', src): fixed |= set(re.findall(r'(\w+)\s*(?:=|,|$)', m[1]))
fixed |= {'ReadAfter', 'ReadAt', 'SoloLast', 'TailMoves', 'CutAfter', 'CutBack', 'MergeMute', 'Reserve', 'InFlight', 'FightOnSam', 'FireTone', 'PlanEvery', 'MissileThink', 'GunRange', 'DodgeMiss', 'DodgeOver', 'SalvoGap', 'QuickTime', 'GroundLead', 'GroundMiss', 'PlanFloor', 'FoeThinks', 'LockReal', 'LockedReal', 'LockNow', 'HotEvade', 'PreCone'}
if pre in ('RX',): fixed.add('ThreatFar')
print(f"gen P12\nstart {start}\nagainst {' '.join('P12@' + f for f in foes)}\njets {jets}\nsize {size}\nstep {step}")
seen = {}
for l in open(start):
    if '=' in l and not l.startswith('#'):
        k, v = l.strip().split('=')
        if k.startswith(pre + '.'): seen[k] = float(v)
for k, v in seen.items():
    n = k.split('.')[-1]
    if n in fixed or v == 0: continue
    if n.startswith(('Up', 'Pursue', 'WCircle', 'WStay', 'WRange', 'BreakNose', 'BreakUp', 'PlanEdge')): a = max(1, abs(v)) if n not in ('WCircle', 'WStay', 'WRange') else max(.5, abs(v)); print(f"x {k} {v - a:g} {v + a:g}")
    elif v > 0: print(f"x {k} {v / 3:g} {v * 3:g} log")
