# What tilts the balance, ranked (night of 2027-01-02)

Sim trials only; nothing here is in the game. Numbers are the rate jet's wins out of 100, and the goal is 50. The newest radius jet bots (radius-g5) flew against four sets of rate jet bots, 120 fights each, so one number is give or take 4 to 9.

## Newest, about 13:45 UTC: why the rate jet wins when it comes in from below

It's flying, not a lock or missile rule. Two things add up, and "below" isn't special: a big height gap either way works. 1v1, rate jet (rate-g8) v radius-g14, 200 fights each, rate jet's wins of 100:

| The rate jet comes in | at 1.2 x its best turn speed | at 1.7 x |
|---|---|---|
| level with the radius jet | 35 | **64** |
| 1,500 m below it (about 650 m by the pass) | 71 | **89** |
| 1,500 m above it | | 91 |

- **What happens:** the rate jet pulls up into the radius jet, turns its extra speed into height, and 18 s after the pass it is about 740 m above a radius jet that is out of speed. Then it dives and shoots, again and again.
- **Level and slow, it has no height to spend.** Both end up at the same height, the radius jet turns inside it and gets a full lock, then the gun: 119 gun kills in 200 fights, against 6 when the rate jet comes from below.
- No kill comes in the pass itself. They come one to two minutes later.

**A rule that acts on the speed half: three times the drag near the speed of sound, both jets** (WaveDrag 0.012 to 0.036).

| | today | 3 x drag |
|---|---|---|
| 1v1, rate-g8 v radius-g14 | 89, fresh 86 | **52, fresh 50** |
| 1v1, rate-g8 v radius-g13 | 85 | 74 |
| 1v1, rate-g7 v radius-g13 | 78 | 79 |
| 2v2, rate-g7 v radius-g13 | 66 | 63 |

- It stops this one move and does little elsewhere, and five times the drag is no better (64, and 74 in 2v2). It also lowers top speed for everybody. So: a candidate to keep counting, not a pick.
- 50% more drag on the rate jet alone: 89 to 81, 78 to 72, 2v2 66 to 62.

## About 13:15 UTC: no rule is ready for the game (still so)

The newest rate jet bots (rate-g7) come in high, at 4,500 m. Every count below this section is between jets that came in low. With both jets coming in high, the rate jet's wins of 100:

| | today | fuse 1.75 s |
|---|---|---|
| 2v2, rate-g7 v radius-g13 (200 fights) | 66 | **46** |
| 2v2, rate-g7 v radius-g11 (200) | 78 | **67** |
| 1v1, rate-g7 v radius-g13 (500, two counts) | 74 | **87, worse** |
| 1v1, rate-g7 v radius-g11 (200) | 75 | **85, worse** |
| 1v1, rate-g7 v rule-radius-1v1-1 (200) | 68 | 66 |

- **The later fuse is a 2v2 fix that can cost 1v1.** In 1v1 it takes away half the radius jet's missile kills, and the rate jet wins the gun fight that follows.
- A shorter fuse is no way round it: 1v1 is 79 at 1.25 s and 85 at 1.5 s, against 78 today.
- **Starts don't fix it.** Starting at 4,500 m: 1v1 78 to 69, 2v2 66 to 62. At 1,200 m: 70 and 82. Teams half as far apart (8 km, not 15, from the middle): 73 and 71.
- **Advice: put no balance rule in the game yet.** What's missing is a rule that helps the radius jet in 1v1 without hanging on a few flares.

## Earlier, about 12:45 UTC, before the high way in: the later fuse alone led, fewer flares were set aside

**1. Missile fuse that goes live at 1.75 s (0.6 now), both jets, 120 flares as today.** It does one job, 2v2, and has done it with every set of the newest bots. 200 fights a cell, each +-7, rate jet's wins of 100:

| 2v2 | today | fuse |
|---|---|---|
| rate-g6 v radius-g13 (newest) | 68 | **50** |
| rate-g5 v radius-g13 | 72 | **56** |
| rate-g3 v radius-g13 | 60 | **48** |
| rate-g2 v radius-g13 | 52 | **40** |
| rate-g6 v rule-radius-pair-1 | 76 | **60** |

- **1v1 does not move:** 87 to 86 (rule-rate-c1 v rule-radius-c1), 48 to 48 (rate-g6 v rule-radius-1v1-1). Against two older radius sets it rose by 6 and 9.
- 1v1 today is anywhere from 48 to 87 depending on which bots fly, so there is no fixed 1v1 gap for a rule to close yet.
- Not every older pairing moved: rate-g4 v radius-g8 went only from 77 to 75 and 76 to 71.
- Cost: no missile kills up close (distances below). Bots trained for the fuse in 2v2 are not counted yet.

