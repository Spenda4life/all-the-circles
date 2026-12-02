using System;
using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// Who can see whom. Every tick:
    ///  1. Each aircraft's own sensors: visual (short range, any aspect) and radar (forward cone,
    ///     range scaled by the target's signature, blinded by the notch, shortened by enemy jamming).
    ///  2. The team picture: while the team's datalink hub (AWACS) is alive, everyone knows
    ///     everything any teammate sees. Otherwise each pilot only knows their own contacts.
    ///  3. RWR: lock warnings from non-LPI radars that are locked on, and missile warnings
    ///     from radar missiles that have gone active. IR missiles never give a warning.
    /// </summary>
    public static class Sensors
    {
        /// <summary>
        /// True if the target's velocity is nearly perpendicular to the line of sight, so a doppler radar
        /// filters it out with the ground clutter.
        /// </summary>
        public static bool IsNotched(Vector3 observerPos, Aircraft target, float notchSpeed)
        {
            // Big, slow radar planes can't hide in the clutter: their return is too strong.
            if (target.Def.Signature >= SimConfig.NotchMaxSignature) return false;
            Vector3 los = SimMath.SafeNormalize(target.Position - observerPos, SimMath.Forward);
            float radial = Math.Abs(Vector3.Dot(target.Velocity, los));
            return radial < notchSpeed;
        }

        public static float EffectiveRadarRange(World w, Aircraft radar, Aircraft target)
        {
            float sig = Math.Max(target.CurrentSignature, radar.Def.LowBandFloor);
            float range = radar.Def.RadarRange * sig;
            if (radar.Jammed) range *= SimConfig.JamRangeFactor;
            return range;
        }

        public static bool RadarSees(World w, Aircraft radar, Aircraft target)
        {
            if (radar.Def.RadarRange <= 0f) return false;
            Vector3 toTarget = target.Position - radar.Position;
            float dist = toTarget.Length();
            if (radar.Def.RadarHalfAngle < 180f &&
                SimMath.Angle(radar.Forward, toTarget) > radar.Def.RadarHalfAngle * SimMath.Deg2Rad)
                return false;
            if (dist > EffectiveRadarRange(w, radar, target)) return false;
            if (!radar.Def.IgnoresNotch && dist > SimConfig.NotchMinRange && IsNotched(radar.Position, target, WeaponDefs.Radar.NotchSpeed))
                return false;
            return true;
        }

        public static void Update(World w)
        {
            var all = w.Aircraft;

            // Jamming state: any enemy AWACS jamming within radius.
            foreach (var a in all)
            {
                a.Jammed = false;
                if (!a.Alive) continue;
                foreach (var j in all)
                {
                    if (!j.Alive || j.Team == a.Team || j.JamTimer <= 0f) continue;
                    if (Vector3.Distance(a.Position, j.Position) <= SimConfig.JamRadius) { a.Jammed = true; break; }
                }
            }

            // Own sensors.
            foreach (var a in all)
            {
                a.RadarContacts.Clear();
                a.OwnContacts.Clear();
                if (!a.Alive) continue;
                foreach (var b in all)
                {
                    if (!b.Alive || b.Team == a.Team) continue;
                    float dist = Vector3.Distance(a.Position, b.Position);
                    if (dist <= SimConfig.VisualRange) a.OwnContacts.Add(b.Id);
                    if (RadarSees(w, a, b))
                    {
                        a.RadarContacts.Add(b.Id);
                        a.OwnContacts.Add(b.Id);
                    }
                }
            }

            // Team picture via datalink.
            for (int team = 0; team < 2; team++)
            {
                bool hub = w.HasLiveDatalinkHub(team);
                foreach (var a in all)
                {
                    if (a.Team != team) continue;
                    a.KnownContacts.Clear();
                    a.DatalinkActive = hub && a.Alive;
                    if (!a.Alive) continue;
                    if (hub)
                    {
                        foreach (var m in all)
                            if (m.Team == team && m.Alive) a.KnownContacts.UnionWith(m.OwnContacts);
                    }
                    else
                    {
                        a.KnownContacts.UnionWith(a.OwnContacts);
                    }
                    if (a.LockedTargetId >= 0 && !a.KnownContacts.Contains(a.LockedTargetId))
                        a.LockedTargetId = -1;
                }
            }

            // RWR.
            foreach (var b in all)
            {
                b.LockedBy.Clear();
                b.MissileWarning = false;
                if (!b.Alive) continue;
                foreach (var a in all)
                {
                    if (!a.Alive || a.Team == b.Team || a.Def.LpiRadar) continue;
                    if (a.LockedTargetId == b.Id && a.RadarContacts.Contains(b.Id)) b.LockedBy.Add(a.Id);
                }
                float closest = float.MaxValue;
                foreach (var m in w.Missiles)
                {
                    if (!m.Alive || !m.Tracking || m.TargetId != b.Id) continue;
                    // Own RWR only hears active radar seekers. The AWACS datalink adds every missile it can see.
                    bool heard = m.Kind == MissileKind.Radar && m.Active;
                    if (!heard && !w.TeamTracksMissile(b.Team, m)) continue;
                    float d = Vector3.Distance(m.Position, b.Position);
                    if (d < closest)
                    {
                        closest = d;
                        b.MissileWarning = true;
                        b.MissileWarningDirection = SimMath.SafeNormalize(m.Position - b.Position, SimMath.Forward);
                    }
                }
            }
        }

        /// <summary>Can someone on the shooter's team keep feeding a radar missile updates on this target?</summary>
        public static bool CanSupport(World w, Aircraft shooter, Aircraft target)
        {
            if (target == null || !target.Alive) return false;
            if (shooter != null && shooter.Alive && shooter.RadarContacts.Contains(target.Id)) return true;
            int team = shooter != null ? shooter.Team : -1;
            foreach (var a in w.Aircraft)
                if (a.Alive && a.Team == team && a.Def.DatalinkHub && a.RadarContacts.Contains(target.Id)) return true;
            return false;
        }
    }
}
