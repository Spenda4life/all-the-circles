using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>A pilot that holds fixed inputs. A missile shot is latched and consumed on the next tick.</summary>
    internal sealed class FixedPilot : IPilot
    {
        public ControlInput Input;
        public bool FireMissile;

        public void Think(World world, Aircraft self, float dt, ref ControlInput input)
        {
            input = Input;
            if (input.Designated == 0) input.Designated = Nearest(world, self) + 1;
            input.FireMissile = FireMissile;
            FireMissile = false;
        }

        /// <summary>Unless told otherwise it has the nearest enemy designated: without a designated enemy nothing locks.</summary>
        private static int Nearest(World w, Aircraft self)
        {
            int id = -1;
            float best = float.MaxValue;
            foreach (var a in w.Aircraft)
            {
                float d = Vector3.Distance(a.Position, self.Position);
                if (a.Alive && a.Team != self.Team && d < best) { best = d; id = a.Id; }
            }
            return id;
        }
    }

    /// <summary>Flies straight at a set speed and height with the real autopilot; optionally drops flares.</summary>
    internal sealed class CruisePilot : IPilot
    {
        public float Speed = 220f, Altitude = -1f;
        public bool Burner, Flares;
        public Vector3 Heading;

        public void Think(World w, Aircraft me, float dt, ref ControlInput input)
        {
            input = new ControlInput();
            if (Heading == default) Heading = SimMath.SafeNormalize(SimMath.Flat(me.Forward), SimMath.Forward);
            if (Altitude < 0f) Altitude = me.Altitude;
            float climb = SimMath.Clamp((Altitude - me.Altitude) / 2000f, -0.2f, 0.2f);
            Autopilot.Steer(me, Vector3.Normalize(Heading + new Vector3(0, climb, 0)), ref input, 3f);
            Autopilot.HoldSpeed(me, Speed, ref input, Burner);
            if (Burner) input.Throttle = 1f;
            input.Flares = Flares;
        }
    }

    internal static class T
    {
        /// <summary>The gun of 2026-12-30, whose rounds hit all of a jet from the start, for tests of something else that were set up with it. Put back with Tuning.Reset("Gun").</summary>
        public static void OldGun() => (WeaponDefs.Gun.SpreadRadians, WeaponDefs.Gun.TightSpread, WeaponDefs.Gun.LooseHitScale, WeaponDefs.Gun.AimFrom) = (0.028f, 0.005f, 1f, 0f);

        /// <summary>A tick in which the ground radar's beam goes all the way round.</summary>
        public static void Sweep(World w)
        {
            float turn = SimConfig.SweepTurn;
            SimConfig.SweepTurn = 0f;
            try { w.NextSweep = 0f; w.Tick(SimConfig.Dt); }
            finally { SimConfig.SweepTurn = turn; }
        }

        public static Aircraft Jet(World w, int team, Vector3 pos, Vector3 fwd, float speed = 220f, IPilot pilot = null) =>
            w.Spawn(AircraftType.Base, team, pos, fwd, speed, pilot);

        /// <summary>A jet that hangs still far above the action. It keeps a team alive without ever being seen, locked or hit.</summary>
        public static Aircraft Park(World w, int team)
        {
            var a = w.Spawn(AircraftType.Base, team, new Vector3(team * 5000f, 100000f, -30000f), SimMath.Up, 0f, null);
            a.Frozen = true;
            return a;
        }

        public static void Run(World w, float seconds, Action each = null)
        {
            int n = (int)MathF.Ceiling(seconds * SimConfig.TickRate);
            for (int i = 0; i < n && w.State == MatchState.Running; i++) { w.Tick(SimConfig.Dt); each?.Invoke(); }
        }

        /// <summary>Runs, keeping every event (World leaves clearing them to its owner).</summary>
        public static List<SimEvent> Record(World w, float seconds, Action each = null)
        {
            var all = new List<SimEvent>();
            Run(w, seconds, () => { all.AddRange(w.Events); w.Events.Clear(); each?.Invoke(); });
            return all;
        }

        public static bool Saw(World w, SimEventType type, string text = null) =>
            w.Events.Any(e => e.Type == type && (text == null || e.Text == text));

        /// <summary>A point at a horizontal bearing (degrees right of +Z) and distance from the 6 km origin.</summary>
        public static Vector3 At(float bearingDeg, float dist, float alt = 6000f)
        {
            float r = bearingDeg * SimMath.Deg2Rad;
            return new Vector3(MathF.Sin(r) * dist, alt, MathF.Cos(r) * dist);
        }

        /// <summary>Holds the shooter's nose on the target until the seeker has a tone, then fires.</summary>
        public static Missile LockAndFire(World w, Aircraft shooter, FixedPilot pilot, Aircraft target, float within = 5f)
        {
            Run(w, within, () =>
            {
                if (shooter.Frozen) shooter.Rotation = SimMath.LookRotation(target.Position - shooter.Position, SimMath.Up);
                if (shooter.LockProgress >= 1f && w.Missiles.Count == 0) pilot.FireMissile = true;
                if (w.Missiles.Count > 0) throw new FiredException();
            });
            return null;
        }

        public sealed class FiredException : Exception { }

        public static Missile Fire(World w, Aircraft shooter, FixedPilot pilot, Aircraft target)
        {
            // Past 4 NM there is no tone in a match, so no shot (owner, 2026-12-31): the tests of how far a missile flies get theirs lower.
            var k = WeaponDefs.Lock;
            float tone = k.Tone;
            k.Tone = Math.Min(tone, World.LockTop(Vector3.Distance(shooter.Position, target.Position)) - 1f);
            try { LockAndFire(w, shooter, pilot, target); } catch (FiredException) { }
            finally { k.Tone = tone; }
            return w.Missiles.FirstOrDefault();
        }
    }

    public class MathTests
    {
        [Test]
        public void RotationConventions()
        {
            var yawRight = Quaternion.CreateFromAxisAngle(SimMath.Up, 0.5f);
            Assert.That(Vector3.Transform(SimMath.Forward, yawRight).X, Is.GreaterThan(0), "+Y rotation yaws right");

            var pitchX = Quaternion.CreateFromAxisAngle(SimMath.Right, 0.5f);
            Assert.That(Vector3.Transform(SimMath.Forward, pitchX).Y, Is.LessThan(0), "+X rotation is nose down");

            var q = SimMath.LookRotation(new Vector3(1, 0, 0), SimMath.Up);
            Assert.That(Vector3.Distance(Vector3.Transform(SimMath.Forward, q), new Vector3(1, 0, 0)), Is.LessThan(1e-4f));
            Assert.That(Vector3.Distance(Vector3.Transform(SimMath.Up, q), SimMath.Up), Is.LessThan(1e-4f));
        }

        [Test]
        public void EachJetHasItsDevMenuTabAndTheRestIsGameplay()
        {
            Assert.That(Tuning.Tabs(), Is.EqualTo(new[] { "Rate jet", "Radius jet", "Gameplay" }));
            Assert.That(Tuning.TabOf("Rate computer"), Is.EqualTo("Rate jet"));
            Assert.That(Tuning.ShortName("Rate computer"), Is.EqualTo("Computer"));
            Assert.That(Tuning.TabOf("Missile"), Is.EqualTo("Gameplay"));
            Assert.That(Tuning.ShortName("Missile"), Is.EqualTo("Missile"));
            foreach (string jet in new[] { "Rate", "Radius" })
                foreach (var x in Tuning.All)
                    if (x.Key.StartsWith(jet + " ") || x.Label.StartsWith(jet + " jet"))
                        Assert.That(Tuning.TabOf(x.Page), Is.EqualTo(jet + " jet"), x.Key);
            Assert.That(Tuning.All.Find(x => x.Key == "Bots.Radius jet: limiter off after the pass (s)")?.Page, Is.EqualTo("Radius bots"), "moved pages, but values saved before still load");
        }

        [Test]
        public void TuningRoundTripsAndResets()
        {
            var t = Tuning.All.Find(x => x.Key == "Missile.Max turn (g)");
            float before = t.Get();
            try
            {
                Assert.That(Tuning.ChangedCount, Is.EqualTo(0));
                foreach (var x in Tuning.All) Assert.That(x.Default, Is.InRange(x.Min, x.Max), x.Key);
                t.Set(50f);
                string saved = Tuning.Export();
                Tuning.Reset();
                Assert.That(WeaponDefs.Missile.MaxG, Is.EqualTo(before));
                Tuning.Import(saved + "junk\nNo.Such = 3\nMissile.Damage = NaN\n");
                Assert.That(WeaponDefs.Missile.MaxG, Is.EqualTo(50f).Within(0.01f));
                Assert.That(Tuning.ChangedCount, Is.EqualTo(1));
            }
            finally { Tuning.Reset(); }
        }
    }

    public class WorldFlightTests
    {
        [Test]
        public void HandsOffJetFliesLevelInsideTheWorld()
        {
            var w = new World(1);
            T.Park(w, 1);
            var a = T.Jet(w, 0, new Vector3(0, 4000, 0), SimMath.Forward, 210f, new FixedPilot());
            T.Run(w, 20);
            Assert.That(a.Alive, Is.True);
            Assert.That(a.Altitude, Is.EqualTo(4000f).Within(100f));
            Assert.That(a.Position.Z, Is.GreaterThan(3000f), "it went somewhere");
            Assert.That(a.PrevPosition, Is.Not.EqualTo(a.Position), "interpolation has two points");
        }

        [Test]
        public void FlyingIntoTheSeaKills()
        {
            var w = new World(1);
            T.Park(w, 1);
            var a = T.Jet(w, 0, new Vector3(0, 400, 0), Vector3.Normalize(new Vector3(0, -1, 1)), 200f, new FixedPilot());
            var events = T.Record(w, 10);
            Assert.That(a.Alive, Is.False);
            Assert.That(events.Any(e => e.Type == SimEventType.Kill && e.Text.Contains("water")), Is.True);
        }

        [Test]
        public void TheGroundIsWhereTheTerrainSaysAndKills()
        {
            var terrain = Terrain.Shared;
            // Find a mountain near the middle and fly straight at its side.
            int bi = 0, bj = 0;
            for (int j = 0; j < 300; j += 3)
            for (int i = 0; i < 300; i += 3)
                if (terrain.Sample(i, j) > terrain.Sample(bi, bj)) { bi = i; bj = j; }
            var peak = new Vector3(bi * Terrain.Cell, terrain.Sample(bi, bj), bj * Terrain.Cell);
            Assume.That(peak.Y, Is.GreaterThan(800f), "the test needs a hill");
            var w = new World(1, terrain);
            T.Park(w, 1);
            var a = T.Jet(w, 0, peak + new Vector3(0, -peak.Y * 0.4f, -6000f), SimMath.Forward, 220f, new FixedPilot());
            var events = T.Record(w, 40);
            Assert.That(a.Alive, Is.False);
            Assert.That(events.Any(e => e.Type == SimEventType.Kill && e.Text.Contains("ground")), Is.True);
        }

        [Test]
        public void SteeringTurnsOntoANewHeadingAndHoldsIt()
        {
            var w = new World(1);
            T.Park(w, 1);
            var pilot = new CruisePilot { Heading = SimMath.Right, Speed = 220f };
            var a = T.Jet(w, 0, new Vector3(0, 5000, 0), SimMath.Forward, 220f, pilot);
            T.Run(w, 40);
            Assert.That(a.Alive, Is.True);
            Assert.That(Vector3.Dot(SimMath.Flat(a.Forward), SimMath.Right), Is.GreaterThan(0.98f), "on the new heading");
            Assert.That(a.Altitude, Is.EqualTo(5000f).Within(250f), "kept its height");
            Assert.That(a.Speed, Is.EqualTo(220f).Within(25f), "and its speed");
            Assert.That(MathF.Abs(a.Right.Y), Is.LessThan(0.1f), "wings level");
        }

        [Test]
        public void AutopilotTurnsAroundForATargetBehind()
        {
            var w = new World(1);
            T.Park(w, 1);
            var pilot = new CruisePilot { Heading = -SimMath.Forward, Speed = 220f };
            var a = T.Jet(w, 0, new Vector3(0, 5000, 0), SimMath.Forward, 220f, pilot);
            T.Run(w, 40);
            Assert.That(Vector3.Dot(SimMath.Flat(a.Forward), -SimMath.Forward), Is.GreaterThan(0.95f));
            Assert.That(a.Altitude, Is.GreaterThan(4000f));
        }

        [Test]
        public void TheAutopilotStaysOutOfTheGround()
        {
            var w = new World(5, Terrain.Shared);
            T.Park(w, 1);
            // Low and pointed down: safety must win over what it is asked.
            var a = T.Jet(w, 0, new Vector3(3000, Terrain.Shared.Surface(3000, 3000) + 900f, 3000), Vector3.Normalize(new Vector3(0, -0.5f, 1)), 260f, new BotBrain(3));
            T.Run(w, 60);
            Assert.That(a.Alive, Is.True, a.DeathCause);
        }

        /// <summary>
        /// Issue 12: a fast, steep dive toward a ridge that rises 2 km in 3 km (peak at 0, 12800). Before the fix the
        /// cruise cap of 4 g held the pull-out and the jet hit the ground; with a heat seeker on its tail it must still live.
        /// </summary>
        [TestCase(false, TestName = "AFastDiveTowardRisingGroundPullsOut")]
        [TestCase(true, TestName = "AFastDiveTowardRisingGroundPullsOutWithAMissileBehind")]
        public void FastDiveTowardRisingGround(bool missile)
        {
            var w = new World(1, Terrain.Shared);
            var park = T.Park(w, 1);
            var start = new Vector3(0, Terrain.Shared.Surface(0, 12800) + 800f, 12800 - 6000);
            var fwd = Vector3.Normalize(new Vector3(0, -0.8f, 1));
            var me = T.Jet(w, 0, start, fwd, 320f, new BotBrain(3));
            if (missile)
                w.Missiles.Add(new Missile
                {
                    Id = 100, Def = WeaponDefs.Missile, ShooterId = park.Id, Team = 1, TargetId = me.Id, TrackId = me.Id,
                    Position = me.Position - fwd * 1500f, Velocity = fwd * 570f, Mass = 80f, Age = 10f,
                });
            bool chased = false;
            float lowest = float.MaxValue;
            T.Run(w, 20f, () => { chased |= me.Incoming != null; lowest = Math.Min(lowest, me.Clearance); });
            Assert.That(me.Alive, Is.True, me.DeathCause);
            Assert.That(lowest, Is.GreaterThan(200f), "pulls out with room to spare");
            Assert.That(chased, Is.EqualTo(missile), "the missile case really defends a missile");
        }

        /// <summary>
        /// Issue 34: pointed nearly straight down, the nose's heading and the wanted one swing about with every roll, and
        /// a pull-out that steered after them rolled from stop to stop at 9 g and corkscrewed into the ground. It pulls
        /// through the canopy instead, whatever heading it is asked for.
        /// </summary>
        [Test]
        public void AVerticalDivePullsOutThroughTheCanopy()
        {
            var w = new World(1);
            T.Park(w, 1);
            var fwd = Vector3.Normalize(new Vector3(-0.1f, -1f, 0f));
            var me = T.Jet(w, 0, new Vector3(0, 1500, 0), fwd, 280f);
            me.Rotation = SimMath.LookRotation(fwd, Vector3.Normalize(new Vector3(1f, -0.1f, 0f))); // canopy toward +X
            Assume.That(Autopilot.PulloutMargin(w, me), Is.LessThan(SimConfig.MinClearance));
            float maxG = 4f;
            Vector3 got = Autopilot.ApplySafety(w, me, Vector3.Normalize(new Vector3(0f, -1f, 0.3f)), ref maxG);
            Assert.That(got.Y, Is.GreaterThan(0f), "pull up");
            Assert.That(SimMath.Angle(SimMath.Flat(got), Vector3.UnitX), Is.LessThan(30f * SimMath.Deg2Rad), $"through the canopy, no roll first: {got}");
        }

        /// <summary>A pilot that keeps pulling through the canopy, the way a bot chases a target over the top, under the autopilot's safety.</summary>
        private sealed class OverTheTopPilot : IPilot
        {
            public void Think(World w, Aircraft me, float dt, ref ControlInput input)
            {
                input = new ControlInput();
                float maxG = 9f;
                Vector3 desired = Autopilot.ApplySafety(w, me, me.Forward + me.Up * 2f, ref maxG);
                Autopilot.Steer(me, desired, ref input, maxG);
                Autopilot.HoldSpeed(me, 400f, ref input, burner: false);
            }
        }

        /// <summary>
        /// Issue 60: a slow jet in a rolling fight at a few hundred metres, pulling over the top on its back, kept curving
        /// into a steeper dive while the pull-out margin read the path it was on, not the one it was turning into; the
        /// safety pulled too late and the jet bottomed out at the alpha limit, nose up, into the ground (the "mushing" crash
        /// lines of the plan matrix). A slow jet, low, nose up and inverted, comes out of it alive.
        /// </summary>
        [TestCase(700f)]
        [TestCase(900f)]
        public void ASlowJetPullingOverTheTopLowRecovers(float height)
        {
            var w = new World(1);
            T.Park(w, 1);
            var fwd = Vector3.Normalize(new Vector3(0, 0.35f, 1));
            var me = T.Jet(w, 0, new Vector3(0, height, 0), fwd, 125f, new OverTheTopPilot());
            me.Rotation = Quaternion.Concatenate(me.Rotation, Quaternion.CreateFromAxisAngle(me.Forward, MathF.PI)); // on its back
            Assume.That(me.Speed, Is.LessThan(me.BestTurnSpeed * 0.9f), "slow");
            float lowest = float.MaxValue;
            T.Run(w, 30f, () => lowest = Math.Min(lowest, me.Clearance));
            Assert.That(me.Alive, Is.True, me.DeathCause);
            Assert.That(lowest, Is.GreaterThan(50f), "pulls out with room to spare");
        }

        /// <summary>A pilot that wants to go straight down, the way a bot chases a target below it, under the autopilot's safety.</summary>
        private sealed class DivingPilot : IPilot
        {
            public void Think(World w, Aircraft me, float dt, ref ControlInput input)
            {
                input = new ControlInput();
                float maxG = 9f;
                Vector3 desired = Autopilot.ApplySafety(w, me, -Vector3.UnitY, ref maxG);
                Autopilot.Steer(me, desired, ref input, maxG);
                Autopilot.HoldSpeed(me, 400f, ref input, burner: false);
            }
        }

        /// <summary>
        /// Issue 60: the two fuelled crashes of `plans 50` on 9ad4f76, taken a few seconds before impact (Bracket v Pincer
        /// 4v4 seed 34, Flank mirror 4v4 seed 31). Each jet was slow (0.85 of its best turn speed), 600 to 700 m over the
        /// mountains, rolled over and diving; it pushed on into a vertical dive while the pull-out margin still read the
        /// path it was on, then pulled out through the canopy toward a slope the margin never looked at. Asked to keep
        /// diving, it must now level out. The mountains of those two crashes are gone with the old map (2026-12-31), so the same two
        /// dives are flown all over the high ground of the new one: 3 of 131 crash, against 11 of 200 on the old map.
        /// </summary>
        [Test]
        public void ASlowRolledOverDiveOverHighGroundLevelsOut()
        {
            var r = new Random(4);
            int dives = 0;
            var crashes = new List<string>();
            for (int k = 0; k < 600; k++)
            {
                float x = r.Next(-50000, 50000), z = r.Next(-50000, 50000), ground = Terrain.Shared.Surface(x, z);
                if (ground < 700f) continue;
                var w = new World(1, Terrain.Shared);
                T.Park(w, 1);
                var vel = k % 2 == 0 ? new Vector3(-28.353333f, -61.9119f, 108.38167f) : new Vector3(-59.406967f, -84.80361f, 68.42172f);
                var me = T.Jet(w, 0, new Vector3(x, ground + 650f, z), Vector3.Normalize(vel), vel.Length(), new DivingPilot());
                me.Rotation = k % 2 == 0 ? new Quaternion(0.12534836f, 0.33724004f, -0.8436484f, 0.39851534f) : new Quaternion(-0.30590707f, -0.07438843f, 0.46983245f, -0.8247089f);
                Assume.That(me.Speed, Is.LessThan(me.BestTurnSpeed * 0.9f), "slow");
                T.Run(w, 30f);
                dives++;
                if (!me.Alive) crashes.Add($"{x}, {z}");
            }
            TestContext.WriteLine($"REPORT {crashes.Count} of {dives} dives crash: {string.Join("; ", crashes)}");
            Assert.That(dives, Is.GreaterThan(100));
            Assert.That(crashes.Count, Is.LessThan(dives * 0.05f));
        }

        /// <summary>
        /// Issue 60: a low-fuel jet hung at the alpha limit at half its best turn speed for a minute of a slow fight a few
        /// hundred metres up, dry power only, its speed bleeding, until it mushed into a slope. Slow and low, the autopilot
        /// caps the pull at the lift of a smaller alpha so the speed comes back; high up, or near the best turn speed, it doesn't.
        /// </summary>
        [Test]
        public void ASlowJetLowUnloadsToGetItsSpeedBack()
        {
            var w = new World(1);
            T.Park(w, 1);
            var low = T.Jet(w, 0, new Vector3(0, 800, 0), SimMath.Forward, 60f);
            var high = T.Jet(w, 0, new Vector3(3000, 4000, 0), SimMath.Forward, 60f);
            var quick = T.Jet(w, 0, new Vector3(6000, 800, 0), SimMath.Forward, 120f);
            Assume.That(quick.Speed, Is.GreaterThan(quick.BestTurnSpeed * SimConfig.SlowUnloadShare));
            float g = 9f;
            Autopilot.ApplySafety(w, low, SimMath.Right, ref g);
            Assert.That(g, Is.LessThan(Autopilot.LiftG(low, low.Body.Fbw.MaxAlpha) - 0.3f), "slow and low: less than the alpha limit's lift");
            Assert.That(g, Is.GreaterThanOrEqualTo(1f), "never under 1 g");
            g = 9f;
            Autopilot.ApplySafety(w, high, SimMath.Right, ref g);
            Assert.That(g, Is.EqualTo(9f), "high up: room to dive for speed, the pull is the bot's");
            g = 9f;
            Autopilot.ApplySafety(w, quick, SimMath.Right, ref g);
            Assert.That(g, Is.EqualTo(9f), "near the best turn speed: no cap");
        }

        /// <summary>
        /// Issue 71: the fuelled crashes of `CRASHES=1 jets 200 1` and `jets 100 2` on 15e67ba, replayed whole: the same match
        /// seed, variants and sides as the harness (normal start). In each a jet under bingo (dry power only) at 0.3 to 0.55 of its best turn speed fought
        /// or ran out a few hundred metres over a slope that kept rising; the ground check pulled it up at the alpha limit
        /// time and again, each zoom bled the speed it had, and it mushed into the hillside nose high. Now it turns for
        /// lower ground, and the match ends with no jet in the ground.
        /// </summary>
        [TestCase("Burner", "Turner", 139, 1)]
        [TestCase("Carrier", "Delta", 164, 1)]
        [TestCase("Standard", "Turner", 93, 1)]
        [TestCase("Delta", "Delta6g", 10, 1)]
        [TestCase("Burner", "DeltaRoll", 24, 2)]
        public void NoJetMushesIntoAHillside(string row, string col, int seed, int size)
        {
            var team = Enumerable.Repeat(AircraftType.Base, size).ToArray();
            var w = World.CreateMatch(team, team, seed * 7919, Terrain.Shared);
            bool swap = seed % 2 == 0; // as the harness: alternate sides
            foreach (var a in w.Aircraft) Jets.All.First(v => v.Name == (a.Team == (swap ? 1 : 0) ? row : col)).Apply(a);
            var crashed = new List<string>();
            while (w.State == MatchState.Running)
            {
                w.Tick(SimConfig.Dt);
                foreach (var e in w.Events)
                    if (e.Type == SimEventType.Kill && e.ActorId < 0 && !e.Text.Contains("collided with") && !e.Text.EndsWith(World.SamKill)) // neither is the hillside
                        crashed.Add($"{e.Text} at {w.Time:0} s");
                w.Events.Clear();
            }
            Assert.That(crashed, Is.Empty);
        }

        /// <summary>
        /// Issue 71: the escape heading is level, away from ground the speed can't zoom over; with the speed to zoom over it,
        /// the jet keeps the way it wants to go (the autopilot asks only below <see cref="SimConfig.SlowEscapeShare"/>).
        /// </summary>
        [Test]
        public void ASlowJetTurnsAwayFromGroundItCannotZoomOver()
        {
            var w = new World(1, Terrain.Shared);
            T.Park(w, 1);
            // 300 m over the steepest side of the hills where Carrier v Delta seed 164 crashed, facing up it.
            Vector3 slope = default, uphill = default;
            float steepest = 0f;
            for (float x = -8000f; x <= -2000f; x += 100f)
                for (float z = -7000f; z <= -1000f; z += 100f)
                {
                    var rise = new Vector3(w.Surface(x + 500f, z) - w.Surface(x - 500f, z), 0f, w.Surface(x, z + 500f) - w.Surface(x, z - 500f));
                    if (rise.Length() <= steepest) continue;
                    steepest = rise.Length();
                    slope = new Vector3(x, w.Surface(x, z) + 300f, z);
                    uphill = Vector3.Normalize(rise);
                }
            var slow = T.Jet(w, 0, slope, uphill, 60f);
            Assert.That(Autopilot.EscapeHeading(w, slow, uphill, SimConfig.MinClearance, false, out Vector3 away), Is.True);
            Assert.That(away.Y, Is.EqualTo(0f), "level");
            Assert.That(Vector3.Dot(away, uphill), Is.LessThan(0.9f), "off the slope");
            var fast = T.Jet(w, 0, slope + new Vector3(0, 0, 500f), uphill, 260f);
            Assert.That(Autopilot.EscapeHeading(w, fast, uphill, SimConfig.MinClearance, false, out _), Is.False, "fast: the zoom clears it, the way it wants is left alone");
        }

        /// <summary>Owner, 2026-12-22: bots go by height above the ground, and by the ground ahead before they are over it.</summary>
        [Test]
        public void HeightIsCountedFromTheGroundAhead()
        {
            var spot = StartSpots.All[0]; // low ground at the start, mountains in the middle
            var w = new World(1, Terrain.Shared.At(spot));
            T.Park(w, 1);
            var inward = SimMath.Yaw(SimMath.Forward, spot.Heading);
            var foot = -inward * 9000f;
            while (w.Surface(foot + inward * 700f) < w.Surface(foot) + 200f) foot += inward * 50f; // where the slope starts
            var me = T.Jet(w, 0, foot + new Vector3(0, w.Surface(foot) + 1500f, 0), inward, 200f);
            Assert.That(Autopilot.Room(w, me), Is.LessThan(1301f), "flying at the slope: less room than the 1,500 m underneath");
            var out_ = T.Jet(w, 0, me.Position, -inward, 200f);
            Assert.That(Autopilot.Room(w, out_), Is.GreaterThan(Autopilot.Room(w, me)), "flying away from it: more");

            float high = me.Position.Y + 3000f;
            var over = T.Jet(w, 0, SimMath.Flat(foot) + new Vector3(0, high, 0), inward, 200f);
            Assert.That(Autopilot.HoldHeight(w, over, inward, high - w.Surface(foot)).Y, Is.GreaterThan(0f), "holding a height climbs for the range ahead");
        }

        /// <summary>
        /// Near the ground a slow jet's climb is held to what its speed can pay for: the bots used to stand it on its tail at
        /// the alpha limit until it sank into the mountain. Slower still, with height in hand, it noses down for speed.
        /// </summary>
        [Test]
        public void ASlowJetNearTheGroundIsNotAskedToStandOnItsTail()
        {
            var w = new World(1);
            T.Park(w, 1);
            Vector3 Asked(float share, float height, float x)
            {
                var me = T.Jet(w, 0, new Vector3(x, height, 0), SimMath.Forward, 100f);
                me.Body.Reset(me.Position, SimMath.Forward, me.BestTurnSpeed * share);
                float g = 9f;
                return Autopilot.ApplySafety(w, me, Vector3.Normalize(new Vector3(0, 3f, 1f)), ref g);
            }
            Assert.That(Asked(0.5f, 800f, 0f).Y, Is.LessThan(SimConfig.SlowClimb), "slow: a shallower climb than it asked for");
            Assert.That(Asked(0.32f, 800f, 2000f).Y, Is.LessThan(0f), "very slow with height to trade: nose down");
            Assert.That(Asked(0.32f, 60f, 4000f).Y, Is.GreaterThan(-0.05f), "but not into the ground");
            Assert.That(Asked(1.1f, 800f, 6000f).Y, Is.GreaterThan(0.9f), "fast: left alone");
        }

        [Test]
        public void PulloutMarginCountsTheDiveTheJetIsCurvingInto()
        {
            var w = new World(1);
            T.Park(w, 1);
            var fwd = Vector3.Normalize(new Vector3(0, -0.3f, 1));
            var steady = T.Jet(w, 0, new Vector3(0, 1500, 0), fwd, 130f);
            var curving = T.Jet(w, 0, new Vector3(3000, 1500, 0), fwd, 130f);
            curving.Acceleration = -Vector3.UnitY * 40f; // pulling the nose down at about 4 g
            Assert.That(Autopilot.PulloutMargin(w, curving), Is.LessThan(Autopilot.PulloutMargin(w, steady) - 25f));
        }

        [Test]
        public void PulloutMarginShrinksWithDiveAndSpeed()
        {
            var w = new World(1);
            T.Park(w, 1);
            var level = T.Jet(w, 0, new Vector3(0, 3000, 0), SimMath.Forward, 250f);
            var gentle = T.Jet(w, 0, new Vector3(2000, 3000, 0), Vector3.Normalize(new Vector3(0, -0.3f, 1)), 250f);
            var steep = T.Jet(w, 0, new Vector3(4000, 3000, 0), Vector3.Normalize(new Vector3(0, -1.5f, 1)), 250f);
            var fast = T.Jet(w, 0, new Vector3(6000, 3000, 0), Vector3.Normalize(new Vector3(0, -1.5f, 1)), 380f);
            var inverted = T.Jet(w, 0, new Vector3(8000, 3000, 0), Vector3.Normalize(new Vector3(0, -1.5f, 1)), 250f);
            inverted.Rotation = Quaternion.Concatenate(inverted.Rotation, Quaternion.CreateFromAxisAngle(inverted.Forward, MathF.PI));
            Assume.That(inverted.Up.Y, Is.LessThan(0f), "flipped on its back");
            Assert.That(Autopilot.PulloutMargin(w, level), Is.EqualTo(float.MaxValue));
            float g = Autopilot.PulloutMargin(w, gentle), s = Autopilot.PulloutMargin(w, steep);
            Assert.That(g, Is.GreaterThan(s));
            Assert.That(Autopilot.PulloutMargin(w, fast), Is.LessThan(s));
            Assert.That(Autopilot.PulloutMargin(w, inverted), Is.LessThan(s), "rolling upright first costs height");
        }

    }

    public class SeekerTests
    {
        private static (World w, Aircraft me, FixedPilot pilot, Aircraft them) Scene(Vector3 themAt, Vector3 themHeading, float throttle, float alt = 5000f)
        {
            var w = new World(7);
            var pilot = new FixedPilot();
            var me = T.Jet(w, 0, new Vector3(0, alt, 0), SimMath.Forward, 230f, pilot);
            me.Frozen = true;
            var them = T.Jet(w, 1, themAt + new Vector3(0, alt, 0), themHeading, 230f, new FixedPilot { Input = new ControlInput { Throttle = throttle } });
            return (w, me, pilot, them);
        }

        [Test]
        public void ToneFromBehindWithinSeconds()
        {
            var (w, me, _, them) = Scene(new Vector3(0, 0, 3000), SimMath.Forward, 0.3f);
            var th = WeaponDefs.Lock;
            T.Run(w, th.Tone / World.LockRate(me, them) + 0.3f, () => me.Rotation = SimMath.LookRotation(them.Position - me.Position, SimMath.Up));
            Assert.That(me.LockTargetId, Is.EqualTo(them.Id));
            Assert.That(me.LockProgress, Is.EqualTo(1f));
            Assert.That(w.ShotBlocker(me), Is.Null);
        }

        [TestCase(0f, TestName = "ACoolJetHeadOnLocksSlowly")]
        [TestCase(1f, TestName = "ABurnerHeadOnLocksSlowlyToo")] // the flame is behind it
        public void HeadOnLocksSlowly(float throttle)
        {
            var (w, me, _, them) = Scene(new Vector3(0, 0, 4000), -SimMath.Forward, throttle);
            T.Run(w, 1.5f, () => me.Rotation = SimMath.LookRotation(them.Position - me.Position, SimMath.Up));
            Assert.That(me.LockTargetId, Is.EqualTo(them.Id), "any aspect locks");
            Assert.That(me.LockProgress, Is.LessThan(0.2f), "far from a good shot");
        }

        [Test]
        public void NoToneOutsideTheCone()
        {
            var (w, me, _, them) = Scene(new Vector3(3000, 0, 2000), SimMath.Forward, 1f);
            T.Run(w, 1f);
            Assert.That(me.LockTargetId, Is.EqualTo(-1));
            Assert.That(w.ShotBlocker(me), Is.EqualTo("NO LOCK"));
        }

        [Test]
        public void MissileRefusedWithNoLockBuilt()
        {
            var (w, me, pilot, them) = Scene(new Vector3(0, 0, 3000), SimMath.Forward, 0.3f);
            me.Rotation = SimMath.LookRotation(them.Position - me.Position, SimMath.Up);
            pilot.FireMissile = true;
            w.Tick(SimConfig.Dt); // fired before the first tick has built anything
            Assert.That(w.Missiles, Is.Empty);
            Assert.That(me.Missiles, Is.EqualTo(me.Def.Missiles));
        }
    }

    public class MissileTests
    {
        /// <summary>A shot from behind; the target flies straight on with the given power, or defends.</summary>
        private static (World w, Missile m, Aircraft them, List<SimEvent> events) Chase(float range, float targetThrottle, bool flares = false,
            float alt = 5000f, int seed = 7, float bearing = 0f)
        {
            var w = new World(seed);
            var pilot = new FixedPilot();
            var me = T.Jet(w, 0, new Vector3(0, alt, 0), SimMath.Forward, 240f, pilot);
            me.Frozen = true; // a steady launch platform
            var heading = SimMath.Yaw(SimMath.Forward, bearing * SimMath.Deg2Rad);
            var cruise = new CruisePilot { Heading = heading, Speed = targetThrottle > 0.6f ? 600f : 230f, Burner = targetThrottle > 0.6f, Flares = false };
            var them = T.Jet(w, 1, new Vector3(0, alt, range), heading, 240f, cruise);
            T.Run(w, 0.5f);
            var m = T.Fire(w, me, pilot, them);
            Assert.That(m, Is.Not.Null, "fired");
            cruise.Flares = flares;
            var events = T.Record(w, 40);
            return (w, m, them, events);
        }

        private static bool Hit(List<SimEvent> e, Aircraft them) => e.Any(x => x.Type == SimEventType.MissileHit && x.TargetId == them.Id);

        [Test]
        public void HitsAJetFlyingAwayFrom3km()
        {
            var (_, _, them, events) = Chase(3000f, 0.4f);
            Assert.That(Hit(events, them), Is.True);
            Assert.That(them.Alive, Is.False, "a close burst kills");
        }

        [Test]
        public void MissesAJetRunningOnTheBurnerFromFarBehindAndLow()
        {
            var (w, m, them, events) = Chase(8000f, 1f, alt: 800f);
            Assert.That(Hit(events, them), Is.False);
            Assert.That(events.Any(e => e.Type == SimEventType.MissileDefeated), Is.True);
        }

        [Test]
        public void ReachesFurtherHighUpThanLow()
        {
            // The same shot at a jet running away on the burner: thin air means less drag.
            var high = Chase(8000f, 1f, alt: 9000f);
            Assert.That(Hit(high.events, high.them), Is.True, "reaches at 9 km");
            var lowRun = Chase(8000f, 1f, alt: 800f);
            Assert.That(Hit(lowRun.events, lowRun.them), Is.False, "falls short at 800 m");
        }

        [Test]
        public void TheRangeCueAgreesWithTheMissile()
        {
            foreach (var (range, alt) in new[] { (3000f, 5000f), (8000f, 800f) })
            {
                var w = new World(2);
                var me = T.Jet(w, 0, new Vector3(0, alt, 0), SimMath.Forward, 240f, new FixedPilot());
                var them = T.Jet(w, 1, new Vector3(0, alt, range), SimMath.Forward, 240f, new FixedPilot { Input = new ControlInput { Throttle = range > 5000f ? 1f : 0.4f } });
                T.Run(w, 3f); // let the burner jet get going
                bool cue = MissileFlight.InRange(WeaponDefs.Missile, me, them);
                Assert.That(cue, Is.EqualTo(range < 5000f), $"{range} m");
            }
        }

        [Test]
        public void EveryMissileHomingOnYouIsListedMostUrgentFirst()
        {
            var w = new World(1);
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward);
            var them = T.Jet(w, 1, new Vector3(0, 6000, 9000), -SimMath.Forward);
            Missile M(int id, float behind) => new Missile
            {
                Id = id, Def = WeaponDefs.Missile, ShooterId = them.Id, Team = 1, TargetId = me.Id, TrackId = me.Id,
                Position = me.Position - SimMath.Forward * behind, Velocity = SimMath.Forward * 700f, Mass = 80f,
            };
            w.Missiles.Add(M(100, 4000f));
            w.Missiles.Add(M(101, 1500f));
            Sensors.Update(w);
            Assert.That(me.AllIncoming.Select(x => x.Id), Is.EqualTo(new[] { 101, 100 }));
            Assert.That(me.Incoming.Id, Is.EqualTo(101));
        }

        [TestCase(8000f, true, TestName = "AMotorIsSeenFar")]
        [TestCase(5000f, false, TestName = "ACoastingMissileIsNotSeenFar")]
        [TestCase(2000f, true, TestName = "ACoastingMissileIsSeenClose")]
        public void MissileWarning(float distance, bool seen)
        {
            var w = new World(1);
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward);
            var them = T.Jet(w, 1, new Vector3(0, 6000, -20000), SimMath.Forward);
            bool motor = distance > 6000f;
            w.Missiles.Add(new Missile
            {
                Id = 100, Def = WeaponDefs.Missile, ShooterId = them.Id, Team = 1, TargetId = me.Id, TrackId = me.Id,
                Position = me.Position - SimMath.Forward * distance, Velocity = SimMath.Forward * 700f, Mass = 80f,
                Age = motor ? 1f : 10f,
            });
            Sensors.Update(w);
            Assert.That(me.Incoming != null, Is.EqualTo(seen));
        }
    }

    public class GunTests
    {
        [Test]
        public void LeadingAMovingTargetHitsIt()
        {
            var w = new World(1);
            var pilot = new FixedPilot();
            var me = T.Jet(w, 0, new Vector3(0, 5000, 0), SimMath.Forward, 230f, pilot);
            me.Frozen = true;
            var them = T.Jet(w, 1, new Vector3(-250, 5000, 400), SimMath.Right, 220f, new FixedPilot()); // inside the gun's reach
            int hits = 0;
            var g = WeaponDefs.Gun;
            var (spread, tight) = (g.SpreadRadians, g.TightSpread);
            g.SpreadRadians = g.TightSpread = 0f; // the lead alone, not the cone
            try
            {
                T.Run(w, 2.5f, () => // to the overheat and the last round's flight
                {
                    Vector3 aim = Gunnery.Aim(me, them, out _);
                    me.Rotation = SimMath.LookRotation(aim, SimMath.Up);
                    pilot.Input.FireGun = true;
                    hits += w.Events.Count(e => e.Type == SimEventType.GunHit);
                    w.Events.Clear();
                });
            }
            finally { (g.SpreadRadians, g.TightSpread) = (spread, tight); }
            Assert.That(hits, Is.InRange(25, 26), "25 kill, and a dead jet takes no more");
            Assert.That(them.Alive, Is.False);
        }

        [Test]
        public void PointingAtTheTargetWithoutLeadMisses()
        {
            var w = new World(1);
            var pilot = new FixedPilot();
            var me = T.Jet(w, 0, new Vector3(0, 5000, 0), SimMath.Forward, 230f, pilot);
            me.Frozen = true;
            var them = T.Jet(w, 1, new Vector3(-400, 5000, 700), SimMath.Right, 220f, new FixedPilot());
            int hits = 0;
            T.Run(w, 1f, () =>
            {
                me.Rotation = SimMath.LookRotation(them.Position - me.Position, SimMath.Up);
                pilot.Input.FireGun = true;
                hits += w.Events.Count(e => e.Type == SimEventType.GunHit);
                w.Events.Clear();
            });
            Assert.That(hits, Is.EqualTo(0));
        }

        /// <summary>
        /// One round past a frozen jet at 5 km facing +Z, flying along <paramref name="dir"/> and passing
        /// <paramref name="offset"/> from its centre at closest approach. True if it hit.
        /// </summary>
        private static bool RoundPasses(Vector3 dir, Vector3 offset, Vector3? jetUp = null)
        {
            var w = new World(1);
            T.Park(w, 0);
            var them = T.Jet(w, 1, new Vector3(0, 5000, 0), SimMath.Forward, 0f);
            them.Frozen = true;
            them.Rotation = SimMath.LookRotation(SimMath.Forward, jetUp ?? SimMath.Up);
            Vector3 start = them.Position + offset - dir * 200f;
            w.Bullets.Add(new Bullet { Position = start, PrevPosition = start, Fired = start, Velocity = dir * 1000f, OwnerId = 0, Team = 0 });
            return T.Record(w, 0.4f).Any(e => e.Type == SimEventType.GunHit && e.TargetId == them.Id);
        }

        [Test]
        public void ARoundThroughThePlanformHitsButTheSameMissNoseOnMisses()
        {
            // 4 m from the centre: inside the old 6 m sphere both ways. The jet is 15 m long and 3 m tall.
            Assert.That(RoundPasses(-SimMath.Up, new Vector3(0, 0, 4f)), Is.True, "from above, 4 m forward of the centre: through the fuselage");
            Assert.That(RoundPasses(-SimMath.Up, new Vector3(4f, 0, 0)), Is.True, "from above, 4 m out: through the wing");
            Assert.That(RoundPasses(-SimMath.Forward, new Vector3(0, 4f, 0)), Is.False, "nose-on, 4 m above the centre: over the jet");
            Assert.That(RoundPasses(SimMath.Forward, new Vector3(0, 4f, 0)), Is.False, "dead astern, 4 m above: over the jet");
            Assert.That(RoundPasses(SimMath.Right, new Vector3(0, 4f, 0)), Is.False, "from the side, 4 m above: over the jet");
            Assert.That(RoundPasses(SimMath.Right, new Vector3(0, 0, 4f)), Is.True, "from the side, 4 m forward: through the fuselage");
            Assert.That(RoundPasses(-SimMath.Forward, new Vector3(0, 1f, 0)), Is.True, "nose-on, dead centre: a hit");
        }

        [Test]
        public void TheHitShapeTurnsWithTheJet()
        {
            // Rolled 90° (wings vertical): the round 4 m above the centre nose-on now meets the wing.
            Assert.That(RoundPasses(-SimMath.Forward, new Vector3(0, 4f, 0), jetUp: SimMath.Right), Is.True);
            Assert.That(RoundPasses(-SimMath.Forward, new Vector3(4f, 0, 0), jetUp: SimMath.Right), Is.False, "and 4 m to the side is now over it");
        }

        [Test]
        public void TheHitShapeScaleIsTunable()
        {
            var g = WeaponDefs.Gun;
            float was = g.HitScale;
            try
            {
                g.HitScale = 3f; // 9 m tall
                Assert.That(RoundPasses(-SimMath.Forward, new Vector3(0, 4f, 0)), Is.True);
            }
            finally { g.HitScale = was; }
        }

        [Test]
        public void GunOverheatsAndResumes()
        {
            var w = new World(1);
            T.Park(w, 1);
            var pilot = new FixedPilot { Input = new ControlInput { FireGun = true } };
            var a = T.Jet(w, 0, new Vector3(0, 5000, 0), SimMath.Forward, 220f, pilot);
            T.Run(w, WeaponDefs.Gun.SecondsToOverheat + 0.1f);
            Assert.That(a.GunOverheated, Is.True);
            int before = w.Bullets.Count;
            pilot.Input.FireGun = false;
            T.Run(w, WeaponDefs.Gun.SecondsToCool);
            Assert.That(a.GunOverheated, Is.False);
        }
    }

    public class SensorTests
    {
        private static (World w, Aircraft me, Aircraft other) Scene(Vector3 otherAt, Vector3? otherForward = null)
        {
            var w = new World(1);
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 180f);
            var other = T.Jet(w, 1, me.Position + otherAt, otherForward ?? SimMath.Forward, 180f);
            Sensors.Update(w);
            return (w, me, other);
        }

        [TestCase(3650f, 0f, true, TestName = "EverythingWithin2NMIsKnownToTheSide")]
        [TestCase(0f, -700f, true, TestName = "EverythingWithin2NMIsKnownCloseBehind")]
        [TestCase(0f, -3650f, true, TestName = "EverythingWithin2NMIsKnownDeadAstern")]
        [TestCase(0f, -3750f, false, TestName = "NothingIsKnownAsternBeyond2NM")]
        [TestCase(0f, 9000f, true, TestName = "RadarSeesAhead")]
        [TestCase(9000f, 1000f, false, TestName = "RadarMissesTheFlank")]
        public void WhoIsSeen(float right, float ahead, bool seen)
        {
            var (_, me, other) = Scene(new Vector3(right, 0, ahead));
            Assert.That(me.KnownContacts.Contains(other.Id), Is.EqualTo(seen));
        }

        [Test]
        public void LowJetsAreLostByRadarSooner()
        {
            Assert.That(Scene(new Vector3(0, -1000, 9000)).me.KnownContacts, Is.Not.Empty, "5,000 m up");
            Assert.That(Scene(new Vector3(0, -5800, 9000)).me.KnownContacts, Is.Empty, "200 m up");
        }

        [TestCase(-700f, true, TestName = "LockFromASeenJetOnOurTail")]
        [TestCase(-2500f, true, TestName = "LockFromAJetFurtherBack")]
        [TestCase(-4500f, false, TestName = "NoLockShownFromAJetNobodySees")]
        public void LockOnMeCountsOnlyJetsWeCanSee(float behind, bool seen)
        {
            var w = new World(1);
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 200f, new FixedPilot { Input = new ControlInput { Throttle = 0.5f } });
            var them = T.Jet(w, 1, me.Position + new Vector3(0, 0, behind), SimMath.Forward, 200f, new FixedPilot { Input = new ControlInput { Throttle = 0.5f } });
            T.Run(w, WeaponDefs.Lock.Tone / WeaponDefs.Lock.Build + 0.4f);
            Assert.That(them.LockTargetId, Is.EqualTo(me.Id), "their seeker has us either way");
            Assert.That(me.LockOnMe, Is.EqualTo(seen ? them.Lock : 0f));
        }

        [Test]
        public void ContactsAreSharedWithTheTeam()
        {
            var w = new World(1);
            var a = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward);
            var b = T.Jet(w, 0, new Vector3(0, 6000, -1000), -SimMath.Forward); // looking away
            var enemy = T.Jet(w, 1, T.At(0, 12000), -SimMath.Forward);
            Sensors.Update(w);
            Assert.That(a.OwnContacts, Does.Contain(enemy.Id));
            Assert.That(b.OwnContacts, Does.Not.Contain(enemy.Id), "b cannot see it itself");
            Assert.That(b.KnownContacts, Does.Contain(enemy.Id), "but a shares it");
        }

        [Test]
        public void SweepHidesLowJetsAndGivesHeading()
        {
            var w = new World(1);
            T.Park(w, 0);
            var high = T.Jet(w, 1, new Vector3(1000, 4000, 2000), SimMath.Right);
            var low = T.Jet(w, 1, new Vector3(-1000, SimConfig.SweepFloor * 0.5f, 2000), SimMath.Right);
            T.Sweep(w);
            Assert.That(T.Saw(w, SimEventType.Sweep), Is.True);
            var blips = w.Sweep[0];
            Assert.That(blips.ContainsKey(low.Id), Is.False, "below the sweep floor");
            Assert.That(blips.ContainsKey(high.Id), Is.True);
            Assert.That(blips[high.Id].Position.Y, Is.EqualTo(0f), "no altitude on the ground radar");
            Assert.That(blips[high.Id].Heading.X, Is.GreaterThan(0.99f), "gives the heading");
            Assert.That(w.Sweep[1].ContainsKey(high.Id), Is.False, "blips are only for the enemy team");
        }
    }

    /// <summary>Ground blocks a jet's radar and its lock, and hides who flies low over it (owner's ask, 2026-12-29).</summary>
    public class LineOfSightTests
    {
        private static readonly Terrain Map = Terrain.Shared;

        /// <summary>Checked every 5 m, with nothing skipped.</summary>
        private static bool Plain(Vector3 a, Vector3 b, out float least)
        {
            least = float.MaxValue;
            int n = (int)(Vector3.Distance(a, b) / 5f) + 1;
            for (int i = 0; i <= n; i++) { var p = Vector3.Lerp(a, b, i / (float)n); least = MathF.Min(least, p.Y - Map.Surface(p.X, p.Z)); }
            return least >= 0f;
        }

        [Test]
        public void ItAgreesWithLookingEverywhereAlongTheLine()
        {
            var r = new Random(1);
            int blocked = 0, open = 0;
            Vector3 Spot() { float x = r.Next(-40000, 40000), z = r.Next(-40000, 40000); return new Vector3(x, Map.Surface(x, z) + 20f + r.Next(1500), z); }
            for (int i = 0; i < 3000; i++)
            {
                var a = Spot();
                var b = a + SimMath.Yaw(SimMath.Forward, (float)r.NextDouble() * 6.28f) * r.Next(500, 15000);
                b.Y = Map.Surface(b.X, b.Z) + 20f + r.Next(1500);
                bool clear = Plain(a, b, out float least);
                if (clear) open++; else blocked++;
                if (MathF.Abs(least) > 15f) Assert.That(Map.Clear(a, b), Is.EqualTo(clear), $"{a} to {b}, {least} m"); // a graze may fall between steps
            }
            Assert.That(Math.Min(blocked, open), Is.GreaterThan(300));
        }

        [TestCase(false), TestCase(true)]
        public void NoSlopeIsSteeperThanItAllowsFor(bool island)
        {
            var map = island ? Terrain.Island : Map;
            float most = 0f;
            for (int j = 0; j < Terrain.Size; j++)
                for (int i = 0; i < Terrain.Size; i++)
                {
                    float h = map.Sample(i, j), e = map.Sample(i + 1, j) - h, n = map.Sample(i, j + 1) - h;
                    most = MathF.Max(most, e * e + n * n);
                }
            Assert.That(MathF.Sqrt(most) / Terrain.Cell, Is.LessThan(11f));
        }

        /// <summary>Two jets either side of a ridge, the enemy at this height over the ground.</summary>
        private static (World w, Aircraft me, Aircraft them) Ridge(float over, float apart = 7000f)
        {
            var r = new Random(2);
            while (true)
            {
                float x = r.Next(-30000, 30000), z = r.Next(-30000, 30000);
                var a = new Vector3(x, Map.Surface(x, z) + 400f, z);
                var b = new Vector3(x, Map.Surface(x, z + apart) + over, z + apart);
                if (Plain(a, b, out float least) || least > -200f) continue;
                var w = new World(1, Map);
                var me = T.Jet(w, 0, a, b - a, 200f);
                var them = T.Jet(w, 1, b, SimMath.Forward, 200f);
                me.Frozen = them.Frozen = true;
                return (w, me, them);
            }
        }

        [Test]
        public void ARidgeHidesAJetFromRadarAndLock()
        {
            var (w, me, them) = Ridge(400f);
            me.Pilot = new FixedPilot { Input = new ControlInput { Designated = them.Id + 1 } };
            Sensors.Update(w);
            Assert.That(me.KnownContacts, Is.Empty);
            var open = them.Position;
            me.Body.Position += SimMath.Up * 4000f; // over the ridge
            them.Body.Position += SimMath.Up * 4000f;
            T.Run(w, 0.5f);
            Assert.That(me.KnownContacts, Does.Contain(them.Id));
            me.Body.Position -= SimMath.Up * 4000f; // and behind it again: held a second, then gone
            them.Body.Position = open;
            T.Run(w, SimConfig.RadarHold * 0.7f);
            Assert.That(me.KnownContacts, Does.Contain(them.Id));
            T.Run(w, SimConfig.RadarHold * 0.5f);
            Assert.That(me.KnownContacts, Is.Empty);
            Assert.That(w.InSight(me.Position, them.Position), Is.False);
        }

        [Test]
        public void ARidgeHidesAJetWithin2NMToo()
        {
            var (w, me, them) = Ridge(400f, 3500f);
            Assert.That(w.InSight(me.Position, them.Position), Is.False);
            me.Pilot = new FixedPilot { Input = new ControlInput { Designated = them.Id + 1 } };
            T.Run(w, 0.5f);
            Assert.That(me.KnownContacts, Is.Empty);
            Assert.That(them.KnownContacts, Is.Empty);
            Assert.That(me.Lock, Is.Zero);
            me.Body.Position += SimMath.Up * 4000f; // over the ridge, still as near
            them.Body.Position += SimMath.Up * 4000f;
            T.Run(w, 0.5f);
            Assert.That(me.KnownContacts, Does.Contain(them.Id));
            Assert.That(them.KnownContacts, Does.Contain(me.Id), "and the other way, dead astern");
            me.Body.Position -= SimMath.Up * 4000f; // behind it again: held a second, then gone, astern as ahead
            them.Body.Position -= SimMath.Up * 4000f;
            T.Run(w, SimConfig.RadarHold * 0.7f);
            Assert.That(them.KnownContacts, Does.Contain(me.Id));
            T.Run(w, SimConfig.RadarHold * 0.5f);
            Assert.That(me.KnownContacts, Is.Empty);
            Assert.That(them.KnownContacts, Is.Empty);
        }

        [TestCase(1.1f, 9000f, true), TestCase(0.9f, 9000f, false), TestCase(0.9f, 4500f, true)]
        public void TheRadarFloorIsOverTheGroundForLockToo(float floors, float ahead, bool seen)
        {
            var w = new World(1); // flat, at sea level
            var me = T.Jet(w, 0, new Vector3(0, 1500, 0), SimMath.Forward);
            var them = T.Jet(w, 1, new Vector3(0, SimConfig.RadarFloor * floors, ahead), SimMath.Forward);
            Sensors.Update(w);
            Assert.That(me.KnownContacts.Contains(them.Id), Is.EqualTo(seen));
            me.Pilot = new FixedPilot { Input = new ControlInput { Designated = them.Id + 1 } }; // as if a teammate saw it
            me.Frozen = them.Frozen = true;
            T.Run(w, 0.5f);
            Assert.That(me.Lock > 0f, Is.EqualTo(seen));
        }
    }

    /// <summary>Jets in a radar's resolution cell are one return: a coarse one for the ground sweep, a fine one for a jet's radar (owner's asks, 2026-12-22 and 2026-12-29).</summary>
    public class OneDotTests
    {
        private static readonly float Near = SimConfig.JetRadarCell * 0.8f, Loose = SimConfig.GroundRadarCell * 0.8f;

        /// <summary>One looker at the origin; enemies <paramref name="ahead"/> of it, side by side at these offsets, flying away.</summary>
        private static (World w, Aircraft me, Aircraft[] them) Scene(float ahead, params float[] rights)
        {
            var w = new World(1);
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 200f);
            var them = rights.Select(r => T.Jet(w, 1, new Vector3(r, 6000, ahead), SimMath.Forward, 200f)).ToArray();
            Sensors.Update(w);
            return (w, me, them);
        }

        [Test]
        public void RadarShowsATightFormationAsOne()
        {
            var (_, me, them) = Scene(9000f, 0f, Near, 2f * Near); // the ends are further apart than the limit: joined by the middle one
            Assert.That(me.KnownContacts, Is.EqualTo(new[] { them[0].Id }));
            Assert.That(me.OwnContacts, Is.EqualTo(new[] { them[0].Id }));
            Assert.That(them.Select(t => me.ContactId(t.Id)), Is.All.EqualTo(them[0].Id));
            Assert.That(them.Select(t => t.TightSize), Is.All.EqualTo(3));
            Assert.That(me.TightSize, Is.EqualTo(1));
        }

        [Test]
        public void LooseJetsShowOneByOne()
        {
            var (_, me, them) = Scene(9000f, 0f, SimConfig.JetRadarCell * 1.1f);
            Assert.That(me.KnownContacts, Is.EquivalentTo(them.Select(t => t.Id)));
            Assert.That(me.Merged, Is.Empty);
        }

        [Test]
        public void EyesTellThemApartForTheWholeTeam()
        {
            var (w, me, them) = Scene(9000f, 0f, Near);
            Assert.That(me.KnownContacts, Has.Count.EqualTo(1));
            T.Jet(w, 0, new Vector3(0, 6000, 9000f - SimConfig.VisualRange * 0.8f), SimMath.Forward, 200f);
            Sensors.Update(w);
            Assert.That(me.KnownContacts, Is.EquivalentTo(them.Select(t => t.Id)));
        }

        [Test]
        public void ATightFormationWithin2NMShowsOneByOneEvenBehindUs()
        {
            var (_, me, them) = Scene(-3600f, 0f, Near);
            Assert.That(me.OwnContacts, Is.EquivalentTo(them.Select(t => t.Id)));
            Assert.That(me.Merged, Is.Empty);
        }

        [Test]
        public void ASplitShowsBothAgain()
        {
            var (w, me, them) = Scene(9000f, 0f, Near);
            them[1].Body.Position += new Vector3(SimConfig.JetRadarCell, 0, 0);
            Sensors.Update(w);
            Assert.That(me.KnownContacts, Is.EquivalentTo(them.Select(t => t.Id)));
        }

        [Test]
        public void EnemiesOfEachOtherAreNotAFormation()
        {
            var w = new World(1);
            var a = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward);
            var b = T.Jet(w, 1, new Vector3(Near, 6000, 0), SimMath.Forward);
            Sensors.Update(w);
            Assert.That(a.FormationSize + b.FormationSize, Is.EqualTo(2));
        }

        [Test]
        public void TheGroundSweepGivesAFormationOneBlip()
        {
            var (w, me, them) = Scene(9000f, 0f, Loose, 5000f);
            Assert.That(me.KnownContacts, Is.EquivalentTo(them.Select(t => t.Id)), "a jet's radar tells them apart");
            T.Sweep(w);
            Assert.That(w.Sweep[0].Keys, Is.EquivalentTo(new[] { them[0].Id, them[2].Id }));

            them[1].Body.Position += new Vector3(1000, 0, 0); // it leaves: the next sweep shows it
            Sensors.Update(w);
            T.Sweep(w);
            Assert.That(w.Sweep[0].Keys, Is.EquivalentTo(them.Select(t => t.Id)));

            them[1].Body.Position = them[0].Position + new Vector3(Loose, 0, 0); // and back in, its old blip goes
            Sensors.Update(w);
            T.Sweep(w);
            Assert.That(w.Sweep[0].Keys, Is.EquivalentTo(new[] { them[0].Id, them[2].Id }));
        }

        [Test]
        public void TheBeamSeesEachJetAsItPasses()
        {
            var w = new World(1);
            T.Park(w, 0);
            Aircraft At(float deg, float far, float height = 6000f)
            {
                var a = T.Jet(w, 1, SimMath.Yaw(SimMath.Forward, deg * SimMath.Deg2Rad) * far + SimMath.Up * height, SimMath.Forward, 0f);
                a.Frozen = true;
                return a;
            }
            var south = At(180f, 9000f);
            var east = At(90f, 9000f);
            var low = At(120f, 9000f, 1000f);
            var wing = At(90.6f, 9000f); // 94 m from east: seen with it
            var seen = new Dictionary<int, float>();
            while (w.Time < SimConfig.SweepFirst + SimConfig.SweepTurn + 1f)
            {
                w.Tick(SimConfig.Dt);
                foreach (var e in w.Events)
                {
                    if (e.Type != SimEventType.Sweep || e.TargetId <= 0) continue; // 0: the parked friend
                    seen.Add(e.TargetId, w.Time);
                    Assert.That(w.Sweep[0].ContainsKey(e.TargetId), Is.EqualTo(e.TargetId != wing.Id));
                    float bearing = e.TargetId == south.Id ? 180f : 90f;
                    Assert.That(w.SweepBeam * SimMath.Rad2Deg, Is.EqualTo(bearing).Within(3f), "as the drawn beam passes it");
                }
                w.Events.Clear();
            }
            Assert.That(seen.Keys, Is.EquivalentTo(new[] { south.Id, east.Id, wing.Id }), "each once, and not the one under the floor");
            Assert.That(seen[east.Id], Is.EqualTo(SimConfig.SweepFirst + SimConfig.SweepTurn / 4f).Within(0.05f));
            Assert.That(seen[wing.Id], Is.EqualTo(seen[east.Id]));
            Assert.That(seen[south.Id], Is.EqualTo(SimConfig.SweepFirst + SimConfig.SweepTurn / 2f).Within(0.05f));
            Assert.That(w.SweepBeam, Is.Null, "round once, then it waits");
        }

        [Test]
        public void TheFirstSweepLeavesTimeToChoose()
        {
            var w = World.CreateMatch(new[] { AircraftType.Base }, new[] { AircraftType.Base }, 1, Terrain.Shared);
            var sweeps = new List<float>();
            while (w.Time < SimConfig.SweepFirst + SimConfig.SweepPeriod + 1f)
            {
                if (sweeps.Count == 0) Assert.That(w.Sweep[0], Is.Empty);
                float until = w.UntilSweep;
                w.Tick(SimConfig.Dt);
                if (w.Events.Exists(e => e.Type == SimEventType.Sweep && e.TargetId < 0)) { sweeps.Add(w.Time); Assert.That(until, Is.LessThan(0.1f), "the TSD's countdown agrees"); }
                w.Events.Clear();
            }
            Assert.That(sweeps, Has.Count.EqualTo(2));
            Assert.That(sweeps[0], Is.EqualTo(SimConfig.SweepFirst).Within(0.05f));
            Assert.That(sweeps[1], Is.EqualTo(SimConfig.SweepFirst + SimConfig.SweepPeriod).Within(0.05f));
        }

        [Test]
        public void ADiveFromTheStartGetsUnderTheFirstSweep()
        {
            var w = new World(1);
            var down = Vector3.Normalize(new Vector3(0, -0.6f, 1f));
            var me = T.Jet(w, 0, new Vector3(0, SimConfig.SpawnAltitude, 0), SimMath.Forward, SimConfig.SpawnSpeed, new SteerPilot { Way = down });
            T.Park(w, 1);
            T.Run(w, SimConfig.SweepFirst);
            Assert.That(me.Altitude, Is.LessThan(SimConfig.SweepFloor));
        }

        private sealed class SteerPilot : IPilot
        {
            public Vector3 Way;
            public void Think(World w, Aircraft me, float dt, ref ControlInput input) { input.Throttle = 0.5f; Autopilot.Steer(me, Way, ref input, 4f); }
        }

        [Test]
        public void BotWingmenJoinTheirLeaderInTightFormation()
        {
            var w = new World(3);
            T.Park(w, 1);
            var leader = T.Jet(w, 0, new Vector3(0, 6000, -20000), SimMath.Forward, 220f, new CruisePilot { Speed = 210f });
            var wing = new[] { -800f, 800f, 1600f }.Select(x => T.Jet(w, 0, new Vector3(x, 6000, -20000), SimMath.Forward, 220f, new BotBrain(2))).ToArray();
            foreach (var b in wing) b.LeaderId = leader.Id;
            int held = 0, ticks = 0;
            for (int s = 0; s < 90; s++)
            {
                T.Run(w, 1f);
                if (s % 5 == 0) TestContext.Out.WriteLine($"{s}: " + leader.FormationSize + " " + string.Join(" ", wing.Select(b => Vector3.Distance(b.Position, leader.Position).ToString("0"))));
                if (s < 45) continue;
                ticks++;
                if (leader.FormationSize == 4) held++;
            }
            Assert.That(wing.All(b => b.Alive) && leader.Alive, Is.True);
            Assert.That(held, Is.GreaterThan(ticks * 9 / 10));
        }
    }

    public class StalemateTests
    {
        /// <summary>A fight that gives no shot: an enemy hanging still off our wing, never in front of the nose for long.</summary>
        private static (World w, Aircraft me, BotBrain bot, Aircraft them) Scene(BotStyle style)
        {
            var w = new World(5);
            var bot = new BotBrain(4) { Style = style };
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 220f, bot);
            var them = T.Jet(w, 1, new Vector3(1500, 6000, 0), SimMath.Forward, 0f, null);
            them.Frozen = true;
            return (w, me, bot, them);
        }

        [Test]
        public void ABotWithMissilesExtendsOutOfAFightThatGivesNoShot()
        {
            float saved = SimConfig.BotPatience;
            SimConfig.BotPatience = 0.05f; // in this test, no patience at all
            try
            {
                var (w, me, bot, them) = Scene(BotStyle.Full);
                bool extended = false;
                float far = 0f;
                T.Run(w, 12f, () => { extended |= bot.Extending; far = Math.Max(far, Vector3.Distance(me.Position, them.Position)); });
                Assert.That(extended, Is.True);
                Assert.That(far, Is.GreaterThan(2500f), "runs away from it to make room");
                Assert.That(me.Alive, Is.True, me.DeathCause);
            }
            finally { SimConfig.BotPatience = saved; }
        }

        // A guns-only bot extends too now (BotStyle.Tactics): see BotTacticsTests.
    }

    public class FormationTests
    {
        [Test]
        public void FollowEndsUpNearTheLeader()
        {
            var w = new World(3);
            T.Park(w, 1);
            var leader = T.Jet(w, 0, new Vector3(0, 6000, -20000), SimMath.Forward, 220f, new CruisePilot { Speed = 210f });
            var follower = T.Jet(w, 0, new Vector3(-2000, 6000, -23000), SimMath.Forward, 220f, new BotBrain(2));
            follower.LeaderId = leader.Id;
            T.Run(w, 120);
            Assert.That(follower.Alive && leader.Alive, Is.True);
            Assert.That(Vector3.Distance(follower.Position, leader.Position), Is.LessThan(1000f));
            Assert.That(follower.LeaderId, Is.EqualTo(leader.Id));
        }

        [Test]
        public void FollowClearsWhenTheLeaderDies()
        {
            var w = new World(3);
            T.Park(w, 1);
            var leader = T.Jet(w, 0, new Vector3(0, 6000, -20000), SimMath.Forward);
            var follower = T.Jet(w, 0, new Vector3(0, 6000, -21000), SimMath.Forward, 220f, new BotBrain(2));
            follower.LeaderId = leader.Id;
            T.Run(w, 1);
            Assert.That(follower.LeaderId, Is.EqualTo(leader.Id));
            leader.Alive = false;
            T.Run(w, 0.1f);
            Assert.That(follower.LeaderId, Is.EqualTo(-1), "free to hunt");
        }

        [Test]
        public void PlayerAutopilotNeverBurns()
        {
            var w = new World(3);
            T.Park(w, 1);
            var pilot = new PlayerPilot { HoldCourse = true };
            var me = T.Jet(w, 0, new Vector3(0, 500, 0), SimMath.Forward, 160f, pilot); // slow and under the floor: it wants speed and height
            me.IsPlayer = true;
            T.Run(w, 45, () => Assert.That(me.Engine, Is.Not.EqualTo(EngineState.Burner)));

            Assert.That(me.Alive, Is.True, me.DeathCause);
            Assert.That(me.Altitude, Is.GreaterThan(SimConfig.HoldCourseFloor - 100f), "climbs to the lowest height it holds");
            Assert.That(Math.Abs(me.Position.X), Is.LessThan(200f), "straight on");

            pilot.HoldCourse = false;
            pilot.Stick.Throttle = 1f;
            T.Run(w, 3);
            Assert.That(me.Engine, Is.EqualTo(EngineState.Burner), "the player can still light it by hand");
        }
    }

    public class LetGoTests
    {
        private static (World w, Aircraft me, PlayerPilot pilot) Turning(float altitude)
        {
            var w = new World(3);
            T.Park(w, 1);
            var pilot = new PlayerPilot();
            var me = T.Jet(w, 0, new Vector3(0, altitude, 0), SimMath.Forward, 220f, pilot);
            me.IsPlayer = true;
            pilot.Stick.Roll = 1f;
            for (int i = 0; i < 200 && me.Up.Y > 0.35f; i++) T.Run(w, 0.02f); // about 70 degrees of bank
            pilot.Stick = new ControlInput { Pitch = 0.6f, Roll = 1f, Throttle = 1f, OverPull = true };
            pilot.GunHeld = pilot.FlaresHeld = pilot.FireMissilePressed = true;
            pilot.LetGo();
            return (w, me, pilot);
        }

        [Test]
        public void JetFliesOnAsItWasUnderTheMenu()
        {
            var (w, me, pilot) = Turning(6000f);
            float bank = me.Up.Y, turned = 0f;
            var last = me.Velocity;
            T.Run(w, 5f, () => { turned += SimMath.Angle(last, me.Velocity); last = me.Velocity; });
            Assert.That(pilot.HoldCourse, Is.False, "nothing in the way");
            Assert.That(turned * SimMath.Rad2Deg, Is.GreaterThan(30f), "the turn goes on");
            Assert.That(me.Up.Y, Is.EqualTo(bank).Within(0.12f), "at the bank it had");
            Assert.That(me.Engine, Is.EqualTo(EngineState.Burner), "with the power it had");
            Assert.That(me.Input.FireGun || me.Input.Flares || me.Input.OverPull, Is.False);
        }

        [Test]
        public void JetLeftFlyingKeepsOutOfTheGround()
        {
            var (w, me, pilot) = Turning(1200f);
            pilot.Stick.Pitch = -0.3f; // on its way down
            T.Run(w, 60f);
            Assert.That(me.Alive, Is.True, me.DeathCause);
            Assert.That(pilot.HoldCourse, Is.True, "the autopilot took it");
        }

        [Test]
        public void TheSpeedBrakeIsNotLeftOut()
        {
            var pilot = new PlayerPilot();
            pilot.Stick.Throttle = PilotInput.SlowDown;
            pilot.LetGo();
            Assert.That(pilot.Stick.Throttle, Is.EqualTo(0f));
        }
    }

    public class MatchTests
    {
        [Test]
        public void EliminationEndsTheMatch()
        {
            var w = new World(1);
            var a = T.Jet(w, 0, new Vector3(0, 5000, 0), SimMath.Forward, 200, new FixedPilot());
            var b = T.Jet(w, 1, new Vector3(0, 300, 5000), Vector3.Normalize(new Vector3(0, -1, -1)), 200, new FixedPilot());
            T.Run(w, 10);
            Assert.That(b.Alive, Is.False);
            Assert.That(w.State, Is.EqualTo(MatchState.Over));
            Assert.That(w.Winner, Is.EqualTo(0));
        }

        [Test]
        public void ASimultaneousEliminationStillHasAWinner()
        {
            var w = new World(1);
            var dive = Vector3.Normalize(new Vector3(0, -1, 0.2f));
            var a = T.Jet(w, 0, new Vector3(-3000, 300, 0), dive, 200, new FixedPilot());
            var b = T.Jet(w, 1, new Vector3(3000, 300, 0), dive, 200, new FixedPilot());
            a.Health = 60f; // hurt before they go in together, so it goes to the other
            var events = T.Record(w, 10);
            Assert.That(a.Alive || b.Alive, Is.False);
            Assert.That(w.State, Is.EqualTo(MatchState.Over));
            Assert.That(w.Winner, Is.EqualTo(1));
            Assert.That(events.Any(e => e.Type == SimEventType.MatchOver && e.Text == "Red team wins"), Is.True);
        }

        [Test]
        public void BotMatchRunsToCompletionDeterministically()
        {
            (int winner, int tenths, int kills, int events) Play(int seed)
            {
                var types = new[] { AircraftType.Base, AircraftType.Base };
                var w = World.CreateMatch(types, types, seed, Terrain.Shared);
                int events = 0;
                while (w.State == MatchState.Running) { w.Tick(SimConfig.Dt); events += w.Events.Count; w.Events.Clear(); }
                return (w.Winner, (int)(w.Time * 10), w.Aircraft.Sum(x => x.Kills), events);
            }
            var first = Play(42);
            Assert.That(Play(42), Is.EqualTo(first));
            Assert.That(first.tenths, Is.GreaterThan(0));
        }
    }

    public class StoresTests
    {
        [Test]
        public void MissilesWeighNothingAndHaveNoDragOnTheJet()
        {
            var w = new World(1);
            var full = T.Jet(w, 0, new Vector3(0, 4000f, 0), SimMath.Forward, 220f, new FixedPilot());
            var empty = T.Jet(w, 1, new Vector3(3000f, 4000f, 0), SimMath.Forward, 220f, new FixedPilot());
            Assert.That(full.Missiles, Is.EqualTo(4), "the base jet's");
            empty.Missiles = 0;
            empty.UpdateStores();
            Assert.That(full.Body.Mass, Is.EqualTo(empty.Body.Mass));
            Assert.That(full.Body.StoresDrag, Is.EqualTo(0f));
            Assert.That(full.BestTurnSpeed, Is.EqualTo(empty.BestTurnSpeed));
        }

        [Test]
        public void FlaresWeighNothingAndBombsStillWeigh()
        {
            var w = new World(1);
            var a = T.Jet(w, 0, new Vector3(0, 4000f, 0), SimMath.Forward, 220f, new FixedPilot());
            float before = a.Body.Mass;
            a.Flares -= 10;
            a.UpdateStores();
            Assert.That(before - a.Body.Mass, Is.EqualTo(0f));
            a.Bombs = 1;
            a.UpdateStores();
            Assert.That(a.Body.StoresMass, Is.EqualTo(WeaponDefs.Bomb.LaunchMass));
            Assert.That(a.Body.StoresDrag, Is.EqualTo(WeaponDefs.Bomb.RailDrag));
        }
    }
}
