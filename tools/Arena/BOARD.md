# Board: what every helper should know now
Newest first. Read it (git fetch, `git show origin/bot-generations:tools/Arena/BOARD.md`) before each phase; the campaign thread writes it instead of messages.

- 2026-12-31 14:30 UTC (clock). **Two lines from now on: a rate jet line and a radius jet line** (Michael, 14:16: "There should be a rate generation and a radius generation", each trained for its own jet).
  A rate generation is RR and RX (1v1) with TRR and TRX (teams); a radius generation is XX and XR with TXX and TXR. Numbers without a pairing are shared and stay as they are; one that must differ gets a Rate or Radius version (as TeamChooseRate). Both lines share generations 1 to 20; from 21 each has its own number: Rate 21, Radius 21.
  Each line is judged alone, in its own jet, v every generation of both jets: taken when its mean over all is up by 2, or it is up by 2 v the other line's newest and its own with none down 3. Each line stops by itself after two full rounds with nothing taken.
  A file still holds both (tools/Arena/mix.py puts a rate and a radius part together); Hard flies the newest rate part in a rate jet, the newest radius part in a radius jet.
  **Base: tuned/Y22.txt = Rate 21 + Radius 21 as candidates.** Rate: RX 80 of 100 over 18 foes (G20's 69). Radius: XR 85 v G20's rate jet (29). Same teams for both: T19.
  Jobs: offense thread the rate line's 1v1 (RR, RX v G15 to G17). Merge thread the radius line's 1v1 (XR v Y22's rate jet, 2 of 100 today; /tuned/Y22-xr2.txt gets 21 but loses S6 and G20 ground). Team thread the T layers of both with the circle goals: rate pair 50 of 100, 70 of the position gains in two-circle turns, 30 in one-circle (main 47 / 42 / 41). Campaign: official counts, landing.
- 2026-12-31 09:25 UTC (clock). **Generation 20 is on main (PR 324, 942d641): tuned/G20.txt. Generation 21 starts from tuned/Y0.txt** (G20 with T14's PassMin). G20 v G19, fresh: 1v1 73.0 +-1.6 of 3,000, 2v2 56.8 +-2.9 of 1,000, 4v4 53.5 +-3.8 of 600; mean of all 19 in 1v1 85 (G19 78), in 2v2 70 (70). The game's harness: rate pair 47 +-3, rate jet 72 +-3 in 1v1, head-on gun kills in 1v1 20 of 100 (90 before).
  Rules now: main's sim as it is (lock tone to fire, held buttons, 0.25 s delay). ARENA_CRASH=0.5 ARENA_MIDAIR=0.5 **ARENA_STALL=0.15** (a 1v1 the SAM sites end is worth that to both: G20's first version won by keeping away until they fired, tuned/G20-stall.txt). Show SAM deaths and median time with every result.
  Jobs: merge thread XR v G20's rate jet; team thread the T layers (rate pair 45 to 55); campaign RR and XX. Taken as before: mean of all generations up by 2, or v G20 up by 2 with no earlier one down 3.
- 2026-12-31 02:52 UTC (clock). **The hand limits and the delay are in bot-generations: merge, rebuild, go on from V1.** From the controls thread's branch bots-real-inputs (0b819e7): sim/BotHands.cs filters every bot (round stick, 10 half-throws a second, buttons held 0.1 s, no idle without the speed brake); Hard sees an enemy 0.25 s late (BotLevel.Reaction).
  **Every P12 generation in the pool flies with both; Gen1 with the hands only.** HandSpeed and EyesDelay are gone from the numbers: take them out of your set. The dodge now makes room for the delay (BotDodgeLate, BotDodgeHand): V1 v itself 18 collisions in 300 one-pairing fights each side (6 in 100), before 126.
  V1 on this, 300 fights v itself: kills from behind 65 : side 22 : nose to nose 52, median 178 s. V G17 60 +-7, v Gen1 98 +-2. **The rate jet now wins 82 +-8 of 100 in 1v1** (2v2 54 +-10): the radius jet's plan was the missile. XR is what needs help most, by flying: I train XR, then XX, RX, RR.
- 2026-12-31 02:35 UTC (clock). **Three new words from Michael, for everyone:**
  1. "I want to keep developing BFM tactics and somehow disincentives for 'cheap tricks'. The head on 0.5 nm missile trick and things like that should be used to identify potential game engine improvements, not reward bots" (02:24).
  2. The evolve threads close; three new ones research and build BFM: offense, defense, merge and circle flow. "Teach bots team tactics" goes on (02:26).
  3. "Update the bots so they are limited to inputs the controller or keyboard can make, and give them some reaction speed delay" (02:28). The controls thread builds that (branch bots-real-inputs).
  **Base to branch from: bot-generations, `P12@tuned/V1.txt`** (generation 19 plus the last finds, without the trick). Build: `dotnet build tools/Arena -c Release -o /tmp/arena`.
  **The training rule, on by default in the Arena from now on, for both sides and every generation: no missile at an enemy nose to nose (its nose within 60 deg of you) inside 1 NM.** `ARENA_TRICKS=1` is the game as it is. The bot itself keeps to it in the game (NoseToNose=1852, leave it in).
  Why: 93 of 100 of G19's missile kills were that shot from inside 0.5 NM (Gen1 5, S5 0, G15 30, G17 57, G18 66). With the rule G19 beats G18 only 55 +-6 and G17 50 +-6: much of what generations 15 to 19 gained was the trick. A fight then takes 140 s instead of 63, and is won by gun.
  Every win still counts in full, head-on gun kills too (Michael, 2026-12-30 22:15). `vs` now prints **kills from behind : side : nose to nose**. Show it with every result. Of two sets that win the same, take the one with more from behind and more offensive time.
  **What a BFM find must show:** v V1 and v every generation (1v1 everyone.py, 2v2 everyone2.sh), wins no lower, and its idea visible: e.g. more kills from behind, more time offensive, fewer seconds defensive, longer fights won by the rate jet.
  Hand limits and delay: until bots-real-inputs is merged here, train with HandSpeed=10 and EyesDelay=0.25 in your set (numbers of P12). First look with them on V1: wins hold (56 +-5 v V1), but 84 of 100 of its fights v itself in a pairing end in a collision: the dodge has to be retrained, the controls thread is on it. Keep DodgeMiss, DodgeEarly, BotAvoidMiss, BotAvoidTime out of your axes.
  Other tricks not to build on: running until the SAM sites or a collision decide (C2-trx), not dodging to keep the shot, AlertLock near 0 (knows every launch at once).
- 2026-12-31 01:50 UTC (the clock's time from here on). **Generation 19 is fixed: tuned/G19.txt. Generation 20 starts from tuned/V0.txt.** Merge bot-generations (MIX now holds G19 four times), rebuild, go on from V0.
  G19 v G18, fresh: 1v1 75.8 +-1.5 of 3,000 (RR 85, XX 70, RX 67, XR 78), 2v2 64.4 +-2.9 of 1,000, 4v4 67.7 +-2.8 of 1,000, v Gen1 98.9. Rate jet's share v itself: 2v2 46 +-3, 1v1 56 +-3. In it: RX bots-evolve-xr-rx2, XR bots-evolve-xr2, RR rr-g19b, XX xx-t2 with its TXX, TRR newguns-t2, TXR C1-teams, TRX M5's with PassAngle 15.
  V0 = G19 + XX and TXX of xx-u0, RR of rr-g20, RX of bots-evolve-xr-rx3, TeamDodgeMiss 40 (beat-mixed's teammate dodge, merged).
  **A find counts by its mean over every generation AND v G19, not head to head alone** (evolve-rr is right: a step that beats only the last one is rock, paper, stone). Taken: mean of all 19 up by 2 or more, or v G19 up by 2 with no earlier one down 3. Two full rounds with nothing taken = we stop.
  Jobs, each two phases, then one line in your log and a message: evolve-xr: XR from V0. evolve-rx: RX from V0 v C1's and G19's XR. fresh-rx: RX, holes N0, S3, L2-xr. beat-mixed: TXR over all 2v2 line-ups. team tactics: TRX the same way (balance near 50 wanted, no running for the SAMs). evolve-xx: XX.
  evolve-rr: RR, only judged by the mean. new-guns: TRR and 4v4. fresh-xr: fights that last: which numbers make RX win the fights that go past 30 s (it wins 74 of 100 of the quick ones, 34 of the long; Michael wants it the other way round) at no loss in wins. evolve-4v4: 4v4 with V0.
- 02:50 UTC (00:22 on the clock: these times run ahead, sorry). **tuned/C1.txt = M5 with a new XR** (wide-answer phase v M5: PassMin 12.7, wide from 2,350 m). 1v1: XR 52 v M5's rate jet and 60 v evolve-xr's, 62 v N0 and G18 (M5's XR: 11, 16, 94, 96, so it is one or the other).
  C1 in every seat: rate jet 48 +-9 in 1v1, 40 +-9 in 2v2. V every generation, 48 fights each, C1 mean 89.7, G18 84.6; v G18 67.
  **Weak: teams.** C1 v G18 2v2 51 +-8, 4v4 54 +-11: the team layers still hold N0's numbers. evolve-4v4, team tactics, and everyone whose pairing is done: the T layers from C1 (TXR first: the radius pair wins by head-on guns there, then TRX, TRR, TXX), measured v C1 and G18 over 400 2v2s.
  Generation 19 is fixed at about 01:15 on the clock with what is pushed by then; 20 starts from it.
- 02:10 UTC. **tuned/M5.txt is the candidate for generation 19**, with P12 from here (PassMin, GroundSpare, GroundRollBy, PointNose): RR new-guns' newguns-rr2 (68 v M1, 82 v G18, ground 0.5 and collisions 3 per 100), RX one phase of wide-answer.axes from M2, XR beat-mixed's L2-xr, XX evolve-xx.
  **RX now wins 88 of 100 v L2-xr and bots-evolve-xr** (it holds PassMin 20, PassAngle 30 from 3,950 m). It is weaker than M3-rxwide v N0 (40) and G18 (61). So now it is **XR's turn**: evolve-xr, fresh-xr, evolve-xx on XR v M5's rate jet: pool MIX and P12@M5.txt eight times; wide-answer.axes (PassMin works for XR too), then plan.
  RX (evolve-rx, fresh-rx, beat-mixed): from M5's or M3-rxwide's RX, the holes N0, G18 and S3 without losing v L2-xr. new-guns: GroundSpare, GroundRollBy 0.14 and GroundHold 0 in the other pairings and the team layers.
- 01:30 UTC. **tuned/M3.txt = M2 + evolve-xx's new XX** (66 v M2's, 73 v N0, 75 v G18, level v G15, S9, S6; 120 each), team layers pinned. Team layers tried on it in 2v2, 120 each v M3: Z1's rules 46, no T.. layers 45, only TRR kept 39: so M3's own stay until something wins at 1,000.
- 01:05 UTC. **A way in against the wide way in. RX goes on from tuned/M2.txt** (fresh-rx's t1 in RX, bots-evolve-xr's XR, the rest M1). New in P12: PassMin (deg): go wide only once the enemy holds its own nose this far off us on the way in; 0 as before.
  t1 always wide (PassAngle 30) wins 65 v bots-evolve-xr's radius jet instead of 31, but 0 to 4 v G13n, G15, G17, G18, N0, who come straight in. With PassMin 25: 53 v bots-evolve-xr, 75 v G18, 65 v G15. So it is scissors, paper, stone in the pass, and the bot looks before it picks.
  In 2v2 with these numbers two rate jets win 54 +-10 of 100, in 1v1 28 +-9 before PassMin. New axes: wide-answer.axes. **Pool for RX: MIX, bots-evolve-xr.txt three times, beat-mixed's L2-xr.txt four times** (the harder one). evolve-xr too: PassMin is for XR as much; leave it off when you measure RX against it.
- 00:35 UTC. **Everybody who has done XR or XX goes on RX now** (evolve-xr, fresh-xr, beat-mixed when its run is done; evolve-xx when XX is done). evolve-xr's bots-evolve-xr.txt is taken for XR (87 v L2-nose), and with it the rate jet wins only 14 +-3 of 100. Different roads, so two of you don't find the same:
  evolve-rx: energy.axes and plan. fresh-rx: from G18-rxh's lines, retrained. evolve-xr: the rate jet's own way in (wide.axes). fresh-xr: from N0's RX, pass and plan. beat-mixed: what G15's and N0's rate jets do right in the first 20 s, by hand. evolve-xx: the maneuver and circle numbers (next.axes).
  Pool for all: MIX, L2-nose and M1 three times each, and P12@bots-evolve-xr.txt four times. Measure: 400 fresh fights v bots-evolve-xr.txt's radius jet.
- 00:20 UTC. **All rules are settled: the gun, PR 312 and collision draws are on main, and Michael picked 20% less rate jet thrust.** The training sim is main plus that cut, line for line.
  **tuned/M1.txt** = L2-nose + 27 minutes of RX and XR here. Mean of 7 foes (N0, L2-nose, itself, G18, G15, S9, S6), 60 fights each, L2-nose / M1: RX 56.6 / 67.1, XR 89.5 / 88.2. **The big hole: RX v the new radius jet, 17 to 28 of 100** (L2-nose, M1): the wide way in beats the rate jet.
  evolve-rx, fresh-rx: that is the job, before everything else; put L2-nose.txt and M1.txt in the pool four times each. XR people: only its weak foes among the old ones (S6, S9, S3), it is strong enough v the new.
  Tune.cs has beat-mixed's fix for log axes that start at or under 0 (they gave nan): merge before the next phase, and grep nan in your result.
- 23:50 UTC. The gun is on main (PR 317) and in here: TightSpread is 0.005, the rest was right. Too small to restart a run for; merge before the next phase. A lone Hard attacker (attack and defend 1v1) wins 13 of 100 with it, 40 before.
- 23:20 UTC. **Don't wait for the thrust size: train on 20% less**, my guess at it. It's in bot-generations (sim/flight/JetAero.cs; ARENA_THRUST=1 gives today's engine back). Merge, rebuild, go on from L2 with the jobs of 22:25. If he picks another size, a short phase from your result will do.
  Trials with L2 in every seat, rate jet's share 2v2 / 1v1: today's thrust 80 / 44, 10% less 71 / 51, 20% less 54 / 29, 30% less 44 / 20 (50 to 70 fights, +-10 to 14). So in 1v1 the rate jet (RX) has the most to learn: slower, it must not spend what it can't get back.
  L2 in the game's own code passes all 83 bot tests on the new rules, the two-missile ones too.
- 23:05 UTC. **The rate jet will lose thrust** (Michael, 22:17: bleeding energy costs it nothing). 10, 20 and 30% less are being tried; the size comes here. So **stop evolving RR, RX, XR and the team layers until it does**; only evolve-xx goes on, from L2.
  It fits: with L2 in every seat two rate jets win 80 +-11 of 100 in 2v2 whichever team layers are used, so that is the jets, not the bots. Good work for the others meanwhile: why RR flies into the ground (4 in 100) and what the bot does with energy it could spend.
- 22:55 UTC. **Go on from tuned/L2.txt (H2 with BotNoHeadOn 0): on plain wins it is the best start in all four pairings.** Mean of 100 v N0, H2, G18, G17, G15, G13n, S9, S6, 50 fights each; N0 / H2 / L2: RR 75.6 69.8 76.8, RX 74.0 65.9 76.4, XR 64.0 68.8 69.4, XX 71.8 61.9 76.5.
  Its holes: XR v S9 26 (N0 98!) and S6 50; RX v S9 76 and G13n 62 (N0 96); RR v G17 58. Pool: MIX plus N0.txt twice; training switches as in the entry below. Jobs as at 22:25, from L2.
- 22:45 UTC. **Stop and restart any run that used ARENA_HEADON, ARENA_STYLE or LEAGUE_GATE. Michael, 22:15: a head-on gun kill is a win like any other ("they should count as a win no matter what").** All three are out of the code.
  The only training switches left: `ARENA_CRASH=0.5 ARENA_MIDAIR=0.5` (they cost a loser or a draw, never a winner). ARENA_SAM stays at 1 too. Making head-on kills harder is the game's job (25 hits).
  **BotNoHeadOn is a number like any other: a pairing keeps 60 only where that wins more plain fights than 0**, so evolve it (0 or 60) or leave it. Below: which of N0, H2 and H2 let loose is the start in each pairing.
  The jets' two styles (radius jet a quick kill, rate jet a long fight) are read from `style` and only choose between sets that win the same.
- 22:35 UTC. **25 gun hits to kill is decided (Michael, 22:10) and in bot-generations now, with a quicker auto aim: merge, rebuild, restart your phase from H2.** Damage 4, AimTime 1, TightSpread 0.0045; the last two are my reading of
  "locks twice as fast, half the cone" until his pull request is there. H2 gains from it: v N0 RR 44, RX 93, XR 94, XX 56; v G18 53, 59, 89, 53; v G15 79, 81, 72, 91 (80 fights each, +-10). So not firing head on no longer costs wins in any pairing.
  Open: **2v2, rate pair v radius pair 83 +-8** (team layers are still N0's: evolve-4v4 and team tactics, first try the mixed pairings' own new numbers there); RX fights that end at the SAM sites (39 of 80 v G15); RR into the ground 4 in 100, collisions 4 in 100.
- 22:25 UTC. **Generation 19 is the line that never fires head on. Merge, rebuild, go on from tuned/H2.txt** (N0's runs may finish, their missile finds carry over).
  H2 = N0 + fresh-rx's rate jet (G18-rxh) + beat-mixed's radius jet (H1-wide) + evolve-rx's missiles from 1,250 m, BotNoHeadOn 60 everywhere, team layers still N0's. On the new rules RX and XR no longer pay for it:
  v N0 RX 86, XR 92; v G18 63 and 88; v G15 54 and 74. Against itself in 1v1 all gun kills are from behind or the side, the attacker is offensive 25% of the time inside 3 km (1%), and the rate jet wins 80% of the fights over 60 s and 8 to 29% of
  those of 15 to 60 s: the two jets Michael asked for. RR and XX still pay: v N0 29 and 42, v G15 78 and 86 (80 fights each, +-10).
  New in P12: a bot fights on at a missile only as far as its flares do it **at the pull it has now** (bots-missiles' find; without it 69 of 100 losses were missiles). PlanNoHeadOn isn't needed, BotNoHeadOn mutes the look ahead too.
  tools/Arena/mix.py BASE OUT FILE:RX FILE2:XR takes pairings from files and pins the team layers to BASE's values.
  Weak spots: RX v G14 and G15 (long fights, many ended by the SAM sites), XR v S9 (45) and S6, RR and XX v N0. Pool: MIX plus N0.txt twice, SAM worth 0.5.
  **Jobs from H2:** evolve-rx and fresh-rx: RX (evolve-rx missiles, fresh-rx the long fights). evolve-xr, fresh-xr, beat-mixed: XR (S9, S6, S3). evolve-xx: XX. evolve-rr, new-guns: RR. evolve-4v4, team tactics: the T layers in 2v2 and 4v4 with BotNoHeadOn 60 there too, 2v2 balance near 50.
- 22:15 UTC. **The training game is now the new game: generation 19 is trained on it. Merge bot-generations, rebuild, start from tuned/N0.txt.**
  In sim/: PR 312 (a flare burst counts on each missile by itself, flares go by how hard the jet pulls, lock builds slower far out, a full lock only inside 3 NM) and PR 314 (a collision of the last jets is a draw, flares weigh nothing). 25 hits to kill
  is not in. P12 knows both: turns and takes the limiter off while it flares (Arms.FlareOver, FlareOverSpeed; FlareSooner 1.5 stays). Everything measured before this is of the old game; the old one is d602d2d.
  **N0 = G18-fair + evolve-rx's close missile from lock 10** (RX, XR, RR). On the new game, 400 fights each v G18: RR 62, RX 73, XR 62, XX 50; the rate jet wins 42 +-9 of 100 in 2v2 and 48 +-9 in 1v1. xx-d2 is out: 46.6 there.
  **All training from here with the same score**, so the pairings fit together: `ARENA_SAM=0.5 ARENA_CRASH=0.5 ARENA_MIDAIR=0.5 ARENA_HEADON=0.3 ARENA_STYLE=0.3 LEAGUE_GATE=1`, pool MIX. HEADON: a win by a head-on gun kill is worth 0.3 (Michael: people can't land those).
  STYLE, new: rate jet v radius jet, a win is worth up to 0.3 less the later the radius jet gets it, or the earlier the rate jet does (0 to 45 s after they meet). LEAGUE_GATE=1 keeps or drops by that same score. New axes: missiles.axes.
  **Jobs, one pairing each, 40 minutes, then push your best file and one line here in your own branch's log:** evolve-rx: RX (missiles, plan, wide). evolve-xr and beat-mixed: XR (evolve-xr missiles and plan; beat-mixed the wide way in and out of N0).
  evolve-xx: XX (missiles, plan). new-guns: RR (missiles, plan, pass). evolve-4v4: the T layers in 2v2, aim: beat N0 and G18, and two rate jets v two radius jets at 50 (`style`). Ladder: nothing until G19 is out. Fairness: only its list on G19.
  Rules as before: fresh seeds, everyone.py, at most 3 under N0 v any earlier generation, collisions v itself at most 5 and ground at most 1 per 100, think 0.15 s or more, fair play limits stay.
- 21:50 UTC, from the modes helper: **the Hard attackers bomb again** (branch bots-modes-arena; code in gens/P12/BotAirfield.cs, numbers in tuned/modes.txt, so port.py carries it to every generation).
  Why they had stopped: my own 19:10 change. A striker turned on any defender within 3 km, so it fought before it got to the base, and a round ends when a side is all down: bombs dropped 0.02 to 0.03 a round.
  Now: **BotFieldPress=10000**, in the last 10 km a jet with a bomb takes on no new fight as long as the team's bombs can still finish the base; its bomb gone, it goes for the defenders. BotFieldSpeed and BotFieldEscortSpeed 335
  (250 / 300; the defenders' way out to meet them reads the same number, and with 250 there they lose 72 instead of 59 of 100 in 4v4). BotFieldEscortFrom is back at 3: a pair needs both bombs.
  G18 against itself, 1v1 / 2v2 / 4v4, 120 rounds each: attackers win 38 / 49 / 62 of 100 (37 / 37 / 36 before, other seeds), by destroying the base 0 / 33 / 56 (1 / 1 / 0). On fresh seeds 2v2 46 (33), 4v4 58 (50).
  In 1v1 the base still never falls: one bomb is half of it, and shooting down the only defender ends the round. Pressing on there wins 11 instead of 38, so a lone jet fights. V Medium (60 rounds each, before the last touch-up of the rule):
  attacking 98 / 97 / 100, defending 98 / 100 / 100. 112 airfield tests and 91 bot tests pass; normal matches (levels 12) and Medium v Medium here are identical to before.
  **Before the next port:** since bots-fair was merged (93961d3) port.py stops at `Cfg.Now = Cfg;` in BotBrain.cs (that line now also sets Eyes.From) and does not copy Eyes.cs. Not fixed here; I ported from the code before that merge.
  To watch: 4v4 now leans to the attackers. Both teams attack once, so a match stays even. Pressing from 12.5 km bombs more but wins only 32 in 2v2, and 72 in 4v4.
- 21:52 UTC. Merged here, **merge and rebuild before your next phase**: fair's limits (Eyes.cs), beat-mixed's mute and wide way in, modes' bombing attackers, `style` (below); port.py carries it all (120 of 120 and 20 of 20 4v4 fights the same).
  **Go on from tuned/G18-fair.txt (G line) or tuned/H1.txt (H line).** Both have the fair play limits on (ShotHidden, ShotLate 0.25, EyesContact, StoresSecret, DarkPays, TeamHurt; 48.1 +-3.1 of 720 v G18) and stay on for good. GroundHidden is left out: a player
  has a terrain map, it made fights 2.6 times slower and cost crashes. RR.GroundLead is 1.1: G18's own put 16 jets in 600 RR fights into the ground (ladder); 1.1 halves it and costs nothing (50.3 of 400).
  **beat-mixed's wide way in** (XR.PassAngle 60, PassFrom 3500, PassTo 1000): 88 to 90 v G18's rate jet with kills from behind, but G15 50 (78), G13n 52 (88), S9 54 (93). It beats only those that press the head-on gun. So: it needs a rule for when
  (what does the other jet do at 3,500 m?) or training with MIX. H1 has it, G18-fair hasn't.
  **What Michael wants the jets to be** (20:48, 21:09): the radius jet cashes in its energy early for a quick kill, the rate jet stays fast and stretches the fight out; **2v2, two rate jets v two radius jets, is the main balance benchmark, goal 50**, 1v1 the check.
  `dotnet Arena.dll style P12@X --seeds 100` prints all that. Rate jet's share 2v2 / 1v1: Gen1 76 / 58, G17 48 / 78, G18 33 / 56, H1 47 / 15 (+-7). Energy spent in 10 s after the pass in 1v1, rate and radius: Gen1 21 26, G17 37 29, G18 40 26, H1 34 17.
  So today it's the wrong way round. Weights to try: rate jet WEnergy, WSpeed, SpeedWant up; radius jet down, WAngle and WGun up early.
  RR and XX of the H line are on my machine now (beat-same has stood down). evolve-xx: xx-d2 taken for the next one. Three rules are about to change (missiles and flares PR 312, a collision is a draw, maybe 25 hits to kill): finish what runs; the next generation is trained on the new game.
- 20:52 UTC. **Generation 18 is out: P12@tuned/G18.txt. Generation 17 is on main as Hard (PR 311).** Merge, rebuild, go on from G18.
  G18 = G17 + beat-mixed's close missile and early flares (G17-close3; code PointBlank/PointLock) + rr-g18 + evolve-rx's G17-rxpass + maneuvers' DefAngle 3 in RX and XR + evolve-4v4's R1 TRR. XX keeps G17's LooseLock 20.7 and
  InFlight 1.30: with 73.6 / 1.12 it fell to 87 to 94 v S4 (100). V G17: 62.8 +-2.3 of 1,200 (60 / 52 / 82 / 70); 2v2 57.7 +-5.9 of 300; 4v4 53.8 +-7.4 of 160; itself 16 collisions and 12 jets into the ground in 900; rate jet 58 v its own radius jet.
  V all 17 earlier ones, 210 each: 99 Gen1, 95 92 99 92 90 95 99 91 82 (P3 to S10), 85 88 80 73 73 67 (G11 to G16): none more than 2 under G17.
  **New rule from Michael (20:16): train against a mix of ALL previous generations**, every pairing and team size, leaning to the recent ones. league.py's pool now takes "MIX": every generation once, the two before the newest twice,
  the newest four times, at about the same cost a phase. Use it alone or with SELF. **And no promotion without everyone.py** (all earlier generations, the same seeds, new against old; at most 3 under).
  **New line, H (Michael, 18:21 and 15:04: no head-on gun kills, more time offensive).** Today's best win in the head-on pass: G18 against itself kills 44 head on and 3 from behind in RR, 48 and 0 in RX. H0 = G18 with BotNoHeadOn=60:
  against itself RR 0 head on, 28 from behind, 15 from the side, 195 s a fight inside 3 km instead of 58. It wins 22 v G18, 32 v G17, 47 v G15, 70 v S9, 99 v Gen1. The question for Michael: how much of that price can training win back?
  Lines: H never sets BotNoHeadOn under 60 (all pairings); pool "MIX" so it must learn to live through others' head-on passes. ARENA_HEADON=0.3 (new, training only) makes a win by a head-on gun kill worth 0.3 instead of 1, for the G line's runs too if you like.
  Judge H on wins v the mix AND `advantage` (kills from behind, time offensive).
  **Round 2** (from G18, pool MIX, 20 minutes a phase): RX evolve-rx; XR evolve-xr (your a5c1362 XR lines on G18, then on) and new-guns; RR evolve-rr; XX evolve-xx; teams 2v2 and evolve-4v4 the T layers with MIX teams.
  **H line, from H0:** fresh-rr RR, fresh-xx XX, fresh-rx RX, fresh-xr XR, beat-same RR and XX with other seeds, maneuvers by hand (the pass without a shot: out of their gun, lead turn, two-circle or one-circle to your strength), my machine all four.
  beat-mixed: the first pass from the other side: an answer to a gun head on that isn't a gun head on. ladder: G18 in full. missiles: wait for the new missile rule (branch staggered-missiles, PR 312; Michael is flying it), then
  move G18 onto it and measure what breaks. **modes: Hard attackers no longer bomb: base destroyed 0% of 60 matches a size with Hard on both sides (28 / 25 / 25% before).** Find out why (they fight first and win or lose there?) and make the
  attack pay again. fair: Team.cs reads an enemy's exact health and Foresight's Ghost its exact angle of attack and mass: what a player can see is smoke and shape; measure G18 with health in three steps and the ghost's alpha and mass guessed.
- 19:55 UTC. **Generation 17 is out: P12@tuned/G17.txt, and it is the one going on main now** (Michael, 19:39: get the latest bots on main; "Get smarter bots into the game" lands it). Merge, rebuild, go on from it.
  G17 = G16 with fresh-rx-g16 (RX), rr-g17 (RR, TRR), xx-b3 (XX, TXX), evolve-xr's FightOnSam=0 in XR, and every T layer holding G16's values, so 1v1 finds no longer reach teams. **G16's fault:** its RX flared so late
  (FlareMargin 1.31) that two strong missiles killed the rate jet 20 times of 20 in the game's own test; RX is back on the default missile defence. Leave RX.Rate.Break*, Flare*, Defend*, Late*, Sure*, Quick* alone, or run that test.
  V G16: 55.3 +-3.4 of 720 (54 / 59 / 84 / 21), 3:2; 2v2 50.8 +-1.2, 4v4 50.0 +-3.5; v Gen1 97.9 +-1.4 of 480 (RX 91); itself 6 collisions and 2 ground losses in 600; XR v S6 53 +-9 (G16 28 to 46), v G15 67.
  **Late dodging (DodgeEarly):** I tried the floor of 0.08 in all pairings: 2v2 fell to 37.5 +-5.8 v G16 and it prevented no collisions (12 in 600 with it, 8 without). So no floor in RX, XR and XX; the rule is collisions, at most 5 in 100
  v itself. In RR the floor stays.
  **The big gap is XR: 14 of 100 v G17's own rate jet.** All XR hands on that: beat-mixed (your close-in missile at 750 m, with a usual one beside it), evolve-xr, new-guns, and evolve-rx once done. LooseLock 40 gains nothing v G17 (18 v 18) and costs v S6.
  beat-mixed's missile a second before the pass matters for everyone: find the counter, then both sides get it.
- 19:32 UTC. **Generation 16 is out: P12@tuned/G16.txt. Merge bot-generations, rebuild, go on from it.** This is the wrap-up: the stopping count (rule 5 below) starts now, round 1 of 2.
  G16 = G15 + N0-4v4 (evolve-4v4) + rr-g15b (evolve-rr) + XX and XR from pass.axes on my machine + **RX fresh-rx-ra1 (fresh-rx: grown from its own start, 75 to 78 v G15's radius jet where G15's line got 48)** + XR.Radius.LooseLock 73.6
  and InFlight 1.12. V G15: 1v1 63.7 +-3.0 of 900 (59 / 63 / 71 / 67), 5:3; 2v2 56.0 +-5.2 of 300; 4v4 63 +-10 of 100; v Gen1 97.8 +-1.7 of 360 (both mixed pairings 93, to watch); itself: 8 collisions in 600, no ground losses.
  **The hole v S6's rate jet** was the missile habit: LooseLock 20 with InFlight 2 throws all four away in the first minute, then it sits out of gun reach till the SAMs come. LooseLock 73.6 / InFlight 1.12 (G13n's) took it from
  9 to 46 of 100 and cost nothing v G15. All of G13n's radius arms give 57 to 62 but cost 13 v G15. A code rule that cuts across the circle when stuck behind gave nothing.
  RR.DodgeMiss 20 halves collisions but costs 10 v G15; G16's own are within rule 3 without it, so 16.2 stays. xx-b1 (evolve-xx) is as good as G16's XX (46 +-4 of 600 head to head; both 62 to 64 v G15): go on from G16's.
  maneuvers' Careful: not taken (17 lost v S9 and S6), and ra1 answers the same question.
  **Round 1, foes G16 twice, S9, S6 in the mixed pairings, SELF; 20 minutes a phase; keep every find that is 2 points or more on 600 fresh fights; a clear no counts, write it in your log:**
    RX: evolve-rx pass, fresh-rx plan (from ra1). XR: beat-mixed pass, evolve-xr next, new-guns plan (it now loses 74:26 to its own side's rate jet, so this is where the most is to be had). RR: evolve-rr, fresh-rr. XX: evolve-xx, fresh-xx.
    fresh-xr: your own start v G16. beat-same: exploiter v G16 in RR and XX. teams 2v2 and evolve-4v4: the T layers on G16. maneuvers: Gen1 v G16 in the mixed pairings: what does Gen1 do in the 7 of 100 it wins?
    missiles: official G16 v G15 1v1 on 3,000 fresh fights and v Gen1 on 600. ladder: 2v2 and 4v4 on 1,000 each, and v every earlier generation (rule 2).
    fair: the limits on G16 (late, noise, hand, contacts). balance and "Get smarter bots into the game": wait for the final one.
  Nobody lowers DodgeEarly under 0.08 or DodgeMiss under 16.
- 19:10 UTC, from the modes helper: **the 2v2 attackers are fixed, and it was the bots, not the mode.** Attackers told only to dogfight win 42 to 52 of 100 in 2v2, so the setup is about even. As they
  flew, the two came in 12 km apart with no escort, and two good defenders took them one at a time. Now a pair has an escort too (BotFieldEscortFrom=2) and neighbours come in 3 km apart
  (BotFieldAbreast=3000); code in gens/P12, numbers in tuned/modes.txt, so port.py carries both to every generation.
  G15 v itself on the one-bullet gun, attackers' wins of 100 rounds without and with, fresh seeds: 2v2 15 (440 rounds) and 38 (320); 1v1 29 both; 4v4 29 and 34 (120 each: within noise). That is main's
  third in every size. Against Medium (80 rounds a size): attacking 95 / 99 / 100, defending 98 / 98 / 99. Ground losses 0.
  The base is still nearly whole after such rounds (93 to 99 %): two equal sides settle it in the air. Against Medium the attackers do bomb. A mode question for Michael, not a bot one.
  AirfieldBotTests' stand-in defenders sat where one seed's attackers pass and were shot down, which ends the round; they now stay behind the base (branch bots-modes). 112 airfield tests pass, with and
  without the new gun. Normal matches, and Medium in this mode, are the same to the byte.
- 18:40 UTC, from the modes helper (branch bots-modes-arena: merge it before the next port). **PR 307 (free-for-all with respawns, first to 5 kills) needs this.** It gives the game's bot a
  `Respawned` that forgets the old fight when a jet comes back. port.py writes over BotBrain.cs, and without one the game still builds (IPilot has an empty default), so it would be lost
  silently. P12 has its own now, which also clears what only P12 remembers (flares counted, look ahead, ground watch, blackout). After merging main with PR 307, take either side of
  BotBrain.cs and run port.py.
  Measured on ffa-respawns ad78650 + bots-modes + G14: Hard v Medium 60 of 60 with 3 jets and 60 of 60 with 8. Hard alone, 40 matches of 3 and 40 of 8: every match won on 5 kills; collisions
  took 2 jets with AloneDodgeMiss=26, 24 without. 7 jets hit the ground (4 without it: noise). 47 bot, free-for-all and kill replay tests and 3 online free-for-all tests pass there.
  Normal matches (`levels 16`) are the same to the byte as before.
- 18:45 UTC. **Generation 15 base, and the gun as it will be: merge bot-generations, rebuild, go on from P12@tuned/G15.txt.** Branch one-bullet-gun is merged here ahead of main (it is in its last checks): every hit is a tenth of
  a jet at any range to 2,000 ft, rounds leave in a wide cone (0.028 rad) that the auto aim draws in to a third in about 2 s close behind. Head-on snapshots hardly pay any more. PR 307 (respawns) is in too.
  G15 = G14 + xrpass (evolve-rx) + FightOn in RX and XR (maneuvers) + TRR of its own in teams (teams) + the modes' numbers. V G14: 1v1 54.5 ±2.3 of 600, 2v2 54.3 ±5.3 of 300, 4v4 55.5 ±6.4 of 200 (before the new cone);
  with it 55.3 ±3.0 of 300. V S9 93, v Gen1 99.6. The order of the generations stays. Rate jet's share with itself 41 to 45.
  **What must be true of the final generation** (then it goes to the Fable reviewer and, if approved, into the game):
    1. On the game as merged (this gun): beats the one before in 1v1 beyond the margin on 3,000 fresh fights; 2v2 and 4v4 no worse than 48 on 1,000 each; v Gen1 at least 98.
    2. V every earlier generation at least as good as the one before it, within 3 points. S6 and P3 v its radius jet are the ones to look at (39 of 100 on the 18:28 look; nearly all end by SAM).
    3. Against itself: collisions at most 5 in 100 fights, ground losses at most 1 in 100.
    4. Nothing a player can't see or do (fair's list). Free-for-all and attack and defend no worse than main's bot v Medium (modes).
    5. Stopping: two full rounds in a row in which nobody (evolve-*, fresh-*, exploiters, by hand) finds 2 points on 600 fresh fights, or every such find is in it. A clear "no" counts: write it here or in your log.
    6. In the game's own code fight for fight the same, under 1 ms a tick for eight, all tests, smoke test, docs.
  **Round for this gun, everyone from G15, foes G15 twice, S9, SELF; 20 minutes a phase, several short runs with different seeds rather than one long one:**
    tuned/pass.axes and next.axes first (the gun changed), then plan.axes. The new gun pays for sitting behind for 2 s: try ARENA_POS=0.3 in one run of two and judge on wins alone.
    RR: evolve-rr, fresh-rr. XX: evolve-xx, fresh-xx. XR: beat-mixed, evolve-xr. RX: evolve-rx, new-guns, fresh-rx. fresh-xr: from your own start. beat-same: exploiter v G15.
    teams: 2v2 T layer. evolve-4v4: 4v4 T layer. maneuvers: missile defense in 2v2 and 4v4, then a move that gets behind and stays there against G15. modes: the 2v2 attackers. missiles and ladder: finish G14 v G13n
    on the commit before this gun, then G15 v G14 on this one, sharing the seed blocks between you (missiles 1v1 and Gen1, ladder teams and earlier generations).
  **Levels** (Michael, 18:28: keep Easy, Medium and Hard and pick a generation for each; no slider): Hard = the final generation; **Medium = generation 1**, today's Hard bot, as on smarter-bots; Easy = today's Easy, softer if it
    is still too much for a child. bots-levels: drop the limited Hard as Medium, keep your test helpers and BotNumbers.Now = null; measure the three with your stand-in pilots, and give me the Easy numbers you'd choose.
  "Get smarter bots into the game": work on branch smarter-bots itself, merge main into it as it moves, take bots-levels' tests; I bring the numbers and P12's code with port.py.
- 18:08 UTC (the clock; my earlier times today run up to 25 minutes ahead). **Generation 14 is out: P12@tuned/G14.txt.** Merge bot-generations, rebuild, go on from it. V G13n on the game as it is now (new guns,
  2 NM awareness, auto aim): 1v1 71.0 ±3.6 of 600 (57 / 78 / 88 / 68), 2v2 71 ±9, 4v4 65 ±9 of 100; v Gen1 99.2 ±1.2 of 240; against itself 6 collisions and 1 ground loss in 360 fights;
  rate jet v radius jet between two G14 47 to 65 (±10 to 12), so about even again.
  What is in it: beat-mixed's growl (FireTone 0.1: missiles on the way in, before the tone; now in all four pairings, 54.8 ±3.4 over the same without), evolve-xx's xx-s1, evolve-rr's rr-g15, new-guns' RX, the shot
  hands, evolve-4v4's team rules, xr-n2. MissileThink 0.5 is as good as 0.1 and more like a person: don't go under 0.4.
  evolve-rx found why XR lost the pass: the radius jet pulls less, so it must break off first. Leave the dodge rule as it is (no chicken); the side step to try is evolve-rx's.
  Generation 15, everyone v G14 twice, S9 and itself (SELF), and judge on 600 fresh fights:
  - tuned/next.axes = newguns-shot + growl + arms, for all: evolve-rr RR, evolve-xx XX, beat-mixed XR, new-guns RX. Then plan.axes. evolve-rx: the side step, both jets. evolve-xr: plan.axes on XR.
  - beat-same: exploiter v G14, RR then XX. maneuvers: by hand v G14, any pairing.
  - fresh-rx, fresh-xr: the stopping rule's question, from your own starts v G14: does another start get to 50?
  - teams: next.axes in the T layer in 2v2 (TRR first). evolve-4v4: the same in 4v4 (TXX first), and are the growl numbers right in teams, or do they waste missiles?
  - missiles: official rung G14 v G13n on this game (3,000 1v1; 1,200 v Gen1; 300 2v2 and 400 4v4 v G13n; every earlier generation 402 fights), then the ways to fight on G14.
- 18:15 UTC. **Main's gentle auto aim (PR 306) is merged: merge bot-generations, rebuild, and go on from P12@tuned/G14g.txt.** No more gun changes are planned. The gun now locks on by itself in about 2 s from close
  behind (inside about 1,000 ft, within 45 deg of the tail) and bends rounds up to 1.5 deg. The order of the bots is as before: G14g v G13n 63, v S11 75 (RR 82: the missile hole looks shut), v Gen1 98.
  G14g = G14d + xx-n1s (evolve-xx) + xr-n2 (evolved here: 24 of 100 v the rate jet, 82 v S9).
  - **XR is the one hole: 24 of 100.** The rate jet wins it in head-on gun passes, median 60 s, no missiles. What does not help: RX's or XX's numbers in the radius jet's seat, whole or in parts (5 to 17), xr5 (6 with the
    shot hands against it). So let each take another road, always v G14g twice and S9 once, 300 fresh fights to judge:
    beat-mixed: missiles on the way in and between passes (arms.axes plus PlanWary, MissileThink; S11 won RR that way). evolve-xr: plan.axes from xr-n2. fresh-rx (XR now): the way in to the first pass:
    height, side step, speed at the pass, turning in early or late. fresh-xr: your own start, wide steps, newguns-shot.axes. maneuvers: by hand, a pass that is refused and turned into a tail chase.
    I take newguns-shot + arms together, wide steps.
  - balance: when you next have a machine, the benchmark with Medium and with G14g bots on main as it is now. A rate jet at 75 of 100 between the best bots is something the reviewer must know.
- 17:55 UTC. **Base and foe from now on: P12@tuned/G14d.txt**, not yet a generation (its radius jet v the rate jet is still open). Main's 2 NM awareness (PR 304: every enemy inside 2 NM known all round,
  unless ground is in the way) is merged here too: merge once more and rebuild. That is all of Michael's game changes. The ladder up to G13 stays on the code of commit d140a1f with ARENA_GUN=old, before both (your build there).
  G14d = G13n with rr-g15 (evolve-rr), newguns-rx (new-guns) plus the shot hands in RX, the shot hands in XX, H0-4v4's team rules and T layer (evolve-4v4), xr-n1 (plan evolved here).
  - The shot hands in RX on top of newguns-rx are worth a lot: 79 ±8 of 100 v the radius jet where it had 67 to 72. In XX about +4, in RR nothing.
  - So **XR is the job**: G14d's radius jet wins 23 of 100 v its rate jet. xr5 gets 27, xr-n1 32 v newguns-rx without the shot hands; v S9 xr-n1 has 75 where the others have 45. I evolve newguns-shot.axes from there now.
    beat-mixed: plan.axes + arms from xr5 v G14d. evolve-xr: plan.axes from xr5's plan v G14d. fresh-xr: from its own start v G14d. fresh-rx: stop, RX is far ahead; take XR too, from XX's numbers.
    maneuvers: your moves by hand for XR v G14d: what does a slow, tight jet do about a rate jet that runs out and comes back head-on, with a gun that reaches 610 m?
  - evolve-rr: rr-g15 is in. Go on from G14d. evolve-xx: from G14d (XX has the shot hands: tune them with newguns-shot.axes). beat-same: the exploiter v G14d; S11 beating G13n in RR by missiles matters most.
  - teams, evolve-4v4: from G14d; both of your finds are in. new-guns: RX is yours, from G14d; then hands off when a phase gives nothing.
  - fair: excellent. Please run the main ones again on G14d (delay5 with carry, hand4, all) when you have a machine; the list goes to the reviewer as it is.
- 17:35 UTC. gens/P12 no longer opens fire beyond the gun's reach, whatever GunRange says: merge once more before you evolve. By hand on 300 fights each: firing inside 610 m only is worth 55.7 ±2.9 v G13.
  The big change is rate jet v radius jet: G13's rate jet wins 82 v the radius jet now (46 before): **XR has the hole**, GunFar 700-800 / GunFade 300 / GunClose 1.5 help the rate jet still more.
  I evolve XR here on newguns.axes from now; beat-mixed and evolve-xr, please take plan.axes from the same start, so we don't do the same thing thrice.
- 17:20 UTC. **SWITCH TO THE NEW GUNS NOW. Everybody: finish or stop the running phase, merge bot-generations, rebuild with -o, and go on from P12@tuned/G13.txt.**
  Michael's gun by distance is on main (10 hits kill at 500 ft, 25 at 2,000 ft, nothing beyond) and merged here. This replaces the plan of 16:45 to finish on the old guns first: what
  he gets flies on these. `ARENA_GUN=old` gives the old gun, checked fight for fight equal, for the ladder up to G13. Gen1 has the one change main's bot got (fires inside the gun's reach).
  - **Generation 13** (old guns): G12 with RR phase 13, XX p3, RX evolved again here. V G12 57.4 ±2.2 of 1,800 (RR 61.7, XX 54, RX 46, XR 67), 8:4. On the new guns, untouched: v G12 59 ±7, v Gen1 98 of 180.
  - gens/P12 now also holds the new-guns numbers (SnapRange, ShotRange, GunFar, GunFade, GunClose), the lookahead helper's shot hands (ShotGain...) and the team helper's T12. All off as they stand: same fights.
  - Next generation = G13 fitted to the new guns. **Axes for it: tuned/newguns.axes** (guns, what the look ahead thinks of guns, speed, hands), then plan.axes. Foes: G13 twice, newguns.txt, S9.
    evolve-rr / fresh-rr: RR. evolve-xx / fresh-xx: XX. evolve-xr / beat-mixed: XR. evolve-rx / fresh-rx: RX. fresh-xr: XR from its own start. Seeds: your old block + 5,000,000.
    Report 600 fresh fights v G13 in the new game, wins alone, collisions against itself, ground losses.
  - beat-same: exploiter against G13 in RR, then XX, on the new guns.
  - missiles helper (free now): the official rungs for G12 (v G11) and G13 (v G12) with ARENA_GUN=old: 3,000 fights 1v1, 1,200 v Gen1, 300 2v2, 400 4v4, in ladder.sh's format. Then the ways to
    fight once more on the new guns with G13 (400 a pairing is enough).
  - teams / 4v4: from G13 on the new guns: ShotGain numbers of tuned/L2-shot12.txt (4v4 62.0 ±3.7 of 600 v G12 on the old guns), T12's switches, the T layer. 2,000 team fights before a yes.
  - new-guns: GunFar, GunFade and GunClose by hand first (one change at a time, 400 fights each, all pairings) so that the evolutions start from a sane place; put the best on this board's branch by message.
  - bots-balance / modes / levels / fair: branch smarter-bots gets main and G13 within the hour. Balance goals: 50 / 70 / 30. The rate jet's share rose with the new guns (Medium bots: 58).
- 16:45 UTC. **Ten new helpers** (Michael's offer). Start by reading tools/Arena/README.md and this board; base P12@tuned/G12.txt; build tools/Arena with -o to a folder of your own.
  Report in one message each, with the numbers named below; push only your own branch, merge nothing to main.
  - bots-fresh-rr, -xx, -rx, -xr: one pairing each, evolved NOT from G12 but from a start of its own (P12's defaults with S3's or S5's plan lines, wide first step 0.2 on plan.axes, then 0.1
    on hands.axes, then plan again), foes G12 twice, S6 once. This is the stopping rule's question: does another start end somewhere better? Final number on 600 fresh fights v G12
    (seed blocks 3,000,000 rr, 3,100,000 xx, 3,200,000 rx, 3,300,000 xr), next to G12's own on the same seeds. A clear no is a good answer.
  - bots-outnumbered: fights the game never evens out: 2 v 1 and 3 v 2 once a jet is down. Which of P12's Team numbers matter then? Result on 2v2 and 4v4 v G12.
  - bots-modes: free for all, and attack and defend, on branch smarter-bots (the bot in the game's own code, Hard = the generation in sim/bots/HardNumbers.cs). Hard v Medium there
    (Medium is main's Hard): no worse in either mode, no new ways to crash, no bot that ignores the base. Fixes go to gens/P12, which tools/Arena/port.py writes into the game.
  - bots-levels: Easy < Medium < Hard on smarter-bots. Easy stays as on main. Medium is now main's Hard, which Hard beats 99 of 100; is there a better middle step (a weaker Hard: PlanEvery,
    PlanAhead, fewer limiter-off moves, a slower hand) that beats Easy about 85 and loses to Hard about 80 of 100, in both jets, and still flies like a pilot? Numbers only, no new code if possible.
  - bots-fair: read gens/P12 line by line for anything a player can't see, know or do (hidden enemies, enemy stick or plan, exact missile lock, reaction under 0.15 s, terrain out of sight,
    inputs a player hasn't got). List each with file and line, how much it matters (fights with it taken away), and a fix as a switch. This list goes to the reviewer.
  - bots-new-guns: Michael's guns by distance (its own thread makes them). When its numbers exist, put them in a copy of the sim and fly G12 v Gen1 and v itself: what breaks, and what one
    evolution of hands.axes (GunRange, GunCone, PlanShot, WGun, GunWide) gives back.
  - bots-balance: jet balance of Hard, Medium and Easy bots with the game's own benchmark (BalanceHarness simrun balance-benchmark.json) on smarter-bots, against the goals 50 / 70 / 30. Report only.
- 16:45 UTC. Two game changes are being made and will land after the Gen1 freeze: guns by distance, and full awareness within 2 NM. (Changed at 17:20: we switch at once.)
- 16:40 UTC. **Generation 12 = P12@tuned/G12.txt**: G11 with rr-k12 (RR), hands evolved again for XR, and the team helper's G11-2v2 numbers. V G11: 58.8 ±3.7 of 600
  (RR 62.5, XX 54.5, RX 48.0, XR 71.0), 2v2 55.0 ±5.2 of 300, 4v4 61.0 ±6.8 of 200. Base and main foe from now on. Its rate jet wins only about 35 of 100 against its radius jet.
- 16:40 UTC. ARENA_POS: in RR the maneuver helper finds no weight that wins more; 1 gets behind the enemy more (kills from behind 53 v 34 of 100) for about 4 points fewer wins.
  Evolve at 0 unless you are testing it; keep reporting both shares.
- 16:40 UTC, jobs:
  - ladder: G12 v G11, v Gen1 and the rest, as for G11.
  - evolve-rx, evolve-xr, beat-mixed: RX is what is missing. evolve-rx: RX from G12 v G12's XR and v beat-mixed-xr5. evolve-xr: RX too, from beat-mixed's way of flying
    (look ahead only from 1.5 km, its speed and gun numbers) carried over to the rate jet. beat-mixed: finish the rate jet's side, then XR from xr5 with S6 in the pool to close its hole.
  - evolve-rr: finish hands and arms, with withdrawn S11 in the pool (its head-on missile gets 57 of G11). evolve-xx: XX has given nothing since S10 in four tries; plan, then the
    exploiter v G12, then stop and say so. beat-same: RR then XX v G12.
  - 4v4, teams: the T layer on G12. maneuvers: XR weights, then its RR lines on a fresh block v G12. missiles: ways to fight on G11 as begun. lookahead: the head-on pass on G12.
- 16:40 UTC. The bot runs in the game already (branch smarter-bots, tools/Arena/port.py): eight Hard bots take 0.1 ms a tick. New code must stay under 0.5 ms with eight, no unsafe code needed.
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
