# All the Circles: design

*Codename. Arcade online dogfighting, 2v2 to 4v4, elimination.*

## Pitch

Real air combat boiled down to a handful of rules you can learn in one match and keep mastering for a hundred. Each player picks one of five aircraft. The five roles counter each other the way real roles do, so team composition and positioning matter as much as aim.

**Pillars**
1. **Energy is life.** Speed and altitude are one budget. Every hard turn spends it, and every dive buys it back.
2. **Information wins.** You can only shoot what someone on your team can see.
3. **Every weapon has a counter you fly.** You defeat missiles with maneuvers (notch, drag, break), not a cooldown button.
4. **Readable at a glance.** The HUD teaches the systems: why you can't shoot, why their missile missed, what to do now.

## Match format

- 2v2, 3v3 or 4v4. Each player picks one aircraft. Maximum one AWACS per team.
- Elimination: the last team with a surviving aircraft wins the round. No respawns.
- Best of N rounds (not built yet; the sandbox plays single rounds).
- 10-minute round limit. At time, the team with more planes alive wins; equal counts are a draw.
- Arena: 35 km radius. Leaving it for 15 s destroys you. The ground is lethal.

## Core systems

### 1. Energy (flight model)
Arcade rules that keep the BFM concepts (`Assets/AllTheCircles/Sim/FlightModel.cs`):

| Rule | Effect in play |
|---|---|
| Velocity is always along the nose | Simple to fly. No sideslip or AoA. |
| `dv/dt = thrust − drag − turn bleed − g·sin(climb)` | Climbs cost speed, dives give it back. Energy is conserved without thrust or drag. |
| Turn rate peaks at **corner speed** (lift-limited below it, G-limited above it) | Too fast or too slow, you turn worse. Fly near corner speed in a knife fight. |
| Pulling hard bleeds speed ∝ load² | Whether a turn is sustainable depends on the plane. The Dogfighter can hold one, the Interceptor can't. |
| Below stall speed the nose falls | Stall is punished, but you can recover. |
| Thrust fades above 12 km | Soft ceiling. |

The HUD shows speed (white at corner speed), G, and an energy bar (energy height = altitude + v²/2g).

### 2. Sensors
- **Visual:** 3 km, any aspect. Stealth doesn't help.
- **Radar:** forward cone (±60°; the AWACS sees 360°). Range = radar range × target signature. Enemy jamming shortens it by 40%.
- **The notch:** doppler radars filter out targets moving perpendicular to them (radial speed under 25 m/s). Beaming hides you from radars beyond 3 km and from radar missile seekers. Exceptions: big targets (signature ≥ 1.5) can't notch, and the AWACS radar ignores the notch.
- **RWR:** warns when a (non-LPI) radar locks you (*SPIKED*) and when a radar missile goes active on you (*MISSILE*, with bearing). **IR missiles give no warning.**

### 3. Datalink
While your team's AWACS is alive, everyone sees everything any teammate sees. The AWACS also calls out every missile it can see (within 15 km of it), including IR shots. Without the AWACS, each pilot only knows their own contacts. HUD contacts seen only through the datalink are tagged `(DL)`.

### 4. Weapons
| Weapon | Range | Guidance | Defeated by |
|---|---|---|---|
| **Radar missile** | 0.6–16 km launch | Proportional navigation. Needs updates (from your radar or the AWACS) until it goes active at 6 km. | **Notch** (1.5 s at the beam), **drag** (outrun its unpowered coast), **chaff** (works mainly while beaming), losing the shooter's support before it goes active |
| **IR missile** | 0.3–3.2 km (full range from behind, half head-on) | Fire-and-forget. Target within 20° of your nose. | **Flares** (better against head-on shots), out-turning the seeker cone, outrunning a long shot |
| **Gun** | ~1.2 km | Ballistic, inherits your velocity. Lead pipper on a locked target. | Not being in front of a gun |

Missiles have a 6 s (radar) or 2.5 s (IR) motor, then coast and slow down from drag, from maneuvering, and when climbing. A missile below its minimum speed is defeated. That's why "drag" works and why max-range shots at a fleeing target miss.

### 5. Countermeasures
Limited flares and chaff with a 0.4 s cooldown. Chaff alone rarely works. Chaff while beaming is the textbook defense.

### 6. Abilities
- **AWACS jam (Space):** for 8 s, enemy radars within 30 km of the AWACS lose 40% range. 30 s cooldown.
- **Stealth bays:** firing opens the bays for 3 s, raising the stealth's signature from 0.25 to 0.6.

## The five aircraft

Stats live in `Assets/AllTheCircles/Sim/Definitions.cs`. Change them there and rerun the balance harness.

