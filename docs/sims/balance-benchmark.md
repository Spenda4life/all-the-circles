# Sim report: Balance benchmark

The game's own 1v1 bot match, rate jet against radius jet. In the first two rows every turn is set to one kind of fight: from the first pass each jet goes the set way round until the end. The third row sets nothing: today's game as it is, and how often it goes each way by itself.

## Setup

### Aircraft

| Jet | Wing area | Thrust | Induced drag | Extra mass kg | Extra burner boost | g limit | Missiles |
|---|---|---|---|---|---|---|---|
| rate jet | the game's own (sim/flight/JetAero.cs) | | | | | 10.5 | 2 |
| radius jet | the game's own (sim/flight/JetAero.cs) | | | | | 6.5 | 2 |

Both jets: departure off; slow-flight alpha cut off.

### Strategy

| Jet | Plan | Pull | Own circle (when free) | Rate fight | Dry run | Punish slow |
|---|---|---|---|---|---|---|
| rate jet | auto | limit | none | no | no | no |
| radius jet | auto | limit | none | no | no | no |

Both bots: matchup read from the best turn rate; a chosen circle is held until the nose is within 90 deg.

### Restrictions

- Rows: Set to two-circle (match start, every turn set to two-circle); Set to one-circle (match start, every turn set to one-circle); Today's game, nothing set (match start)
- Gun damage 4 a hit (25 hits kill); head-on gun shots allowed.
- Start: opposite headings 150-400 m abeam, 3000-6000 m up (±30 m each), entry 1.1 x each jet's own corner speed.
- 3,000 fights a row, seeds from 10001; time limit 480 s (draw).
- Match rows (start: match) are the game's own 1v1 bot match, built by `MatchSetup.Create`: `AircraftDefs`' rate jet (flown as rate jet) against its radius jet (as radius jet), the game's bot defaults (`BotStyle.Full`), two missiles each and rounds, its spawn 30 km apart, its time limit (480 s) and the SAM sites, and each team's plan drawn as `OnlineHost` draws it for a team with no people. The spec's jets, per-jet strategy and the weapons, circle, start and time-limit restrictions do not apply to them; the flight and gun rules, the matchup reading and the circle release do, with each row's overrides, and `ownCircle` sets that jet's circle pick.

<details><summary>Spec file (resolved)</summary>

```json
{
  "name": "Balance benchmark",
  "notes": "The game\u0027s own 1v1 bot match, rate jet against radius jet. In the first two rows every turn is set to one kind of fight: from the first pass each jet goes the set way round until the end. The third row sets nothing: today\u0027s game as it is, and how often it goes each way by itself.",
  "aircraft": {
    "common": {
      "departBelowStall": 0,
      "departSeconds": 2.5,
      "slowAlphaFromPa": 0,
      "slowAlphaToPa": 2000,
      "slowAlphaShare": 0.5
    },
    "jets": [
      {
        "name": "rate jet",
        "game": "RateJet",
        "wing": 1,
        "thrust": 1,
        "inducedDrag": 1,
        "extraMass": 0,
        "extraBoost": 0,
        "maxG": 10.5,
        "missiles": 2
      },
      {
        "name": "radius jet",
        "game": "RadiusJet",
        "wing": 1,
        "thrust": 1,
        "inducedDrag": 1,
        "extraMass": 0,
        "extraBoost": 0,
        "maxG": 6.5,
        "missiles": 2
      }
    ]
  },
  "strategy": {
    "matchupByRate": true,
    "circleReleaseDeg": 90,
    "jets": {
      "rate jet": {
        "plan": "auto",
        "pull": "limit",
        "circle": "none",
        "rateFight": false,
        "dryRun": false,
        "punishSlow": false
      },
      "radius jet": {
        "plan": "auto",
        "pull": "limit",
        "circle": "none",
        "rateFight": false,
        "dryRun": false,
        "punishSlow": false
      }
    }
  },
  "restrictions": {
    "weapons": "full",
    "circle": "free",
    "gunDamage": 4,
    "noHeadOnGunDeg": 0,
    "fights": 3000,
    "firstSeed": 10001,
    "abeamM": [
      150,
      400
    ],
    "altitudeM": [
      3000,
      6000
    ],
    "altitudeJitterM": 30,
    "entryCornerFactor": 1.1,
    "entrySpeedMps": [
      170,
      240
    ],
    "timeLimitS": 480,
    "sixHoldS": 2
  },
  "conditions": [
    {
      "label": "Set to two-circle",
      "circle": "free",
      "weapons": "full",
      "start": "match",
      "firstTurn": "two-circle",
      "everyTurn": true
    },
    {
      "label": "Set to one-circle",
      "circle": "free",
      "weapons": "full",
      "start": "match",
      "firstTurn": "one-circle",
      "everyTurn": true
    },
    {
      "label": "Today\u0027s game, nothing set",
      "circle": "free",
      "weapons": "full",
      "start": "match",
      "everyTurn": false
    }
  ],
  "control": false,
  "targets": [],
  "goals": {
    "overall": 0.5,
    "twoCircle": 0.7,
    "oneCircle": 0.7
  }
}
```

