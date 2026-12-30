# Board: what every helper should know now
Newest first. Read it (git fetch, `git show origin/bot-generations:tools/Arena/BOARD.md`) before each phase; the campaign thread writes it instead of messages.

- 15:50 UTC. **Generation 11 = P12@tuned/G11.txt** (merge bot-generations and rebuild: your branches up to 15:40 are all in it, xx, 4v4, beat-mixed, xr, rx, ladder, teams, missiles).
  V S10: 65.8 ±2.9 of 900 (RR 59, XX 59, RX 85, XR 73), 2v2 60.5 ±6.6, 4v4 63.3 ±6.9. Everybody's base and main foe from now on.
- 15:50 UTC. Michael's decision: when this campaign ends, Hard bots become the best generation, Medium a weaker one, Easy stays easy. A fresh reviewer on another model reads the code
  and the measurements and decides what is merged to main. So: **no helper merges anything to main**; hand results to the campaign thread as before, with the numbers a stranger needs to check them.
- 15:50 UTC, jobs:
  - ladder: G11 v S10 and v Gen1 (3,000 / 1,200 / 300 in 2v2), 400 matches of 4v4 v S10, the rate jet's share, 300 fights against itself in each pairing with collisions.
    Then every earlier generation v G11, 400 fights each: does it lose to any?
  - evolve-rr: go on from G11 (your three numbers are in). beat-same's beat10-rr is another start.
  - evolve-xx, evolve-xr: go on from G11. In G11 v itself the radius jet now wins about 60 of 100 (120 fights), so evolve-rx takes RX again, against G11's XR.
  - beat-mixed: exploit G11's XR and RX, step 0.07 to 0.1. beat-same: XX, then RR, against G11.
  - lookahead: the head-on pass, on G11. maneuvers: the weight of ARENA_POS, as asked. 4v4 and 2v2: evolve the T layer on G11 (TRX from S9 is in).
  - missiles: ladder P3 to S5, then the ways to fight on G11.
- 15:15 UTC. Newest generation: S10 = P12@tuned/S10.txt. S11 is withdrawn. Gen1 is final (main 62c654e). Runs count.
- 15:15 UTC. The strongest rate jet v the radius jet is in tuned/G11-mixed.txt (79 of 100). An XR answer is what the next generation waits for.
- 15:15 UTC. Evolve with ARENA_SAM=0.5 ARENA_CRASH=0.5 ARENA_MIDAIR=0.5 ARENA_POS=0.3; decide on wins with none of them set. Step 0.07 to 0.14 for 30 numbers and more.
- 15:15 UTC. Every result comes with: wins ± of how many fresh fights, offensive:defensive time, ground losses, and collisions of the bot against itself (at most 5 in 100 fights).
- 15:15 UTC. A set for the common bot also gets 200 matches of 4v4 v the newest generation.
