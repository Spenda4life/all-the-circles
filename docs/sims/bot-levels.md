# Bot levels: which bot goes in Easy, Medium and Hard

2026-12-30, measured with **generation 15** as Hard, on the one-tenth gun; the game has Rate Gen B and Radius Gen B since 2027-01-02 (their own check is at the end). **No person or child has flown these levels.** The people below are stand-ins: simple programs (`tools/BalanceHarness/Chase.cs` on branch `bots-levels`) with a late, shaky hand, not fitted to anyone, and the autopilot keeps them off the ground better than a person.

| Level | Bot |
|---|---|
| Hard | Generation 15 here: looks ahead, flies by the evolved numbers. The same as `P12@tuned/G15.txt` in 128 of 128 fights (72 1v1, 40 2v2, 16 4v4). |
| Medium | Generation 1, the Hard bot up to 0.8.1, without the early missile defense that is Hard's alone (owner, 2026-12-28). Settings only, no old code. |
| Easy | The old Easy, softer: 3 g (was 4.5), a looser aim, slow to shoot, seldom a missile, flares 1 time in 10. |

## Confirmed on fresh seeds (3,920,000 to 3,921,729)

Wins of 100 for the first named, 95% margins over the seeds. RR: both in rate jets. XX: both in radius jets. RX: the first in the rate jet, the other in the radius jet. XR: the reverse. Every fight from both seats.

| 1v1 | Fights | Wins | RR | XX | RX | XR | Median |
|---|---|---|---|---|---|---|---|
| Hard v Medium | 800 | 99.0 ±0.7 | 100 | 99.5 | 98 | 98.5 | 90 s |
| Medium v Easy | 800 | 94.8 ±2.3 | 97.5 | 97 | 89 | 95.5 | 100 s |
| Hard v Easy | 800 | 99.8 ±0.3 | 100 | 100 | 100 | 99 | 59 s |
| Average stand-in v Easy | 400 | 99.8 ±0.5 | 100 | 100 | 99 | 100 | 95 s |
| Average stand-in v Medium | 400 | 48.3 ±4.0 | 44 | 76 | 16 | 57 | 174 s |
| Average stand-in v Hard | 400 | 1.0 ±0.9 | 0 | 0 | 0 | 4 | 78 s |
| Beginner stand-in v Easy | 400 | 96.0 ±2.5 | 100 | 93 | 94 | 97 | 115 s |
| Beginner stand-in v Medium | 400 | 16.5 ±4.3 | 5 | 26 | 6 | 29 | 146 s |
| Beginner stand-in v Hard | 400 | 0.0 | 0 | 0 | 0 | 0 | 63 s |
| Child stand-in v Easy | 400 | 69.5 ±4.3 | 85 | 75 | 69 | 49 | 267 s |

| Teams | 2v2 (matches) | 4v4 (matches) |
|---|---|---|
| Hard v Medium | 97.0 ±1.9 (300) | 99.3 ±1.3 (150) |
| Medium v Easy | 97.3 ±1.8 (300) | 97.3 ±2.6 (150) |
| Hard v Easy | 100 (300) | not flown |
| Beginner stand-ins v Easy | 95.0 ±5.5 (60) | 98.3 ±3.3 (60) |
| Average stand-ins v Medium | 43.3 ±11.3 (60) | 33.3 ±11.8 (60) |

- **How fights end.** Guns or missiles decide nearly all of them. In 800 fights SAMs decide 1 of Hard v Medium and 15 of Medium v Easy. The child against Easy is the exception: of the 122 fights it loses, Easy shoots it down in 29; the rest are mostly the ground (41) and SAMs (52). SAMs take Easy 43 times.
- **Ground losses:** Hard flew into the ground once in its 1,600 1v1 fights against Medium and Easy, Medium once in its 1,600 against Hard and Easy.
- **Rate jet against radius jet, same bot in both** (160 fights): the rate jet wins 35 ±12 with Hard, 50 ±11 with Medium, 11 ±7 with Easy.

## Why not a generation in between

First looks on the same build, seeds 3,915,000 to 3,915,014, 90 fights a pair (margins to 11, some jet pairings to 26). Wins of 100 for the bot named. Gen1 here still has its early missile defense.

