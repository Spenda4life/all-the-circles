using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// Who can see whom. Each jet has eyes (short, all round) and a forward radar cone, shared live with the
    /// whole team. A ground-radar sweep (World.Sweep) adds coarse map blips. Everyone is warned about locks and missiles.
    /// </summary>
    public static class Sensors
    {
        public static bool Sees(Aircraft a, Aircraft b)
        {
            Vector3 to = b.Position - a.Position;
            float d = to.Length();
            if (d <= SimConfig.VisualRange) return true;
            return d <= SimConfig.RadarRange && SimMath.Angle(a.Forward, to) <= SimConfig.RadarHalfAngle * SimMath.Deg2Rad;
        }

        public static void Update(World w)
        {
            var all = w.Aircraft;
            foreach (var a in all)
            {
                a.OwnContacts.Clear();
                a.KnownContacts.Clear();
                if (!a.Alive) continue;
                foreach (var b in all)
                    if (b.Alive && b.Team != a.Team && Sees(a, b)) a.OwnContacts.Add(b.Id);
            }
            foreach (var a in all)
            {
                if (!a.Alive) continue;
                foreach (var m in all)
                    if (m.Alive && m.Team == a.Team) a.KnownContacts.UnionWith(m.OwnContacts);
            }

            foreach (var a in all)
            {
                a.LockedOnMe = 0f;
                a.Threat = null;
                a.ThreatTime = float.MaxValue;
                if (!a.Alive) continue;
                foreach (var e in all)
                {
                    if (!e.Alive || e.Team == a.Team || e.LockTargetId != a.Id || e.LockProgress <= a.LockedOnMe) continue;
                    a.LockedOnMe = e.LockProgress;
                    a.LockedFrom = SimMath.SafeNormalize(e.Position - a.Position, SimMath.Forward);
                }
                foreach (var m in w.Missiles)
                {
                    if (!m.Alive || !m.Tracking || m.TargetId != a.Id) continue;
                    float t = m.TimeToImpact(a);
                    if (a.Threat != null && t >= a.ThreatTime) continue;
                    a.Threat = m;
                    a.ThreatTime = t;
                    a.ThreatDirection = SimMath.SafeNormalize(m.Position - a.Position, SimMath.Forward);
                }
            }
        }
    }
}
