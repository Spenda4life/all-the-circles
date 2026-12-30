# Generation 18 on the new missile rule (branch staggered-missiles b53dc88, PR 312)

Provisional: the rule isn't on main and may change once it has been flown. Flown in a local merge of bots-missiles and staggered-missiles.
`mkM18.py`, run from such a merge, makes gens/M18: P12 with the branch's three changes to Defend and FlaresDue, plus `FlarePulls` (0 = as before).
It can't be built on this branch, because it needs World.FlarePull.

**What breaks.** Share of losses by missile, G18 against itself, 600 fights a pairing:

| | old rule | new rule | new rule, FlarePulls 1 |
|---|---|---|---|
| RR | 11% | 12% | 11% |
| XX | 45% | 87% | 52% |
| RX and XR | 32% | 69% | 56% |

Nearly every one of these missiles is fired head on, at a lock of about 30 to 35 of 150. In XX, those from about 3 km killed 2 of 164 on the old rule and 82 of 138 on the new.

**Why.** FightOn keeps a bot fighting while its flares should beat the missile, and counts them as in a full turn. Flying straight they now do 0.3 of that.
A scripted jet that turns hard and flares beats a missile at lock 35 from ahead at 1.5, 3 and 4.5 km every time; G18's radius jet died to 98 to 100 of 100 (`salvo`).

**The fix.** FightOn times World.FlarePull(me), at most 1: count the flares at the pull it has now. Against G18 as is: 61.7 ±1.7 of 1,800 (RR 48, XX 85, RX 66, XR 39); the branch's own changes alone 50.6 ±1.1.
V G15 72.5 ±3.6 (as is 62.0), v G17 71.0 ±3.5 (56.5), v S9 94.2 (94.2), v Gen1 99.7 (99.5), 600 each. G17's numbers with it v without: 61.1 ±1.7 of 1,200 (XX 83).

**Not fixed.** A missile fired nose to nose inside about 1.2 km, 1 to 1.5 s before impact (PointBlank, 750 m). In XR 58 of 86 fired from 400 to 800 m killed, with or without the fix.
Flares, turn time and limiter settings gave nothing. XR.Radius.PointBlank 1500 took XR from 39 to 47 (51 from 41 on the version before), but that is firing first, not a defense.

Files: `fights.txt` (all runs on b53dc88), `salvo-old-rule.txt`, `salvo-new-rule.txt` (1292408, before lock built faster up close): 1 to 4 missiles, 3.5 s apart, by range, lock and side.
