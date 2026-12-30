using System;
using System.Collections.Generic;
using System.Numerics;
using AllTheCircles.Sim;

namespace AllTheCircles.Gens.T1
{
    /// <summary>
    /// Team play. It reads only what the game's bots and players have: where teammates are and where they point, and the
    /// team's contacts. Who a teammate is on is judged from that, never asked. All of it is off in a 1v1, which is flown as Gen1 does.
    /// </summary>
    public sealed partial class BotBrain
    {
        private bool _team;     // a match of teams
        private int _onto = -1; // who we were fighting a tick ago
        private float _leaveUntil = -1f;
        private Role _given, _own;

        private void TeamStart(World w, Aircraft me)
        {
            _team = !w.FreeForAll && w.Aircraft.Count > 2;
            if (!_team || w.Airfield != null || Role == null || Role == _own) return;
            var c = Cfg.Now;
            int slot = 0, n = 0, mine = 0, rank = 0;
            foreach (var a in w.Aircraft)
            {
                if (a.Team != me.Team) continue;
                if (a == me) slot = n;
                n++;
            }
            _given = Role;
            if (c.TeamPlan >= 0) Role = _own = Plans.All[c.TeamPlan].RoleFor(slot, n);
            else if (c.TeamOwnPlan)
            {
                // Our own: line abreast, each kind of jet at its own height and place in depth, the rate jets on one side.
                bool rate = me.Type == (AircraftType)0;
                foreach (var a in w.Aircraft)
                {
                    if (a.Team != me.Team || a == me) continue;
                    mine++;
                    if (a.Type == me.Type ? a.Id < me.Id : (a.Type == (AircraftType)0)) rank++;
                }
                Role = _own = new Role
                {
                    Altitude = rate ? c.OwnHighRate : c.OwnHighRadius, Lateral = (rank - mine * 0.5f) * c.OwnSpacing,
                    Trail = rate ? c.OwnTrailRate : c.OwnTrailRadius, Speed = c.OwnSpeed, Burner = c.OwnSpeed > 300f, CommitRange = c.OwnCommit,
                };
            }
        }

        private static float Claim(Aircraft a, Aircraft t) =>
            Vector3.Distance(a.Position, t.Position) * (1f + 0.5f * SimMath.Angle(a.Forward, t.Position - a.Position) / MathF.PI);

        /// <summary>The enemy this teammate looks to be on: the one its place and nose say.</summary>
        private static Aircraft LooksOn(World w, Aircraft mate)
        {
            Aircraft best = null; float least = float.MaxValue;
            foreach (var id in mate.KnownContacts)
            {
                var t = w.Get(id);
                if (t == null || !t.Alive) continue;
                float s = Claim(mate, t);
                if (s < least) { least = s; best = t; }
            }
            return best;
        }

        /// <summary>How much this enemy is worth going for to a team: below 1, more. Multiplies the score of the pick.</summary>
        private float Worth(World w, Aircraft me, Aircraft t)
        {
            var c = Cfg.Now;
            float k = 1f, mine = Claim(me, t);
            if (t.Id == _onto) k *= c.TeamStick;
            foreach (var m in w.Aircraft)
            {
                if (!m.Alive || m.Team != me.Team || m == me) continue;
                Vector3 toMate = m.Position - t.Position;
                if (toMate.Length() < c.TeamSaveRange && SimMath.Angle(t.Forward, toMate) < 0.7f) k *= c.TeamSave; // on a teammate, and not minding us
                if (LooksOn(w, m) != t) continue;
                k *= c.TeamFocus;
                if (Claim(m, t) < mine) k *= c.TeamSort; // theirs before it is ours
            }
            Vector3 toMe = me.Position - t.Position;
            float off = SimMath.Angle(t.Forward, toMe);
            k *= SimMath.Lerp(1f, c.TeamRear, off / MathF.PI);
            if (off < 0.5f && toMe.Length() < c.TeamThreatRange) k *= c.TeamThreat;
            k *= SimMath.Lerp(c.TeamHurt, 1f, SimMath.Clamp01(t.Health / 100f));
            return k;
        }

        /// <summary>Any enemy we know of getting its nose on us, not only the one we fight: the burner off for them too.</summary>
        private bool AnyLiningUp(World w, Aircraft me)
        {
            foreach (var id in me.KnownContacts)
            {
                var e = w.Get(id);
                if (e != null && e.Alive && LiningUp(e, me)) return true;
            }
            return false;
        }

        /// <summary>
        /// Outnumbered here with help elsewhere: go to it, unless someone is too close with a nose on us to turn away from.
        /// With <see cref="Cfg.TeamLeaveFight"/> also out of a fight already on.
        /// </summary>
        private bool Leaves(World w, Aircraft me, Aircraft target, out Vector3 way)
        {
            way = me.Forward;
            var c = Cfg.Now;
            if (c.TeamLeave <= 0f || target == null) return false;
            float d = Vector3.Distance(me.Position, target.Position);
            int them = 0, us = 1; Aircraft help = null; float near = float.MaxValue;
            foreach (var id in me.KnownContacts)
            {
                var e = w.Get(id);
                if (e == null || !e.Alive) continue;
                Vector3 to = me.Position - e.Position;
                float de = to.Length();
                if (de < c.TeamLeave) them++;
                if (de < c.TeamLeaveMin && SimMath.Angle(e.Forward, to) < c.TeamLeaveNose * SimMath.Deg2Rad) return false;
            }
            foreach (var m in w.Aircraft)
            {
                if (!m.Alive || m.Team != me.Team || m == me) continue;
                float dm = Vector3.Distance(me.Position, m.Position);
                if (dm < c.TeamLeave) us++;
                if (dm < near) { near = dm; help = m; }
            }
            if (them > us && help != null && near > c.TeamLeaveMin) _leaveUntil = w.Time + 3f;
            if (w.Time >= _leaveUntil || help == null) return false;
            way = SimMath.SafeNormalize(SimMath.Flat(help.Position + help.Velocity * 5f - me.Position), me.Forward);
            way = Autopilot.HoldHeight(w, me, way, 3000f);
            return true;
        }
    }
}