| Bot | v Hard | v Gen1 | v old Easy | v beginner | v average |
|---|---|---|---|---|---|
| Gen1 | 0 | | 93 | 96 | 53 |
| P3 | 11 | 93 | 98 | 93 | 66 |
| S3 | 3 | 98 | 97 | 96 | 87 |
| S4 | 1 | 82 | 99 | 96 | 66 |
| S5 | 10 | 98 | 100 | 99 | 79 |
| S6 | 19 | 96 | 100 | 100 | 81 |
| S7 | 7 | 98 | 100 | 100 | 92 |
| S8 | 0 | 96 | 100 | 99 | 91 |
| S9 | 6 | 97 | 100 | 99 | 97 |
| S10 | 17 | 97 | 100 | 100 | 90 |
| G11 | 19 | 99 | 100 | 100 | 93 |
| Hard weakened | 17 | 66 | 92 | 86 | 72 |

- The generations that sometimes beat Hard beat Easy always and the stand-ins 81 to 100 times: a second Hard for a person.
- P3 and S6 beat Hard almost only with their rate jet against its radius jet (53 and 87), and SAMs decided 10 and 16 of those 90 fights.
- S9, S10 and G11 fly on today's bot code from numbers alone. P3 to S8 were flown with their own frozen code; whether today's code flies them the same was not checked.
- Hard weakened (6 g, wobble 5, slow with missiles, late or without flares now and then) is the only one with a step on both sides, but lopsided: in rate jet against rate jet it wins 20 against Gen1 and defends all fight long.

**The price: Medium hardly ever beats Hard.** A person who beats Medium half the time meets a wall at Hard.

## Rate Gen B and Radius Gen B as Hard

`levels 20`, 2027-01-02, 20 matches a cell (±22 points at 50, ±14 at 89):

| | 1v1 | 2v2 | 4v4 |
|---|---|---|---|
| Hard v Medium | 89 | 100 | 100 |
| Medium v Easy | 95 | 100 | 100 |
| Hard v Easy | 100 | 100 | 100 |

## Rate 22 and Radius 21 as Hard

The same run as below, 2026-12-31:

| | 1v1 | 2v2 | 4v4 |
|---|---|---|---|
| Hard v Medium | 100 | 90 | 100 |
| Medium v Easy | 90 | 95 | 98 |
| Hard v Easy | 100 | 100 | 100 |

## Rate 21 and Radius 21 as Hard

`BalanceHarness -- levels 60` (2026-12-31, the new map), 60 matches a cell, half with the sides swapped, share of wins (95% margins up to ±8), every level under the controller limits:

| | 1v1 | 2v2 | 4v4 |
|---|---|---|---|
| Hard v Medium | 100 | 88 | 98 |
| Medium v Easy | 90 | 95 | 98 |
| Hard v Easy | 100 | 100 | 100 |

## Generation 20 as Hard

`BalanceHarness -- levels 60` (2026-12-31), 60 matches a cell, half with the sides swapped, share of wins (95% margins up to ±8), every level under the controller limits:

| | 1v1 | 2v2 | 4v4 |
|---|---|---|---|
| Hard v Medium | 100 | 98 | 92 |
| Medium v Easy | 88 | 93 | 98 |
| Hard v Easy | 100 | 100 | 100 |

## Generation 19 as Hard

`BalanceHarness -- levels 60` (2026-12-31), 60 matches a cell, half with the sides swapped, share of wins (95% margins up to ±8):

| | 1v1 | 2v2 | 4v4 |
|---|---|---|---|
| Hard v Medium | 100 | 95 | 100 |
| Medium v Easy | 88 | 98 | 98 |
| Hard v Easy | 100 | 98 | 100 |

## Generation 17 as Hard

`BalanceHarness -- levels 100`, 100 matches a cell, half with the sides swapped, share of wins (95% margins up to ±5):

| | 1v1 | 2v2 | 4v4 |
|---|---|---|---|
| Hard v Medium | 98 | 100 | 100 |
| Medium v Easy | 92 | 99 | 98 |
| Hard v Easy | 100 | 99 | 100 |

## Again after a change

`BalanceHarness -- levels 200` flies the levels against each other. The stand-in pilots and the older generations are on branch `bots-levels` (`BalanceHarness -- ladder` and `tools/Arena` there), not in the game's tools.