</details>

## Jets as flown (4,000 m, full burner)

| Jet | Mass kg | Wing loading kg/m2 | g limit | Corner m/s | Best turn deg/s | Sustained deg/s at m/s | Top speed m/s |
|---|---|---|---|---|---|---|
| rate jet | 11607 | 309 | 10.5 | 238 | 24.7 | 19.0 at 285 | 700 |
| radius jet | 11982 | 177 | 6.5 | 142 | 25.5 | 15.8 at 195 | 360 |

## Results

![Balance against the goals](balance-benchmark.svg)

Each row is 3,000 fights: the first 3,000 seeds from 10001 whose jet draw is one rate jet against one radius jet (up to seed 15974). Shares are of decided fights unless marked; ± is the 95% interval.

| Condition | rate jet wins | Draws | Kills by rate jet: gun / missile / ground | Kills by radius jet: gun / missile / ground | First clean shot: rate jet / radius jet / none | First gun hit: rate jet / radius jet / none | Turn flown, deg/s on m: rate jet / radius jet | First to the six: rate jet / radius jet / none | Head-on gun kills | Length s, median / mean | First turn two-circle | Same-way turning |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Set to two-circle | **67%** ±2 | 24% | 820 / 635 / 65 | 329 / 416 / 5 | 81% / 19% / 229 | 73% / 27% / 270 | 13.5 / 13.2 on 1058 / 493 | 55% / 45% / 819 | 23% | 268 / 286 | 94% | 73% |
| Set to one-circle | **25%** ±2 | 40% | 138 / 200 / 102 | 772 / 562 / 15 | 37% / 63% / 418 | 18% / 82% / 115 | 16.4 / 14.7 on 689 / 443 | 15% / 85% / 1417 | 45% | 396 / 354 | 9% | 28% |
| Today's game, nothing set | **47%** ±2 | 23% | 428 / 616 / 50 | 654 / 556 / 15 | 49% / 51% / 371 | 50% / 50% / 213 | 14.2 / 13.3 on 814 / 491 | 31% / 69% / 835 | 26% | 252 / 282 | 56% | 58% |

## Benchmark

In the set fights both bots go the set way round for the whole fight. They are scored on the fights whose first turn went the way it was set. Unrestricted is the row with nothing set.

| Fights | rate jet wins | Goal | Draws | Went as set, of decided | rate jet wins, went as set or not | Turning time in the set circle |
|---|---|---|---|---|---|---|
| Unrestricted | **47%** ±2 | 50% | 23% | | 47% | |
| Two-circle | **68%** ±2 | 70% | 24% | 92% (2,098) | 67% | 73% |
| One-circle | **19%** ±2 | 30% | 40% | 89% (1,588) | 25% | 72% |

## Detail by row

