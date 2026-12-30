# All the Circles: vision

*Codename. This is the why. [design.md](design.md) is the what (the game as it is built today) and [roadmap.md](roadmap.md) is the when.*

## Mission

**A squad dogfighting game where the team that reads the situation, picks the right plan and flies it together wins.** Online, 1v1 to 4v4, 5 to 8 minute matches. Real flight physics you fly with a gamepad, and a strategy game underneath that holds up even without the flying.

## The feeling we're after

- **"We read it right, picked the right plan, and executed it."** The strategy win is the must-have. The best moment is the plan paying off at the merge.
- **A squad, not an ace.** No lone pilot turns the tide. Teamwork (covering, bracketing, baiting, sharing what you see) beats individual skill.
- **Mess up either half and you're toast.** A great plan flown badly loses, and great flying from a bad position loses. The exact split between plan and stick is a tuning knob, set by play-testing.
- **Short and repeatable.** 5 to 8 minutes a match, so you can try a different plan next round.

Strategic depth comes from three places, each tested in simulation before it ships:
1. **Team plans and roles:** stacking high and low, bracketing, baiting, splitting, when to commit.
2. **The pre-match choice:** the jet. Each one is good at a different fight.
3. **Information and stealth:** what you can see, what gives you away, where you can hide.

## The two bars

The game works if it clears both. Every feature is judged against them.

### 1. Look and feel
Smooth, good-looking and fun just to fly around, with nobody to shoot. This is the entry bar: if flying isn't a joy on its own, nothing else matters.

- Real physics, simple controls. The jet is a true flight model (lift, drag, stall, energy), but the player never fights it. A flight computer turns the stick into "pull this hard, roll this fast" and keeps the jet out of trouble.
- Clean, readable visuals: a horizon you can trust, speed you can feel, a HUD that shows only what matters (speed in knots and Mach).
- Controls feel like a modern flight game on a controller (MSFS/FlightGear layout), with keyboard and mouse as equals.

### 2. Strategy you can simulate
Take away the stick skill and the strategy should still be a good game: plans with trade-offs, resources that run short, information you don't fully have, and **strategies that beat and lose to each other, rock-paper-scissors style**. Think of it as "would this work as a board game", but as a lens, not a literal board game: the test is that the strategic layer can be broken down into strategies, simulated against each other, and the results show a counter cycle with no single best plan.

Questions to ask of any mechanic:
- What decision does the player make, and what does it cost?
- What beats it, and what does it beat?
- When does it matter: before the merge, during it, or after?
- Does it create a guess (hidden information, a bluff) or is the right answer always obvious?

## Principles

1. **Simple for the player, complex behind the scenes.** "Arcade" means easy to use, never fake physics. Fewer buttons is better: if the game plays the same with an input automated (like flares), automate it.
2. **Outcomes come out of the simulation, not rules.** Whether a missile reaches you or a flare fools it follows from heat, energy, geometry and drag. No dice rolls, no hit chances, no scripted counters. If a rock-paper-scissors exists, it should come out of the physics.
3. **Every advantage has a price.** Speed on the burner costs heat: you become an easier missile target. Altitude costs time. Shooting early costs a missile. Hiding low costs energy and sight.
4. **The SAM sites are the clock.** Time pressure is physical, not a timer: sites with real missiles fill the map from its edges to the middle until a side has won (fuel did this job until 2026-12-21). Most matches end within 8 minutes, and all of them within about 15.
5. **Teamwork over heroics.** Mechanics should reward coordination: shared sensors, mutual support, roles that need each other.
6. **Bots play by the player's rules.** Same physics, same stick, same sensors. No cheating AI.
7. **The sim is engine-free.** Pure C#, deterministic and testable from the command line, so it can become a server-authoritative online game.
8. **Everything built in code.** Procedural terrain, models and sky. No asset pipeline to maintain while the design is still moving. **Sound** has to sound awesome and cinematic (heard from outside, like the chase camera). Generated sound is in the game (`game/Audio`, 2026-12-05); whether to keep it or move to licensed recordings is still open.

## How we got here

The project has changed direction several times in a short time. That is fine while finding the game; the record is here so old decisions aren't repeated by accident.

| When | Direction | What we kept | What we learned |
|---|---|---|---|
| 2026-12-02 | **Unity sandbox.** Five aircraft (Interceptor, Dogfighter, Missile Truck, AWACS, Stealth), radar and IR missiles, notching, datalink, jamming. | The engine-free sim, NUnit tests, the bot-vs-bot balance harness. | Replaced within a day by a simpler core loop. |
| 2026-12-02 | **Moved to Godot 4.7 (C#).** | The sim moved across unchanged, which proved the engine-free split. | |
| 2026-12-02 | **Arcade model.** Three jets and three verbs: Missile > Boost > Turn > Missile. Scripted shot quality and a countermeasure rule. Fuel clock, map command view, procedural sound. | Fuel as the clock, the map positioning phase, controller support, dev-mode sliders. | "Arcade" had been misread as simplified physics. What was wanted was simple controls on real physics. |
| 2026-12-03 to 04 | **Flight sim rebuild.** 6-DOF flight model and fly-by-wire, procedural world, then the match moved onto it with physical weapons. The arcade model was removed. | Everything current. | Flight feel and visuals approved by play-testing. The strategy layer is now the thin part. |

## Where it stands

Bar 1 (look and feel) is largely met for flying; the full match still needs play-testing. Bar 2 (strategy you can simulate) is the open question: the positioning phase, lock, heat and sensors give real decisions, but nobody has yet checked whether they add up to strategies that counter each other. That is the next phase on the [roadmap](roadmap.md).
