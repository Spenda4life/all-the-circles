# Game changes for the balance goals (2027-01-01, sim only, stopped early)

Goals: the rate pair wins 50 of 100 in 2v2, makes 70 of 100 position gains in two-circle turning and 30 in one-circle.
Stopped at 21:28 UTC at Michael's word, until the new pull is settled. Every number here is on the pull of 0.9.2 and has to be counted again on the new one. Nothing is in the game.

## With the first trained rate pair (TRX-a1) v six untrained radius pairs, 360 2v2 fights a row, same seeds
Wins ±3 to 5, circle shares ±2 to 3.

| Change | Wins | Two-circle | One-circle |
|---|---|---|---|
| Today (0.9.2) | 92 | 64 | 37 |
| Radius jet turning drag 0.273 -> 0.19 | 88 | 70 | 35 |
| Hotter burners | 78 | 59 | 33 |
| 6 missiles for the radius jet | 83 | 59 | 33 |
| Hotter burners + 6 missiles | 62 | 56 | 30 |
| ... + radius jet pays drag in fast turns (FastTurnDrag 1) | 70 | 60 | 29 |
| ... + rate jet turning drag 0.135 -> 0.11 | 68 | 56 | 31 |
| ... + radius jet turning drag 0.19 | 64 | 54 | 30 |
| Heavier radius jet (branch heavier-radius-jet) | 92 | 63 | 40 |
| Heavier + turning drag 0.19 + hotter burners + 6 missiles | 66 | 52 | 33 |

Hotter burners: Lock.MaxHeat 3 -> 5, HeatBuild 0.1 -> 0.2, HeatFeed 10 -> 5. Halving the feed keeps the flare rule: 60 flares still beat every shot tried but the head-on one from 0.43 NM, as today. With the feed at 10 they don't on the hottest jets.

1v1, trained rate jet v the untrained radius jet of the start set, 300 fights, rate jet's wins (±5.5): today 61, hotter burners 69, 6 missiles 54, both 56. V generation 17's: 80, 88, 80, 85.

## Today's bots
300 2v2s each in screen.tsv (seed 500001), BOT_BEST_TURN=2. Three rows were counted on 600 fresh fights before that run was dropped for the trained pair (confirm.tsv): today 92 / 60 / 40, hotter burners 87 / 59 / 39, with turning drag 0.19 77 / 54 / 38. The screen had looked better in one-circle than the fresh count, so don't trust screen.tsv alone.

Out: weaker flares (FlareChunk 2.5) break Michael's flare rule; more lift tightens the radius jet's circle, which he already finds too tight; a 5.5 g radius jet is worse. A radius jet with twice the health still loses 81 of 100.

## Limits
- The radius pair was untrained. The set that drains flares together (branch train-txr, circle/txr-e2.txt) was not counted; changes/j3.sh is ready for it.
- Not counted: 8 missiles, and burner heat to 4x.
- No bots were trained on any change.
- Trap: a radius jet with more lift or wing makes the rate jet's bots run instead of turn (BotSlashEdge). Set it to 0.3 in such trials.

Tools: changes/ in tools/BalanceHarness (paths in them are this session's), TRIAL as in LAB.md, judge.py. `M` rows in screen.tsv are an early guess at the heavier jet; the `Heavier` rows above use its real numbers.
