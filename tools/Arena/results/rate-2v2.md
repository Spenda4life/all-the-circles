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
