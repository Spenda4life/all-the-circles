using System;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// The SAM ring (#113): the arena edge closes on a schedule, so two teams that both wait at home are pushed into each
    /// other's commit range with time left to fight. Outside it the SAMs kill after OutOfBoundsKillTime.
    /// </summary>
    public class RingTests
    {
        [Test]
        public void RadiusIsFullUntilTheStartThenStraightDownToTheEnd()
        {
            Assert.That(SimConfig.ArenaRadiusAt(0f), Is.EqualTo(SimConfig.ArenaRadius));
            Assert.That(SimConfig.ArenaRadiusAt(SimConfig.RingStart), Is.EqualTo(SimConfig.ArenaRadius));
            float mid = (SimConfig.RingStart + SimConfig.RingEnd) / 2f;
            Assert.That(SimConfig.ArenaRadiusAt(mid), Is.EqualTo((SimConfig.ArenaRadius + SimConfig.RingEndRadius) / 2f).Within(1f));
            Assert.That(SimConfig.ArenaRadiusAt(SimConfig.RingEnd), Is.EqualTo(SimConfig.RingEndRadius).Within(0.5f));
            Assert.That(SimConfig.ArenaRadiusAt(SimConfig.TimeLimit), Is.EqualTo(SimConfig.RingEndRadius));
            Assert.That(SimConfig.RingTimeAt(SimConfig.ArenaRadiusAt(mid)), Is.EqualTo(mid).Within(0.05f));
        }

        [Test]
        public void ARingThatStartsAtTheTimeLimitNeverCloses()
        {
            float was = SimConfig.RingStart;
            try
            {
                SimConfig.RingStart = SimConfig.TimeLimit;
                Assert.That(SimConfig.ArenaRadiusAt(SimConfig.TimeLimit), Is.EqualTo(SimConfig.ArenaRadius));
                Assert.That(SimConfig.RingTimeAt(10000f), Is.EqualTo(float.PositiveInfinity));
            }
            finally { SimConfig.RingStart = was; }
        }

        /// <summary>The issue's bounds on the defaults, so a retune that breaks one fails here.</summary>
        [Test]
        public void DefaultsStayInsideTheBounds()
        {
            float closing = (SimConfig.ArenaRadius - SimConfig.RingEndRadius) / (SimConfig.RingEnd - SimConfig.RingStart);
            Assert.That(closing, Is.LessThanOrEqualTo(0.75f * SimConfig.CruiseSpeed), "a jet at cruise outruns the ring");
            Assert.That(SimConfig.RingEndRadius, Is.GreaterThanOrEqualTo(SimConfig.MergeRange / 2f), "room to fight at the end");
            Assert.That(SimConfig.RingEnd, Is.LessThanOrEqualTo(SimConfig.TimeLimit - 60f), "a minute of the closed ring");
            float capCommit = Plans.Cap.RoleFor(0, 2).CommitRange;
            Assert.That(SimConfig.ArenaRadiusAt(SimConfig.TimeLimit - 180f), Is.LessThanOrEqualTo(capCommit / 2f),
                "two teams that wait are inside each other's commit range with 180 s left");
        }

        [Test]
        public void AJetOutsideTheClosedRingFallsToTheSamsAfterTheTimer()
        {
            var w = new World(1) { Time = SimConfig.RingEnd };
            var outside = T.Jet(w, 0, new Vector3(SimConfig.RingEndRadius + 1000f, 5000f, 0f), SimMath.Forward, 0f);
            var inside = T.Jet(w, 1, new Vector3(0f, 5000f, SimConfig.RingEndRadius - 1000f), SimMath.Forward, 0f);
            outside.Frozen = inside.Frozen = true;
            T.Run(w, SimConfig.OutOfBoundsKillTime - 0.5f);
            Assert.That(outside.Alive, Is.True, "the timer runs first");
            Assert.That(outside.OutOfBoundsTime, Is.GreaterThan(0f));
            T.Run(w, 1f);
            Assert.That(outside.Alive, Is.False);
            Assert.That(outside.DeathCause, Is.EqualTo(World.SamKill));
            Assert.That(inside.Alive, Is.True);
            Assert.That(inside.OutOfBoundsTime, Is.EqualTo(0f));
        }

        [Test]
        public void AJetInsideTheFullArenaIsSafeBeforeTheRingCloses()
        {
            var w = new World(1);
            var a = T.Jet(w, 0, new Vector3(SimConfig.ArenaRadius - 1000f, 5000f, 0f), SimMath.Forward, 0f);
            a.Frozen = true;
            T.Park(w, 1);
            T.Run(w, Math.Min(SimConfig.RingStart, 20f));
            Assert.That(a.OutOfBoundsTime, Is.EqualTo(0f));
        }

        /// <summary>
        /// Two Cap teams orbit at home 30 km apart and, with no ring, draw every time. The ring carries them into each
        /// other's commit range: most matches are decided (about 1 in 7 one-on-ones still ends in a draw, so no single seed
        /// says much), no bot is caught by the ring, and the same seed repeats bit for bit.
        /// </summary>
        [Test]
        public void CapVersusCapIsMostlyDecidedAndNoBotDiesToTheRing()
        {
            ulong Play(int seed, out World w)
            {
                var types = new[] { AircraftType.Base, AircraftType.Base };
                w = World.CreateMatch(types, types, seed * 7919, Terrain.Shared);
                Plans.Cap.Assign(w, 0);
                Plans.Cap.Assign(w, 1);
                while (w.State == MatchState.Running) { w.Tick(SimConfig.Dt); w.Events.Clear(); }
                return StateHash.Fold(w).Value;
            }

            const int Matches = 12;
            int decided = 0;
            ulong first = 0;
            for (int seed = 1; seed <= Matches; seed++)
            {
                ulong end = Play(seed, out var w1);
                if (seed == 1) first = end;
                foreach (var a in w1.Aircraft)
                    Assert.That(a.DeathCause, Is.Not.EqualTo(World.SamKill), $"seed {seed}: jet {a.Id} was caught by the ring");
                if (w1.Winner != -1) decided++;
            }
            Assert.That(decided, Is.GreaterThanOrEqualTo(Matches / 2), "matches decided before the time limit");
            Assert.That(Play(1, out _), Is.EqualTo(first), "the same seed gives the same final state");
        }
    }
}
