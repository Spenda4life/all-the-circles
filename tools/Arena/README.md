# Arena: evolving the bots

Any generation of bot against any other, in the game's own matches (Michael, 2026-12-30: learn the jets, basic fighter
maneuvers, offence and defence, 1v1 and team strategy; keep generation 1 and measure every later one against it). Modes are at
the top of Program.cs, an evolution's spec at the top of Tune.cs.

- `gens/<Name>/` is a generation: a whole bot in a namespace of its own, every number it reads in its `Cfg`. `freeze.py`
  makes one from sim/ or from another generation. Generations that count are named Gen1, Gen2, ... and never change once
  frozen; anything else is a candidate.
- `tuned/<Name>.txt` are numbers for one: `Gen2@tools/Arena/tuned/x.txt`.
- Bots fly the game's stick through the game's autopilot and flight computer, and know only what the game's bots know: their
  team's contacts, those jets' motion, and the jet types. No reading of another bot's mind, stick or dice.

## Rules, set before the campaign (2026-12-30)

Seeds: evolving uses 10,000,000 and up, quick looks 1,000 to 99,999, and confirmations a fresh block of 10,000 from 1,000,000
up that is used once and logged in `log.md`.

A candidate becomes the next generation when, on a fresh block:
1. it beats the latest generation, 95% sure, over at least 3,000 fights 1v1 (each jet against each, both seats), or over at
   least 2,000 matches of 2v2 and 4v4 if it changes team play, and doesn't lose the other kind by more than 2 points; and
2. it does no worse than the latest generation, within 3 points, against every earlier generation and every kept strategy, so it isn't only
   an answer to one bot; and
3. it flies into the ground in under 1% of fights.

The campaign stops when, against the latest generation, all of these in a row bring no confirmed gain of 2 points or more:
evolving all its numbers again from two starts, for each jet; a round on new maneuvers; a round on missiles and defence; a
round on team play; and a bot evolved only to beat it (an exploiter) that gets no more than 55%.

## Offensive and defensive time (Michael, 2026-12-30)
Every `vs` prints the share of the time within 3 km of an enemy that the first bot is offensive and defensive, in all and per pairing. One definition for everybody, `Advantage.Of`:
offensive is being within 60 degrees of the enemy's tail with the nose within 60 degrees of them; defensive is the same the other way about; the rest (head on, side by side, out
of 3 km) is neither. In teams a jet counts as offensive if it is so against anyone near it and nobody is on its own tail.
Evolving counts it on top of the win: `ARENA_POS=0.3` makes a fight worth 0.3 x (offensive share less defensive share) more. Never set it for a result that counts: a generation is
still promoted on wins, and its offensive and defensive shares v Gen1 and v the one before stand next to them in the report. Watch for bots that sit behind an enemy and never finish.
