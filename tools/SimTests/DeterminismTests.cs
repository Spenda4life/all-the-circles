using System;
using System.Collections.Generic;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;
using NUnit.Framework;

namespace AllTheCircles.Tests
{
    /// <summary>
    /// Same seed and inputs, same match, bit for bit, on one machine (issue 17): what server authority and replays need.
    /// Each tick's whole visible state is folded into a hash and the two runs are compared tick by tick, over a minute of
    /// seeded 2v2s chained back to back (one match can be decided in well under a minute).
    /// </summary>
    public class DeterminismTests
    {
        private const float Seconds = 60f;

        /// <summary>A 2v2 that fights inside a minute: the teams start 8 km apart, head on, 5 km up, over the real ground.</summary>
        private static World Match(int seed, int size = 2)
        {
            var w = new World(seed, Terrain.Shared);
            for (int team = 0; team < 2; team++)
            {
                float side = team == 0 ? -1f : 1f;
                for (int i = 0; i < size; i++)
                {
                    float lateral = (i - (size - 1) * 0.5f) * 800f + w.Random.Range(-100f, 100f);
                    w.Spawn(AircraftType.Fighter, team, new Vector3(lateral, 5000f, side * 4000f), new Vector3(0, 0, -side),
                        SimConfig.SpawnSpeed, new BotBrain(w.Random.NextUInt().GetHashCode()));
                }
            }
            Sensors.Update(w);
            return w;
        }

        /// <summary>What a run did, for the test to show the hash covered a real fight.</summary>
        private sealed class Seen
        {
            public int Shots, Flares, Bullets, Kills;
        }

        /// <summary>One tick of the world: every jet, missile, flare, round and event, floats by their bits.</summary>
        private static ulong Hash(World w, Seen seen)
        {
            var h = new Fnv();
            h.Add(w.Time); h.Add((int)w.State); h.Add(w.Winner); h.Add(w.NextSweep);
            foreach (var a in w.Aircraft)
            {
                var b = a.Body;
                h.Add(a.Id); h.Add(a.Team); h.Add(a.Alive);
                h.Add(b.Position); h.Add(b.Velocity); h.Add(b.Rotation); h.Add(b.Rates);
                h.Add(b.Elevator); h.Add(b.Aileron); h.Add(b.Rudder); h.Add(b.Power); h.Add(b.Fuel);
                h.Add(b.Alpha); h.Add(b.Beta); h.Add(b.G); h.Add(b.SlipRequest); h.Add(b.StoresMass); h.Add(b.StoresDrag);
                h.Add(a.Health); h.Add(a.Kills); h.Add(a.Missiles); h.Add(a.Flares); h.Add(a.JammerPairs);
                h.Add(a.GunHeat); h.Add(a.GunOverheated); h.Add(a.GunCooldown); h.Add(a.MissileCooldown); h.Add(a.FlareCooldown);
                h.Add(a.LockTargetId); h.Add(a.LockProgress); h.Add(a.LockInRange); h.Add(a.OutOfBoundsTime); h.Add(a.Clearance);
                h.Add(a.Input.Pitch); h.Add(a.Input.Roll); h.Add(a.Input.Yaw); h.Add(a.Input.Throttle);
                h.Add(a.Input.FireGun); h.Add(a.Input.FireMissile); h.Add(a.Input.Flares);
                h.Add(a.Threat?.Id ?? -1); h.Add(a.ThreatTime); h.Add(a.Tracked);
                // Iteration order too: bots walk these sets, so their order is part of what must repeat.
                foreach (int id in a.KnownContacts) h.Add(id);
                h.Add(-1);
                foreach (int id in a.OwnContacts) h.Add(id);
                h.Add(-1);
                if (a.Pilot is BotBrain bot) h.Add(bot.Extending);
            }
            foreach (var m in w.Missiles)
            {
                h.Add(m.Id); h.Add(m.Alive); h.Add(m.Position); h.Add(m.Velocity); h.Add(m.Mass); h.Add(m.Age);
                h.Add((int)m.Track); h.Add(m.TrackId); h.Add(m.LastSeen); h.Add(m.Blind); h.Add(m.FlareThreshold); h.Add(m.Detected);
            }
            foreach (var f in w.Flares) { h.Add(f.Id); h.Add(f.Position); h.Add(f.Velocity); h.Add(f.Age); }
            foreach (var b in w.Bullets) { h.Add(b.OwnerId); h.Add(b.Position); h.Add(b.Velocity); h.Add(b.Age); }
            for (int team = 0; team < 2; team++)
                foreach (var kv in w.Sweep[team]) { h.Add(kv.Key); h.Add(kv.Value.Position); h.Add(kv.Value.Heading); h.Add(kv.Value.Time); }
            foreach (var e in w.Events)
            {
                h.Add((int)e.Type); h.Add(e.Time); h.Add(e.ActorId); h.Add(e.TargetId); h.Add(e.Position); h.Add(e.Text ?? "");
                if (e.Type == SimEventType.MissileLaunched) seen.Shots++;
                if (e.Type == SimEventType.Flares) seen.Flares++;
                if (e.Type == SimEventType.Kill) seen.Kills++;
            }
            seen.Bullets = Math.Max(seen.Bullets, w.Bullets.Count);
            return h.Value;
        }