**2. Fewer flares: set aside.** They move 1v1, but the result hangs on a few flares. The bots' first three missiles each cost the rate jet about 27 flares (another thread's count), so everything turns on what is left for the fourth. All with the fuse:

| Flares a jet | 96 | 100 | 104 | 108 | 112 | 120 |
|---|---|---|---|---|---|---|
| 1v1, rule-rate-c1 v rule-radius-c1 | 40 | 48 | 65 | 74 | 79 | 86 |
| 1v1, rule-rate-c1 v rule-radius-1v1-1 | 34 | | 62 | | 77 | 83 |
| 2v2, rate-g6 v rule-radius-pair-1 | 43 | 50 | 50 | | 59 | 60 |

- And it goes too far with other bots: at 104, 1v1 rate-g6 v rule-radius-1v1-1 falls from 48 to 22, and 2v2 v radius-g13 to 41.
- A hotter burner in place of fewer flares is as steep in 1v1 (71 at 120 flares, 56 at 112, 38 at 104).
- Any rule that works through the flare supply should have the same edge. Real pilots waste flares less evenly than the bots, so for them it may be softer; that isn't tested.

## Earlier, about 11:50 UTC: two small changes together (set aside since, see above)

**104 flares a jet (120 now), and a missile fuse that goes live at 1.75 s (0.6 now), for both jets.**

