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
            Assert.That((m.LaunchG, m.LaunchFrom, m.LaunchTime), Is.EqualTo((30f, 0.3f, 1f)), "the launch phase: 30 g more from 0.3 s to 1 s");
            Assert.That((WeaponDefs.Sam.LaunchG, WeaponDefs.Sam.LaunchTime), Is.EqualTo((0f, 0f)), "a SAM has none");
            Assert.That(m.FuseRadius, Is.EqualTo(14f), "bursts inside 14 m");
            Assert.That(m.LethalRadius, Is.EqualTo(6f), "full damage inside 6 m");
            Assert.That(m.BlastRadius, Is.EqualTo(22f), "none beyond 22 m");
            var k = WeaponDefs.Lock;
            Assert.That((k.Build, k.Cone, k.NoAspect, k.Drain, k.Max), Is.EqualTo((40f, 35f, 135f, 15f, 150f)), "lock: how it builds");
            Assert.That(k.Tone, Is.EqualTo(35f), "the lock tone");
            Assert.That((k.MaxHeat, k.HeatBuild, k.HeatCool, k.HeatFeed), Is.EqualTo((3f, 0.1f, 0.1f, 10f)), "heat");
            Assert.That((k.PullDrain, k.PullG, k.PullShare), Is.EqualTo((100f, 13f, 2f)), "the drain from the g the missile needs");
            Assert.That((k.FlareChunk, k.FlareBurst), Is.EqualTo((5f, 1.08f)), "each pair in a burst takes 1.08 times the last, with no cap");
            Assert.That((k.FlareFull, k.FlareNone), Is.EqualTo((926f, 2778f)), "flares: full strength inside 0.5 NM, nothing from 1.5 NM");
            Assert.That((AircraftDefs.Get(0).Missiles, AircraftDefs.Get(0).Flares), Is.EqualTo((4, 104)));
            Assert.That(WeaponDefs.Flare.BurnTime, Is.EqualTo(3f), "flares burn out over 3 s");
            Assert.That(WeaponDefs.Flare.Interval, Is.EqualTo(0.1f), "a pair every 0.1 s while held");
            var g = WeaponDefs.Gun;
            Assert.That(g.RoundsPerSecond, Is.EqualTo(30f));
            Assert.That(g.MuzzleSpeed, Is.EqualTo(1000f));
            Assert.That(g.HitScale, Is.EqualTo(1f), "rounds hit the jet's own shape");
            var f = FlightDefaults.Frame;
            Assert.That((f.Length, f.Span, f.Height), Is.EqualTo((15f, 11.5f, 3f)), "the shape: 15 m long, 11.5 m span, 3 m tall");
            Assert.That((g.Damage, g.CloseRange, g.FarRange), Is.EqualTo((4f, 152.4f, 609.6f)), "25 hits kill, none do anything beyond 2,000 ft");
            Assert.That(g.SpreadRadians, Is.EqualTo(0.028f).Within(1e-6f), "the cone");
            Assert.That(g.TightSpread, Is.EqualTo(0.005f).Within(1e-6f), "the cone with the auto aim locked on");
            Assert.That(g.SecondsToOverheat, Is.EqualTo(2f), "60 rounds overheat it");
            Assert.That(g.Rounds, Is.Zero, "unlimited rounds");
        }

        /// <summary>Fired at a jet crossing 30 degrees off the nose, it swings onto it in its first second; without the launch phase it hardly turns.</summary>
        [Test]
        public void TheLaunchPhaseSwingsItOntoACrossingJet()
        {
            float Turned(MissileDef d)
            {
                Vector3 pos = new Vector3(0, 4000, 0), vel = SimMath.Forward * 220f, tp = pos + SimMath.Yaw(SimMath.Forward, 0.52f) * 900f, tv = SimMath.Right * 200f;
                float mass = d.LaunchMass;
                for (float age = 0f; age < 1f; age += SimConfig.Dt)
                {
                    MissileFlight.Step(d, ref pos, ref vel, ref mass, age, MissileFlight.Guidance(d, age, pos, vel, tp, tv), SimConfig.Dt);
                    tp += tv * SimConfig.Dt;
                }
                return SimMath.Angle(SimMath.Forward, vel) * SimMath.Rad2Deg;
            }
            var plain = WeaponDefs.Missile.Clone();
            plain.LaunchG = plain.LaunchTime = 0f;
            Assert.That(Turned(WeaponDefs.Missile), Is.GreaterThan(40f));
            Assert.That(Turned(plain), Is.LessThan(12f));
        }

        /// <summary>Following a jet in a hard turn takes lock off a missile only once its launch phase is over.</summary>
        [Test]
        public void TheLaunchPhaseCostsItNoLock()
        {
            var (w, shooter, them) = Range();
            var m = Launch(w, shooter, them, them.Position + new Vector3(-700, 0, 0), SimMath.Forward * 220f, 0f);
            m.Lock = 100f;
            void Until(float age) { while (m.Age < age) { them.Acceleration = new Vector3(0, 0, -80f); w.Tick(SimConfig.Dt); } } // an 8 g turn, as the missile sees it
            Until(WeaponDefs.Missile.LaunchTime - 0.05f);
            Assert.That(m.Lock, Is.EqualTo(100f));
            Until(WeaponDefs.Missile.LaunchTime + 0.2f);
            Assert.That(m.Lock, Is.LessThan(100f), "and after it, as ever");
            var none = WeaponDefs.Missile.Clone();
            none.LaunchG = 0f;
            Assert.That(MissileFlight.Launching(none, 0.5f), Is.False, "with no extra g there is no phase, and nothing is free");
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

        // ------------------------------------------------------------------ flares

        [Test]
        public void AFlaresGlowFadesToNothingOverItsBurnTime()
        {
            var d = WeaponDefs.Flare;
            var f = new Flare();
            Assert.That(f.Glow(d), Is.EqualTo(1f));
            f.Age = d.BurnTime * 0.5f;
            Assert.That(f.Glow(d), Is.EqualTo(0.5f).Within(1e-4f));
            f.Age = d.BurnTime + 1f;
            Assert.That(f.Glow(d), Is.EqualTo(0f));
        }

        [Test]
        public void FlaresBurnOutAndFallBehind()
        {
            var fd = WeaponDefs.Flare;
            var w = new World(1);
            T.Park(w, 1);
            var pilot = new FixedPilot { Input = new ControlInput { Flares = true } };
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 220f, pilot);
            w.Tick(SimConfig.Dt);
            pilot.Input.Flares = false;
            Assert.That(w.Flares.Count, Is.EqualTo(2), "one pair");
            Assert.That(me.Flares, Is.EqualTo(me.Def.Flares - 2));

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
