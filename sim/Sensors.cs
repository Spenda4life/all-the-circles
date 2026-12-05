using System;
using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>When a jet's radar emits. A radar sees far, but anyone it points at hears it from twice as far.</summary>
    public enum RadarUse
    {
        /// <summary>On all the time.</summary>
        On,
        /// <summary>Silent: eyes, teammates and the ground sweep only, but nobody hears you coming.</summary>
        Off,
        /// <summary>On, except below the ground radar's floor (1,000 m): a jet hiding low doesn't give itself away.</summary>
        Auto,
    }

    /// <summary>
    /// Who can see whom. Each jet has eyes (short, with a blind spot behind) and a forward radar cone, shared live with
    /// the whole team. A rare ground-radar sweep (World.Sweep) adds coarse map blips. A radar that is on gives itself away:
    /// every enemy inside its cone hears it on their warning receiver out to RwrRange, about twice the radar's own reach,
    /// and the team shares what it hears. Heat seekers are passive, so nobody is warned of a lock; a missile warning sensor
    /// sees a burning motor, and a coasting missile is only seen close by.
    /// </summary>
    public static class Sensors
    {
        public static bool Sees(Aircraft a, Aircraft b)
        {
            Vector3 to = b.Position - a.Position;
            float d = to.Length();
            bool blind = d > SimConfig.BlindRange && SimMath.Angle(-a.Forward, to) < SimConfig.BlindHalfAngle * SimMath.Deg2Rad;
            if (d <= SimConfig.VisualRange && !blind) return true;
            if (!a.RadarOn) return false;
            float range = b.Altitude < SimConfig.SweepFloor ? Math.Min(SimConfig.RadarRange, SimConfig.LowRadarRange) : SimConfig.RadarRange;
            return d <= range && SimMath.Angle(a.Forward, to) <= SimConfig.RadarHalfAngle * SimMath.Deg2Rad;
        }

        /// <summary>Whether <paramref name="a"/>'s warning receiver hears <paramref name="b"/>'s radar: it is on and pointed at a, close enough.</summary>
        public static bool Hears(Aircraft a, Aircraft b)
        {
            if (!b.RadarOn) return false;
            Vector3 to = a.Position - b.Position;
            return to.Length() <= SimConfig.RwrRange && SimMath.Angle(b.Forward, to) <= SimConfig.RadarHalfAngle * SimMath.Deg2Rad;
        }

        /// <summary>Whether a jet's radar emits this tick under its <see cref="RadarUse"/>.</summary>
        public static bool Emits(Aircraft a) => a.Alive && (a.RadarUse == RadarUse.On || (a.RadarUse == RadarUse.Auto && a.Altitude >= SimConfig.SweepFloor));

        public static void Update(World w)
        {
            var all = w.Aircraft;
            foreach (var a in all) a.RadarOn = Emits(a);
            foreach (var a in all)
            {
                a.OwnContacts.Clear();
                a.KnownContacts.Clear();
                a.OwnEmitters.Clear();
                a.KnownEmitters.Clear();
                if (!a.Alive) continue;
                foreach (var b in all)
                {
                    if (!b.Alive || b.Team == a.Team) continue;
                    if (Sees(a, b)) a.OwnContacts.Add(b.Id);
                    if (Hears(a, b)) a.OwnEmitters.Add(b.Id);
                }
            }
            foreach (var a in all)
            {
                if (!a.Alive) continue;
                foreach (var m in all)
                    if (m.Alive && m.Team == a.Team)
                    {
                        a.KnownContacts.UnionWith(m.OwnContacts);
                        a.KnownEmitters.UnionWith(m.OwnEmitters);
                    }
            }

            // Each team remembers where it last heard each radar: a rough, ageing position the approach can steer for.
            foreach (var b in all)
            {
                var heard = w.Heard[1 - b.Team];
                bool now = false;
                if (b.Alive)
                    foreach (var a in all)
                        if (a.Alive && a.Team != b.Team && a.OwnEmitters.Contains(b.Id)) { now = true; break; }
                if (now)
                    heard[b.Id] = new SweepBlip
                    {
                        Position = SimMath.Flat(b.Position),
                        Heading = SimMath.SafeNormalize(SimMath.Flat(b.Velocity), SimMath.Flat(b.Forward)),
                        Time = w.Time,
                    };
                else if (heard.TryGetValue(b.Id, out var old) && (!b.Alive || w.Time - old.Time > SimConfig.HeardMemory)) heard.Remove(b.Id);
            }

            foreach (var a in all)
            {
                a.Threat = null;
                a.Threats.Clear();
                a.ThreatTime = float.MaxValue;
                if (!a.Alive) continue;
                foreach (var m in w.Missiles)
                {
                    if (!m.Alive || !m.Homing(a.Id)) continue;
                    // The warning sensor sees a burning motor; after burnout you need to have seen it, or see it now.
                    float d = Vector3.Distance(m.Position, a.Position);
                    if (!m.Detected && ((m.MotorBurning && d <= SimConfig.WarnMotorRange) || d <= SimConfig.WarnVisualRange)) m.Detected = true;
                    if (!m.Detected) continue;
                    float t = m.TimeToImpact(a);
                    a.Threats.Add(m);
                    if (a.Threat != null && t >= a.ThreatTime) continue;
                    a.Threat = m;
                    a.ThreatTime = t;
                    a.ThreatDirection = SimMath.SafeNormalize(m.Position - a.Position, SimMath.Forward);
                }
                a.Threats.Sort((x, y) => x.TimeToImpact(a) != y.TimeToImpact(a) ? x.TimeToImpact(a).CompareTo(y.TimeToImpact(a)) : x.Id.CompareTo(y.Id));
            }
        }
    }
}
