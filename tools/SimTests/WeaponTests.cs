using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// The weapon rules docs/design.md states, one by one: when a missile gives up, how the proximity fuse hurts, how the
    /// seeker coasts and quits, how long a flare burns, and how gun rounds fly.
    /// </summary>
    public class WeaponRuleTests
    {
        /// <summary>The numbers docs/design.md gives. Change them here and in the doc together.</summary>
        [Test]
        public void TheWeaponNumbersAreTheOnesTheDesignStates()
        {
            var m = WeaponDefs.Missile;
            Assert.That(m.BurnTime, Is.EqualTo(5.5f), "5.5 s of motor");
            Assert.That(m.MinSpeed, Is.EqualTo(160f), "gives up under 160 m/s with the motor out");
            Assert.That(m.MaxAge, Is.EqualTo(30f), "gives up after 30 s");
            Assert.That(m.FuseRadius, Is.EqualTo(14f), "bursts inside 14 m");
            Assert.That(m.LethalRadius, Is.EqualTo(6f), "full damage inside 6 m");
            Assert.That(m.BlastRadius, Is.EqualTo(22f), "none beyond 22 m");
            Assert.That(m.Memory, Is.EqualTo(0.4f), "coasts 0.4 s on the last line of sight");
            var th = WeaponDefs.Threat;
            Assert.That((th.Cone, th.BuildAstern, th.Drain, th.MaxBuilt, th.MaxBase, th.ShotLine), Is.EqualTo((12f, 30f, 15f, 100f, 150f, 35f)),
                "threat: 12° cone, 30 a second from right behind, drains 15 a second, 100 built + 150 base, the tone at 35");
            Assert.That((th.BuildNose, th.BuildCurve, th.BuildFar), Is.EqualTo((0.05f, 3f, 0.35f)), "a twentieth of that head-on, most of it kept for the rear, about a third at the range limit");
            Assert.That(WeaponDefs.Flare.BurnTime, Is.EqualTo(3f), "flares burn out over 3 s");
            Assert.That(WeaponDefs.Flare.Interval, Is.EqualTo(0.1f), "a pair every 0.1 s while held");
            var g = WeaponDefs.Gun;
            Assert.That(g.RoundsPerSecond, Is.EqualTo(30f));
            Assert.That(g.MuzzleSpeed, Is.EqualTo(1000f));
            Assert.That(g.HitScale, Is.EqualTo(1f), "rounds hit the jet's own shape");
            var f = FlightDefaults.Frame;
            Assert.That((f.Length, f.Span, f.Height), Is.EqualTo((15f, 11.5f, 3f)), "the shape: 15 m long, 11.5 m span, 3 m tall");
            Assert.That(g.Damage, Is.EqualTo(4f), "25 hits kill");
            Assert.That(g.SecondsToOverheat, Is.EqualTo(2f), "60 rounds overheat it");
            Assert.That(g.Rounds, Is.Zero, "unlimited rounds");
        }

        // ------------------------------------------------------------------ a missile range

        /// <summary>
        /// A frozen target jet at 6 km facing +Z, and a parked jet on team 0 to own the missiles (so the match isn't over).
        /// </summary>
        private static (World w, Aircraft shooter, Aircraft them) Range()
        {
            var w = new World(1);
            var shooter = T.Park(w, 0);
            var them = T.Jet(w, 1, new Vector3(0, 6000, 0), SimMath.Forward, 220f);
            them.Frozen = true;
            return (w, shooter, them);
        }

        private static Missile Launch(World w, Aircraft shooter, Aircraft target, Vector3 pos, Vector3 vel, float age, bool tracking = true)
        {
            var d = WeaponDefs.Missile;
            var m = new Missile
            {
                Id = 100, Def = d, ShooterId = shooter.Id, Team = shooter.Team, TargetId = target.Id,
                Track = tracking ? TrackKind.Aircraft : TrackKind.None, TrackId = tracking ? target.Id : -1,
                Position = pos, PrevPosition = pos, Velocity = vel, Age = age,
                Mass = age < d.BurnTime ? d.LaunchMass - d.Propellant * age / d.BurnTime : d.LaunchMass - d.Propellant,
                LastSeen = SimMath.SafeNormalize(target.Position - pos, SimMath.Forward),
            };
            w.Missiles.Add(m);
            return m;
        }

        private static bool Defeated(IEnumerable<SimEvent> events, string why) =>
            events.Any(e => e.Type == SimEventType.MissileDefeated && e.Text == why);

        // ------------------------------------------------------------------ giving up

        [TestCase(-5f, 7f, true, TestName = "ACoastingMissileUnderTheMinimumSpeedFallsAway")]
        [TestCase(15f, 7f, false, TestName = "ACoastingMissileOverTheMinimumSpeedFliesOn")]
        [TestCase(-5f, 1f, false, TestName = "ASlowMissileWithItsMotorBurningFliesOn")]
        public void MissileGivesUpWhenSlowWithTheMotorOut(float overMin, float age, bool givesUp)
        {
            var (w, shooter, them) = Range();
            var d = WeaponDefs.Missile;
            Assume.That(age < d.BurnTime, Is.EqualTo(!givesUp && overMin < 0f), "the motor case is the only slow one that flies on");
            var m = Launch(w, shooter, them, them.Position - SimMath.Forward * 3000f, SimMath.Forward * (d.MinSpeed + overMin), age);
            var events = T.Record(w, 2 * SimConfig.Dt);
            Assert.That(m.Alive, Is.EqualTo(!givesUp));
            Assert.That(Defeated(events, "ran out of energy"), Is.EqualTo(givesUp));
        }

        [Test]
        public void MissileGivesUpAfterItsMaximumAge()
        {
            var (w, shooter, them) = Range();
            var d = WeaponDefs.Missile;
            var m = Launch(w, shooter, them, them.Position - SimMath.Forward * 5000f, SimMath.Forward * 500f, d.MaxAge - 0.1f);
            T.Run(w, 0.05f);
            Assert.That(m.Alive, Is.True, "still flying just before the limit");
            var late = T.Record(w, 0.1f);
            Assert.That(m.Alive, Is.False);
            Assert.That(Defeated(late, "timed out"), Is.True);
            Assert.That(m.Age, Is.EqualTo(d.MaxAge).Within(2 * SimConfig.Dt), "and no later");
        }

        // ------------------------------------------------------------------ proximity fuse

        /// <summary>A missile flying straight past the target at <paramref name="miss"/> metres. Returns the damage done and whether it burst.</summary>
        private static (float damage, bool burst) FlyBy(float miss, float age = 2f)
        {
            var (w, shooter, them) = Range();
            them.Health = 1000f; // measure the damage instead of the kill
            var m = Launch(w, shooter, them, them.Position + new Vector3(miss, 0, -60f), SimMath.Forward * 600f, age, tracking: false);
            var events = T.Record(w, 0.3f);
            Assume.That(m.Position.Z > them.Position.Z || !m.Alive, "it got past the target");
            return (1000f - them.Health, events.Any(e => e.Type == SimEventType.MissileHit && e.TargetId == them.Id));
        }

        private static float Expected(float miss)
        {
            var d = WeaponDefs.Missile;
            return d.Damage * (1f - SimMath.InverseLerp(d.LethalRadius, d.BlastRadius, miss));
        }

        [TestCase(2f)]
        [TestCase(5.5f)]
        public void FuseDoesFullDamageInsideTheLethalRadius(float miss)
        {
            Assume.That(miss, Is.LessThan(WeaponDefs.Missile.LethalRadius));
            var (damage, burst) = FlyBy(miss);
            Assert.That(burst, Is.True);
            Assert.That(damage, Is.EqualTo(WeaponDefs.Missile.Damage).Within(0.01f));
        }

        [TestCase(9f)]
        [TestCase(13f)]
        public void FuseWoundsBetweenTheLethalAndFuseRadius(float miss)
        {
            var (damage, burst) = FlyBy(miss);
            Assert.That(burst, Is.True);
            Assert.That(damage, Is.LessThan(WeaponDefs.Missile.Damage));
            Assert.That(damage, Is.EqualTo(Expected(miss)).Within(1f), "falls off in a straight line to the blast radius");
        }

        [Test]
        public void FuseDoesNotBurstBeyondItsRadius()
        {
            var (damage, burst) = FlyBy(WeaponDefs.Missile.FuseRadius + 2f);
            Assert.That(burst, Is.False);
            Assert.That(damage, Is.EqualTo(0f));
        }

        [Test]
        public void FuseIsNotArmedStraightOffTheRail()
        {
            var (damage, burst) = FlyBy(2f, age: 0f);
            Assume.That(0.3f, Is.LessThan(WeaponDefs.Missile.ArmTime));
            Assert.That(burst, Is.False);
            Assert.That(damage, Is.EqualTo(0f));
        }

        /// <summary>The blast reaches no further than its radius, even if a fuse were to burst out there.</summary>
        [TestCase(20f, true)]
        [TestCase(22f, false)]
        [TestCase(26f, false)]
        public void BlastDoesNoDamageBeyondItsRadius(float miss, bool hurts)
        {
            var d = WeaponDefs.Missile;
            float keep = d.FuseRadius;
            try
            {
                d.FuseRadius = 30f;
                var (damage, burst) = FlyBy(miss);
                Assert.That(burst, Is.True);
                Assert.That(damage > 0f, Is.EqualTo(hurts));
                Assert.That(damage, Is.EqualTo(Expected(miss)).Within(1f));
            }
            finally { d.FuseRadius = keep; }
        }

        // ------------------------------------------------------------------ seeker memory

        /// <summary>
        /// A missile chasing the target from behind. <paramref name="visible"/> says, tick by tick, whether the target is dead
        /// ahead of the missile (2.5 km, tail on) or 90° off its nose, far outside the seeker's gimbal.
        /// </summary>
        private static (Missile m, List<SimEvent> events, float hiddenAt) Blink(Func<float, bool> visible, float seconds)
        {
            var (w, shooter, them) = Range();
            var m = Launch(w, shooter, them, them.Position - SimMath.Forward * 2500f, SimMath.Forward * 600f, 2f);
            var events = new List<SimEvent>();
            float t = 0f, hiddenAt = -1f;
            int n = (int)MathF.Round(seconds * SimConfig.TickRate);
            for (int i = 0; i < n; i++)
            {
                bool see = visible(t);
                if (!see && hiddenAt < 0f) hiddenAt = w.Time;
                Vector3 dir = m.Direction, side = Vector3.Normalize(Vector3.Cross(SimMath.Up, dir));
                them.Position = m.Position + (see ? dir : side) * 2500f;
                w.Tick(SimConfig.Dt);
                events.AddRange(w.Events);
                w.Events.Clear();
                t += SimConfig.Dt;
            }
            return (m, events, hiddenAt);
        }

        [Test]
        public void SeekerCoastsThroughAShortLossAndKeepsTheTarget()
        {
            float memory = WeaponDefs.Missile.Memory;
            var (m, events, _) = Blink(t => t < 0.2f || t >= 0.2f + memory - 0.1f, 1f);
            Assert.That(m.Alive, Is.True);
            Assert.That(m.Homing(m.TargetId), Is.True, "picked it up again inside the memory");
            Assert.That(events.Any(e => e.Type == SimEventType.MissileDefeated), Is.False);
        }

        [Test]
        public void SeekerGivesUpAfterItsMemoryAndNeverSearchesAgain()
        {
            float memory = WeaponDefs.Missile.Memory;
            // Hidden for longer than the memory, then dead ahead again.
            var (m, events, hiddenAt) = Blink(t => t < 0.2f || t >= 0.2f + memory + 0.2f, 1.5f);
            var lost = events.Where(e => e.Type == SimEventType.MissileDefeated).ToList();
            Assert.That(lost.Select(e => e.Text), Is.EqualTo(new[] { "lost the target" }));
            Assert.That(lost[0].Time - hiddenAt, Is.InRange(memory, memory + 3 * SimConfig.Dt), "gives up after the memory, not before");
            Assert.That(m.Alive, Is.True);
            Assert.That(m.Tracking, Is.False, "the target came back dead ahead, and it never looked");
            Assert.That(SimMath.Angle(m.Direction, SimMath.Forward) * SimMath.Rad2Deg, Is.LessThan(0.5f), "it flew on along its last line");
        }

        // ------------------------------------------------------------------ flares

        [Test]
        public void FlareHeatFadesToNothingOverItsBurnTime()
        {
            var d = WeaponDefs.Flare;
            var f = new Flare();
            Assert.That(f.Heat(d), Is.EqualTo(d.Heat));
            f.Age = d.BurnTime * 0.5f;
            Assert.That(f.Heat(d), Is.EqualTo(d.Heat * 0.5f).Within(1e-4f));
            f.Age = d.BurnTime;
            Assert.That(f.Heat(d), Is.EqualTo(0f));
            f.Age = d.BurnTime + 1f;
            Assert.That(f.Heat(d), Is.EqualTo(0f));
        }

        [Test]
        public void FlaresBurnOutAndFallBehind()
        {
            var fd = WeaponDefs.Flare;
            bool auto = fd.Auto;
            try
            {
                fd.Auto = false;
                var w = new World(1);
                T.Park(w, 1);
                var pilot = new FixedPilot { Input = new ControlInput { Flares = true } };
                var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 220f, pilot);
                w.Tick(SimConfig.Dt);
                pilot.Input.Flares = false;
                Assert.That(w.Flares.Count, Is.EqualTo(2), "one pair");
                Assert.That(me.Flares, Is.EqualTo(me.StartFlares - 2));

                T.Run(w, 1f - SimConfig.Dt);
                foreach (var f in w.Flares)
                {
                    Assert.That(f.Velocity.Length(), Is.LessThan(me.Speed * 0.5f), "drag slows them quickly");
                    Assert.That(f.Position.Z, Is.LessThan(me.Position.Z - 100f), "and they fall behind");
                    Assert.That(f.Position.Y, Is.LessThan(me.Position.Y), "and below");
                }

                float gone = -1f;
                T.Run(w, fd.BurnTime + 0.5f, () => { if (gone < 0f && w.Flares.Count == 0) gone = w.Time; });
                Assert.That(gone, Is.EqualTo(fd.BurnTime).Within(2 * SimConfig.Dt), "burnt out after BurnTime, not on the ground");
            }
            finally { fd.Auto = auto; }
        }

        // ------------------------------------------------------------------ gun rounds

        /// <summary>
        /// One round fired level from a still jet at this height, followed for a second. Rounds keep the jet's velocity,
        /// lose speed as Drag × density ratio × v², and fall under gravity: v = v0 / (1 + k v0 t).
        /// </summary>
        [TestCase(1000f)]
        [TestCase(9000f)]
        public void GunRoundsSlowAndDrop(float alt)
        {
            var g = WeaponDefs.Gun;
            float spread = g.SpreadRadians;
            try
            {
                g.SpreadRadians = 0f;
                var w = new World(1);
                T.Park(w, 1);
                var pilot = new FixedPilot { Input = new ControlInput { FireGun = true } };
                var me = T.Jet(w, 0, new Vector3(0, alt, 0), SimMath.Forward, 230f, pilot);
                me.Frozen = true;
                me.Rotation = SimMath.LookRotation(SimMath.Forward, SimMath.Up);
                w.Tick(SimConfig.Dt);
                pilot.Input.FireGun = false;
                Assert.That(w.Bullets.Count, Is.EqualTo(1));
                float v0 = me.Speed + g.MuzzleSpeed; // the jet's speed carries over

                int steps = 1;
                T.Run(w, 1f);
                steps += (int)MathF.Ceiling(SimConfig.TickRate);
                var b = w.Bullets.Single();
                float t = steps * SimConfig.Dt;
                float k = g.Drag * Atmosphere.Density(alt) / Atmosphere.SeaLevelDensity;
                float vNow = v0 / (1f + k * v0 * t);
                Assert.That(b.Velocity.Z, Is.EqualTo(vNow).Within(vNow * 0.01f), "quadratic drag, thinner air higher");
                Assert.That(b.Velocity.Z, Is.LessThan(v0 * 0.97f), "it does slow");
                Assert.That(b.Velocity.Y, Is.InRange(-SimMath.G * t, -0.85f * SimMath.G * t), "falls under gravity");
                Assert.That(b.Position.Y - alt, Is.InRange(-0.5f * SimMath.G * t * t, -0.4f * SimMath.G * t * t), "and drops");

                T.Run(w, g.Lifetime);
                Assert.That(w.Bullets, Is.Empty, "gone after its lifetime");
            }
            finally { g.SpreadRadians = spread; }
        }

        [Test]
        public void GunRoundsSlowLessInThinAir()
        {
            float k(float alt) => WeaponDefs.Gun.Drag * Atmosphere.Density(alt) / Atmosphere.SeaLevelDensity;
            Assert.That(k(9000f), Is.LessThan(k(1000f) * 0.5f));
        }
    }
}
