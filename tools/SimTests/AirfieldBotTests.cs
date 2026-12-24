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
        /// <summary>Circles far off and never fights: a defender in name only.</summary>
        private sealed class Bystander : IPilot
        {
            public void Think(World w, Aircraft me, float dt, ref ControlInput input)
            {
                input = new ControlInput();
                float maxG = 4f;
                Vector3 off = SimMath.Flat(new Vector3(0f, 0f, 20000f) - me.Position);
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
            int missiles = 0, rounds = 0;
            while (w.State == MatchState.Running)
            {
                w.Tick(SimConfig.Dt);
                missiles += w.Events.Count(e => e.Type == SimEventType.MissileHit && e.TargetId == w.Airfield.Id);
                rounds += w.Events.Count(e => e.Type == SimEventType.GunHit && e.TargetId == w.Airfield.Id);
                w.Events.Clear();
            }
            Assert.That(w.Airfield.Alive, Is.False, $"{w.Airfield.Share:P0} left at {w.Time:0} s");
            Assert.That(w.AliveCount(1 - w.DefendingTeam), Is.EqualTo(size), "a gun run ends above the ground");
            Assert.That(missiles, Is.GreaterThan(0));
            Assert.That(rounds, Is.GreaterThan(0));
        }

        [Test]
        public void ItsMissilesAloneAreNotEnoughForOneJet()
        {
            foreach (var jet in AircraftDefs.All)
                Assert.That(jet.Missiles * GroundDefs.Airfield.MissileDamage, Is.LessThan(GroundDefs.Airfield.HealthPerAttacker));
        }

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
    }
}
