# Sim report: one-held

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

- Rows: Set to one-circle (match start, every turn set to one-circle)
- Gun damage 10 a hit (10 hits kill); head-on gun shots allowed.
- Start: opposite headings 150-400 m abeam, 3000-6000 m up (±30 m each), entry 1.1 x each jet's own corner speed.
- 1,500 fights a row, seeds from 120001; no time limit: the SAM sites end what the jets don't.
- Match rows (start: match) are the game's own 1v1 bot match, built by `MatchSetup.Create`: `AircraftDefs`' rate jet (flown as rate jet) against its radius jet (as radius jet), the game's bot defaults (`BotStyle.Full`), two missiles each and rounds, its spawn 30 km apart, no time limit, the SAM sites, and each team's plan drawn as `OnlineHost` draws it for a team with no people. The spec's jets, per-jet strategy and the weapons, circle, start and time-limit restrictions do not apply to them; the flight and gun rules, the matchup reading and the circle release do, with each row's overrides, and `ownCircle` sets that jet's circle pick.

<details><summary>Spec file (resolved)</summary>

```json
{
  "name": "one-held",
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
    "fights": 1500,
    "firstSeed": 120001,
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
      "label": "Set to one-circle",
      "circle": "free",
      "weapons": "full",
      "start": "match",
      "firstTurn": "one-circle",
      "everyTurn": true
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

Each row is 1,500 fights: the first 1,500 seeds from 120001 whose jet draw is one rate jet against one radius jet (up to seed 123061). Shares are of decided fights unless marked; ± is the 95% interval.

| Condition | rate jet wins | Ended by the SAMs | Kills by rate jet: gun / missile / ground | Kills by radius jet: gun / missile / ground | First clean shot: rate jet / radius jet / none | First gun hit: rate jet / radius jet / none | Turn flown, deg/s on m: rate jet / radius jet | First to the six: rate jet / radius jet / none | Head-on gun kills | Length s, median / mean | First turn two-circle | Same-way turning |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Set to one-circle | **36%** ±2 | 0% | 291 / 248 / 1 | 951 / 2 / 0 | 2% / 98% / 899 | 7% / 93% / 225 | 16.7 / 15.2 on 859 / 593 | 6% / 94% / 1423 | 74% | 79 / 84 | 0% | 63% |

## Detail by row

**Set to one-circle**: rate jet 546, radius jet 954, ended by the SAMs 0. The longest took 602 s.
- Kills: rate jet gun 291, missile 248, ground 1, collision 6; radius jet gun 951, missile 2, collision 1.
- First clean shot a median 9 s after the first pass, first gun hit 12 s; whoever had the first clean shot won 90% of the 601 decided fights with one. First to the six a median 95 s into the match. Match length median 79 s, mean 84 s.
- The kill comes a median 67 s into the match when rate jet wins (middle half 51 to 96), 80 s when radius jet wins (66 to 101). The first pass is at a median 52 s.
- Wins by the circle the first pass went into: two-circle 2 decided fights, rate jet wins 100%; one-circle 1273, radius jet wins 75%; no clear first turn 225.
- Seat check: team 0 wins 50% ±3 of decided fights, whichever jet it flew.
- Kills by the SAM sites: rate jet 0, radius jet 0; collisions 7.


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
