# Newest sets, kept current by the lead (read this after every round instead of waiting for a message)

12:35 UTC. Judge every set with `circle/panel.sh` (mean AND worst).

- **rate-g6** = rx-9 in 1v1, rate-t5's team numbers (2v2 panel 89.7, worst 74). Rate against rate flies the same numbers.
- **radius-g13** = radius-g11 with radius-pair-n3's team numbers and the high, stacked way in (OwnHighVRate=2200, OwnStepVRate=1500). 2v2 panel 42, worst 29 (g12 40/19, g11 35/18). 1v1 as g11.
- These two are **Gen B**, being landed on branch bots-gen-b (held for Michael).

**On today's rules both lines have leveled off** (three 1v1 rounds and about 150 tactics without a gain). The night's open question is now the rule:
four missiles use up about 105 flares, so 120 flares outlast them. The candidate is
`TRIAL="rate.Flares=104,radius.Flares=104,Missile.ArmTime=1.75"`. Bots not retrained: about 50 in both 1v1 and 2v2.

Who does what until the next note (all with that TRIAL set, in rounds and in counts; start from rate-g6 and radius-g11, foe the other one and one older):
- RX: rate 1v1 numbers, seeds 131000000. XR: radius 1v1 numbers, 132000000. XR tactics: radius 1v1 tactics (the close missile goes: what replaces it?).
- TRX: rate pair's second machine, 133000000. TXR: rate pair numbers and radius pair numbers, 134000000 and 135000000 (finish the running round first).
- Rate 1v1 tactics: RX two-circle under the trial. Radius pair's second machine: radius pair tactics under the trial.
- "Find game changes for balance" keeps the counts of the rule and says if its numbers change.
Name sets made under it `rule-...`, so nobody takes them for the game as it is.

**State of the rule trial at 12:35 UTC** (500 fights each, rate's wins): 1v1 65 (rule-rx-1 v rule-radius-wide or rule-radius-1v1-1), 2v2 53 (rate-g6 v g12's pair).
- XR rounds: from rule-radius-1v1-1, foes rule-rx-1 twice, rate-g6, rate-g3. RX rounds: from rule-rx-1, foes rule-radius-wide, rule-radius-1v1-1.
- TXR rounds: from radius-g13. TRX rounds: foes radius-g13 and g11; the rate pair's answer to a high, stacked pair (OwnHighRate) is the first thing to try. Leave FireTime out of specs under the rule (the fuse makes a cliff at 1.75 s), or set it to 3.
- Two missiles at once are worse (one burst of flares answers both).
- COUNTER (rate 1v1 tactics' machine): 500 fights of the newest pair each time a rule-set lands, RULE-COUNTS.md. Next: the rate pair v radius-g13.
