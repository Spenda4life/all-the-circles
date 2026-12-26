# Sim report: Balance benchmark

The game's own 1v1 bot match, rate jet against radius jet. In the first two rows every turn is set to one kind of fight: from the first pass each jet goes the set way round until the end. The third row sets nothing: today's game as it is, and how often it goes each way by itself.

## Setup

### Aircraft

| Jet | Wing area | Thrust | Induced drag | Extra mass kg | Extra burner boost | g limit | Missiles |
|---|---|---|---|---|---|---|---|
| rate jet | x0.85 | x1.47 | x1 | 0 | 0 | 10.5 | 2 |
| radius jet | x1.3 | x0.8 | x1.3 | 300 | 1 | 6.5 | 2 |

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
        "wing": 0.85,
        "thrust": 1.47,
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
| rate jet | 9332 | 211 | 10.5 | 197 | 29.8 | 21.2 at 225 | 568 |
| radius jet | 9632 | 142 | 6.5 | 127 | 28.3 | 18.0 at 190 | 341 |

## Results

![Balance against the goals](balance-benchmark.svg)

Each row is 3,000 fights: the first 3,000 seeds from 10001 whose jet draw is one rate jet against one radius jet (up to seed 15974). Shares are of decided fights unless marked; ± is the 95% interval.

| Condition | rate jet wins | Draws | Kills by rate jet: gun / missile / ground | Kills by radius jet: gun / missile / ground | First shot: rate jet / radius jet / none | First to the six: rate jet / radius jet / none | Head-on gun kills | Length s, median / mean | First turn two-circle | Same-way turning |
|---|---|---|---|---|---|---|---|---|---|---|
| Set to two-circle | **81%** ±2 | 12% | 1282 / 825 / 16 | 325 / 178 / 1 | 77% / 23% / 0 | 61% / 39% / 1284 | 32% | 209 / 249 | 98% | 79% |
| Set to one-circle | **36%** ±2 | 32% | 474 / 210 / 40 | 1057 / 239 / 3 | 70% / 30% / 2 | 29% / 71% / 2002 | 59% | 350 / 326 | 4% | 24% |
| Today's game, nothing set | **52%** ±2 | 11% | 906 / 463 / 23 | 981 / 297 / 0 | 72% / 28% / 0 | 26% / 74% / 1181 | 41% | 209 / 248 | 50% | 55% |

## Benchmark

In the set fights both bots go the set way round for the whole fight. They are scored on the fights whose first turn went the way it was set. Unrestricted is the row with nothing set.

| Fights | rate jet wins | Goal | Draws | Went as set, of decided | rate jet wins, went as set or not | Turning time in the set circle |
|---|---|---|---|---|---|---|
| Unrestricted | **52%** ±2 | 50% | 11% | | 52% | |
| Two-circle | **82%** ±2 | 70% | 12% | 96% (2,514) | 81% | 79% |
| One-circle | **34%** ±2 | 30% | 32% | 94% (1,897) | 36% | 76% |

## Detail by row

**Set to two-circle**: rate jet 2124, radius jet 505, draws 371.
- Kills: rate jet gun 1282, missile 825, ground 16, arena 1; radius jet gun 325, missile 178, ground 1, arena 1.
- First shot after a median 71 s; first to the six after a median 163 s. Match length median 209 s, mean 249 s.
- Wins by the circle the first pass went into: two-circle 2514 decided fights, rate jet wins 82%; one-circle 64, radius jet wins 66%; no clear first turn 51.
- Seat check: team 0 wins 50% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 364 of 3000.
- Kills by the SAM sites: rate jet 1, radius jet 1; collisions 0.


**Set to one-circle**: rate jet 726, radius jet 1300, draws 974.
- Kills: rate jet gun 474, missile 210, ground 40, arena 2; radius jet gun 1057, missile 239, ground 3, arena 1.
- First shot after a median 71 s; first to the six after a median 185 s. Match length median 350 s, mean 326 s.
- Wins by the circle the first pass went into: two-circle 78 decided fights, rate jet wins 44%; one-circle 1897, radius jet wins 66%; no clear first turn 51.
- Seat check: team 0 wins 51% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 959 of 3000.
- Kills by the SAM sites: rate jet 2, radius jet 1; collisions 0.


**Today's game, nothing set**: rate jet 1392, radius jet 1281, draws 327.
- Kills: rate jet gun 906, missile 463, ground 23; radius jet gun 981, missile 297, arena 3.
- First shot after a median 71 s; first to the six after a median 161 s. Match length median 209 s, mean 248 s.
- Wins by the circle the first pass went into: two-circle 1313 decided fights, rate jet wins 53%; one-circle 1309, radius jet wins 51%; no clear first turn 51.
- Seat check: team 0 wins 50% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 323 of 3000.
- Kills by the SAM sites: rate jet 0, radius jet 3; collisions 0.


## Definitions

- **Wins**: share of decided fights (a fight ends when one jet dies; at the time limit it is a draw).
- **Kill type**: how the loser died. Ground: flew into the ground or sea while fighting the winner.
- **First shot**: first jet to have a gun solution (gun lead within 2 deg, inside 1,100 m) or, with missiles, a full lock in range.
- **First to the six**: first jet to hold the other's six for 2 s (inside 1,200 m, other jet within 20 deg of the nose, us within 60 deg of its tail).
- **Head-on gun kills**: gun kills where the victim's nose pointed within 60 deg of the killer.
- **First turn two-circle**: of the decided fights, the share whose first pass went into a two-circle fight (both jets turning the same way round for most of the 6 s after the pass); the rest went one-circle. The detail splits the wins by it.
- **Same-way turning**: of all the time inside 3 km with both jets turning hard, the share turning the same way round. That is two-circle, but also any tail chase, so it reads high even in one-circle rows.
