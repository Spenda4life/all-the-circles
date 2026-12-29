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
- 5,000 fights a row, seeds from 10001; time limit 480 s (draw).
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
    "fights": 5000,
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
| radius jet | 11982 | 187 | 6.5 | 145 | 24.9 | 15.3 at 200 | 365 |

## Results

![Balance against the goals](balance-benchmark.svg)

Each row is 5,000 fights: the first 5,000 seeds from 10001 whose jet draw is one rate jet against one radius jet (up to seed 19978). Shares are of decided fights unless marked; ± is the 95% interval.

| Condition | rate jet wins | Draws | Kills by rate jet: gun / missile / ground | Kills by radius jet: gun / missile / ground | First clean shot: rate jet / radius jet / none | First gun hit: rate jet / radius jet / none | Turn flown, deg/s on m: rate jet / radius jet | First to the six: rate jet / radius jet / none | Head-on gun kills | Length s, median / mean | First turn two-circle | Same-way turning |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Set to two-circle | **70%** ±1 | 23% | 1368 / 1209 / 96 | 456 / 697 / 20 | 81% / 19% / 406 | 73% / 27% / 499 | 13.4 / 12.9 on 1069 / 513 | 57% / 43% / 1559 | 22% | 256 / 281 | 93% | 71% |
| Set to one-circle | **27%** ±2 | 45% | 207 / 373 / 168 | 1115 / 838 / 35 | 42% / 58% / 755 | 20% / 80% / 206 | 16.5 / 14.6 on 690 / 456 | 18% / 82% / 2683 | 45% | 431 / 368 | 11% | 26% |
| Today's game, nothing set | **54%** ±2 | 21% | 616 / 1378 / 124 | 887 / 907 / 16 | 49% / 51% / 656 | 50% / 50% / 386 | 14.2 / 13.1 on 815 / 507 | 32% / 68% / 1448 | 25% | 257 / 283 | 55% | 58% |

## Benchmark

In the set fights both bots go the set way round for the whole fight. They are scored on the fights whose first turn went the way it was set. Unrestricted is the row with nothing set.

| Fights | rate jet wins | Goal | Draws | Went as set, of decided | rate jet wins, went as set or not | Turning time in the set circle |
|---|---|---|---|---|---|---|
| Unrestricted | **54%** ±2 | 50% | 21% | | 54% | |
| Two-circle | **71%** ±1 | 70% | 23% | 92% (3,529) | 70% | 71% |
| One-circle | **22%** ±2 | 30% | 45% | 86% (2,368) | 27% | 74% |

## Detail by row

**Set to two-circle**: rate jet 2678, radius jet 1175, draws 1147.
- Kills: rate jet gun 1368, missile 1209, ground 96, arena 5; radius jet gun 456, missile 697, ground 20, arena 2.
- First clean shot a median 41 s after the first pass, first gun hit 34 s; whoever had the first clean shot won 75% of the 3544 decided fights with one. First to the six a median 143 s into the match. Match length median 256 s, mean 281 s.
- The kill comes a median 166 s into the match when rate jet wins (middle half 112 to 275), 260 s when radius jet wins (166 to 344). The first pass is at a median 69 s.
- Wins by the circle the first pass went into: two-circle 3529 decided fights, rate jet wins 71%; one-circle 253, radius jet wins 64%; no clear first turn 71.
- Seat check: team 0 wins 50% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 1144 of 5000.
- Kills by the SAM sites: rate jet 5, radius jet 2; collisions 0.


**Set to one-circle**: rate jet 752, radius jet 1991, draws 2257.
- Kills: rate jet gun 207, missile 373, ground 168, arena 4; radius jet gun 1115, missile 838, ground 35, arena 3.
- First clean shot a median 59 s after the first pass, first gun hit 15 s; whoever had the first clean shot won 64% of the 2349 decided fights with one. First to the six a median 183 s into the match. Match length median 431 s, mean 368 s.
- The kill comes a median 313 s into the match when rate jet wins (middle half 200 to 365), 278 s when radius jet wins (155 to 370). The first pass is at a median 69 s.
- Wins by the circle the first pass went into: two-circle 303 decided fights, rate jet wins 54%; one-circle 2368, radius jet wins 78%; no clear first turn 72.
- Seat check: team 0 wins 50% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 2248 of 5000.
- Kills by the SAM sites: rate jet 4, radius jet 3; collisions 0.


**Today's game, nothing set**: rate jet 2123, radius jet 1814, draws 1063.
- Kills: rate jet gun 616, missile 1378, ground 124, arena 5; radius jet gun 887, missile 907, ground 16, arena 4.
- First clean shot a median 48 s after the first pass, first gun hit 27 s; whoever had the first clean shot won 60% of the 3365 decided fights with one. First to the six a median 166 s into the match. Match length median 257 s, mean 283 s.
- The kill comes a median 223 s into the match when rate jet wins (middle half 141 to 329), 191 s when radius jet wins (135 to 302). The first pass is at a median 69 s.
- Wins by the circle the first pass went into: two-circle 2113 decided fights, rate jet wins 52%; one-circle 1753, radius jet wins 46%; no clear first turn 71.
- Seat check: team 0 wins 51% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 1056 of 5000.
- Kills by the SAM sites: rate jet 5, radius jet 4; collisions 0.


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
