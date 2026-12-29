using System;
using System.Collections.Generic;
using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// The mobile SAM sites that end a match (owner, 2026-12-24 and 2026-12-29). Trucks spawn on a wide circle round the
    /// arena's middle and drive slowly in, over whatever ground is there, so the space free of their missiles shrinks. Then
    /// more come up inside the circle, at random but each nearer the middle, until nowhere is out of reach. A jet within a
    /// truck's reach, or farther out than the circle, is fired at (<see cref="World"/>), and the more trucks reach it the
    /// faster. Where a truck is follows from the seed and the clock, so online, in a replay and in the debrief nothing has
    /// to be sent. They can't be destroyed: they are the match's only clock.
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

        /// <summary>How far the trucks of the circle are from the arena's middle (m).</summary>
        public static float Distance(float time)
        {
            float t = SimMath.InverseLerp(SimConfig.SamSpawnTime, Math.Max(SimConfig.SamStopTime, SimConfig.SamSpawnTime + 1f), time);
            return SimMath.Lerp(SimConfig.SamSpawnRadius, Math.Min(SimConfig.SamStopRadius, SimConfig.SamSpawnRadius), t);
        }

        /// <summary>The level direction from the middle to a truck of the circle: evenly round, none on the line between the teams' starts.</summary>
        public static Vector3 Bearing(World w, int i) =>
            SimMath.Yaw(SimMath.Forward, w.StartHeading + (i + 0.5f) * 2f * MathF.PI / SimConfig.SamCount);

        /// <summary>Where a truck stands, on the ground (or afloat: over water it rides a landing craft).</summary>
        public static Vector3 Position(World w, int i, float time)
        {
            Vector3 p = i < SimConfig.SamCount ? Bearing(w, i) * Distance(time) : w.SamSpots[i - SimConfig.SamCount];
            return new Vector3(p.X, w.Surface(p), p.Z);
        }

        /// <summary>
        /// How far from the middle a jet may go along a level direction before a truck of the circle fires: to the nearest truck's reach, or
        /// between two of them to the circle they stand on. Infinity while there are none.
        /// </summary>
        public static float Edge(World w, Vector3 direction, float time)
        {
            if (!Out(w, time)) return float.PositiveInfinity;
            float d = Distance(time), edge = d;
            for (int i = 0; i < SimConfig.SamCount; i++)
            {
                float along = Vector3.Dot(Bearing(w, i), direction) * d;
                float off2 = d * d - along * along, reach2 = SimConfig.SamReach * SimConfig.SamReach;
                if (along <= 0f || off2 >= reach2) continue;
                edge = Math.Min(edge, Math.Max(0f, along - MathF.Sqrt(reach2 - off2)));
            }
            return edge;
        }

        /// <summary>How much farther a jet here could go before a truck fires (m): outward, or toward one inside the circle. Negative: they fire.</summary>
        public static float Room(World w, Vector3 position, float time)
        {
            Vector3 flat = SimMath.Flat(position);
            return Math.Min(Edge(w, SimMath.SafeNormalize(flat, SimMath.Forward), time) - flat.Length(), InnerRoom(w, flat, time));
        }

        /// <summary>The same, counting only the trucks inside the circle. Infinity while there are none.</summary>
        public static float InnerRoom(World w, Vector3 flat, float time)
        {
            float room = float.PositiveInfinity;
            for (int k = Inner(w, time) - 1; k >= 0; k--) room = Math.Min(room, Vector3.Distance(flat, w.SamSpots[k]) - SimConfig.SamReach);
            return room;
        }

        /// <summary>The trucks that fire at a jet here, into <paramref name="into"/>: the circle's nearest if it is in the circle's reach, and each one inside that reaches it.</summary>
        public static void Firing(World w, Vector3 position, float time, List<int> into)
        {
            into.Clear();
            Vector3 flat = SimMath.Flat(position);
            if (Edge(w, SimMath.SafeNormalize(flat, SimMath.Forward), time) < flat.Length()) into.Add(Nearest(w, position));
            for (int k = Inner(w, time) - 1; k >= 0 && into.Count < SimConfig.SamMostFiring; k--)
                if (Vector3.Distance(flat, w.SamSpots[k]) < SimConfig.SamReach) into.Add(SimConfig.SamCount + k);
        }

        /// <summary>
        /// The place out of every truck's reach with the most room round it: the middle until the first one comes up inside the
        /// circle. False once they reach everywhere (nothing but a pocket under <see cref="LeastRoom"/> is left).
        /// </summary>
        public static bool Haven(World w, float time, out Vector3 haven)
        {
            haven = Vector3.Zero;
            int inner = Inner(w, time);
            if (inner == 0) return true;
            if (!w.SamHavens.TryGetValue(inner, out var found))
            {
                // As it is when the newest comes up, so every copy of the match finds the same one whenever it asks.
                float at = SimConfig.SamInnerTime + (inner - 1) * SimConfig.SamInnerEvery, best = LeastRoom, wide = Distance(at);
                for (float x = -wide; x <= wide; x += HavenGrid)
                    for (float z = -wide; z <= wide; z += HavenGrid)
                    {
                        float room = Room(w, new Vector3(x, 0f, z), at);
                        if (room > best) { best = room; found = new Vector3(x, 0f, z); }
                    }
                w.SamHavens[inner] = found;
            }
            haven = found ?? Vector3.Zero;
            return found != null;
        }
        private const float LeastRoom = 300f, HavenGrid = 250f; // m

        /// <summary>The truck of the circle nearest to a jet.</summary>
        private static int Nearest(World w, Vector3 position)
        {
            int best = 0;
            for (int i = 1; i < SimConfig.SamCount; i++)
                if (Vector3.Dot(Bearing(w, i), position) > Vector3.Dot(Bearing(w, best), position)) best = i;
            return best;
        }
    }
}
