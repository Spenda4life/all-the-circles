using System;
using System.Numerics;

namespace AllTheCircles.Sim
{
    public enum OrderKind { None, MoveTo, Follow }

    /// <summary>A standing instruction given on the map. Players and bots fly them the same way.</summary>
    public struct Order
    {
        public OrderKind Kind;
        public Vector3 Point;   // MoveTo (Y is the altitude)
        public int LeaderId;    // Follow

        public const float MaxRadius = 27000f, MinAltitude = 600f, MaxAltitude = 10000f;
        public static Order MoveTo(Vector3 point, float altitude)
        {
            Vector3 p = SimMath.Flat(point);
            if (p.Length() > MaxRadius) p = Vector3.Normalize(p) * MaxRadius;
            p.Y = SimMath.Clamp(altitude, MinAltitude, MaxAltitude);
            return new Order { Kind = OrderKind.MoveTo, Point = p };
        }
        public static Order Follow(int leaderId) => new Order { Kind = OrderKind.Follow, LeaderId = leaderId };
    }

    public static class OrderPilot
    {
        public const float OrbitRadius = 2500f;

        /// <summary>Would following this leader lead back to the follower? link = the jet following it (null if itself).</summary>
        public static bool WouldCycle(World w, Aircraft follower, int leaderId, out Aircraft link)
        {
            link = null;
            var cur = w.Get(leaderId);
            for (int i = 0; i <= w.Aircraft.Count && cur != null && cur.Alive; i++)
            {
                if (cur == follower) return true;
                if (cur.Order.Kind != OrderKind.Follow) break;
                link = cur;
                cur = w.Get(cur.Order.LeaderId);
            }
            link = null;
            return false;
        }

        private static bool ValidLeader(World w, Aircraft a, int id)
        {
            var l = w.Get(id);
            return l != null && l.Alive && l.Team == a.Team && !WouldCycle(w, a, id, out _);
        }

        /// <summary>Where to fly for the standing order, and how fast.</summary>
        public static Vector3 Fly(World w, Aircraft a, out float speed)
        {
            speed = SimConfig.CruiseSpeed;
            if (a.Order.Kind == OrderKind.Follow && !ValidLeader(w, a, a.Order.LeaderId))
            {
                var old = w.Get(a.Order.LeaderId);
                a.Order = old != null && old.Order.Kind == OrderKind.Follow && ValidLeader(w, a, old.Order.LeaderId) ? old.Order : default;
            }
            Vector3 ahead = SimMath.SafeNormalize(SimMath.Flat(a.Forward), SimMath.Forward);

            // A leader goes a little under cruise, so the formation can catch up.
            if (a.Order.Kind != OrderKind.Follow && HasFollowers(w, a)) speed *= 0.93f;

            if (a.Order.Kind == OrderKind.MoveTo)
            {
                Vector3 flat = SimMath.Flat(a.Order.Point - a.Position);
                float r = flat.Length() / OrbitRadius;
                // 0° (straight in) at 1.6 radii, 90° on the circle, 140° inside.
                float angle = r >= 1f ? 90f * (1f - SimMath.Clamp01((r - 1f) / 0.6f)) : 90f + 50f * (1f - r);
                Vector3 heading = SimMath.Yaw(SimMath.SafeNormalize(flat, ahead), angle * SimMath.Deg2Rad);
                return HoldAltitude(w, a, Gentle(ahead, heading), a.Order.Point.Y);
            }
            if (a.Order.Kind == OrderKind.Follow) return FlyFormation(w, a, w.Get(a.Order.LeaderId), ahead, out speed);
            return HoldAltitude(w, a, ahead, Math.Max(a.Altitude, SimConfig.AltLow));
        }

        private static Vector3 FlyFormation(World w, Aircraft a, Aircraft leader, Vector3 ahead, out float speed)
        {
            Vector3 fwd = SimMath.SafeNormalize(SimMath.Flat(leader.Forward), ahead);
            Vector3 right = SimMath.Yaw(fwd, MathF.PI * 0.5f);
            int slot = FormationSlot(w, a);
            float side = (slot % 2 == 0 ? 1f : -1f) * (slot / 2 + 1);
            Vector3 spot = leader.Position + right * (side * 300f) - fwd * (Math.Abs(side) * 200f);
            Vector3 off = spot - a.Position, flat = SimMath.Flat(off);
            float behind = Vector3.Dot(flat, fwd);
            Vector3 lateral = flat - fwd * behind;
            speed = leader.Speed + SimMath.Clamp(behind * 0.04f, -50f, 80f);

            if (flat.Length() > 2500f) return HoldAltitude(w, a, Gentle(ahead, Vector3.Normalize(flat)), spot.Y);
            // Close in: match the leader's heading and climb, slide over.
            Vector3 heading = Vector3.Normalize(fwd * 1500f + lateral);
            float leaderSlope = leader.Forward.Y / Math.Max(0.5f, SimMath.Flat(leader.Forward).Length());
            float slope = SimMath.Clamp(leaderSlope + off.Y / 1500f, -0.6f, 0.45f);
            return Vector3.Normalize(new Vector3(heading.X, slope, heading.Z));
        }

        /// <summary>Turn limit for orders: a few degrees ahead of the nose, so the autopilot turns gently and keeps its speed.</summary>
        private static Vector3 Gentle(Vector3 ahead, Vector3 heading)
        {
            const float max = 20f * SimMath.Deg2Rad;
            if (Vector3.Dot(ahead, heading) < -0.999f) return SimMath.Yaw(ahead, max);
            return SimMath.RotateTowards(ahead, heading, max);
        }

        /// <summary>Climb or descend toward an altitude, never lower than the ground ahead allows.</summary>
        public static Vector3 HoldAltitude(World w, Aircraft a, Vector3 heading, float altitude)
        {
            Vector3 flat = SimMath.SafeNormalize(SimMath.Flat(heading), SimMath.Forward);
            float ground = 0f;
            for (float d = 0f; d <= 6000f; d += 1500f) ground = Math.Max(ground, w.Surface(a.Position + flat * d));
            altitude = Math.Max(altitude, ground + SimConfig.MinClearance + 150f);
            float climb = SimMath.Clamp((altitude - a.Altitude) / 2500f, -0.3f, 0.3f);
            return Vector3.Normalize(new Vector3(flat.X, climb, flat.Z));
        }

        private static bool HasFollowers(World w, Aircraft leader)
        {
            foreach (var b in w.Aircraft)
                if (b.Alive && b != leader && b.Order.Kind == OrderKind.Follow && b.Order.LeaderId == leader.Id) return true;
            return false;
        }

        private static int FormationSlot(World w, Aircraft a)
        {
            int n = 0;
            foreach (var b in w.Aircraft)
            {
                if (b == a) break;
                if (b.Alive && b.Team == a.Team && b.Order.Kind == OrderKind.Follow && b.Order.LeaderId == a.Order.LeaderId) n++;
            }
            return n;
        }
    }
}
