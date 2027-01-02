using System;
using System.Collections.Generic;
using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// Who can see whom. Each jet has eyes (every enemy within 2 NM, all round: owner, 2026-12-30) and a forward radar cone
    /// that loses low jets early (SimConfig.RadarFloor). Ground blocks both, and both are shared live with the whole team. A rare ground-radar sweep (World.Sweep) adds coarse map blips. Heat seekers are passive, so nobody is
    /// warned of a lock; a missile warning sensor sees a burning motor, and a coasting missile is only seen close by.
    /// Each kind of radar has a resolution cell, inside which teammates are one return: the ground radar's is coarse (a formation is
    /// one blip), a jet's own much finer, and someone's eyes on one of the jets tell them all apart.
    /// With SimConfig.RadarWarning a jet hears enemy radars pointed at it as bearings only, and a jet may fly silent.
    /// </summary>
    public static class Sensors
    {
        /// <summary>With eyes alone.</summary>
        private static bool Eyes(World w, Aircraft a, Aircraft b) => Near(a, b) && w.InSight(a.Position, b.Position);

        private static bool Near(Aircraft a, Aircraft b) => Vector3.Distance(a.Position, b.Position) <= SimConfig.VisualRange;

        public static bool Sees(World w, Aircraft a, Aircraft b)
        {
            bool near = Near(a, b);
            if (!near)
            {
                Vector3 to = b.Position - a.Position;
                if (!a.RadarOn && SimConfig.RadarWarning) return false; // a silent jet has only its eyes
                if (to.Length() > SimConfig.RadarRange || SimMath.Angle(a.Forward, to) > SimConfig.RadarHalfAngle * SimMath.Deg2Rad) return false;
            }
            if (near ? w.InSight(a.Position, b.Position) : Open(w, a, b)) { a.RadarSaw[b.Id] = w.Time; return true; }
            return a.RadarSaw.TryGetValue(b.Id, out float saw) && w.Time >= saw && w.Time - saw < SimConfig.RadarHold;
        }

        /// <summary>Whether the ground lets a's radar, and its lock, reach b: nothing in the way, and b is near or over the radar floor.</summary>
        public static bool Open(World w, Aircraft a, Aircraft b) =>
            (Vector3.Distance(a.Position, b.Position) <= SimConfig.LowRadarRange || b.Altitude - w.Surface(b.Position) >= SimConfig.RadarFloor)
            && w.InSight(a.Position, b.Position);

        /// <summary>Whether <paramref name="a"/> hears <paramref name="b"/>'s radar: it is on and has a inside its cone and the warning range.</summary>
        public static bool Hears(Aircraft a, Aircraft b)
        {
            if (!b.RadarOn) return false;
            Vector3 to = a.Position - b.Position;
            return to.Length() <= SimConfig.RadarWarningRange && SimMath.Angle(b.Forward, to) <= SimConfig.RadarHalfAngle * SimMath.Deg2Rad;
        }

        /// <summary>Which jets each kind of radar sees as one: teammates within its cell of each other, or joined by others who are.</summary>
        private static void FindFormations(List<Aircraft> all)
        {
            Group(all, SimConfig.GroundRadarCell);
            foreach (var a in all) (a.FormationId, a.FormationSize) = (a.TightId, a.TightSize);
            Group(all, SimConfig.JetRadarCell);
        }

        /// <summary>Sets each jet's TightId and TightSize for a cell of this size (m).</summary>
        private static void Group(List<Aircraft> all, float cell)
        {
            foreach (var a in all) { a.TightId = a.Id; a.TightSize = 1; }
            for (bool changed = true; changed;)
            {
                changed = false;
                foreach (var a in all)
                foreach (var b in all)
                {
                    if (b.TightId >= a.TightId || a.Team != b.Team || !a.Alive || !b.Alive) continue;
                    if (Vector3.DistanceSquared(a.Position, b.Position) > cell * cell) continue;
                    a.TightId = b.TightId;
                    changed = true;
                }
            }
            foreach (var a in all)
            foreach (var b in all)
                if (a != b && a.TightId == b.TightId) a.TightSize++;
        }

        /// <summary>Folds each tight group <paramref name="a"/>'s team holds on radar alone into one contact: the first of its jets they hold.</summary>
        private static void MergeTight(World w, List<Aircraft> all, Aircraft a)
        {
            foreach (var b in all)
            {
                if (b.TightSize < 2 || !a.KnownContacts.Contains(b.Id)) continue;
                Aircraft first = null;
                foreach (var c in all) if (c.TightId == b.TightId && a.KnownContacts.Contains(c.Id)) { first = c; break; }
                if (first != b && !InSight(w, all, a.Team, b.TightId)) a.Merged[b.Id] = first.Id;
            }
            foreach (var (id, contact) in a.Merged)
            {
                a.KnownContacts.Remove(id);
                if (a.OwnContacts.Remove(id)) a.OwnContacts.Add(contact);
            }
        }

        private static bool InSight(World w, List<Aircraft> all, int team, int tight)
        {
            foreach (var m in all)
            {
                if (!m.Alive || m.Team != team) continue;
                foreach (var b in all) if (b.Alive && b.TightId == tight && Eyes(w, m, b)) return true;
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
                    if (b.Alive && b.Team != a.Team && Sees(w, a, b)) a.OwnContacts.Add(b.Id);
            }
            foreach (var a in all)
            {
                if (!a.Alive) continue;
                foreach (var m in all)
                    if (m.Alive && m.Team == a.Team) a.KnownContacts.UnionWith(m.OwnContacts);
            }
            foreach (var a in all) if (a.Alive) MergeTight(w, all, a); // after every jet has its team's whole picture
            if (TrialRule.Paired) foreach (var a in all) foreach (var b in all) if (a.Alive && b.Alive && a.Team != b.Team && TrialRule.Apart(w, a, b)) { a.OwnContacts.Remove(b.Id); a.KnownContacts.Remove(b.Id); }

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
                a.Incoming = null;
                a.AllIncoming.Clear();
                a.IncomingTime = float.MaxValue;
                a.LockOnMe = 0f;
                if (!a.Alive) continue;
                foreach (var b in all)
                {
                    if (!b.Alive || b.Team == a.Team || b.LockTargetId != a.Id || b.Missiles <= 0 || b.Lock <= a.LockOnMe) continue;
                    if (!a.KnownContacts.Contains(a.ContactId(b.Id))) continue; // an unseen jet's seeker gives nothing away
                    a.LockOnMe = b.Lock;
                }
                foreach (var m in w.Missiles)
                {
                    if (!m.Alive || !m.Homing(a.Id)) continue;
                    // The warning sensor sees a burning motor; after burnout you need to have seen it, or see it now.
                    float d = Vector3.Distance(m.Position, a.Position);
                    if (!m.Detected && ((m.MotorBurning && d <= SimConfig.WarnMotorRange) || d <= SimConfig.WarnVisualRange)) m.Detected = true;
                    if (!m.Detected) continue;
                    float t = m.TimeToImpact(a);
                    a.AllIncoming.Add(m);
                    if (a.Incoming != null && t >= a.IncomingTime) continue;
                    a.Incoming = m;
                    a.IncomingTime = t;
                    a.IncomingDirection = SimMath.SafeNormalize(m.Position - a.Position, SimMath.Forward);
                }
                if (a.AllIncoming.Count > 1) SortIncoming(a);
            }
        }

        private static void SortIncoming(Aircraft a) => // apart, so its closure is made only when there is something to sort
            a.AllIncoming.Sort((x, y) => x.TimeToImpact(a) != y.TimeToImpact(a) ? x.TimeToImpact(a).CompareTo(y.TimeToImpact(a)) : x.Id.CompareTo(y.Id));
    }
}
