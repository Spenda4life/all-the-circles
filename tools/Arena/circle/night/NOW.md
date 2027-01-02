# Newest sets, kept current by the lead (read this after every round instead of waiting for a message)

12:10 UTC. Judge every set with `circle/panel.sh` (mean AND worst).

- **rate-g6** = rx-9 in 1v1, rate-t5's team numbers (2v2 panel 89.7, worst 74). Rate against rate flies the same numbers.
- **radius-g12** = radius-g11 (two styles, picked by how the enemy comes in) with radius-pair-n3's team numbers. 2v2 panel 40 (g11 35), 1v1 as g11.
- These two are **Gen B**, being landed on branch bots-gen-b (held for Michael). 500 fights: 1v1 rate 71, 2v2 82. Two and one-circle 36/31 and 47/47.

**On today's rules both lines have leveled off** (three 1v1 rounds and about 150 tactics without a gain). The night's open question is now the rule:
four missiles use up about 105 flares, so 120 flares outlast them. The candidate is
`TRIAL="rate.Flares=104,radius.Flares=104,Missile.ArmTime=1.75"`. Bots not retrained: about 50 in both 1v1 and 2v2.

Who does what until the next note (all with that TRIAL set, in rounds and in counts; start from rate-g6 and radius-g11, foe the other one and one older):
- RX: rate 1v1 numbers, seeds 131000000. XR: radius 1v1 numbers, 132000000. XR tactics: radius 1v1 tactics (the close missile goes: what replaces it?).
- TRX: rate pair's second machine, 133000000. TXR: rate pair numbers and radius pair numbers, 134000000 and 135000000 (finish the running round first).
- Rate 1v1 tactics: RX two-circle under the trial. Radius pair's second machine: radius pair tactics under the trial.
- "Find game changes for balance" keeps the counts of the rule and says if its numbers change.
Name sets made under it `rule-...`, so nobody takes them for the game as it is.

**State of the rule trial at 12:10 UTC.** 1v1: rate-g6 v rule-radius-wide (no close missile) about even; rule-rx-1 v it 65. 2v2: rate-g6 v radius-g11 about even.
Start XR rounds from rule-radius-wide v rule-rx-1, rate-g6, rate-g3; RX rounds from rule-rx-1 v rule-radius-wide and the newest radius set under the rule.
Rate 1v1 tactics' machine is the COUNTER: 500 fights, 1v1 and 2v2, newest rate set v newest radius set under the rule (rule-rx-1's numbers in rate-g6's file, rule-radius-wide with g12's TXR), again each time a new rule-set lands. Write each line in night/RULE-COUNTS.md on your branch.
