using System;
using System.Numerics;
using AllTheCircles.Sim;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// The cartoon theme's shot cues (<see cref="ShotQuality"/>): a missile shot rated by its chance against the target's
    /// best answer, and the odds of living through an incoming one for each effort. The cues have to be honest: the odds
    /// they show must be the odds the sim then plays out.
    /// </summary>
    public class ShotQualityTests
    {
        private static (World w, Aircraft shooter, Aircraft target) Chase(float range, float aspectDeg = 0f)
        {
            var w = new World(3);
            var target = T.Jet(w, 1, new Vector3(0, 6000, range), SimMath.Yaw(SimMath.Forward, aspectDeg * SimMath.Deg2Rad), 230f, new CruisePilot { Speed = 230f });
            var shooter = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 250f, new CruisePilot { Speed = 250f });
            return (w, shooter, target);
        }

        [Test]
        public void CloseBehindIsBetterThanFarOrHeadOn()
        {
            float Rate(float range, float aspect = 0f) { var (_, s, t) = Chase(range, aspect); return ShotQuality.Rate(s, t); }
            foreach (float r in new[] { 1000f, 2000f, 3500f, 5000f, 7000f, 9000f })
                TestContext.WriteLine($"{r,6:0} m: from behind {Rate(r):P0}, crossing {Rate(r, 90f):P0}, head-on {Rate(r, 180f):P0}");
            Assert.That(Rate(2000f), Is.GreaterThan(Rate(2000f, 180f)), "the tail beats the nose");
            Assert.That(Rate(1000f), Is.GreaterThan(Rate(3500f)), "closer is better");
            Assert.That(Rate(9000f), Is.EqualTo(0f), "far behind: out of reach");
        }

        private static (World w, Aircraft me, Missile m) Incoming(float behind, float threshold = 1.5f)
        {
            var w = new World(4);
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 250f);
            me.Body.Power = 1f; // already at full dry, as the runs below fly: the prediction takes the engine as it is
            var them = T.Jet(w, 1, new Vector3(0, 6000, -30000), SimMath.Forward);
            var m = new Missile
            {
                Id = 100, Def = WeaponDefs.Missile, ShooterId = them.Id, Team = 1, TargetId = me.Id, TrackId = me.Id,
                Position = me.Position - SimMath.Forward * behind, Velocity = SimMath.Forward * 650f,
                Mass = WeaponDefs.Missile.LaunchMass - 10f, Age = 2f, FlareThreshold = threshold,
            };
            m.PrevPosition = m.Position;
            w.Missiles.Add(m);
            return (w, me, m);
        }

        private static float[] Predicted(float behind)
        {
            var (_, me, m) = Incoming(behind);
            var s = new float[ShotQuality.Efforts];
            ShotQuality.Defence(m, me, s);
            return s;
        }

        [Test]
        public void FarOutItCannotCatchYou()
        {
            foreach (float d in new[] { 1500f, 2500f, 3500f, 4500f, 6000f, 9000f })
            {
                var s = Predicted(d);
                TestContext.WriteLine($"{d,6:0} m behind: fly on {s[0]:P0}, best turn {s[1]:P0}, cash in {s[2]:P0}");
            }
            Assert.That(Predicted(9000f), Is.All.EqualTo(1f));
            Assert.That(Predicted(2500f)[0], Is.LessThan(1f), "close in it can");
        }

        /// <summary>
        /// Holding the cash-in with a missile coming breaks at the hardest turn; flares are pressed in the window, as the cue
        /// says. Over seekers of every rejection, the share that live must be near what the cue showed. (Measured: with
        /// today's missile, breaking hard pays little or loses, as it drags the jet out of its own flares' gate.)
        /// </summary>
        [TestCase(2500f)]
        [TestCase(3500f)]
        public void TheOddsShownAreTheOddsPlayedOut(float behind)
        {
            bool auto = WeaponDefs.Flare.Auto;
            WeaponDefs.Flare.Auto = false; // the player's button, as in the cartoon theme
            try
            {
                var predicted = Predicted(behind);
                const int seekers = 16;
                float Lived(bool cashIn)
                {
                    int lived = 0;
                    for (int i = 0; i < seekers; i++)
                    {
                        float threshold = 1f + WeaponDefs.Missile.FlareRejection * (i + 0.5f) / seekers;
                        var (w, me, _) = Incoming(behind, threshold);
                        var pilot = new PlayerPilot { Stick = new ControlInput { Throttle = 0.6f }, SpendTurn = cashIn }; // full dry: on the burner no flare outshines you
                        me.Pilot = pilot;
                        bool broke = false;
                        T.Run(w, 20f, () =>
                        {
                            broke |= pilot.Defending;
                            pilot.FlaresHeld = ShotQuality.MostUrgent(w, me, out float t) != null && t < WeaponDefs.Flare.AutoFirst && t > WeaponDefs.Flare.AutoLast;
                        });
                        if (cashIn) Assert.That(broke, "holding the cash-in with a missile coming breaks");
                        if (me.Alive && me.Health >= me.Def.Health) lived++;
                    }
                    return lived / (float)seekers;
                }
                float flyOn = Lived(false), cash = Lived(true);
                TestContext.WriteLine($"{behind} m: fly on predicted {predicted[0]:P0} lived {flyOn:P0}; cash in predicted {predicted[2]:P0} lived {cash:P0}");
                Assert.That(flyOn, Is.EqualTo(predicted[0]).Within(0.3f), "flying on");
                Assert.That(cash, Is.EqualTo(predicted[2]).Within(0.3f), "cashing in");
            }
            finally { WeaponDefs.Flare.Auto = auto; }
        }
    }
}
