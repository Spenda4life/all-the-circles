using System;
using System.Collections.Generic;
using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// The mobile SAM sites that end a match (owner, 2026-12-24 and 2026-12-29). Trucks spawn all round the arena, at uneven
    /// bearings and distances, and drive slowly in, over whatever ground is there. Then more come up inside the
    /// circle, at random but each nearer the middle. A jet within a truck's reach and sight is fired at (<see cref="World"/>),
    /// and the more trucks have it the faster; one that hides or leaves is hunted (<see cref="Hunted"/>). Where a truck is
    /// follows from the seed and the clock, so online, in a replay and in the debrief nothing has to be sent, but for the hunting
    /// ones, which ride in the snapshot. They can't be destroyed: they are the match's only clock.
    /// </summary>
    public static class SamSites
    {
        /// <summary>The shooter id on a truck's missile: no jet has it, and it fits the byte a snapshot gives a shooter.</summary>
        public const int ShooterId = 255;
        /// <summary>The team of a truck's missile: nobody's, so it can hurt any jet.</summary>
        public const int Team = -1;

        /// <summary>A match has them: not attack and defend, whose clock is the carrier group (a spawn time of infinity means none).</summary>
        public static bool Used(World w) => w.Airfield == null && SimConfig.SamSpawnTime < float.PositiveInfinity;
        /// <summary>The trucks are out at this time.</summary>
        public static bool Out(World w, float time) => Used(w) && time >= SimConfig.SamSpawnTime;

        /// <summary>How many have come up inside the circle by this time. They are numbered on from the circle's own.</summary>
        public static int Inner(World w, float time) =>
            !Used(w) || time < SimConfig.SamInnerTime ? 0
            : (int)Math.Min(SimConfig.SamInnerMost, 1f + MathF.Floor((time - SimConfig.SamInnerTime) / Math.Max(SimConfig.SamInnerEvery, 0.1f)));

        /// <summary>The trucks by number: the first wave (<see cref="SimConfig.SamCount"/> of them) from 0, then those inside, then those that hunt a jet.</summary>
        public const int FirstInner = SimConfig.SamCountMost, FirstHunter = FirstInner + SimConfig.SamInnerMost, Most = FirstHunter + SimConfig.SamHunters;

        /// <summary>When a truck came up, s: the circle's, one inside it (when it is due), or a hunting one. Infinity: it isn't there.</summary>
        public static float Since(World w, int i)
        {
            if (!Used(w)) return float.PositiveInfinity;
            if (i < FirstInner) return i < SimConfig.SamCount ? SimConfig.SamSpawnTime : float.PositiveInfinity;
            i -= FirstInner;
            if (i < SimConfig.SamInnerMost) return SimConfig.SamInnerTime + i * Math.Max(SimConfig.SamInnerEvery, 0.1f);
            i -= SimConfig.SamInnerMost;
            return i < w.SamHunters.Count ? w.SamHunters[i].Since : float.PositiveInfinity;
        }

        /// <summary>A new truck came up in the last <paramref name="seconds"/>: the HUD says so for that long.</summary>
        public static bool JustUp(World w, float seconds)
        {
            for (int i = 0; i < Most; i++)
                if (w.Time >= Since(w, i) && w.Time < Since(w, i) + seconds) return true;
            return false;
        }

        /// <summary>
        /// A match must end, so nobody may sit behind a mountain or fly away for good. From this time everywhere, and before it farther
        /// out than any of the first wave can stand, a jet that no truck has fired at for a while gets a truck of its own
        /// (<see cref="World"/>), on the highest ground near it that sees it.
        /// </summary>
        public static bool Hunted(World w, Vector3 position, float time) =>
            Out(w, time) && (time >= HuntTime || SimMath.Flat(position).Length() > Distance(time) + SimConfig.SamFarther);

        /// <summary>When the last step of the ones inside stands on the middle.</summary>
        public static float HuntTime => SimConfig.SamInnerTime + (SimConfig.SamInnerSteps - 1) * SimConfig.SamInnerEvery;

        internal static Vector3 HunterSpot(World w, Vector3 jet)
        {
            const float grid = 500f;
            const int across = 8; // 4 km each way
            Vector3 best = SimMath.Flat(jet);
            float highest = float.NegativeInfinity;
            for (int i = -across; i <= across; i++)
                for (int j = -across; j <= across; j++)
                {
                    var p = new Vector3(jet.X + i * grid, 0f, jet.Z + j * grid);
                    p.Y = w.Surface(p);
                    if (p.Y <= highest || w.Terrain != null && !w.Terrain.Clear(p + new Vector3(0, SimConfig.SamMast, 0), jet)) continue;
                    highest = p.Y;
                    best = p;
                }
            return new Vector3(best.X, 0f, best.Z);
        }

        internal static Vector3[] Spots(World w)
        {
            var spots = new Vector3[SimConfig.SamInnerMost];
            for (int k = 0; k < spots.Length; k++) spots[k] = InnerSpot(w, k);
            return spots;
        }

        /// <summary>Where the one inside comes up, level: a bearing drawn from the seed, and nearer the middle the later it comes.</summary>
        private static Vector3 InnerSpot(World w, int k)
        {
            var draw = new SimRandom(w.Seed ^ 0x3c6ef372 + k * 7919);
            float out_ = k < SimConfig.SamInnerSteps ? SimConfig.SamStopRadius * (1f - (k + 1f) / SimConfig.SamInnerSteps) : draw.Range(0f, SimConfig.SamInnerScatter);
            return SimMath.Yaw(SimMath.Forward, draw.Range(0f, 2f * MathF.PI)) * out_;
        }

        /// <summary>How far the nearest a truck of the first wave can be stands from the arena's middle (m): the arena, as bots keep to it.</summary>
        public static float Distance(float time)
        {
            float t = SimMath.InverseLerp(SimConfig.SamSpawnTime, Math.Max(SimConfig.SamStopTime, SimConfig.SamSpawnTime + 1f), time);
            return SimMath.Lerp(SimConfig.SamSpawnRadius, Math.Min(SimConfig.SamStopRadius, SimConfig.SamSpawnRadius), t);
        }

        /// <summary>
        /// Where a truck of the first wave is, level. They go all the way round but unevenly, each at its own bearing and distance drawn
        /// from the seed, so they close the fight in without making a circle (owner, 2026-12-29).
        /// </summary>
        public static Vector3 First(World w, int i, float time) => w.SamFirst[i].Way * (Distance(time) + w.SamFirst[i].Extra);

        internal static (Vector3 Way, float Extra)[] DrawFirst(World w)
        {
            int n = SimConfig.SamCount;
            var draw = new SimRandom(w.Seed ^ 0x1b873593);
            float from = draw.Range(0f, 2f * MathF.PI);
            var all = new (Vector3, float)[n];
            for (int k = 0; k < n; k++)
                all[k] = (SimMath.Yaw(SimMath.Forward, from + (k + draw.Range(-SimConfig.SamStray, SimConfig.SamStray)) * 2f * MathF.PI / n), draw.Range(0f, SimConfig.SamFarther));
            return all;
        }

        /// <summary>Where a truck stands, on the ground (or afloat: over water it rides a landing craft).</summary>
        public static Vector3 Position(World w, int i, float time)
        {
            Vector3 p = i < FirstInner ? First(w, i, time) : i < FirstHunter ? w.SamSpots[i - FirstInner] : w.SamHunters[i - FirstHunter].At;
            return new Vector3(p.X, w.Surface(p), p.Z);
        }

        /// <summary>How far a jet here is from the reach of the nearest truck, the hunting ones aside (m). Negative: it is in reach. Infinity while there are none.</summary>
        public static float Room(World w, Vector3 position, float time)
        {
            if (!Out(w, time)) return float.PositiveInfinity;
            Vector3 flat = SimMath.Flat(position);
            float near = float.PositiveInfinity;
            for (int i = 0; i < SimConfig.SamCount; i++) near = Math.Min(near, Vector3.Distance(flat, First(w, i, time)));
            for (int k = Inner(w, time) - 1; k >= 0; k--) near = Math.Min(near, Vector3.Distance(flat, w.SamSpots[k]));
            return near - SimConfig.SamReach;
        }

        /// <summary>
        /// The trucks that fire at a jet here, into <paramref name="into"/>: the nearest of the first wave, each hunting one and each one inside, of
        /// those that reach and see it.
        /// </summary>
        public static void Firing(World w, Vector3 position, float time, List<int> into)
        {
            into.Clear();
            Vector3 flat = SimMath.Flat(position);
            int nearest = NearestInSight(w, position, time);
            if (nearest >= 0) into.Add(nearest);
            for (int h = 0; h < w.SamHunters.Count; h++)
            {
                int i = FirstHunter + h;
                if (into.Count < SimConfig.SamMostFiring && Vector3.Distance(flat, w.SamHunters[h].At) < SimConfig.SamReach && Sees(w, i, position, time)) into.Add(i);
            }
            for (int k = Inner(w, time) - 1; k >= 0 && into.Count < SimConfig.SamMostFiring; k--)
                if (Vector3.Distance(flat, w.SamSpots[k]) < SimConfig.SamReach && Sees(w, FirstInner + k, position, time)) into.Add(FirstInner + k);
        }

        /// <summary>No ground stands between a truck's mast and a jet here (owner, 2026-12-29: a site needs line of sight to detect and launch).</summary>
        public static bool Sees(World w, int i, Vector3 position, float time) =>
            w.Terrain == null || w.Terrain.Clear(Position(w, i, time) + new Vector3(0, SimConfig.SamMast, 0), position);

        /// <summary>
        /// Where bots go to be out of every truck's reach, with the most room round it: the middle until the first one comes up inside
        /// the circle. False once nothing but a pocket under <see cref="LeastRoom"/> is left inside it, or every jet is hunted.
        /// </summary>
        public static bool Haven(World w, float time, out Vector3 haven)
        {
            haven = Vector3.Zero;
            int inner = Inner(w, time);
            if (time >= HuntTime) return false;
            if (inner == 0) return true;
            if (!w.SamHavens.TryGetValue(inner, out var found))
            {
                // As it is when the newest comes up, so every copy of the match finds the same one whenever it asks.
                float at = SimConfig.SamInnerTime + (inner - 1) * SimConfig.SamInnerEvery, best = LeastRoom, wide = Distance(at);
                for (float x = -wide; x <= wide; x += HavenGrid)
                    for (float z = -wide; z <= wide; z += HavenGrid)
                    {
                        float room = Math.Min(Room(w, new Vector3(x, 0f, z), at), wide - MathF.Sqrt(x * x + z * z));
                        if (room > best) { best = room; found = new Vector3(x, 0f, z); }
                    }
                w.SamHavens[inner] = found;
            }
            haven = found ?? Vector3.Zero;
            return found != null;
        }
        private const float LeastRoom = 300f, HavenGrid = 250f; // m

        /// <summary>The first wave's truck nearest to a jet that reaches and sees it, or -1.</summary>
        private static int NearestInSight(World w, Vector3 position, float time)
        {
            int best = -1;
            float nearest = SimConfig.SamReach;
            Vector3 flat = SimMath.Flat(position);
            for (int i = 0; Out(w, time) && i < SimConfig.SamCount; i++)
            {
                float away = Vector3.Distance(First(w, i, time), flat);
                if (away < nearest && Sees(w, i, position, time)) { best = i; nearest = away; }
            }
            return best;
        }
    }
}
