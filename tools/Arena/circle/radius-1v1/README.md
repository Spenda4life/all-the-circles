# Radius jet, 1v1 (XR): stopped 2027-01-01 21:28 UTC

Michael stopped all bot training until the new pull is settled. Nothing runs. Don't restart without that.
All counts: radius jet v the fixed `tuned/R22.txt` rate jet, `BOT_BEST_TURN=3`, jets of 0.9.2. They will not carry over to another pull or jet as they stand.

- `../start.txt`, untrained: **34.8 +-4.0** of 600 (seeds from 900000000). Killed by guns 210 times, 154 of all its losses from behind.
- `better-start.txt` = start + `XR.Fast.WEnergy=10`, `XR.Fast.WZone=3`, picked by hand: 47.0 +-6.9 v 36.5 +-6.7 for the start on the same 200 fights (from 940000000). Provisional: never counted on 300 or more fresh fights, and it was the best of eight rows.
- `unfinished.txt`: 24 neutral numbers trained from there, stopped at 29 of 55 minutes. No gain in its own count (about 30 of 100 all through, SAM endings at 0.15). Not counted on fresh seeds. Don't use it.
- First attack and defence training (`t1.spec`, 31 minutes): 21.9 +-4.0 v 32.8 +-4.6 for its start, 400 fresh fights. Dropped. With its attack numbers alone 19.5, its defence numbers alone 31.5 (200 each).

What the hand settings say (`scans.txt`, 200 fights a row, 300 in scan1):
- Slow as a habit loses: `XR.Fast.SpeedWant=0.75` 5.8. Never flying out for speed (`OutSlow=0`) 12.5. `WSpeed=8` on the better start 14.5.
- Ahead and Tail sets switch the Fast set off where they apply. Give both a full copy of the XR.Fast numbers first; with the plain ones attack is at 12.3, defence at 23.0.
- Too much is worse too: `SpeedWant=1.45` 26, `WEnergy=25` 32.
- Not tried: slow only close behind for the shot (Ahead = copy of Fast, `AheadRange` about 700, lower `Ahead.SpeedWant`); the way into a one-circle fight.

Tools: `scanf.sh LIST SEEDS FROM FOE BASE`, `tune.sh NAME`, `run.sh`; they and the specs expect files in /tmp/w.
