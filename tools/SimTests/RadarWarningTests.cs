using System.Numerics;
using AllTheCircles.Sim;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// The radar warning switch (SimConfig.RadarWarning, strategy.md round 14): a radar that is on is heard as a bearing only,
    /// silent roles fly with their radar off, and a silent jet still sees what its team sees.
    /// </summary>
    public class RadarWarningTests
    {
        private bool _was;
        [SetUp] public void On() { _was = SimConfig.RadarWarning; SimConfig.RadarWarning = true; }
        [TearDown] public void Restore() => SimConfig.RadarWarning = _was;

        /// <summary>We fly north at 6 km; an enemy radar 20 km off our left-rear quarter points straight at us.</summary>
        private static (World w, Aircraft me, Aircraft them) Painted(float dist = 20000f, float theirAlt = 6000f, bool theirRadar = true, IPilot pilot = null)
        {
            var w = new World(1);
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward, 220f, pilot);
            var at = T.At(-135f, dist, theirAlt);
            var them = T.Jet(w, 1, at, SimMath.SafeNormalize(me.Position - at, SimMath.Forward));
            them.RadarOn = theirRadar;
            Sensors.Update(w);
            return (w, me, them);
        }

        [Test]
        public void ASilentJetIsNotHeard()
        {
            Assert.That(Painted(theirRadar: true).me.Heard, Has.Count.EqualTo(1), "a radar that is on is heard");
            Assert.That(Painted(theirRadar: false).me.Heard, Is.Empty, "a silent one is not");
        }

        [Test]
        public void ASilentJetSeesOnlyWithItsEyes()
        {
            var w = new World(1);
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward);
            var enemy = T.Jet(w, 1, T.At(0, 9000), -SimMath.Forward);
            Assert.That(Sensors.Sees(w, me, enemy), Is.True, "radar on: 9 km ahead is seen");
            me.RadarOn = false;
            Assert.That(Sensors.Sees(w, me, enemy), Is.False, "radar off: beyond the eyes' reach");
            enemy.Body.Position = T.At(0, 2000);
            Assert.That(Sensors.Sees(w, me, enemy), Is.True, "eyes still see 2 km ahead");
        }

        [Test]
        public void ARadiatingJetGivesABearingAndNoPosition()
        {
            var (_, near, them) = Painted(12000f, 6000f);
            var (_, far, _) = Painted(28000f, 1500f);
            Assert.That(near.KnownContacts, Is.Empty, "hearing a radar does not make it a contact");
            Assert.That(near.Heard[0].Y, Is.EqualTo(0f), "no height");
            Assert.That(near.Heard[0].Length(), Is.EqualTo(1f).Within(1e-5f), "no range: a unit direction");
            Assert.That(far.Heard[0], Is.EqualTo(near.Heard[0]), "near or far, high or low: the same bearing");
            Vector3 toThem = SimMath.SafeNormalize(SimMath.Flat(them.Position - near.Position), SimMath.Forward);
            Assert.That(Vector3.Dot(near.Heard[0], toThem), Is.GreaterThan(0.9999f), "toward the radar");
        }

        [Test]
        public void ARadarOutsideItsConeOrRangeIsNotHeard()
        {
            Assert.That(Painted(31000f).me.Heard, Is.Empty, "past the warning range");
            var w = new World(1);
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward);
            T.Jet(w, 1, T.At(0, 10000), SimMath.Forward); // ahead of us, its radar looking away
            Sensors.Update(w);
            Assert.That(me.Heard, Is.Empty);
        }

        [Test]
        public void BearingsAreNotSharedWithTheTeam()
        {
            var w = new World(1);
            var me = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward);
            var mate = T.Jet(w, 0, new Vector3(25000, 6000, 0), SimMath.Forward);
            T.Jet(w, 1, T.At(0, 20000), -SimMath.Forward); // its 45 deg cone holds me, not my mate 25 km to the side
            Sensors.Update(w);
            Assert.That(me.Heard, Has.Count.EqualTo(1));
            Assert.That(mate.Heard, Is.Empty, "two bearings are never put together into a position");
        }

        [Test]
        public void ASilentJetStillGetsTheDatalink()
        {
            var w = new World(1);
            var silent = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward);
            var mate = T.Jet(w, 0, new Vector3(1000, 6000, 0), SimMath.Forward);
            var enemy = T.Jet(w, 1, T.At(0, 12000), -SimMath.Forward);
            silent.RadarOn = false;
            Sensors.Update(w);
            Assert.That(silent.OwnContacts, Is.Empty, "it sees nothing itself");
            Assert.That(mate.OwnContacts, Does.Contain(enemy.Id));
            Assert.That(silent.KnownContacts, Does.Contain(enemy.Id), "but has its team's radar picture");
        }

        [Test]
        public void SwitchedOffNothingIsHeardAndEveryRadarWorks()
        {
            SimConfig.RadarWarning = false;
            var (_, me, _) = Painted();
            Assert.That(me.Heard, Is.Empty);
            var w = new World(1);
            var a = T.Jet(w, 0, new Vector3(0, 6000, 0), SimMath.Forward);
            var enemy = T.Jet(w, 1, T.At(0, 9000), -SimMath.Forward);
            a.RadarOn = false;
            Assert.That(Sensors.Sees(w, a, enemy), Is.True);
        }

        /// <summary>One tick of a bot's thinking, with the enemy known only by the bearing of its radar.</summary>
        private static ControlInput ThinkWithOnlyABearing(float dist, float alt, TeamPlan plan)
        {
            var bot = new BotBrain(7) { Level = T.Rules };
            var (w, me, _) = Painted(dist, alt, pilot: bot);
            if (plan != null) plan.Assign(w, 0);
            Assert.That(me.KnownContacts, Is.Empty);
            Assert.That(me.Heard, Has.Count.EqualTo(1));
            var input = new ControlInput();
            bot.Think(w, me, SimConfig.Dt, ref input);
            return input;
        }

        [Test]
        public void ABotNeverFiresOnOrFliesToAPointFromABearing()
        {
            foreach (var plan in new TeamPlan[] { null, Plans.High, Plans.Bracket })
            {
                var near = ThinkWithOnlyABearing(12000f, 6000f, plan);
                var far = ThinkWithOnlyABearing(28000f, 1500f, plan);
                string p = plan?.Name ?? "no plan";
                Assert.That(near.FireGun || near.FireMissile || far.FireGun || far.FireMissile, Is.False, p + ": no shot at a bearing");
                Assert.That(far, Is.EqualTo(near), p + ": the same stick whatever the radar's range and height: a bearing, not a point");
            }
        }

        [Test]
        public void ABotTurnsToFaceARadarItHears()
        {
            var bot = new BotBrain(7) { Level = T.Rules };
            var (w, me, them) = Painted(20000f, pilot: bot);
            them.Frozen = true; // hangs there, radar on us
            T.Park(w, 0); T.Park(w, 1);
            Vector3 bearing = me.Heard[0];
            float before = SimMath.Angle(SimMath.Flat(me.Forward), bearing);
            T.Run(w, 12f);
            Assert.That(SimMath.Angle(SimMath.SafeNormalize(SimMath.Flat(me.Forward), SimMath.Forward), bearing), Is.LessThan(before * 0.5f));
        }

        [Test]
        public void ASilentRoleKeepsItsRadarOffUntilNear()
        {
            var bot = new BotBrain(7) { Level = T.Rules };
            var w = new World(1);
            var me = T.Jet(w, 0, new Vector3(0, 600, 0), SimMath.Forward, 220f, bot);
            var enemy = T.Jet(w, 1, T.At(0, 25000, 6000), -SimMath.Forward);
            Plans.Low.Assign(w, 0);
            Assert.That(bot.Role.Silent, Is.True);
            Sensors.Update(w);
            Assert.That(me.KnownContacts, Is.Empty);
            var input = new ControlInput();
            bot.Think(w, me, SimConfig.Dt, ref input);
            Assert.That(me.RadarOn, Is.False, "silent while the enemy should be far");
            me.Body.Position = new Vector3(0, 600, 6000); // nobody seen yet, but their side's start is 9 km off
            Sensors.Update(w);
            bot.Think(w, me, SimConfig.Dt, ref input);
            Assert.That(me.RadarOn, Is.True, "on once near where the enemy should be");

            Plans.High.Assign(w, 0);
            me.Body.Position = new Vector3(0, 600, 0);
            Sensors.Update(w);
            bot.Think(w, me, SimConfig.Dt, ref input);
            Assert.That(me.RadarOn, Is.True, "a role that is not silent keeps its radar on");
        }
    }
}