| | Interceptor | Dogfighter | Missile Truck | AWACS | Stealth |
|---|---|---|---|---|---|
| Real analogue | MiG-25 / F-14 | F-16 / Su-27 | F-15E / Su-30 | E-2 / E-3 | F-22 / F-35 |
| Top speed (m/s) | **360** | 300 | 300 | 190 | 320 |
| Turn (°/s @ corner) | 13 @ 230 | **22 @ 170** | 14 @ 200 | 8 @ 140 | 17 @ 200 |
| Radar (km, vs sig 1) | 12 | 9 | **18** | **30, 360°** | 13 (LPI) |
| Signature | 1.0 | 0.55 | 1.3 | 2.0 | **0.25** |
| Radar / IR / gun | 4 / 0 / 300 | 2 / 4 / 500 | **8** / 0 / 300 | none | 2 / 2 / 300 |
| Special | Drags missiles | Out-turns everything | Volume of fire | Datalink hub, missile call-outs, sees stealth (×0.5 floor), ignores notch, jam | Silent locks (LPI), tiny signature |

## The counter loop

**Short version:** range beats turn, turn beats speed, speed beats range. Stealth beats radar, and the AWACS beats stealth.

```
          Missile Truck
          ▲          │
  out-runs│          │out-ranges
          │          ▼
  Interceptor ◀── Dogfighter
           out-turns / hides (small signature)

  Stealth ──beats──▶ Truck, Interceptor (can't be seen, so can't be shot)
  AWACS   ──counters─▶ Stealth (sees it at half range, shares it with everyone)
```

**Real-world reasoning:**
- **Truck > Dogfighter:** a long radar and 8 missiles against a short-radar jet that has to cross 15 km of sky to reach a merge.
- **Dogfighter > Interceptor:** the Dogfighter's small signature keeps it hidden from the Interceptor's weaker radar until it's close, and inside 3 km nothing out-turns it.
- **Interceptor > Truck:** it shoots first from higher speed, then turns cold and drags the Truck's missiles out of energy.
- **Stealth > Truck / Interceptor:** they can't lock what their radar can't see, and the Stealth's own locks give no warning.
- **AWACS > Stealth:** its low-band radar floor spots stealth at half range, and the datalink hands that track to the whole team.

### Measured by the balance harness (bot vs bot)

`dotnet run -c Release --project tools/BalanceHarness -- 40` gives row wins / losses / draws over 40 fights:

```
                 Intcpt        Dogftr         Truck       Stealth
Intcpt                -        2/36/2        26/7/7       14/25/1
Dogftr           36/2/2             -        4/36/0       16/23/1
Truck            7/26/7        36/4/0             -       16/23/1
Stealth         25/14/1       23/16/1       23/16/1             -

Truck alone vs Stealth: 16/23/1.   Truck + AWACS vs Stealth: 24/2/14.
Truck + AWACS vs Truck + Dogfighter: 1/32/7.   Balanced 4v4 (AWACS side vs 4 fighters): 4/32/4.
```

(Rerun the harness after any stat change.)

**Where it stands**
- ✅ Truck > Dogfighter > Interceptor > Truck works as a clean triangle.
- ✅ Stealth beats the radar planes, and adding an AWACS flips Truck vs Stealth.
- ⚠️ **Stealth is too strong.** It wins or ties against everything one-on-one. Design intent: the Dogfighter should beat it in the merge (bots can't find it until 3 km, then lose the fight).
- ⚠️ **The AWACS isn't worth a fighter slot yet** with bots. A team that trades a fighter for an AWACS loses most 2v2 and 4v4 bot matches. See open questions.
- Bots are deliberately imperfect (reaction delay, ±15° beam error) and are the main source of error here. Human play-testing comes next.

## Open design questions
1. **AWACS value.** Options: (a) the AWACS is a free extra slot (4 fighters + AWACS), (b) a stronger datalink, e.g. teammates' missiles go active further out or use the AWACS track for mid-course updates, (c) a respawn or "command" mechanic tied to the AWACS staying alive, (d) score or win conditions that reward protecting it.
2. **Stealth vs Dogfighter.** Give the Dogfighter an IRST (short passive infrared detection, e.g. 6 km, ignores signature)? That's realistic for Su-27/Rafale-type jets.
3. **Rounds and economy.** Best-of-N with re-picks between rounds would let teams counter-pick, which is the RPS payoff.
4. **Terrain.** Ground clutter and terrain masking would make low-altitude ingress a real tactic (see roadmap).
5. **Interceptor identity.** It currently has no IR missiles. Fine for "pure BVR", but is a gun-only merge too punishing?
