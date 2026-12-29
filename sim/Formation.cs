using System;
using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// Bot wingmen flying formation on the person who leads them (<see cref="Aircraft.LeaderId"/>, set with the match). They
    /// leave it to fight, and hunt on their own once the leader is down.
    /// </summary>
    public static class Formation
    {
        /// <summary>Where to fly to keep station, and how fast. A leader who is gone clears the jet's LeaderId; it holds its course this once.</summary>
        public static Vector3 Fly(World w, Aircraft a, out float speed)
        {
            var leader = w.Get(a.LeaderId);
            if (leader == null || !leader.Alive || leader.Team != a.Team || leader == a)
            {
                a.LeaderId = -1;
                return Autopilot.HoldCourse(w, a, out speed);
            }
            return KeepStation(w, a, leader, SimMath.SafeNormalize(SimMath.Flat(a.Forward), SimMath.Forward), out speed);
        }

        private static Vector3 KeepStation(World w, Aircraft a, Aircraft leader, Vector3 ahead, out float speed)
        {
            Vector3 fwd = SimMath.SafeNormalize(SimMath.Flat(leader.Forward), ahead);
            Vector3 right = SimMath.Yaw(fwd, MathF.PI * 0.5f);
            int slot = FormationSlot(w, a);
            float side = (slot % 2 == 0 ? 1f : -1f) * (slot / 2 + 1);
            Vector3 spot = leader.Position + right * (side * 90f) - fwd * (Math.Abs(side) * 60f);
            Vector3 off = spot - a.Position, flat = SimMath.Flat(off);
            float behind = Vector3.Dot(flat, fwd);
            Vector3 lateral = flat - fwd * behind;
            // Firm, or it settles far back: the autopilot flies a few m/s under the speed asked, more the more power that takes.
            speed = leader.Speed + SimMath.Clamp(behind * 0.3f, -50f, 80f);

            if (flat.Length() > 2500f) return Autopilot.HoldAltitude(w, a, Gentle(ahead, Vector3.Normalize(flat)), spot.Y);
            // Close in: match the leader's heading and climb, slide over.
            Vector3 heading = Vector3.Normalize(fwd * 1500f + lateral);
            float leaderSlope = leader.Forward.Y / Math.Max(0.5f, SimMath.Flat(leader.Forward).Length());
            float slope = SimMath.Clamp(leaderSlope + off.Y / 1500f, -0.6f, 0.45f);
            return Vector3.Normalize(new Vector3(heading.X, slope, heading.Z));
        }

        /// <summary>Turn limit in transit: a few degrees ahead of the nose, so the autopilot turns gently and keeps its speed.</summary>
        private static Vector3 Gentle(Vector3 ahead, Vector3 heading)
        {
            const float max = 20f * SimMath.Deg2Rad;
            if (Vector3.Dot(ahead, heading) < -0.999f) return SimMath.Yaw(ahead, max);
            return SimMath.RotateTowards(ahead, heading, max);
        }

        /// <summary>Does anyone alive fly formation on this jet?</summary>
        public static bool HasFollowers(World w, Aircraft leader)
        {
            foreach (var b in w.Aircraft)
                if (b.Alive && b != leader && b.LeaderId == leader.Id) return true;
            return false;
        }

        private static int FormationSlot(World w, Aircraft a)
        {
            int n = 0;
            foreach (var b in w.Aircraft)
            {
                if (b == a) break;
                if (b.Alive && b.Team == a.Team && b.LeaderId == a.LeaderId) n++;
            }
            return n;
        }
    }
}