        /// <summary>Runs a match for up to <paramref name="ticks"/> ticks (or until it ends), one hash per tick.</summary>
        private static List<ulong> Run(World w, Seen seen, Action eachTick, int ticks)
        {
            var hashes = new List<ulong> { Hash(w, seen) };
            for (int i = 0; i < ticks && w.State == MatchState.Running; i++)
            {
                w.Tick(SimConfig.Dt);
                hashes.Add(Hash(w, seen));
                w.Events.Clear();
                eachTick?.Invoke();
            }
            return hashes;
        }

        /// <summary>
        /// Seeded 2v2s back to back until a full minute of ticks has been hashed. The bots can decide a 2v2 well inside a
        /// minute, so one match no longer covers 60 s; chaining keeps the minute of live combat however strong they get.
        /// Match k uses seed + 100 k, clear of the other matches' seeds. Counts ticks, not World.Time.
        /// </summary>
        private static List<ulong> RunChain(int seed, Seen seen, Action eachTick, out int matches)
        {
            var hashes = new List<ulong>();
            int left = (int)(Seconds * SimConfig.TickRate);
            matches = 0;
            while (left > 0)
            {
                var part = Run(Match(seed + 100 * matches), seen, eachTick, left);
                Assert.That(part.Count - 1, Is.GreaterThan(0), $"match {matches} of the chain ran");
                hashes.AddRange(part);
                left -= part.Count - 1;
                matches++;
            }
            return hashes;
        }

        private static void AssertSame(List<ulong> a, List<ulong> b, string what)
        {
            for (int i = 0; i < Math.Min(a.Count, b.Count); i++)
                if (a[i] != b[i]) Assert.Fail($"{what}: the runs part at tick {i} ({i / SimConfig.TickRate:0.00} s)");
            Assert.That(b.Count, Is.EqualTo(a.Count), $"{what}: the runs last as long");
        }

        [Test]
        public void ASeededMatchReplaysBitForBit()
        {
            const int seed = 1717;
            var seen = new Seen();
            var first = RunChain(seed, seen, null, out int matches);
            int ticks = first.Count - matches;
            TestContext.WriteLine($"REPORT determinism: {ticks} ticks over {matches} matches, {seen.Shots} missiles, {seen.Flares} flare drops, " +
                                  $"up to {seen.Bullets} rounds in the air, {seen.Kills} kills");
            Assert.That(ticks, Is.EqualTo((int)(Seconds * SimConfig.TickRate)), "a whole minute of combat was hashed");
            Assert.That(matches, Is.LessThanOrEqualTo(6), "the matches fight (10 s each on average), not end at once");
            Assert.That(seen.Shots, Is.GreaterThan(0), "missiles flew, so the hash covered them");
            Assert.That(seen.Flares, Is.GreaterThan(0), "flares were dropped");
            Assert.That(seen.Bullets, Is.GreaterThan(0), "the guns fired");

            // A different match in between: anything one World leaves behind in static state would show in the rerun.
            Run(Match(seed + 1, 1), new Seen(), null, (int)(20f * SimConfig.TickRate));

            // The rerun, ticked in lockstep with yet another match: two Worlds alive at once must not touch each other.
            var other = Match(seed + 2, 3);
            var again = RunChain(seed, new Seen(), () => { if (other.State == MatchState.Running) other.Tick(SimConfig.Dt); }, out int againMatches);
            Assert.That(againMatches, Is.EqualTo(matches), "the rerun chains as many matches");
            AssertSame(first, again, "rerun after and beside other matches");

            // A different seed is a different match (the hash is not blind).
            Assert.That(Hash(Match(seed + 3), new Seen()), Is.Not.EqualTo(first[0]));
        }

        /// <summary>
        /// FNV-1a, 64-bit. Not System.HashCode: that one is seeded randomly per process, so its values never repeat across runs.
        /// </summary>
        private struct Fnv
        {
            private ulong _h;
            public ulong Value => _h;

            public void Add(int v)
            {
                if (_h == 0) _h = 14695981039346656037UL;
                for (int i = 0; i < 4; i++) { _h ^= (byte)(v >> (8 * i)); _h *= 1099511628211UL; }
            }

            public void Add(float v) => Add(BitConverter.SingleToInt32Bits(v));
            public void Add(bool v) => Add(v ? 1 : 0);
            public void Add(Vector3 v) { Add(v.X); Add(v.Y); Add(v.Z); }
            public void Add(Quaternion q) { Add(q.X); Add(q.Y); Add(q.Z); Add(q.W); }
            public void Add(string s) { foreach (char c in s) Add(c); Add(s.Length); }
        }
    }
}