**Set to two-circle**: rate jet 1522, radius jet 751, draws 727.
- Kills: rate jet gun 820, missile 635, ground 65, arena 2; radius jet gun 329, missile 416, ground 5, arena 1.
- First clean shot a median 37 s after the first pass, first gun hit 33 s; whoever had the first clean shot won 72% of the 2113 decided fights with one. First to the six a median 140 s into the match. Match length median 268 s, mean 286 s.
- The kill comes a median 165 s into the match when rate jet wins (middle half 110 to 285), 256 s when radius jet wins (160 to 343). The first pass is at a median 69 s.
- Wins by the circle the first pass went into: two-circle 2098 decided fights, rate jet wins 68%; one-circle 124, radius jet wins 68%; no clear first turn 51.
- Seat check: team 0 wins 52% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 726 of 3000.
- Kills by the SAM sites: rate jet 2, radius jet 1; collisions 0.


**Set to one-circle**: rate jet 441, radius jet 1352, draws 1207.
- Kills: rate jet gun 138, missile 200, ground 102, arena 1; radius jet gun 772, missile 562, ground 15, arena 3.
- First clean shot a median 52 s after the first pass, first gun hit 15 s; whoever had the first clean shot won 67% of the 1571 decided fights with one. First to the six a median 158 s into the match. Match length median 396 s, mean 354 s.
- The kill comes a median 302 s into the match when rate jet wins (middle half 180 to 363), 262 s when radius jet wins (145 to 366). The first pass is at a median 69 s.
- Wins by the circle the first pass went into: two-circle 154 decided fights, rate jet wins 56%; one-circle 1588, radius jet wins 81%; no clear first turn 51.
- Seat check: team 0 wins 49% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 1204 of 3000.
- Kills by the SAM sites: rate jet 1, radius jet 3; collisions 0.


**Today's game, nothing set**: rate jet 1096, radius jet 1227, draws 677.
- Kills: rate jet gun 428, missile 616, ground 50, arena 2; radius jet gun 654, missile 556, ground 15, arena 2.
- First clean shot a median 47 s after the first pass, first gun hit 26 s; whoever had the first clean shot won 61% of the 1994 decided fights with one. First to the six a median 160 s into the match. Match length median 252 s, mean 282 s.
- The kill comes a median 209 s into the match when rate jet wins (middle half 137 to 303), 192 s when radius jet wins (133 to 305). The first pass is at a median 69 s.
- Wins by the circle the first pass went into: two-circle 1269 decided fights, rate jet wins 44%; one-circle 1002, radius jet wins 51%; no clear first turn 52.
- Seat check: team 0 wins 49% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 675 of 3000.
- Kills by the SAM sites: rate jet 2, radius jet 2; collisions 0.


## Definitions

- **Wins**: share of decided fights (a fight ends when one jet dies; at the time limit it is a draw).
- **Kill type**: how the loser died. Ground: flew into the ground or sea while fighting the winner.
- **First clean shot**: first jet after the first pass to have a gun solution (gun lead within 2 deg, inside 1,100 m) with the other jet's nose at least 60 deg off it.
- **First gun hit**: first jet to land a round after the first pass, head-on or not.
- **Turn flown**: how fast each jet's path really curved in the first 60 s after the first pass, straight flying included, and the circle that makes at its mean speed. Set it against the held turn in the table of jets.
- **First to the six**: first jet to hold the other's six for 2 s (inside 1,200 m, other jet within 20 deg of the nose, us within 60 deg of its tail).
- **Head-on gun kills**: gun kills where the victim's nose pointed within 60 deg of the killer.
- **First turn two-circle**: of the decided fights, the share whose first pass went into a two-circle fight (both jets turning the same way round for most of the 6 s after the pass); the rest went one-circle. The detail splits the wins by it.
- **Same-way turning**: of all the time inside 3 km with both jets turning hard, the share turning the same way round. That is two-circle, but also any tail chase, so it reads high even in one-circle rows.
