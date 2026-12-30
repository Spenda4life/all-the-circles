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
- 1,000 fights a row, seeds from 10001; no time limit: the SAM sites end what the jets don't.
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
    "fights": 1000,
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


Each row is 1,000 fights: the first 1,000 seeds from 10001 whose jet draw is one rate jet against one radius jet (up to seed 11965). Shares are of decided fights unless marked; ± is the 95% interval.

| Condition | rate jet wins | Ended by the SAMs | Kills by rate jet: gun / missile / ground | Kills by radius jet: gun / missile / ground | First clean shot: rate jet / radius jet / none | First gun hit: rate jet / radius jet / none | Turn flown, deg/s on m: rate jet / radius jet | First to the six: rate jet / radius jet / none | Head-on gun kills | Length s, median / mean | First turn two-circle | Same-way turning |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Set to two-circle | **78%** ±3 | 5% | 657 / 93 / 0 | 113 / 86 / 0 | 74% / 26% / 169 | 66% / 34% / 88 | 13.4 / 12.1 on 1256 / 645 | 36% / 64% / 618 | 26% | 200 / 245 | 89% | 74% |
| Set to one-circle | **36%** ±3 | 4% | 263 / 71 / 0 | 513 / 114 / 0 | 48% / 52% / 239 | 23% / 77% / 77 | 16.2 / 14.2 on 846 / 526 | 14% / 86% / 576 | 53% | 206 / 239 | 12% | 31% |
| Today's game, nothing set | **60%** ±3 | 4% | 447 / 131 / 0 | 168 / 211 / 0 | 49% / 51% / 128 | 35% / 65% / 115 | 13.0 / 11.7 on 1057 / 644 | 32% / 68% / 356 | 13% | 188 / 236 | 49% | 61% |

## Benchmark

In the set fights both bots go the set way round for the whole fight. They are scored on the fights whose first turn went the way it was set. Unrestricted is the row with nothing set.

| Fights | rate jet wins | Goal | Ended by the SAMs | Went as set, of decided | rate jet wins, went as set or not | Turning time in the set circle |
|---|---|---|---|---|---|---|
| Unrestricted | **60%** ±3 | 50% | 4% | | 60% | |
| Two-circle | **85%** ±2 | 70% | 5% | 84% (838) | 78% | 74% |
| One-circle | **29%** ±3 | 30% | 4% | 83% (831) | 36% | 69% |

## Detail by row

**Set to two-circle**: rate jet 778, radius jet 222, ended by the SAMs 51. The longest took 933 s.
- Kills: rate jet gun 657, missile 93, arena 28; radius jet gun 113, missile 86, arena 23.
- First clean shot a median 70 s after the first pass, first gun hit 51 s; whoever had the first clean shot won 74% of the 831 decided fights with one. First to the six a median 180 s into the match. Match length median 200 s, mean 245 s.
- The kill comes a median 199 s into the match when rate jet wins (middle half 144 to 304), 204 s when radius jet wins (143 to 315). The first pass is at a median 68 s.
- Wins by the circle the first pass went into: two-circle 838 decided fights, rate jet wins 85%; one-circle 106, radius jet wins 69%; no clear first turn 56.
- Seat check: team 0 wins 53% ±3 of decided fights, whichever jet it flew.
- Kills by the SAM sites: rate jet 28, radius jet 23; collisions 0.


**Set to one-circle**: rate jet 356, radius jet 644, ended by the SAMs 37. The longest took 931 s.
- Kills: rate jet gun 263, missile 71, collision 2, arena 20; radius jet gun 513, missile 114, arena 17.
- First clean shot a median 50 s after the first pass, first gun hit 23 s; whoever had the first clean shot won 61% of the 761 decided fights with one. First to the six a median 137 s into the match. Match length median 206 s, mean 239 s.
- The kill comes a median 178 s into the match when rate jet wins (middle half 118 to 273), 221 s when radius jet wins (155 to 309). The first pass is at a median 68 s.
- Wins by the circle the first pass went into: two-circle 113 decided fights, rate jet wins 73%; one-circle 831, radius jet wins 71%; no clear first turn 56.
- Seat check: team 0 wins 52% ±3 of decided fights, whichever jet it flew.
- Kills by the SAM sites: rate jet 20, radius jet 17; collisions 2.


**Today's game, nothing set**: rate jet 602, radius jet 398, ended by the SAMs 43. The longest took 928 s.
- Kills: rate jet gun 447, missile 131, arena 24; radius jet gun 168, missile 211, arena 19.
- First clean shot a median 52 s after the first pass, first gun hit 31 s; whoever had the first clean shot won 68% of the 872 decided fights with one. First to the six a median 133 s into the match. Match length median 188 s, mean 236 s.
- The kill comes a median 202 s into the match when rate jet wins (middle half 129 to 327), 162 s when radius jet wins (121 to 255). The first pass is at a median 68 s.
- Wins by the circle the first pass went into: two-circle 466 decided fights, rate jet wins 60%; one-circle 479, radius jet wins 39%; no clear first turn 55.
- Seat check: team 0 wins 51% ±3 of decided fights, whichever jet it flew.
- Kills by the SAM sites: rate jet 24, radius jet 19; collisions 0.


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
