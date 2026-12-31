# Which game rule takes the bots' tricks away (2026-12-31)

`Arena kills A B --csv F` writes how each jet was lost; `ARENA_RULES="Lock.FireFloor=35"` tries a rule (Kills.cs). New rules, all off by default: Lock.FireFloor (least lock to
fire), Missile.MinFlight (s; no shot that would arrive sooner), Missile.NoseOff (deg; no shot with the target's nose this near). Lock.Nose is the game's own.
Generation 19 on the game as at 7a2ccbe, no hand limits. A bot against itself flies the same fight twice; `kills` flies it once.

How jets are lost, 200 fights a 1v1 row and 120 a 2v2 row, share of losses today -> FireFloor 35:
- rate v rate: head-on missile 76 -> 3, kills from behind 14 -> 44, median 52 -> 166 s
- radius v radius: head-on missile 55 -> 9, from behind 18 -> 36, median 92 -> 119 s
- rate v radius: head-on missile 97 -> 4, head-on gun 2 -> 87, from behind 0 -> 3, median 72 -> 168 s; rate jet wins 57 -> 40
- 2v2: head-on missile 40 -> 9, from behind 31 -> 47; two rate jets v two radius jets: rate wins 45 -> 41 (+-9)

What the trick is worth: G19 firing nose to nose from 900, 1,300, 1,800 and 2,500 m at any lock, v G19 without it, 100 fights a cell (+-10):
| rule | rate v radius | radius v rate | rate v rate |
| --- | --- | --- | --- |
| none may be fired (what it is worth less than) | 38 | 62 | 50 |
| today | 100 98 96 84 | 100 97 96 92 | 78 76 68 56 |
| MinFlight 2 s | 47 78 82 74 | 64 100 96 94 | 54 58 58 60 |
| MinFlight 2.5 s | 38 40 43 41 | 61 93 94 87 | 54 54 56 60 |
| MinFlight 3 s | 38 38 38 38 | 62 64 69 68 | 50 50 48 48 |
| FireFloor 20 | 63 57 55 55 | 89 85 87 86 | 58 61 50 55 |
| **FireFloor 35, the tone** | 38 38 38 38 | 66 66 66 66 | 52 50 50 50 |
| Lock.Nose 0 | 38 38 38 38 | 68 68 66 64 | 50 50 50 50 |

On V1 with human hands and delay (60 fights, +-12): today 96, 84, 62, radius v radius 83; FireFloor 35 78, 31, 45, 63; barred 78, 22, 29, 47.

Head-on gun: SpreadRadians 0.028 -> 0.07 or FarRange 450 don't stop it (radius jet v a rate jet that holds fire head on: 99 -> 98). Flying does: G19's radius jet with
BotNoHeadOn 60, PassAngle 45 or 60 from 3,500 to 1,000 m beats G19's rate jet 85 and 82 of 100 (80 fights each, FireFloor 35). The same way in for the rate jet lost all but 1 or 2 of 100.
Running rate pair (G19-trx v G19-apart, 50 fights): 84 of 100, SAM clock twice as fast 68, four times 60. Most of its kills are from behind, on jets that threw their missiles away chasing.
