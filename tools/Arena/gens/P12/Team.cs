using System;
using System.Collections.Generic;
using System.Numerics;
using AllTheCircles.Sim;

namespace AllTheCircles.Gens.P12
{
    /// <summary>
    /// Team play. It reads only what the game's bots and players have: where teammates are and where they point, and the
    /// team's contacts, and who each teammate has designated, as players on voice would say. All of it is off in a 1v1, which is
    /// flown as the generation it was added to flies it (tools/Arena/team.py; this is a copy of team/Team.cs.in).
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
            if (!_team && !Cfg.Now.WaySolo || w.Airfield != null || Role == null || Role == _own) return;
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
                    Altitude = rate ? c.OwnHighRate : c.OwnHighRadius, Lateral = c.OwnSide + (rank - mine * 0.5f) * c.OwnSpacing,
                    Trail = rate ? c.OwnTrailRate : c.OwnTrailRadius, Speed = rate ? c.OwnSpeedRate : c.OwnSpeedRadius, Burner = rate ? c.OwnBurner : c.OwnBurnerRadius, CommitRange = (rate ? c.OwnCommitRate : c.OwnCommitRadius) is var own && own > 0f ? own : c.OwnCommit,
                    Behind = rate ? c.OwnBehindRate : c.OwnBehindRadius, CommitFromBehind = c.OwnRear,
                };
            }
        }

        /// <summary>The numbers to fly by now: a team match's by who has more jets left (kills are announced to everybody), a 1v1's once only two are left.</summary>
        private (Cfg, Cfg[]) Numbers(World w, Aircraft me)
        {
            if (w.FreeForAll || w.Aircraft.Count <= 2) return (Cfg, Cfg.For);
            int us = 0, them = 0;
            foreach (var a in w.Aircraft) if (a.Alive) { if (a.Team == me.Team) us++; else them++; }
            if (us == 1 && them == 1 && Cfg.TeamDuel >= 1 || them == 1 && Cfg.TeamDuel == 2 || us == 1 && Cfg.TeamDuel == 3) return (Cfg, Cfg.For);
            if (us < them && Cfg.Few != null) return (Cfg.Few, Cfg.ForFew);
            if (us > them && Cfg.Many != null) return (Cfg.Many, Cfg.ForMany);
            return (Cfg, Cfg.ForTeam);
        }

        /// <summary>
        /// Outnumbered and not yet in reach of a gun: run from them on the burner while they come in together, so the faster ones get ahead of
        /// the rest, and turn on the first when the next is <see cref="Cfg.RunGap"/> behind it.
        /// </summary>
        private bool Strings(World w, Aircraft me, out Vector3 way)
        {
            way = me.Forward;
            var c = Cfg.Now;
            if (c.RunFar <= 0f) return false;
            int us = 0, them = 0; float first = float.MaxValue, second = float.MaxValue; Vector3 from = Vector3.Zero;
            foreach (var a in w.Aircraft) if (a.Alive) { if (a.Team == me.Team) us++; else them++; }
            if (us >= them) return false;
            foreach (var id in me.KnownContacts)
            {
                var e = w.Get(id);
                if (e == null || !e.Alive) continue;
                float d = Vector3.Distance(e.Position, me.Position);
                from += e.Position - me.Position;
                if (d < first) { second = first; first = d; } else if (d < second) second = d;
            }
            if (second > 1e6f || first < c.RunNear || first > c.RunFar || second - first > c.RunGap) return false;
            if (_ran > c.RunMost) return false; // not all day: the SAM sites are closing in
            _ran += SimConfig.Dt;
            way = Autopilot.HoldHeight(w, me, SimMath.SafeNormalize(SimMath.Flat(-from), me.Forward), 1500f);
            return true;
        }
        private float _ran;

        /// <summary>How far from help an enemy is, 0 to 1 from 4 km.</summary>
        private static float Apart(World w, Aircraft me, Aircraft t)
        {
            float near = 4000f;
            foreach (var o in w.Aircraft) if (o.Alive && o.Team == t.Team && o != t && me.KnownContacts.Contains(o.Id)) near = Math.Min(near, Vector3.Distance(o.Position, t.Position));
            return near / 4000f;
        }

        private static float Claim(Aircraft a, Aircraft t) =>
            Vector3.Distance(a.Position, t.Position) * (1f + 0.5f * SimMath.Angle(a.Forward, t.Position - a.Position) / MathF.PI);

        /// <summary>The enemy this teammate is on: the one it has designated, else the one its place and nose say.</summary>
        private static Aircraft LooksOn(World w, Aircraft mate)
        {
            var said = mate.Input.Designated > 0 ? w.Get(mate.Input.Designated - 1) : null;
            if (said != null && said.Alive) return said;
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

        private float _sharedAt = -1f;
        private int _shared = -1;
        private readonly List<Aircraft> _us = new List<Aircraft>(), _them = new List<Aircraft>();
        private readonly int[] _load = new int[8], _try = new int[8];

        /// <summary>
        /// Who is ours when the enemies are shared out over the whole team at once, for the least flying in all and none taken twice
        /// while another goes free. Every teammate sees the same picture, so all come to the same answer. Thought over twice a second.
        /// </summary>
        private int Shared(World w, Aircraft me)
        {
            if (_sharedAt >= 0f && w.Time - _sharedAt < 0.5f && w.Get(_shared) is { Alive: true }) return _shared;
            _sharedAt = w.Time; _shared = -1;
            _us.Clear(); _them.Clear();
            foreach (var a in w.Aircraft)
            {
                if (!a.Alive) continue;
                if (a.Team == me.Team) { if (_us.Count < 4) _us.Add(a); }
                else if (me.KnownContacts.Contains(a.Id) && _them.Count < 4) _them.Add(a);
            }
            if (_them.Count == 0) return -1;
            int cap = (_us.Count + _them.Count - 1) / _them.Count, mine = _us.IndexOf(me);
            float best = float.MaxValue;
            Array.Clear(_load);
            void Next(int i, float cost)
            {
                if (cost >= best) return;
                if (i == _us.Count) { best = cost; _shared = mine >= 0 ? _them[_try[mine]].Id : -1; return; }
                for (int k = 0; k < _them.Count; k++)
                {
                    if (_load[k] >= cap) continue;
                    _load[k]++; _try[i] = k;
                    Next(i + 1, cost + Claim(_us[i], _them[k]) * (LooksOn(w, _us[i]) == _them[k] ? 0.8f : 1f));
                    _load[k]--;
                }
            }
            Next(0, 0f);
            return _shared;
        }

        /// <summary>How much this enemy is worth going for to a team: below 1, more. Multiplies the score of the pick.</summary>
        private float TeamWorth(World w, Aircraft me, Aircraft t)
        {
            var c = Cfg.Now;
            float k = 1f + c.TeamAngle * SimMath.Angle(me.Forward, t.Position - me.Position) / MathF.PI, mine = Claim(me, t);
            if (t.Id == _onto) k *= c.TeamStick;
            if (c.TeamAssign > 1f && Shared(w, me) is int mineToTake && mineToTake >= 0 && t.Id != mineToTake) k *= c.TeamAssign;
            if (t.Type != me.Type) k *= me.Type == AircraftType.RateJet ? c.TeamOtherRate : c.TeamOtherRadius;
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
            if (c.TeamApart != 1f) k *= SimMath.Lerp(1f, c.TeamApart, Apart(w, me, t));
            k *= SimMath.Lerp(c.TeamHurt, 1f, SimMath.Clamp01(t.Health / 100f));
            if (c.TeamChoose > 0f && Vector3.Distance(me.Position, t.Position) < 5000f) k *= MathF.Exp(-c.TeamChoose * Prospect(w, me, t));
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

        /// <summary>The whole team's missiles on it.</summary>
        private static int TeamMissilesOn(World w, Aircraft me, Aircraft t)
        {
            int n = 0;
            foreach (var m in w.Missiles) if (m.Alive && m.Team == me.Team && m.Homing(t.Id)) n++;
            return n;
        }

        /// <summary>
        /// Shots of opportunity, whoever the fight is with: the gun on any enemy that crosses its lead, and the seeker on the one it
        /// can build lock on fastest when that is much faster than on the one being fought. Nothing a teammate is in the way of
        /// matters: our rounds pass our own.
        /// </summary>
        private void TeamShoot(World w, Aircraft me, Aircraft target, ref ControlInput input)
        {
            var c = Cfg.Now;
            if (!_team || !c.TeamSnap && c.TeamLockAny <= 0f || w.Airfield != null) return;
            Aircraft best = target;
            float most = target != null ? Seeker(me, target) + c.TeamLockAny : 0f;
            foreach (var id in me.KnownContacts)
            {
                var e = w.Get(id);
                if (e == null || !e.Alive || e == target) continue;
                float d = Vector3.Distance(e.Position, me.Position);
                if (c.TeamSnap && Style.Guns && d < Math.Min(Cfg.Now.GunRange, WeaponDefs.Gun.FarRange) && SimMath.Angle(me.Forward, Gunnery.Aim(me, e, out _)) < Level.GunCone * SimMath.Deg2Rad) input.FireGun = true;
                if (c.TeamLockAny <= 0f || me.Missiles <= 0 || d > 6000f) continue;
                float s = Seeker(me, e) + (me.LockTargetId == id ? 0.5f * c.TeamLockAny : 0f);
                if (s > most) { most = s; best = e; }
            }
            if (best != null && best != target && !input.FireMissile) input.Designated = best.Id + 1;
        }

        /// <summary>How fast our seeker would lock it, 0 to 1.</summary>
        private static float Seeker(Aircraft me, Aircraft t)
        {
            Vector3 to = t.Position - me.Position;
            float x = 1f - SimMath.Angle(me.Forward, to) * SimMath.Rad2Deg / 20f;
            if (x <= 0f) return 0f;
            float r = 1f - SimMath.Angle(t.Forward, to) / MathF.PI;
            return x * x * (0.05f + 0.95f * r * r * r);
        }

        private readonly Foresight _scout = new Foresight();
        private readonly Dictionary<int, (float At, float Value)> _prospects = new Dictionary<int, (float, float)>();

        /// <summary>How the next few seconds against this one look, about -1 to 1: thought over twice a second.</summary>
        private float Prospect(World w, Aircraft me, Aircraft t)
        {
            if (_prospects.TryGetValue(t.Id, out var p) && w.Time - p.At < 0.5f) return p.Value;
            float v = _scout.Prospect(w, me, t, Cfg.Now);
            _prospects[t.Id] = (w.Time, v);
            return v;
        }

        /// <summary>Tells the look ahead of the other enemies near: their noses count too.</summary>
        private void SeeOthers(World w, Aircraft me, Aircraft target)
        {
            _ahead.Others = _ahead.Mates = 0;
            _ahead.Busy = 0f;
            var c = Cfg.Now;
            if (!_team) return;
            if (c.TeamHelp > 0f || c.TeamBusy > 0f)
            {
                float mine = SimMath.Angle(target.Forward, me.Position - target.Position);
                foreach (var m in w.Aircraft)
                {
                    if (!m.Alive || m.Team != me.Team || m == me) continue;
                    Vector3 to = m.Position - target.Position;
                    if (to.Length() > 4000f) continue;
                    if (SimMath.Angle(target.Forward, to) < Math.Min(mine, 1f)) _ahead.Busy = c.TeamBusy;
                    if (c.TeamHelp > 0f && LooksOn(w, m) == target) _ahead.AddMate(new Ghost(m, false));
                }
            }
            if (c.TeamSee <= 0f) return;
            foreach (var id in me.KnownContacts)
            {
                var e = w.Get(id);
                if (e == null || !e.Alive || e == target || Vector3.Distance(e.Position, me.Position) > c.TeamSee) continue;
                _ahead.AddOther(new Ghost(e, false));
            }
        }
    }

    public sealed partial class Foresight
    {
        private static readonly Move[] Quickly = { Move.Lead, Move.Lag, Move.Pull0, Move.Pull90, Move.Pull270 };

        /// <summary>The best of a few moves against an enemy that goes on as it is, in units of WAngle.</summary>
        public float Prospect(World w, Aircraft me, Aircraft foe, Cfg c)
        {
            var m0 = new Ghost(me, true); var f0 = new Ghost(foe, false);
            float ground = w.Surface(me.Position), top = float.MinValue;
            _k = new Weights(c, m0, f0);
            int n = Math.Min(_path.Length, (int)(c.PlanAhead / c.PlanStep));
            var ghost = f0;
            for (int i = 0; i < n; i++) { ghost.Fly(ghost.Load, false, c.PlanStep); _path[i] = ghost; }
            foreach (var mv in Quickly) top = Math.Max(top, Look(w, m0, f0, mv, _path, null, c, ground));
            return SimMath.Clamp(top / Math.Max(c.WAngle, 0.1f), -2f, 2f);
        }

        private const int MostOthers = 3;
        public int Others;
        private readonly Ghost[] _others = new Ghost[MostOthers];
        private readonly Ghost[,] _otherPaths = new Ghost[MostOthers, 64], _matePaths = new Ghost[MostOthers, 64];
        /// <summary>Teammates on the same enemy, and how far (0 to 1) to believe that enemy is minding one of them, not us.</summary>
        public int Mates;
        public float Busy;
        private readonly Ghost[] _mates = new Ghost[MostOthers];

        public void AddMate(in Ghost g) { if (Mates < MostOthers) _mates[Mates++] = g; }

        public void AddOther(in Ghost g) { if (Others < MostOthers) _others[Others++] = g; }

        /// <summary>The others, going on as they are.</summary>
        private void FlyOthers(int n, float dt)
        {
            for (int k = 0; k < Others; k++)
            {
                var g = _others[k];
                for (int i = 0; i < n; i++) { g.Fly(g.Load, false, dt); _otherPaths[k, i] = g; }
            }
            for (int k = 0; k < Mates; k++)
            {
                var g = _mates[k];
                for (int i = 0; i < n; i++)
                {
                    Vector3 to = _path[i].P - g.P;
                    g.Toward(SimMath.SafeNormalize(to + (_path[i].V - g.V) * Math.Min(to.Length() / 1000f, 2f), g.F), g.Jet.MaxG, g.Speed < g.Best, dt);
                    _matePaths[k, i] = g;
                }
            }
        }

        /// <summary>What the enemy gives our teammates where our move takes it: turn it into their guns.</summary>
        private float JudgeHelp(in Ghost foe, int i, Cfg c)
        {
            float v = 0f;
            for (int k = 0; k < Mates; k++)
            {
                ref readonly Ghost m = ref _matePaths[k, i];
                Vector3 to = foe.P - m.P;
                float d = Math.Max(to.Length(), 1f);
                Vector3 nose = m.Nose;
                if (d < 1500f) v += _k.Gun * Gun(m, foe, nose, d, c);
                v += _k.Lock * Lock(Quick.Acos(Vector3.Dot(nose, to) / d), Quick.Acos(-Vector3.Dot(foe.Nose, to) / d));
            }
            return v * c.TeamHelp;
        }

        /// <summary>What a moment is worth against the others: their guns and seekers on us, and ours on them.</summary>
        private float JudgeOthers(in Ghost me, int i, Cfg c)
        {
            float v = 0f;
            for (int k = 0; k < Others; k++)
            {
                ref readonly Ghost o = ref _otherPaths[k, i];
                Vector3 to = o.P - me.P;
                float d = Math.Max(to.Length(), 1f);
                Vector3 dir = to / d, mine = me.Nose, theirs = o.Nose;
                float a = Quick.Acos(Vector3.Dot(mine, dir)), b = Quick.Acos(-Vector3.Dot(theirs, dir));
                v -= c.TeamWary * _k.Angle * (1f - b / MathF.PI) / (1f + d / c.PlanNear);
                if (d < 1500f) v += c.TeamPrey * _k.Gun * Gun(me, o, mine, d, c) - c.TeamGunned * _k.Threat * Gun(o, me, theirs, d, c);
                v += c.TeamPrey * _k.Lock * Lock(a, b) - 0.2f * c.TeamLocked * _k.Threat * Lock(b, a);
            }
            return v;
        }
    }

    public sealed partial class Cfg
    {
        // Team play (Team.cs). As written here each does nothing.
        public int TeamPlan = -1;            // fly this plan of Plans.All whatever the match drew
        public bool WaySolo = false;         // the way in below in a 1v1 too
        public bool TeamOwnPlan = false;     // or our own way in, below
        public float OwnHighRate = 5000f, OwnHighRadius = 5000f, OwnTrailRate = 0f, OwnTrailRadius = 0f, OwnSpacing = 1500f, OwnCommit = 8000f;
        public float OwnSpeedRate = 250f, OwnSpeedRadius = 250f; // m/s
        public float OwnSide = 0f, OwnBehindRate = 0f, OwnBehindRadius = 0f; // m: the whole team off to one side; for a point this far behind them
        public float OwnCommitRate = 0f, OwnCommitRadius = 0f; // m: OwnCommit for one kind of jet; 0, the common one
        public bool OwnBurner = false, OwnBurnerRadius = false, OwnRear = false; // on the burner; no fight until behind their wing line
        public float TeamAssign = 1f;        // of one that is not ours when the enemies are shared out over the team at once (above 1: keep to it)
        public float TeamOtherRate = 1f, TeamOtherRadius = 1f; // a rate jet's, a radius jet's eye for the other kind of jet
        public float TeamAngle = 0f;         // more for one ahead of us than behind
        public float TeamStick = 1f;         // x the score of who we were on already (below 1: stay)
        public float TeamSort = 1f;          // of one a teammate has the better claim to (above 1: spread out)
        public float TeamFocus = 1f;         // for each teammate on it (below 1: gang up)
        public float TeamSave = 1f, TeamSaveRange = 4000f; // of one with its nose on a teammate
        public float TeamRear = 1f;          // of one facing dead away from us, less the more it faces us
        public float TeamThreat = 1f, TeamThreatRange = 3000f; // of one with its nose on us
        public int TeamDuel = 0;             // 1: the last two fly by the 1v1's numbers; 2: also anybody against a last enemy; 3: also the last of us against several
        public float RunFar = 0f, RunNear = 2500f, RunGap = 1500f, RunMost = 60f; // outnumbered: string them out by running (Strings); m, m, m, s; RunFar 0: never
        public float TeamApart = 1f;         // of one 4 km or more from its nearest teammate (below 1: pick off the stragglers)
        public float TeamHurt = 1f;          // of one shot nearly to pieces
        public bool TeamCool = false;        // the burner off for anyone lining up on us
        public float TeamAvoidTime = 1.5f, TeamAvoidMiss = 40f; // s, m: a collision with a teammate, seen this far ahead and given this much room
        public bool TeamSnap = false;        // the gun at anyone who crosses its lead
        public float TeamLockAny = 0f;       // the seeker on someone else when it would lock that much faster (0 to 1); 0: never
        public int TeamShots = 9;            // the most missiles the team has on one jet
        public float TeamLeave = 0f, TeamLeaveMin = 2500f, TeamLeaveNose = 60f; // m: outnumbered inside this, go to a teammate; not with a nose this near on us
        // In the look ahead: the other enemies inside TeamSee, 0 for none
        public float TeamSee = 0f;
        public float TeamWary = 0f;          // x WAngle: their noses toward us
        public float TeamGunned = 1f, TeamLocked = 1f; // x WThreat: their guns on us; x a fifth of it: their seekers
        public float TeamPrey = 0f;          // x WGun, WLock: ours on them
        public float TeamHelp = 0f;          // x WGun, WLock: a teammate's gun and seeker on the one we both fight, as our move turns it
        public float TeamChoose = 0f;        // go for the one the next seconds look best against
        public float TeamBusy = 0f;          // 0 to 1: how far to take an enemy with its nose on a teammate as not minding us
    }
}
