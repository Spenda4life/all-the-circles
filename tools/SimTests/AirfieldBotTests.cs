using System.Linq;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim.Net;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>What the bots do in attack and defend (sim/BotAirfield.cs).</summary>
    public class AirfieldBotTests
    {
        /// <summary>
        /// Circles far off, on the other side of the base from where the attackers started, and never fights: a defender in name only. In
        /// their way it would be shot down, which wins the round with the base untouched.
        /// </summary>
        private sealed class Bystander : IPilot
        {
            private Vector3? _post;
            public void Think(World w, Aircraft me, float dt, ref ControlInput input)
            {
                input = new ControlInput();
                float maxG = 4f;
                _post ??= -20000f * Vector3.Normalize(SimMath.Flat(w.Aircraft.First(a => a.Team != me.Team).Position));
                Vector3 off = SimMath.Flat(_post.Value - me.Position);
                Vector3 way = off.Length() > 3000f ? off : SimMath.Yaw(off, 1.5f);
                Autopilot.Steer(me, Autopilot.ApplySafety(w, me, Autopilot.HoldHeight(w, me, way, 6000f), ref maxG), ref input, maxG);
                Autopilot.HoldSpeed(me, SimConfig.CruiseSpeed, ref input, false);
            }
        }

        private static World Match(int seed, int size, bool person = false)
        {
            var s = new MatchStart { Seed = seed, TeamSize = size, Airfield = true, Level = 2 };
            if (person) s.Humans.Add(new MatchHuman { PlayerId = 0, Slot = World.DefenderOf(seed) == 0 ? size : 0, Name = "Lead" });
            return MatchSetup.Create(s, Terrain.Shared);
        }

        [Test]
        public void AttackersAloneDestroyTheFieldAndFlyAway([Values(1, 2, 3)] int seed, [Values(1, 2)] int size)
        {
            var w = Match(seed, size);
            foreach (var a in w.Aircraft) if (a.Team == w.DefendingTeam) a.Pilot = new Bystander();
            int bombs = 0, rounds = 0;
            while (w.State == MatchState.Running)
            {
                w.Tick(SimConfig.Dt);
                bombs += w.Events.Count(e => e.Type == SimEventType.BombBurst && e.TargetId == w.Airfield.Id);
                rounds += w.Events.Count(e => e.Type == SimEventType.GunHit && e.TargetId == w.Airfield.Id);
                w.Events.Clear();
            }
            Assert.That(w.Airfield.Alive, Is.False, $"{w.Airfield.Share:P0} left at {w.Time:0} s");
            Assert.That(w.AliveCount(1 - w.DefendingTeam), Is.EqualTo(size), "a gun run ends above the ground");
            Assert.That(bombs, Is.GreaterThan(0));
            if (size == 1) Assert.That(rounds, Is.GreaterThan(0));
        }

        [Test]
        public void ItsBombAloneIsNotEnoughForOneJet() =>
            Assert.That(GroundDefs.Airfield.Bombs * GroundDefs.Airfield.BombDamage, Is.LessThan(GroundDefs.Airfield.Health));

        [Test]
        public void DefendersMeetTheAttackersNearTheField([Values(1, 2, 3)] int seed)
        {
            var w = Match(seed, 2);
            float furthest = 0f;
            bool fought = false;
            while (w.State == MatchState.Running)
            {
                w.Tick(SimConfig.Dt);
                foreach (var a in w.Aircraft)
                {
                    if (!a.Alive || a.Team != w.DefendingTeam) continue;
                    furthest = System.Math.Max(furthest, SimMath.Flat(a.Position - w.Airfield.Position).Length());
                    fought |= a.Input.FireGun;
                }
                fought |= w.Events.Any(e => e.Type == SimEventType.MissileLaunched && w.Get(e.ActorId).Team == w.DefendingTeam);
                w.Events.Clear();
            }
            Assert.That(fought, Is.True);
            Assert.That(furthest, Is.LessThan(SimConfig.BotFieldLeash + 5000f));
        }

        [Test]
        public void WingmenHoldFormationUntilTheirLeaderIsNearTheField()
        {
            var w = Match(1, 2, person: true);
            foreach (var a in w.Aircraft) if (a.Team == w.DefendingTeam) a.Pilot = new Bystander();
            var lead = w.Aircraft.Single(a => a.IsPlayer);
            var wingman = w.Aircraft.Single(a => a.LeaderId == lead.Id);
            float first = float.NaN;
            while (w.State == MatchState.Running && w.Time < 200f && float.IsNaN(first))
            {
                w.Tick(SimConfig.Dt);
                w.Events.Clear();
                if (wingman.Input.Designated == w.Airfield.Id + 1) first = SimMath.Flat(lead.Position - w.Airfield.Position).Length();
            }
            Assert.That(first, Is.EqualTo(SimConfig.BotFieldJoin).Within(100f), "the leader's distance when the wingman turned on the field");
        }

        [Test]
        public void DefendersDoNotKnowWhereTheAttackComesFrom([Values(1, 2)] int size)
        {
            // The same match with the attackers moved round to the other side: until something shows them the defenders fly the same.
            World a = Match(3, size), b = Match(3, size);
            foreach (var j in b.Aircraft)
                if (j.Team != b.DefendingTeam) { j.Position = new Vector3(-j.Position.X, j.Position.Y, -j.Position.Z); j.Body.Velocity = new Vector3(-j.Velocity.X, j.Velocity.Y, -j.Velocity.Z); }
            while (a.Time < AirfieldDef.FirstSweep - 0.1f)
            {
                a.Tick(SimConfig.Dt);
                b.Tick(SimConfig.Dt);
                if (a.Aircraft.Concat(b.Aircraft).Any(j => j.KnownContacts.Count > 0)) break;
            }
            Assert.That(a.Time, Is.GreaterThan(15f), "nobody in sight for a while");
            foreach (var j in a.Aircraft)
                if (j.Team == a.DefendingTeam) Assert.That(Vector3.Distance(j.Position, b.Get(j.Id).Position), Is.LessThan(0.01f));
        }

        [Test]
        public void TwoDefendersTakeAnAttackerEach([Values(1, 2, 3, 4)] int seed)
        {
            var w = Match(seed, 2);
            int both = 0, apart = 0;
            while (w.State == MatchState.Running && w.AliveCount(0) == 2 && w.AliveCount(1) == 2)
            {
                w.Tick(SimConfig.Dt);
                w.Events.Clear();
                var d = w.Aircraft.Where(a => a.Team == w.DefendingTeam).ToArray();
                if (d.Any(a => a.KnownContacts.Count < 2 || a.Incoming != null)) continue;
                both++;
                if (d[0].Input.Designated != d[1].Input.Designated) apart++;
            }
            Assert.That(both, Is.GreaterThan(0));
            Assert.That((float)apart / both, Is.GreaterThan(0.8f));
        }
    }
}
