# All the Circles: vision

*Codename. This is the why. [design.md](design.md) is the what (the game as it is built today) and [roadmap.md](roadmap.md) is the when.*

## Mission

**An online dogfighting game, 1v1 to 4v4, that is simple to pick up and deep to master: real flight physics you fly with a gamepad, and a strategy game underneath that would be fun even without the flying.**

## The two bars

The game works if it clears both. Every feature is judged against them.

### 1. Look and feel
Smooth, good-looking and fun just to fly around, with nobody to shoot. This is the entry bar: if flying isn't a joy on its own, nothing else matters.

- Real physics, simple controls. The jet is a true flight model (lift, drag, stall, energy, fuel), but the player never fights it. A flight computer turns the stick into "pull this hard, roll this fast" and keeps the jet out of trouble.
- Clean, readable visuals: a horizon you can trust, speed you can feel, a HUD that shows only what matters (speed in knots and Mach).
- Controls feel like a modern flight game on a controller (MSFS/FlightGear layout), with keyboard and mouse as equals.

### 2. The board-game test
Take away the stick skill and the mechanics should still be a good game: decisions with trade-offs, resources that run short, information you don't fully have, and moves that counter other moves. If the game could be played as a board game and that board game would be fun, the strategy is real.

Questions to ask of any mechanic:
- What decision does the player make, and what does it cost?
- What beats it, and what does it beat?
- When does it matter: before the merge, during it, or after?
- Does it create a guess (hidden information, a bluff) or is the right answer always obvious?

## Principles

1. **Simple for the player, complex behind the scenes.** "Arcade" means easy to use, never fake physics.
2. **Outcomes come out of the simulation, not rules.** Whether a missile reaches you or a flare fools it follows from heat, energy, geometry and drag. No dice rolls, no hit chances, no scripted counters. If a rock-paper-scissors exists, it should come out of the physics.
3. **Every advantage has a price.** Speed costs heat and fuel. Altitude costs time. Shooting early costs a missile. Hiding low costs energy and sight.
4. **Fuel is the clock.** Time pressure is physical, not a timer.
5. **Bots play by the player's rules.** Same physics, same stick, same sensors. No cheating AI.
6. **The sim is engine-free.** Pure C#, deterministic and testable from the command line, so it can become a server-authoritative online game.
7. **Everything built in code.** Procedural terrain, models, sky and sound. No asset pipeline to maintain while the design is still moving.

## How we got here

The project has changed direction several times in a short time. That is fine while finding the game; the record is here so old decisions aren't repeated by accident.

| When | Direction | What we kept | What we learned |
|---|---|---|---|
| 2026-12-02 | **Unity sandbox.** Five aircraft (Interceptor, Dogfighter, Missile Truck, AWACS, Stealth), radar and IR missiles, notching, datalink, jamming. | The engine-free sim, NUnit tests, the bot-vs-bot balance harness. | Replaced within a day by a simpler core loop. |
| 2026-12-02 | **Moved to Godot 4.7 (C#).** | The sim moved across unchanged, which proved the engine-free split. | |
| 2026-12-02 | **Arcade model.** Three jets and three verbs: Missile > Boost > Turn > Missile. Scripted shot quality and a countermeasure rule. Fuel clock, map command view, procedural sound. | Fuel as the clock, the map positioning phase, controller support, dev-mode sliders. | "Arcade" had been misread as simplified physics. What was wanted was simple controls on real physics. |
| 2026-12-03 to 04 | **Flight sim rebuild.** 6-DOF flight model and fly-by-wire, procedural world, then the match moved onto it with physical weapons. The arcade model was removed. | Everything current. | Flight feel and visuals approved by play-testing. The strategy layer is now the thin part. |

## Where it stands

Bar 1 (look and feel) is largely met for flying; the full match still needs play-testing. Bar 2 (the board-game test) is the open question: the positioning phase, fuel, heat and sensors give real decisions, but nobody has yet checked whether they add up to a good strategy game. That is the next phase on the [roadmap](roadmap.md).
