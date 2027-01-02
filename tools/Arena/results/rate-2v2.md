# The rate pair in 2v2, attack and defense numbers (branch rate-2v2-train, 2027-01-01)

Tool: `circle/judge.py FROM SEEDS SET...` (each set's rate pair v fixed radius pairs, same seeds; wins and two-circle gains pooled; `FOES` names the foes). Training: `ARENA_GAIN=0.6` counts two-circle gains beside the win.

## On the old pull (BOT_BEST_TURN=3): doesn't carry over
Six radius pairs (start-xr, R22, G20, G17, G15, G13n), 300 fights a set, seeds 930000000: wins / two-circle gains / one-circle gains.
- start 82.0 ±4.3 / 52.0 / 32.1. TRX-a1 (Tail, Ahead, TailPick, Cash; 45 min) 89.7 ±3.4 / 65.6 / 34.5. TRX-a2 (plain and team numbers from a1; 46 min) 88.7 / 65.8 / 39.5.
- TRX-a3 = the average of a1 and a2: 92.0 ±3.1 / 65.2 / 37.9, but it was made and counted on the seeds that showed a2's faults. Never counted on a third set.
- First set of seeds (920000000): start 83.0 / 51.2, a1 87.3 / 65.9.
- Against it: fights last longer (median v start-xr 155 -> 207 s, v G15 194 -> 245 s), and the rate jets spent MORE time with an enemy behind them (v start-xr 19 -> 26%, v G15 17 -> 39%). V G15 about a fifth of the start's and a1's kills were SAM sites.
- A third run (trx3.spec) was stopped in its 58 minutes when the pull changed; nothing kept.

## On the gates of PR 337 (BOT_GATES=1), before the burner fix: short look, to be redone
Four radius pairs (start + txr-team, start-xr, G20, G15), 200 fights a set, seeds 950000000:
- start 82.5 ±5.3 / 35.0 / 38.7; start + trx-tail (cold engine) 81.5 ±5.4 / 35.8 / 42.1; TRX-a3 + trx-tail 60.5 ±6.8 / 46.2 / 36.6 (34 of 100 v G20).
- So the old training loses here, the cold engine shows no gain, and the rate pair's two-circle share is far lower than on the old pull.

## On the gates with the burner fix (BOT_GATES=1)
Four radius pairs (start-xr, R22, G20, G15), 160 fights a set, seeds 960000000, wins / two-circle / one-circle gains:
start 86.9 ±5.2 / 56.5 ±3.7 / 39.2; + trx-tail (cold engine) 87.8 ±5.1 / 47.5 / 46.8; + TRX.GateCool 1.3 73.8 ±6.8 / 44.5 / 35.6; GateCool 2 85.6 ±5.4 / 46.1 / 36.3. Neither taken; training starts from start.txt.

TRX-b1 (trx-b1.spec: Tail, Ahead, TailPick and Cash numbers, 57 min, ARENA_GAIN 0.6, ARENA_POS 0.3), six radius pairs, 300 fresh fights a set, seeds 970000000, wins / two-circle / one-circle: start 91.3 ±3.2 / 54.8 ±2.6 / 39.5; TRX-b1 90.3 ±3.3 / 55.1 ±2.5 / 40.9. No gain, not taken: start.txt stays the best rate pair.
One number at a time on start.txt, 160 fights each, seeds 960000000, four radius pairs (start there 86.9 ±5.2 / 56.5 ±3.7 / 39.2):
OwnSpeedRate 285 89.4 / 50.6 / 37.8; 380 88.8 / 55.3 / 40.1; OwnHighRate 2000 88.1 / 53.9 / 34.6; TRX.WCircle 1 87.5 / 44.4 / 30.1, 3 86.2 / 38.5 / 32.8; TRX.SpeedWant 1.0 84.4 / 49.2 / 37.8, 1.45 91.9 / 50.6 / 37.7; TRX.WSpeed 5 93.8 ±3.8 / 54.1 / 40.1; TRX.TeamSort 4 88.2 / 50.8 / 38.3; TRX.MergeWant 1 87.5 / 58.1 / 38.7.
Nothing proven (best of ten, seen once); wanting two circles (WCircle) gives more of them and a smaller share of each.

## Draws and SAM endings left out (ARENA_CLEAN=1), 2027-01-02's new rule, code of ce2359d
Rate-best-2v2 = start.txt + TRX.WSpeed 5. Wins / two-circle / one-circle, same fresh seeds.
- Six radius pairs (radius-best, foe-low, R22, G20, G17, G15), seeds 980000000, 300 flown: start 89.4 ±3.6 / 55.0 ±2.9 / 41.6, left out 26; WSpeed 5 92.4 ±3.1 / 57.7 ±2.9 / 42.1, left out 25.
- Radius-best alone, seeds 985000000, 200 flown: start 83.1 ±5.6 / 56.0 ±3.9 / 45.0, left out 28; WSpeed 5 87.4 ±4.9 / 59.0 ±3.7 / 49.0, left out 26. Lost to the gun from behind 27 -> 8.
- Both together, wins 87.0 of 446 against 90.4 of 449: +3.4 ±4.2, so likely but not proven. It was picked as the best of ten on other seeds (960000000).
Then on hold as the radius pair's opponent.

## Night of 2027-01-02, the new lock and missile (ARENA_CLEAN=1)
- Rounds of all TRX numbers from rate-a2: 89.9 ±3.6 v its start's 88.5 ±3.9 on a second set of 300 v radius-a1, and 83 v 88 on radius-t1 and x1. Top 24 numbers again v three foes: 87.9 v 83.0 there, 65.9 v 67.6 v radius-p1. None kept.
- rate-pair-lt (lead and trail) checked: 94.0 ±3.3 of 199 v rate-g1's 84.0 ±5.1, v radius-t3 and radius-g1.
- Radius pair's answer: night/radius-pair-w1.txt, counts in its first line. Small looks (80 to 100 fights) v rate-pair-lt: radius-t3 4 and 11; trail 1.5 / 2.2 / 3 / 4.5 / 6 km 22 / 25 / 24 / 25 / 25; 3 / 5 / 8 km apart 21 / 21 to 25 / 13; 5 km apart and 3 km trail 31; the second 2 km higher 5, with trail 5; faster or slower in 6.
- TRX round from rate-g2 v radius-g2 (201 numbers, 4,000 fights, seeds 66000000), step 0.22: 83.5 v 75.8 of 600 each (998000000 and 999000000). Against radius-g4 rate-g3 is better, 83.3 ±4.7 v 72.5 ±5.6 of 240, and the same changes on top of rate-g3 give 77.5. Dropped.
- TXR round from radius-g5 v rate-g3, g2 and pair-lt, judged on the panel (rate-g2, g3, pair-lt, t3). Fit on 5,200 fights: 35.0 v 35.3 of 480, nothing. Fit on 12,800 (four machines): step 0.1 / 0.2 / 0.3 42.5 / 42.5 / 40.0 v 31.9 of 320 (995000000), then 37.9 / 38.3 v 35.3 of 480 (994000000). Step 0.2 kept as night/radius-pair-n1.txt.
- TXR round 2 from radius-pair-n1 v rate-pair-w1, g2, pair-lt, t3 (13,300 fights of three machines), panel rate-g2, g3, g4, pair-lt, t3: step 0.1 / 0.2 43.7 / 41.5 v 35.0 of 300 (993000000), then 43.1 / 45.2 v 36.8 of 500 (992000000). Step 0.2 kept as night/radius-pair-n2.txt: 43.8 v 36.1 of 800.
- TXR round 3 from radius-pair-n2 v rate-g5, g3, g2, t3 (14,400 fights of three machines), panel of six: step 0.1 / 0.2 46.4 / 47.8 v 39.5 of 360 (991000000), then 41.3 / 44.4 v 41.1 of 480 (990000000). Step 0.2 kept as night/radius-pair-n3.txt: 45.8 v 40.4 of 840, a smaller and less certain gain than rounds 1 and 2.
- Radius-g13 (today's rules, panel of six, 988000000) with the way-in numbers of radius-pair-n3 (speed 258, 3,488 m aside, 5,522 m apart, 3,120 m behind): 42.2 v 40.6 of 480, no difference.
- Trial rule of 104 flares and ArmTime 1.75, TXR round from radius-g11 v rate-g6 and g3 (14,000 fights of two machines), v rate-g3, g5, g6, pair-lt: step 0.1 / 0.2 58.8 / 58.3 v 55.4 of 240 (989000000); on top of radius-g13 61.5 / 62.5 v 65.3 of 320 (987000000). Dropped. rule-radius-pair-1 there 59.1, with the high way in 63.5.
- TXR round from radius-g13 under the fuse alone (ArmTime 1.75; 12,500 fights of three machines v rate-g7, g6, g3), step 0.2. Under the fuse, v rate-g7, g6, g3, pair-lt: step 0.1 / 0.2 56.9 / 60.3 v 55.0 of 320, then 0.2 58.5 v 54.0 of 480. On today's rules 48.5 v 35.2 of 400 and, with rate-g5, 47.4 v 33.8 of 500. Kept as night/radius-pair-n4.txt.
