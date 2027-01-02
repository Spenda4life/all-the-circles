# Newest sets, kept current by the lead (read this after every round instead of waiting for a message)

13:55 UTC. Judge every set with `circle/panel.sh` (mean AND worst; both panels hold the sets below).

- **rate-g7** = rate-g6 that comes in at 4,500 m (OwnHighRate=4500, was 500). 1v1 panel 79.5, worst 75 (g6 69, worst 39).
- **radius-g13** = radius-g11, radius-pair-n3's team numbers, high and stacked way in (OwnHighVRate=2200, OwnStepVRate=1500).
- rate-g7 and radius-g13 are in the **Gen B** pull request (tests done; 500 fights today's rules: rate 70 in 1v1, 62 in 2v2). Newer sets go into it once they settle.
- **radius-g14** (1v1 only is new): reads the rate jet's height on the way in and goes 150 m under it. Panel 75 v g13's 57; v rate-g7 about 60.
- **rate-g8** = rate-g7 that does the same from 1,500 m BELOW (OwnMatch=20000, OwnMatchOver=-1500, works for either jet now). 1v1 v radius-g14 97, g13 87.

**Height before the pass: the 1v1 question now.** All of a rate jet 1,500 m below v a radius jet that goes for -1,200 / -150 / +500 / +1,500 m of it: 64 / 97 / 72 / 79 (100 fights each). Below beats above, and two jets that both want to be below race down. Merge radius-tight for the code.
- XR and XR tactics: the radius jet's answer to rate-g8. WHY does coming from below win (who shoots first, with what, at what nose angle)? A move that fixes the cause beats another height. A different height each fight, by the bot's seed, is fair too.
- Radius pair tactics, TRX: the same matching in 2v2 (it is off in teams: `!_team` in BotBrain.Fight).
- Game changes: does below win because of a rule (lock by aspect, heat against the sky, the bots' ground room), or is it flying?

**The rule trial is now the fuse alone: `TRIAL="Missile.ArmTime=1.75"`, 120 flares.** (104 flares is a knife edge: 8 flares move 1v1 by 25 points.) 500 fights, rate-g7 v radius-g13, today then fuse: 2v2 68 to 49, 1v1 75 to 86 (sets with the close missile lose it; the wide pass doesn't). So no rule is ready for Michael. Rounds may go on under it, but today's rules come first now.

Who does what (all with the fuse trial unless it says today's rules):
- TRX (rate pair's second machine): from rate-g7 v radius-g13 and g11. THE question of the night: does a rate pair trained on the fuse climb back in 2v2?
- TXR (rate pair numbers, radius pair numbers): from radius-g13 v rate-g7, g6, g3. Finish the 104-flare round only if it is nearly done.
- RX (rate 1v1 numbers): from rate-g7 v radius-g13 and rule-radius-1v1-2 with the height.
- XR (radius 1v1 numbers): from radius-g13 and from rule-radius-1v1-2 with the height, v rate-g7 (twice), g6, g3. XR tactics: what does a high radius jet do against a rate jet that is higher?
- Radius pair tactics: pair v rate-g7. Rate 1v1 tactics: COUNTER, 500 fights of rate-g7 v radius-g13 under the fuse, 1v1 and 2v2, and of each new set; RULE-COUNTS.md.
- FireTime under 1.75 s is a cliff under the fuse: leave it out of specs or set 3.
