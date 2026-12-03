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

        public static Vector3 Fly(World w, Aircraft a, out EngineState engine)
        {
            engine = EngineState.Cruise;
            if (a.Order.Kind == OrderKind.Follow && !ValidLeader(w, a, a.Order.LeaderId))
            {
                var old = w.Get(a.Order.LeaderId);
                a.Order = old != null && old.Order.Kind == OrderKind.Follow && ValidLeader(w, a, old.Order.LeaderId) ? old.Order : default;
            }
            Vector3 ahead = SimMath.SafeNormalize(SimMath.Flat(a.Forward), SimMath.Forward);

            // A formation travels at its slowest member's cruise speed, so nobody burns fuel just to keep up.
            if (a.Order.Kind != OrderKind.Follow && a.Speed > SlowestInFormation(w, a) * 0.96f) engine = EngineState.Brake;

            if (a.Order.Kind == OrderKind.MoveTo)
            {
                Vector3 flat = SimMath.Flat(a.Order.Point - a.Position);
                float r = flat.Length() / OrbitRadius;
                // 0° (straight in) at 1.6 radii, 90° on the circle, 140° inside.
                float angle = r >= 1f ? 90f * (1f - SimMath.Clamp01((r - 1f) / 0.6f)) : 90f + 50f * (1f - r);
                Vector3 heading = SimMath.Yaw(SimMath.SafeNormalize(flat, ahead), angle * SimMath.Deg2Rad);
                return HoldAltitude(a, Gentle(ahead, heading), a.Order.Point.Y);
            }
            if (a.Order.Kind == OrderKind.Follow) return FlyFormation(w, a, w.Get(a.Order.LeaderId), ahead, out engine);
            return HoldAltitude(a, ahead, Math.Max(a.Altitude, SimConfig.AltLow));
        }

        private static Vector3 FlyFormation(World w, Aircraft a, Aircraft leader, Vector3 ahead, out EngineState engine)
        {
            engine = EngineState.Cruise;
            Vector3 fwd = SimMath.SafeNormalize(SimMath.Flat(leader.Forward), ahead);
            Vector3 right = SimMath.Yaw(fwd, MathF.PI * 0.5f);
            int slot = FormationSlot(w, a);
            float side = (slot % 2 == 0 ? 1f : -1f) * (slot / 2 + 1);
            Vector3 spot = leader.Position + right * (side * 300f) - fwd * (Math.Abs(side) * 200f);
            Vector3 off = spot - a.Position, flat = SimMath.Flat(off);
            float behind = Vector3.Dot(flat, fwd);
            Vector3 lateral = flat - fwd * behind;

            float wanted = leader.Speed + SimMath.Clamp(behind * 0.04f, -40f, 40f);
            bool pointed = Vector3.Dot(ahead, SimMath.SafeNormalize(flat, ahead)) > 0.7f;
            bool burn = pointed && a.FuelFraction > SimConfig.BingoFraction &&
                        ((behind > 400f && leader.Engine == EngineState.Burner && a.Speed < wanted + 30f) ||
                         (behind > 400f && a.Speed < wanted && a.FuelFraction > 0.4f));
            if (burn) engine = EngineState.Burner;
            else if (behind < 1500f && lateral.Length() < 1500f && a.Speed > wanted + (behind > 0f ? 40f : 5f) &&
                     a.Speed > a.Def.StallSpeed * 1.5f) engine = EngineState.Brake;

            if (flat.Length() > 2500f) return HoldAltitude(a, Gentle(ahead, Vector3.Normalize(flat)), spot.Y);
            // Close in: match the leader's heading and climb, slide over.
            Vector3 heading = Vector3.Normalize(fwd * 1500f + lateral);
            float leaderSlope = leader.Forward.Y / Math.Max(0.5f, SimMath.Flat(leader.Forward).Length());
            float slope = SimMath.Clamp(leaderSlope + off.Y / 1500f, -0.6f, 0.45f);
            return Vector3.Normalize(new Vector3(heading.X, slope, heading.Z));
        }

        /// <summary>Turn limit for orders: about half a pull, so the autopilot doesn't throw speed away.</summary>
        private static Vector3 Gentle(Vector3 ahead, Vector3 heading)
        {
            const float max = 3f * SimMath.Deg2Rad;
            if (Vector3.Dot(ahead, heading) < -0.999f) return SimMath.Yaw(ahead, max);
            return SimMath.RotateTowards(ahead, heading, max);
        }

        public static Vector3 HoldAltitude(Aircraft a, Vector3 heading, float altitude)
        {
            float climb = SimMath.Clamp((altitude - a.Altitude) / 2500f, -0.35f, 0.3f);
            return Vector3.Normalize(new Vector3(heading.X, climb, heading.Z));
        }

        private static float SlowestInFormation(World w, Aircraft leader)
        {
            float slowest = float.MaxValue;
            foreach (var b in w.Aircraft)
                if (b.Alive && b.Team == leader.Team && b.Order.Kind == OrderKind.Follow && b.Order.LeaderId == leader.Id &&
                    b.Def.CruiseSpeed < leader.Def.CruiseSpeed)
                    slowest = System.Math.Min(slowest, b.Def.CruiseSpeed);
            return slowest;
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
