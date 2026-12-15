using System;
using System.Numerics;
using AllTheCircles.Sim;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// The cartoon theme's missile game (<see cref="MissileDef.Grip"/>, <see cref="ShotQuality"/>), read like hit points. A
    /// shot's lock starts higher from the tail, charged and on a hot target; in flight the target's heat feeds it and turning
    /// (far more, spending energy in the turn) and flares drain it; empty, it is shaken off. The cue that says which effort
    /// is enough has to be right when that effort is flown.
    /// </summary>
    public class ShotQualityTests
    {
        private static Aircraft Jet(World w, float speed = 250f)
        {
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, speed);
            me.Body.Power = 1f; // full dry, as the runs below fly
            me.Temperature = 1f;
            return me;
        }

        [Test]
        public void TheHardestTurnHealsSeveralTimesTheSustainedTurn()
        {
            var d = WeaponDefs.Missile;
            foreach (float v in new[] { 180f, 250f, 320f })
            {
                var me = Jet(new World(3), v);
                float best = ShotQuality.TurnHealOver(d, me, false, 6f), hard = ShotQuality.TurnHealOver(d, me, true, 6f);
                TestContext.WriteLine($"{v} m/s, 6 s: the sustained turn takes {best:0} lock, the hardest {hard:0}");
                Assert.That(hard, Is.GreaterThan(3f * best), $"{v} m/s: spending energy pays");
            }
            Assert.That(ShotQuality.TurnHeal(d, 0f, 50f), Is.EqualTo(0f), "bleeding on a straight line is no defence");
        }

        [Test]
        public void FlaresDoMostOnTheBeamAndLittleOnTheBurner()
        {
            var w = new World(3);
            var me = Jet(w);
            var d = WeaponDefs.Missile;
            float tail = ShotQuality.FlarePair(d, me, me.Position - SimMath.Forward * 2000f);
            float beam = ShotQuality.FlarePair(d, me, me.Position + SimMath.Right * 2000f);
            me.Body.Power = 2f;
            me.Temperature = Heat.Engine(me.Body);
            float burner = ShotQuality.FlarePair(d, me, me.Position - SimMath.Forward * 2000f);
            TestContext.WriteLine($"a pair takes: from behind {tail:0}, on the beam {beam:0}, from behind on the burner {burner:0}");
            Assert.That(beam, Is.GreaterThan(tail));
            Assert.That(burner, Is.LessThan(tail * 0.5f));
        }

        [Test]
        public void TheStartingLockRewardsTheTailTheChargeAndAHotTarget()
        {
            ShotQuality.Start Lock(float aspect, float charge = 0f, float power = 1f)
            {
                var w = new World(3);
                var target = T.Jet(w, 1, new Vector3(0, 6000, 3000), SimMath.Yaw(SimMath.Forward, aspect * SimMath.Deg2Rad), 230f);
                target.Body.Power = power;
                target.Temperature = Heat.Engine(target.Body);
                var shooter = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 250f);
                shooter.LockTargetId = target.Id;
                shooter.LockCharge = charge;
                return ShotQuality.StartLock(shooter, target);
            }
            var d = WeaponDefs.Missile;
            float tail = Lock(0f).Total, beam = Lock(90f).Total, nose = Lock(180f).Total;
            float charged = Lock(0f, 1f).Total, hot = Lock(0f, 0f, 2f).Total, all = Lock(0f, 1f, 2f).Total;
            TestContext.WriteLine($"starting lock: tail {tail:0}, beam {beam:0}, head-on {nose:0}; tail charged {charged:0}, on a burner {hot:0}, both {all:0} (most {d.GripMax:0})");
            Assert.That(tail, Is.GreaterThan(beam));
            Assert.That(beam, Is.GreaterThan(nose));
            Assert.That(Lock(180f).Aspect, Is.LessThan(0.5f), "head-on: nothing for the aspect");
            Assert.That(charged - tail, Is.EqualTo(d.GripCharge).Within(0.01f));
            Assert.That(hot - tail, Is.GreaterThan(d.GripHeat * 0.7f), "fresh off the burner: most of the heat part");
            Assert.That(all, Is.LessThanOrEqualTo(d.GripMax));
        }

        [Test]
        public void HeatFeedsTheLockFromBehindAndNotHeadOn()
        {
            var w = new World(3);
            var me = Jet(w);
            var d = WeaponDefs.Missile;
            Vector3 behind = me.Position - SimMath.Forward * 2000f, ahead = me.Position + SimMath.Forward * 2000f;
            float dry = ShotQuality.Dot(d, me, behind);
            me.Temperature = 3f;
            float hot = ShotQuality.Dot(d, me, behind), nose = ShotQuality.Dot(d, me, ahead);
            TestContext.WriteLine($"lock a second from behind: dry {dry:0.0}, hot {hot:0.0}; head-on {nose:0.0}");
            Assert.That(hot, Is.EqualTo(3f * dry).Within(0.01f));
            Assert.That(nose, Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void TheJetHeatsUpQuicklyAndCoolsSlowly()
        {
            var w = new World(3);
            var me = Jet(w);
            T.Jet(w, 1, new Vector3(0, 6000, -30000), SimMath.Forward); // someone to fight, or the match is over at once
            var pilot = new PlayerPilot { Stick = new ControlInput { Throttle = 1f } };
            me.Pilot = pilot;
            T.Run(w, 3f, () => { });
            float hot = me.Temperature;
            pilot.Stick = new ControlInput { Throttle = 0.6f };
            T.Run(w, 3f, () => { });
            float after = me.Temperature;
            TestContext.WriteLine($"temperature: 3 s on the burner {hot:0.00}, then 3 s at full dry {after:0.00} (dry 1)");
            Assert.That(hot, Is.GreaterThan(2f), "the burner heats it within seconds");
            Assert.That(after, Is.GreaterThan(1f + 0.4f * (hot - 1f)), "and it is still hot well after");
        }

        private enum Effort { FlyOn, Sustained, MaxTurn, MaxTurnAndFlares }

        private static (World w, Aircraft me, Missile m) Incoming(float behind)
        {
            var w = new World(4);
            var me = Jet(w);
            var them = T.Jet(w, 1, new Vector3(0, 6000, -30000), SimMath.Forward);
            var m = new Missile
            {
                Id = 100, Def = WeaponDefs.Missile, ShooterId = them.Id, Team = 1, TargetId = me.Id, TrackId = me.Id,
                Position = me.Position - SimMath.Forward * behind, Velocity = SimMath.Forward * 650f,
                Mass = WeaponDefs.Missile.LaunchMass - 10f, Age = 2f,
            };
            m.PrevPosition = m.Position;
            w.Missiles.Add(m);
            return (w, me, m);
        }

        /// <summary>Fly one effort against a missile <paramref name="behind"/> m back: was it shaken off?</summary>
        private static bool ShakesIt(float behind, Effort e, out float gripLeft) => ShakesIt(behind, e, out gripLeft, out _);

        private static bool ShakesIt(float behind, Effort e, out float gripLeft, out float seconds)
        {
            var (w, me, m) = Incoming(behind);
            var pilot = new PlayerPilot
            {
                Stick = new ControlInput { Throttle = 0.6f }, // full dry: on the burner flares do little
                Auto = e == Effort.Sustained, NudgeYaw = MathF.PI / 2f, // no target: the best turn, held to the right
                SpendTurn = e >= Effort.MaxTurn, FlaresHeld = e == Effort.MaxTurnAndFlares,
            };
            me.Pilot = pilot;
            bool shaken = false;
            float time = 0f;
            T.Run(w, 20f, () =>
            {
                if (m.Alive && m.Homing(me.Id)) time += SimConfig.Dt;
                foreach (var ev in w.Events) shaken |= ev.Type == SimEventType.MissileDefeated && ev.Text == "shaken off";
                w.Events.Clear();
            });
            seconds = time;
            gripLeft = m.Grip;
            return shaken;
        }

        [TestCase(2000f)]
        [TestCase(3000f)]
        [TestCase(4000f)]
        public void TheEffortTheCueSaysIsEnoughIsEnough(float behind)
        {
            bool grip = WeaponDefs.Missile.Grip, auto = WeaponDefs.Flare.Auto;
            WeaponDefs.Missile.Grip = true;
            WeaponDefs.Flare.Auto = false;
            try
            {
                var (_, me0, m0) = Incoming(behind);
                var plan = ShotQuality.Defence(m0, me0);
                float[] predicted = { plan.FlyOn, plan.Sustained, plan.MaxTurn, plan.MaxTurnAndFlares };
                int agree = 0;
                foreach (Effort e in Enum.GetValues<Effort>())
                {
                    bool said = plan.Beats(predicted[(int)e]), did = ShakesIt(behind, e, out float left, out float secs);
                    TestContext.WriteLine($"{behind} m, {plan.ToGo:0.0} s: {e,-16} cue takes {predicted[(int)e]:0} of {plan.Grip:0} ({(said ? "enough" : "not enough")}), flown {secs:0.0} s: {(did ? "shaken off" : $"lock left {left:0}")}");
                    if (said == did) agree++;
                    if (said) Assert.That(did, Is.True, $"{e}: the cue said enough");
                }
                Assert.That(agree, Is.GreaterThanOrEqualTo(3), "and right about nearly every effort");
                Assert.That(ShakesIt(behind, Effort.FlyOn, out _), Is.False, "flying on never shakes it");
            }
            finally { WeaponDefs.Missile.Grip = grip; WeaponDefs.Flare.Auto = auto; }
        }

        [Test]
        public void CloseBehindTakesMoreOfTheirDefenceThanFarOrHeadOn()
        {
            float Work(float range, float aspect = 0f)
            {
                var w = new World(3);
                var target = T.Jet(w, 1, new Vector3(0, 6000, range), SimMath.Yaw(SimMath.Forward, aspect * SimMath.Deg2Rad), 230f);
                target.Body.Power = 1f;
                var shooter = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 250f);
                return ShotQuality.Work(shooter, target);
            }
            foreach (float r in new[] { 1500f, 2500f, 3500f, 5000f, 7000f, 9000f })
                TestContext.WriteLine($"{r,6:0} m: from behind {Work(r):P0}, crossing {Work(r, 90f):P0}, head-on {Work(r, 180f):P0}");
            Assert.That(Work(1500f), Is.GreaterThan(Work(3500f)), "closer leaves them less time");
            Assert.That(Work(2500f), Is.GreaterThan(Work(2500f, 180f)), "the tail beats the nose");
            Assert.That(Work(9000f), Is.EqualTo(0f), "far behind: out of reach");
        }
    }
}
