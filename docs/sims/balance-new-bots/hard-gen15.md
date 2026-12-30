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
- Gun damage 10 a hit (10 hits kill); head-on gun shots allowed.
- Start: opposite headings 150-400 m abeam, 3000-6000 m up (±30 m each), entry 1.1 x each jet's own corner speed.
- 3,000 fights a row, seeds from 10001; no time limit: the SAM sites end what the jets don't.
- Match rows (start: match) are the game's own 1v1 bot match, built by `MatchSetup.Create`: `AircraftDefs`' rate jet (flown as rate jet) against its radius jet (as radius jet), the game's bot defaults (`BotStyle.Full`), two missiles each and rounds, its spawn 30 km apart, no time limit, the SAM sites, and each team's plan drawn as `OnlineHost` draws it for a team with no people. The spec's jets, per-jet strategy and the weapons, circle, start and time-limit restrictions do not apply to them; the flight and gun rules, the matchup reading and the circle release do, with each row's overrides, and `ownCircle` sets that jet's circle pick.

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
    "gunDamage": 10,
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
| rate jet | 11435 | 304 | 10.5 | 261 | 22.5 | 19.9 at 295 | 675 |
| radius jet | 11810 | 184 | 6.5 | 152 | 23.7 | 16.2 at 200 | 389 |

## Results

![Balance against the goals](hard-gen15.svg)

Each row is 3,000 fights: the first 3,000 seeds from 10001 whose jet draw is one rate jet against one radius jet (up to seed 15974). Shares are of decided fights unless marked; ± is the 95% interval.

| Condition | rate jet wins | Ended by the SAMs | Kills by rate jet: gun / missile / ground | Kills by radius jet: gun / missile / ground | First clean shot: rate jet / radius jet / none | First gun hit: rate jet / radius jet / none | Turn flown, deg/s on m: rate jet / radius jet | First to the six: rate jet / radius jet / none | Head-on gun kills | Length s, median / mean | First turn two-circle | Same-way turning |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Set to two-circle | **71%** ±2 | 0% | 1872 / 222 / 4 | 266 / 581 / 0 | 94% / 6% / 2371 | 52% / 48% / 773 | 18.4 / 17.5 on 697 / 537 | 90% / 10% / 2745 | 80% | 79 / 77 | 99% | 83% |
| Set to one-circle | **52%** ±2 | 0% | 1331 / 200 / 0 | 841 / 583 / 1 | 25% / 75% / 2718 | 41% / 59% / 772 | 20.2 / 18.4 on 578 / 498 | 50% / 50% / 2966 | 94% | 71 / 71 | 1% | 27% |
| Today's game, nothing set | **34%** ±2 | 0% | 831 / 162 / 2 | 1396 / 578 / 0 | 7% / 93% / 2617 | 28% / 72% / 773 | 21.4 / 19.1 on 526 / 472 | 33% / 67% / 2970 | 89% | 71 / 71 | 2% | 26% |

## Benchmark

In the set fights both bots go the set way round for the whole fight. They are scored on the fights whose first turn went the way it was set. Unrestricted is the row with nothing set.

| Fights | rate jet wins | Goal | Ended by the SAMs | Went as set, of decided | rate jet wins, went as set or not | Turning time in the set circle |
|---|---|---|---|---|---|---|
| Unrestricted | **34%** ±2 | 50% | 0% | | 34% | |
| Two-circle | **88%** ±1 | 70% | 0% | 74% (2,214) | 71% | 83% |
| One-circle | **62%** ±2 | 30% | 0% | 74% (2,214) | 52% | 73% |

## Detail by row

**Set to two-circle**: rate jet 2130, radius jet 870, ended by the SAMs 0. The longest took 296 s.
- Kills: rate jet gun 1872, missile 222, ground 4, collision 32; radius jet gun 266, missile 581, collision 23.
- First clean shot a median 32 s after the first pass, first gun hit 16 s; whoever had the first clean shot won 93% of the 629 decided fights with one. First to the six a median 94 s into the match. Match length median 79 s, mean 77 s.
- The kill comes a median 82 s into the match when rate jet wins (middle half 69 to 88), 52 s when radius jet wins (51 to 76). The first pass is at a median 52 s.
- Wins by the circle the first pass went into: two-circle 2214 decided fights, rate jet wins 88%; one-circle 14, radius jet wins 29%; no clear first turn 772.
- Seat check: team 0 wins 49% ±2 of decided fights, whichever jet it flew.
- Kills by the SAM sites: rate jet 0, radius jet 0; collisions 55.


**Set to one-circle**: rate jet 1552, radius jet 1448, ended by the SAMs 0. The longest took 200 s.
- Kills: rate jet gun 1331, missile 200, collision 21; radius jet gun 841, missile 583, ground 1, collision 23.
- First clean shot a median 19 s after the first pass, first gun hit 9 s; whoever had the first clean shot won 66% of the 282 decided fights with one. First to the six a median 89 s into the match. Match length median 71 s, mean 71 s.
- The kill comes a median 71 s into the match when rate jet wins (middle half 61 to 83), 70 s when radius jet wins (51 to 79). The first pass is at a median 52 s.
- Wins by the circle the first pass went into: two-circle 14 decided fights, rate jet wins 86%; one-circle 2214, radius jet wins 38%; no clear first turn 772.
- Seat check: team 0 wins 50% ±2 of decided fights, whichever jet it flew.
- Kills by the SAM sites: rate jet 0, radius jet 0; collisions 44.


**Today's game, nothing set**: rate jet 1011, radius jet 1989, ended by the SAMs 0. The longest took 256 s.
- Kills: rate jet gun 831, missile 162, ground 2, collision 16; radius jet gun 1396, missile 578, collision 15.
- First clean shot a median 23 s after the first pass, first gun hit 8 s; whoever had the first clean shot won 81% of the 383 decided fights with one. First to the six a median 104 s into the match. Match length median 71 s, mean 71 s.
- The kill comes a median 71 s into the match when rate jet wins (middle half 61 to 78), 71 s when radius jet wins (52 to 80). The first pass is at a median 52 s.
- Wins by the circle the first pass went into: two-circle 53 decided fights, rate jet wins 58%; one-circle 2175, radius jet wins 63%; no clear first turn 772.
- Seat check: team 0 wins 50% ±2 of decided fights, whichever jet it flew.
- Kills by the SAM sites: rate jet 0, radius jet 0; collisions 31.


## Definitions

- **Wins**: share of decided fights (a fight ends when one jet dies; if both die at once, the one hurt less before that wins, then the one with more energy).
- **Kill type**: how the loser died. Ground: flew into the ground or sea while fighting the winner.
- **First clean shot**: first jet after the first pass to have a gun solution (gun lead within 2 deg, inside 1,100 m) with the other jet's nose at least 60 deg off it.
- **First gun hit**: first jet to land a round after the first pass, head-on or not.
- **Turn flown**: how fast each jet's path really curved in the first 60 s after the first pass, straight flying included, and the circle that makes at its mean speed. Set it against the held turn in the table of jets.
- **First to the six**: first jet to hold the other's six for 2 s (inside 1,200 m, other jet within 20 deg of the nose, us within 60 deg of its tail).
- **Head-on gun kills**: gun kills where the victim's nose pointed within 60 deg of the killer.
- **First turn two-circle**: of the decided fights, the share whose first pass went into a two-circle fight (both jets turning the same way round for most of the 6 s after the pass); the rest went one-circle. The detail splits the wins by it.
- **Same-way turning**: of all the time inside 3 km with both jets turning hard, the share turning the same way round. That is two-circle, but also any tail chase, so it reads high even in one-circle rows.
