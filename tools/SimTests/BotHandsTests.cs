using System;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>Bots make only inputs a controller can, and know what an enemy did late (owner, 2026-12-31).</summary>
    public class BotHandsTests
    {
        [Test]
        public void EveryLevelFliesWithinTheController([Values(0, 1, 2)] int level, [Values(false, true)] bool airfield)
        {
            var w = MatchSetup.Create(new MatchStart { Seed = 7919, TeamSize = 2, Level = level, Airfield = airfield }, Terrain.Shared);
            var last = new Vector2[w.Aircraft.Count];
            var held = new (bool Down, float At)[w.Aircraft.Count, 4];
            for (int i = 0; i < w.Aircraft.Count; i++) for (int b = 0; b < 4; b++) held[i, b].At = -1f;
            float most = SimConfig.BotStickSpeed * SimConfig.Dt + 1e-4f;
            for (int t = 0; t < 120 * 60 && w.State == MatchState.Running; t++)
            {
                w.Tick(SimConfig.Dt);
                w.Events.Clear();
                foreach (var a in w.Aircraft.Where(a => a.Alive))
                {
                    var stick = new Vector2(a.Input.Roll, a.Input.Pitch);
                    Assert.That(stick.Length(), Is.LessThan(1.0001f), "the stick is round");
                    Assert.That(Vector2.Distance(stick, last[a.Id]), Is.LessThan(most), "and takes time to cross");
                    Assert.That(a.Input.Throttle >= 0f || a.Input.Throttle == PilotInput.SlowDown, Is.True, "no idle without the speed brake");
                    last[a.Id] = stick;
                    var buttons = new[] { a.Input.FireGun, a.Input.OverPull, a.Input.Flares, a.Input.Throttle < 0f };
                    for (int b = 0; b < 4; b++)
                    {
                        if (buttons[b] == held[a.Id, b].Down) continue;
                        Assert.That(w.Time - held[a.Id, b].At, Is.GreaterThan(SimConfig.BotButtonHold - 0.001f), "gun, limiter, flares, brake: number " + b + " changed too soon");
                        held[a.Id, b] = (buttons[b], w.Time);
                    }
                }
            }
        }

        [Test]
        public void ACornerIsReachedInATenthOfASecondAndAButtonStaysPressed()
        {
            var h = new BotHands();
            float now = 1f;
            ControlInput Ask(float roll, float pitch, bool gun)
            {
                var i = new ControlInput { Roll = roll, Pitch = pitch, FireGun = gun };
                h.Move(now += SimConfig.Dt, SimConfig.Dt, ref i);
                return i;
            }
            Assert.That(Ask(1f, 1f, true).FireGun, Is.True);
            Assert.That(Ask(1f, 1f, false).FireGun, Is.True, "a tap lasts a moment");
            ControlInput last = default;
            for (int t = 0; t < 6; t++) last = Ask(1f, 1f, false);
            Assert.That(last.FireGun, Is.False);
            Assert.That(last.Roll, Is.EqualTo(0.7071f).Within(0.001f));
            Assert.That(last.Pitch, Is.EqualTo(0.7071f).Within(0.001f));
        }

        /// <summary>A person leaves, a bot takes the seat: it does not go on from an earlier bot's stick.</summary>
        [Test]
        public void ABotNewToTheSeatStartsWithTheStickCentred()
        {
            var w = new World(3);
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 220f, new FullStick());
            T.Park(w, 1);
            T.Run(w, 1f);
            Assert.That(me.Input.Roll, Is.EqualTo(1f).Within(0.001f));
            me.Pilot = new CruisePilot();
            T.Run(w, 1f);
            me.Pilot = new FullStick();
            w.Tick(SimConfig.Dt);
            Assert.That(me.Input.Roll, Is.EqualTo(SimConfig.BotStickSpeed * SimConfig.Dt).Within(0.001f));
        }

        private sealed class FullStick : IBotPilot
        {
            public void Think(World w, Aircraft me, float dt, ref ControlInput input) => input = new ControlInput { Roll = 1f };
        }

        /// <summary>The enemy jumps sideways: the bot goes on as if it had not until its reaction time is up.</summary>
        [Test]
        public void ABotKnowsWhatAnEnemyDidOnlyAfterItsReactionTime([Values(0, 1, 2)] int level)
        {
            Vector3[] Noses(bool jump)
            {
                var w = new World(3);
                var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 220f, new BotBrain(4) { Level = BotLevels.All[level] });
                var them = T.Jet(w, 1, new Vector3(0, 6000, 2000), SimMath.Forward, 0f);
                them.Frozen = true;
                var noses = new Vector3[60];
                for (int t = 0; t < 120; t++)
                {
                    if (t == 60 && jump) them.Position = them.PrevPosition = new Vector3(900, 6000, 2600);
                    w.Tick(SimConfig.Dt);
                    if (t >= 60) noses[t - 60] = new Vector3(me.Input.Roll, me.Input.Pitch, me.Input.Throttle);
                }
                return noses;
            }
            var still = Noses(false); var jumped = Noses(true);
            int first = Enumerable.Range(0, 60).First(t => still[t] != jumped[t]);
            Assert.That(first * SimConfig.Dt, Is.EqualTo(BotLevels.All[level].Reaction).Within(0.05f));
        }
    }
}
