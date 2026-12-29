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
| radius jet | 11982 | 197 | 6.5 | 149 | 24.2 | 14.8 at 200 | 374 |

## Results

![Balance against the goals](balance-benchmark.svg)

Each row is 5,000 fights: the first 5,000 seeds from 10001 whose jet draw is one rate jet against one radius jet (up to seed 19978). Shares are of decided fights unless marked; ± is the 95% interval.

| Condition | rate jet wins | Draws | Kills by rate jet: gun / missile / ground | Kills by radius jet: gun / missile / ground | First clean shot: rate jet / radius jet / none | First gun hit: rate jet / radius jet / none | Turn flown, deg/s on m: rate jet / radius jet | First to the six: rate jet / radius jet / none | Head-on gun kills | Length s, median / mean | First turn two-circle | Same-way turning |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Set to two-circle | **72%** ±1 | 24% | 1275 / 1344 / 106 | 380 / 684 / 15 | 81% / 19% / 426 | 73% / 27% / 570 | 13.3 / 12.7 on 1076 / 538 | 58% / 42% / 1536 | 23% | 266 / 284 | 94% | 70% |
| Set to one-circle | **31%** ±2 | 52% | 182 / 354 / 208 | 893 / 741 / 27 | 48% / 52% / 876 | 24% / 76% / 211 | 16.6 / 14.4 on 691 / 472 | 21% / 79% / 2979 | 45% | 480 / 384 | 14% | 25% |
| Today's game, nothing set | **56%** ±2 | 22% | 625 / 1413 / 128 | 821 / 893 / 13 | 52% / 48% / 620 | 53% / 47% / 374 | 14.1 / 13.0 on 825 / 525 | 34% / 66% / 1493 | 24% | 268 / 290 | 54% | 58% |

## Benchmark

In the set fights both bots go the set way round for the whole fight. They are scored on the fights whose first turn went the way it was set. Unrestricted is the row with nothing set.

| Fights | rate jet wins | Goal | Draws | Went as set, of decided | rate jet wins, went as set or not | Turning time in the set circle |
|---|---|---|---|---|---|---|
| Unrestricted | **56%** ±2 | 50% | 22% | | 56% | |
| Two-circle | **73%** ±1 | 70% | 24% | 93% (3,522) | 72% | 70% |
| One-circle | **25%** ±2 | 30% | 52% | 84% (2,022) | 31% | 75% |

## Detail by row

**Set to two-circle**: rate jet 2728, radius jet 1079, draws 1193.
- Kills: rate jet gun 1275, missile 1344, ground 106, arena 3; radius jet gun 380, missile 684, ground 15.
- First clean shot a median 44 s after the first pass, first gun hit 36 s; whoever had the first clean shot won 75% of the 3487 decided fights with one. First to the six a median 152 s into the match. Match length median 266 s, mean 284 s.
- The kill comes a median 165 s into the match when rate jet wins (middle half 114 to 277), 274 s when radius jet wins (176 to 347). The first pass is at a median 69 s.
- Wins by the circle the first pass went into: two-circle 3522 decided fights, rate jet wins 73%; one-circle 226, radius jet wins 58%; no clear first turn 59.
- Seat check: team 0 wins 50% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 1189 of 5000.
- Kills by the SAM sites: rate jet 3, radius jet 0; collisions 0.


**Set to one-circle**: rate jet 748, radius jet 1662, draws 2590.
- Kills: rate jet gun 182, missile 354, ground 208, arena 4; radius jet gun 893, missile 741, ground 27, arena 1.
- First clean shot a median 65 s after the first pass, first gun hit 16 s; whoever had the first clean shot won 60% of the 2009 decided fights with one. First to the six a median 196 s into the match. Match length median 480 s, mean 384 s.
- The kill comes a median 318 s into the match when rate jet wins (middle half 207 to 365), 296 s when radius jet wins (158 to 375). The first pass is at a median 69 s.
- Wins by the circle the first pass went into: two-circle 329 decided fights, rate jet wins 55%; one-circle 2022, radius jet wins 75%; no clear first turn 59.
- Seat check: team 0 wins 50% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 2578 of 5000.
- Kills by the SAM sites: rate jet 4, radius jet 1; collisions 0.


**Today's game, nothing set**: rate jet 2173, radius jet 1728, draws 1099.
- Kills: rate jet gun 625, missile 1413, ground 128, arena 7; radius jet gun 821, missile 893, ground 13, arena 1.
- First clean shot a median 50 s after the first pass, first gun hit 29 s; whoever had the first clean shot won 58% of the 3370 decided fights with one. First to the six a median 169 s into the match. Match length median 268 s, mean 290 s.
- The kill comes a median 223 s into the match when rate jet wins (middle half 149 to 337), 198 s when radius jet wins (139 to 317). The first pass is at a median 69 s.
- Wins by the circle the first pass went into: two-circle 2090 decided fights, rate jet wins 56%; one-circle 1751, radius jet wins 46%; no clear first turn 60.
- Seat check: team 0 wins 49% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 1095 of 5000.
- Kills by the SAM sites: rate jet 7, radius jet 1; collisions 0.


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
