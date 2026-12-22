using System;
using System.Collections.Generic;
using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// Who can see whom. Each jet has eyes (short, with a blind spot behind) and a forward radar cone, shared live with
    /// the whole team. A rare ground-radar sweep (World.Sweep) adds coarse map blips. Heat seekers are passive, so nobody is
    /// warned of a lock; a missile warning sensor sees a burning motor, and a coasting missile is only seen close by.
    /// Radar can't tell jets in tight formation apart: they are one contact, and one blip, until someone's eyes are on one of them.
    /// With SimConfig.RadarWarning a jet hears enemy radars pointed at it as bearings only, and a jet may fly silent.
    /// </summary>
    public static class Sensors
    {
        /// <summary>With eyes alone.</summary>
        private static bool Eyes(Aircraft a, Aircraft b)
        {
            Vector3 to = b.Position - a.Position;
            float d = to.Length();
            bool blind = d > SimConfig.BlindRange && SimMath.Angle(-a.Forward, to) < SimConfig.BlindHalfAngle * SimMath.Deg2Rad;
            return d <= SimConfig.VisualRange && !blind;
        }

        public static bool Sees(Aircraft a, Aircraft b)
        {
            if (Eyes(a, b)) return true;
            Vector3 to = b.Position - a.Position;
            float d = to.Length();
            if (!a.RadarOn && SimConfig.RadarWarning) return false; // a silent jet has only its eyes
            float range = b.Altitude < SimConfig.SweepFloor ? Math.Min(SimConfig.RadarRange, SimConfig.LowRadarRange) : SimConfig.RadarRange;
            if (a.JammerPairs > 0) range *= MathF.Pow(WeaponDefs.Pods.JammerRadarBoost, a.JammerPairs);
            if (b.JammerPairs > 0) range *= MathF.Pow(WeaponDefs.Pods.JammerRadarHide, b.JammerPairs);
            return d <= range && SimMath.Angle(a.Forward, to) <= SimConfig.RadarHalfAngle * SimMath.Deg2Rad;
        }

        /// <summary>Whether <paramref name="a"/> hears <paramref name="b"/>'s radar: it is on and has a inside its cone and the warning range.</summary>
        public static bool Hears(Aircraft a, Aircraft b)
        {
            if (!b.RadarOn) return false;
            Vector3 to = a.Position - b.Position;
            return to.Length() <= SimConfig.RadarWarningRange && SimMath.Angle(b.Forward, to) <= SimConfig.RadarHalfAngle * SimMath.Deg2Rad;
        }

        /// <summary>Which jets fly in tight formation: teammates within reach of each other, or joined by others who are.</summary>
        private static void FindFormations(List<Aircraft> all)
        {
            foreach (var a in all) { a.FormationId = a.Id; a.FormationSize = 1; }
            float reach = SimConfig.TightFormation * SimConfig.TightFormation;
            for (bool changed = true; changed;)
            {
                changed = false;
                foreach (var a in all)
                foreach (var b in all)
                {
                    if (b.FormationId >= a.FormationId || a.Team != b.Team || !a.Alive || !b.Alive) continue;
                    if (Vector3.DistanceSquared(a.Position, b.Position) > reach) continue;
                    a.FormationId = b.FormationId;
                    changed = true;
                }
            }
            foreach (var a in all)
            foreach (var b in all)
                if (a != b && a.FormationId == b.FormationId) a.FormationSize++;
        }

        /// <summary>Folds each formation <paramref name="a"/>'s team holds on radar alone into one contact: the first of its jets they hold.</summary>
        private static void MergeFormations(List<Aircraft> all, Aircraft a)
        {
            foreach (var b in all)
            {
                if (b.FormationSize < 2 || !a.KnownContacts.Contains(b.Id)) continue;
                var first = all.Find(c => c.FormationId == b.FormationId && a.KnownContacts.Contains(c.Id));
                if (first != b && !InSight(all, a.Team, b.FormationId)) a.Merged[b.Id] = first.Id;
            }
            foreach (var (id, contact) in a.Merged)
            {
                a.KnownContacts.Remove(id);
                if (a.OwnContacts.Remove(id)) a.OwnContacts.Add(contact);
            }
        }

        private static bool InSight(List<Aircraft> all, int team, int formation)
        {
            foreach (var m in all)
            {
                if (!m.Alive || m.Team != team) continue;
                foreach (var b in all) if (b.Alive && b.FormationId == formation && Eyes(m, b)) return true;
            }
            return false;
        }

        public static void Update(World w)
        {
            var all = w.Aircraft;
            FindFormations(all);
            foreach (var a in all)
            {
                a.OwnContacts.Clear();
                a.KnownContacts.Clear();
                a.Merged.Clear();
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
            foreach (var a in all) if (a.Alive) MergeFormations(all, a); // after every jet has its team's whole picture

            // Radar warning: each jet hears, for itself only, the direction of every enemy radar that has it in its cone.
            foreach (var a in all)
            {
                a.Heard.Clear();
                if (!a.Alive || !SimConfig.RadarWarning) continue;
                foreach (var b in all)
                    if (b.Alive && b.Team != a.Team && Hears(a, b)) a.Heard.Add(SimMath.SafeNormalize(SimMath.Flat(b.Position - a.Position), SimMath.Forward));
            }

            foreach (var a in all)
            {
                a.Threat = null;
                a.Threats.Clear();
                a.ThreatTime = float.MaxValue;
                a.ThreatOnMe = a.Alive ? a.BaseThreat : 0f;
                if (!a.Alive) continue;
                foreach (var b in all)
                {
                    if (!b.Alive || b.Team == a.Team || b.LockTargetId != a.Id || b.LockThreat <= a.ThreatOnMe) continue;
                    if (!a.KnownContacts.Contains(a.ContactId(b.Id))) continue; // an unseen jet's seeker gives nothing away
                    a.ThreatOnMe = b.LockThreat;
                }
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
