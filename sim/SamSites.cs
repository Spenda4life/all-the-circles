using System;
using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// The mobile SAM sites that end a match (owner, 2026-12-24; they replaced the closing ring). Trucks spawn on a wide
    /// circle round the arena's middle and drive slowly in, over whatever ground is there, so the space free of their missiles
    /// shrinks. A jet within a truck's reach, or farther out than the trucks, is fired at (<see cref="World"/>).
    /// Where a truck is follows from the clock alone, so online, in a replay and in the debrief nothing has to be sent.
    /// They can't be destroyed: they are the match's only clock.
    /// </summary>
    public static class SamSites
    {
        /// <summary>The shooter id on a truck's missile: no jet has it, and it fits the byte a snapshot gives a shooter.</summary>
        public const int ShooterId = 255;
        /// <summary>The team of a truck's missile: nobody's, so it can hurt any jet.</summary>
        public const int Team = -1;

        /// <summary>A match has them: not attack and defend, whose clock is the carrier group (a spawn time at or past the time limit means none).</summary>
        public static bool Used(World w) => w.Airfield == null && SimConfig.SamSpawnTime < SimConfig.TimeLimit;
        /// <summary>The trucks are out at this time.</summary>
        public static bool Out(World w, float time) => Used(w) && time >= SimConfig.SamSpawnTime;

        /// <summary>How far the trucks are from the arena's middle (m).</summary>
        public static float Distance(float time)
        {
            float t = SimMath.InverseLerp(SimConfig.SamSpawnTime, Math.Max(SimConfig.SamStopTime, SimConfig.SamSpawnTime + 1f), time);
            return SimMath.Lerp(SimConfig.SamSpawnRadius, Math.Min(SimConfig.SamStopRadius, SimConfig.SamSpawnRadius), t);
        }

        /// <summary>The level direction from the middle to a truck: evenly round, none on the line between the teams' starts.</summary>
        public static Vector3 Bearing(World w, int i) =>
            SimMath.Yaw(SimMath.Forward, w.StartHeading + (i + 0.5f) * 2f * MathF.PI / SimConfig.SamCount);

        /// <summary>Where a truck stands, on the ground (or afloat: over water it rides a landing craft).</summary>
        public static Vector3 Position(World w, int i, float time)
        {
            Vector3 p = Bearing(w, i) * Distance(time);
            return new Vector3(p.X, w.Surface(p), p.Z);
        }

        /// <summary>
        /// How far from the middle a jet may go along a level direction before a truck fires: to the nearest truck's reach, or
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

        /// <summary>How much farther out a jet here could go before a truck fires (m); negative: they fire.</summary>
        public static float Room(World w, Vector3 position, float time)
        {
            Vector3 flat = SimMath.Flat(position);
            return Edge(w, SimMath.SafeNormalize(flat, SimMath.Forward), time) - flat.Length();
        }

        /// <summary>The truck nearest to a jet: the one that fires at it.</summary>
        public static int Nearest(World w, Vector3 position)
        {
            int best = 0;
            for (int i = 1; i < SimConfig.SamCount; i++)
                if (Vector3.Dot(Bearing(w, i), position) > Vector3.Dot(Bearing(w, best), position)) best = i;
            return best;
        }
    }
}