Four missiles cost their target about 105 flares (the radius jet training's count), so 120 outlast all four and 104 don't. Flares alone pull 1v1 down further than 2v2. The fuse lowers 2v2 and, with the newest bots, raises 1v1. Together both land near even.

| Who flew | 2v2 now | both | 1v1 now | both |
|---|---|---|---|---|
| The two Gen B sets, rate-g6 v radius-g11 (200 each) | 84 | **60** | 70 | **55** |
| Four rate jet sets v radius-g9, average of two counts | 73 | **48** | 55 | **46** |

- In 2v2 it helped the radius jet in all nine counts, by 18 to 33 points.
- **Your flare rule holds, just:** 52 flares, half of 104, take 160 off a missile's lock, and a full lock is 150. That is for a cold jet flying straight with the missile half a mile behind. At 100 flares, half would fall just short (146).
- **Costs:** no missile kills up close (distances below), and 16 fewer flares to live on.
- **It doesn't fix the circles:** two-circle 37 and 37, one-circle 31 and 34.
- **Not known yet:** whether bots trained on it find a way around it. The training threads are on that now. Until then it's a candidate, not advice.
- A copy to fly is on branch `fewer-flares-late-fuse`. Both numbers are on F1. Of 1,059 tests, one failed because it states the old flare count; updated, it passes.

Also counted for the Gen B pair: 100 flares with the burner rule gives 60 in 2v2 as well (1v1 not run).

## Earlier, about 10:50 UTC: each rule by itself got weaker

After the tables further down were made, stronger bots came in: radius-g8 and rate-g4, which may become Gen B. 120 to 200 fights each.

| Against radius-g8 | 2v2 now | fuse 1.75 s | 1v1 now | fuse 1.75 s |
|---|---|---|---|---|
| rate-g4 (newest), first seeds | 77 | 75 | 62 | 75 |
| rate-g4, second seeds | 76 | 71 | not run | not run |
| rate-g3 | 76 | 69 | 36 | 52 |
| rate-g2 | 43 | 37 | 45 | 49 |
| rate-pair-lt | 49 | 37 | 50 | 47 |
| rate-t3 | 65 | 58 | 35 | 36 |
| Average of the five (first seeds) | 62 | 55 | 46 | 52 |

- **The fuse's effect in 2v2 has shrunk as the bots trained:** 15 points off with radius-g5, 10 with radius-pair-n1 (61 to 51), 7 now, and little or nothing between the two newest. It can now raise the rate jet's 1v1 wins.
- **The burner rule (20 a second) is the one that evens the newest pair:** 2v2 76 to 52 and 1v1 62 to 43. With rate-g3 and rate-g2 it took 2v2 from 76 to 68 and 43 to 40, and pushed 1v1 too far, 36 to 21 and 45 to 32.
- **Advice then: put no balance rule in the game yet.** Wait until the bots stop changing, then count both rules once more. Flying the fuse is still worthwhile, to see how it feels.

The rest of this page is the earlier count, with radius-g5.

Where it stands with no rule changed: **2v2 favors the rate jet (68 on average), 1v1 now favors the radius jet (26 on average).** The 1v1 side depends heavily on the bots: 58 with the newest rate jet set, 7 to 23 with the older three.

## 1. Close missiles hit before flares can work (2v2)

The rate jet's missile kills were fired from about 400 m, at a radius jet doing about 150 kt, and hit after about 1.6 s. The radius jet's own hits took about 3 s. (Measured with an earlier pair of bots, rate-g1 v radius-t3.)

**Fix, recommended at the time: the missile's fuse goes live 1.75 s after launch, not 0.6.**

| Rate jet bots | 2v2 now | 1.5 s | **1.75 s** | 2 s | 1v1 now | 1.5 s | 2 s |
|---|---|---|---|---|---|---|---|
| rate-g3 (newest) | 80 | 76 | **68** | 54 | 58 | 58 | 57 |
| rate-g2 | 68 | 59 | **52** | 36 | 23 | 22 | 22 |
| rate-pair-lt | 44 | 35 | **28** | 24 | 17 | 17 | 14 |
| rate-t3 | 80 | 71 | **64** | 52 | 7 | 7 | 7 |
| Average | 68 | 60 | **53** | 42 | 26 | 26 | 25 |

- It moves 2v2 and leaves 1v1 alone with these bots. Against earlier radius jet bots, 2 s took 5 to 30 points off in 2v2 in five other pairings, and 1v1 moved by 10 or less.
- Circles don't change: with rate-g3 in 1v1 (200 fights), two-circle 41 now and 42 at 1.75 s, one-circle 16 and 17.
- One training round of a rate pair on 2 s won back 10 points (50 to 59). Without the rule that pair's starting set won 78.
- **Cost:** no missile kills up close. Inside that distance it's guns. The missile still launches and pulls hard.

Where missile hits start, in feet, at the speeds each jet typically fired at in one bot count (target flying straight, no flares):

| | From behind, now | 1.75 s | Crossing, now | 1.75 s |
|---|---|---|---|---|
| Rate jet, 315 kt at a 160 kt target | 200 | **950** | 500 | **1,300** |
| Radius jet, 155 kt at a 260 kt target | 100 | **200** | 1,400 | **1,400** |
| Both at 400 kt | 100 | **500** | 1,750 | **1,750** |

(The radius jet also hits a crossing target inside 300 ft, with either fuse.) A copy to fly is on branch `late-missile-fuse`, with the fuse time on F1's Missile page. All 1,059 tests pass.

## 2. A burner costs little with a missile on the way (1v1)

A hot jet feeds the lock of a missile flying at it. Feeding it two or three times as fast took 9 to 25 points off the rate jet in 1v1 against the earlier radius jet bots. In 2v2 it ran from 11 points off to 3 points on.

**Not now:** 1v1 already leans to the radius jet with the newest bots, and this would push it further. It also weakens your rule that 60 flares beat almost any missile, for a jet on a hot burner (worked out, not flown). Keep it in reserve in case the rate jet pulls ahead in 1v1 again.

## 3. A last rate jet that runs (old game)

It outran two radius jets until the SAM sites decided the fight. SAM sites that hunt a running jet took 2v2 from 68 to 62, within chance, and halved the longest fights. Newer bots hardly ever reach the SAM sites, so there is little to fix now.

## Not fixed: two-circle

The goal is 70 or more. **The bots seem to matter more here than the rules.** The bots from the start of tonight's training (rate-a1 v radius-a1) reach it in today's game: 72 two-circle and 25 one-circle, with 68 of 100 wins for the rate jet in 1v1. Against the radius jet bots trained since, the same rate jet bots get 13 to 21.

Part of it is how the newer radius jet bots come into the first pass: wide and high, about 35 degrees off. With the old straight pass put back into the newest set, two-circle went from 31 to 49 v rate-g2 and from 14 to 30 v rate-a1, but not v rate-g3 (48 and 41). So the rate jet's bots need an answer to that pass before a rule is blamed.

Tried without a clear gain with both rate sets: cheaper turns or more g for the rate jet, costlier turns or more stall drag for the radius jet, a lower start. A higher start (16,400 ft) cut it, 48 to 27 and 31 to 16. One-circle meets its goal in most pairings, not all.

## Tried and dropped

- **Lock rate, aspect limit and launch push, the numbers you let us tune:** none clearly evened the wins, so they stay as they are.
- **More drag near the speed of sound, both jets:** 2v2 78 to 55 with early bots, then 78 to 85 with later ones.
- **A slower missile motor:** 80 to 83 in one count.
- **Wider, nearer or slower starts; longer-reaching flares; missiles that lose lock sooner in a turn:** no clear help in 2v2.

## How far to trust this

- Which bots meet moves the numbers more than most rules do. The size of the drop repeats better than where it lands.
- The bots trained on the game as it is, and may find ways around a new rule.
- No person has flown the later fuse.

All counts: branch `balance-mechanics`, `tools/Arena/circle/mech/grid-night.txt`. To repeat: `TRIAL="Missile.ArmTime=1.75"`.
