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
                bool vRadius = rate && c.OwnHighVRadius > 0f && w.Aircraft.TrueForAll(a => a.Team == me.Team || a.Type != (AircraftType)0);
                bool vRate = !rate && c.OwnHighVRate > 0f && w.Aircraft.TrueForAll(a => a.Team == me.Team || a.Type == (AircraftType)0);
                foreach (var a in w.Aircraft)
                {
                    if (a.Team != me.Team || a == me) continue;
                    mine++;
                    if (a.Type == me.Type ? a.Id < me.Id : (a.Type == (AircraftType)0)) rank++;
                }
                Role = _own = new Role
                {
                    Altitude = rate ? (vRadius ? (!_team && c.OwnHighSolo > 0f ? c.OwnHighSolo : c.OwnHighVRadius) : c.OwnHighRate) + rank * c.OwnStepRate : vRate ? (!_team && c.OwnHighSolo > 0f ? c.OwnHighSolo : c.OwnHighVRate) + rank * c.OwnStepVRate : c.OwnHighRadius, Lateral = (vRate ? c.OwnSideVRate : c.OwnSide) + (rank - mine * 0.5f) * (vRate ? c.OwnSpacingVRate : c.OwnSpacing),
                    Trail = rate ? (rank > 0 && c.OwnTrail2Rate > 0f ? c.OwnTrail2Rate : c.OwnTrailRate) : vRate && rank > 0 && c.OwnTrailVRate > 0f ? rank * c.OwnTrailVRate : c.OwnTrailRadius, Speed = rate ? c.OwnSpeedRate : c.OwnSpeedRadius, Burner = rate ? c.OwnBurner : c.OwnBurnerRadius, CommitRange = (rate ? c.OwnCommitRate : c.OwnCommitRadius) is var own && own > 0f ? own : c.OwnCommit,
                    Behind = rate ? c.OwnBehindRate : c.OwnBehindRadius, CommitFromBehind = c.OwnRear,
                };
            }
        }

        private bool _pins;
        /// <summary>1: a teammate is on this enemy too and it is turning on us; -1: on the teammate; 0: we are on it alone.</summary>
        private int Paired(World w, Aircraft me, Aircraft t)
        {
            if (t == null || Vector3.Distance(me.Position, t.Position) > Cfg.Now.PinRange) return 0;
            float mine = SimMath.Angle(t.Forward, me.Position - t.Position);
            foreach (var m in w.Aircraft)
            {
                if (!m.Alive || m.Team != me.Team || m == me || Vector3.Distance(m.Position, t.Position) > Cfg.Now.PinRange || LooksOn(w, m)?.Id != t.Id) continue;
                float theirs = SimMath.Angle(t.Forward, m.Position - t.Position);
                _pins = mine < theirs + (_pins ? 0.3f : -0.3f) || Math.Abs(mine - theirs) <= 0.3f && !_pins && me.Id < m.Id;
                return _pins ? 1 : -1;
            }
            return 0;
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
        private int Shared(World w, Aircraft me, Cfg c)
        {
            if (_sharedAt >= 0f && w.Time - _sharedAt < 0.5f && w.Get(_shared) is { Alive: true }) return _shared;
            _sharedAt = w.Time; _shared = -1;
            _us.Clear(); _them.Clear();
            foreach (var a in w.Aircraft)
            {
                if (!a.Alive) continue;
                if (a.Team == me.Team) { if (_us.Count < 4) _us.Add(a); }
                else if (me.KnownContacts.Contains(a.Id) && _them.Count < 4) _them.Add(See(w, a.Id));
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
                    Next(i + 1, cost + Claim(_us[i], _them[k]) * (LooksOn(w, _us[i])?.Id == _them[k].Id ? c.AssignKeep : 1f) * Faces(_us[i], _them[k], c));
                    _load[k]--;
                }
            }
            Next(0, 0f);
            return _shared;
        }

        /// <summary>For the sharing out: an enemy whose nose is on one of us goes to that one, so each of us has the one that is after it.</summary>
        private static float Faces(Aircraft us, Aircraft them, Cfg c)
        {
            if (c.AssignFace == 1f) return 1f;
            Vector3 to = us.Position - them.Position;
            return to.Length() > c.AssignFaceRange ? 1f : SimMath.Lerp(c.AssignFace, 1f, SimMath.Clamp01(SimMath.Angle(them.Forward, to) / 1.2f));
        }

        /// <summary>How much this enemy is worth going for to a team: below 1, more. Multiplies the score of the pick.</summary>
        private float TeamWorth(World w, Aircraft me, Aircraft t)
        {
            var c = Cfg.ForTeam?[(me.Type == AircraftType.RadiusJet ? 2 : 0) + (t.Type == AircraftType.RadiusJet ? 1 : 0)] ?? Cfg.Now; // TXR.TeamSave counts too
            if (c.Two != null || c.Low != null) c = Role2(w, me, c);
            bool rate = me.Type == AircraftType.RateJet;
            float choose = rate && c.TeamChooseRate >= 0f ? c.TeamChooseRate : c.TeamChoose, rear = rate && c.TeamChooseRearRate >= 0f ? c.TeamChooseRearRate : c.TeamChooseRear;
            float threat = rate && c.TeamThreatRate >= 0f ? c.TeamThreatRate : c.TeamThreat;
            float k = 1f + c.TeamAngle * SimMath.Angle(me.Forward, t.Position - me.Position) / MathF.PI, mine = Claim(me, t);
            if (t.Id == _onto) k *= c.TeamStick;
            if (w.Time < _droppedUntil && t.Id != _dropped) k *= (_against ?? c).ChaseDrop;
            if (c.TeamAssign > 1f && Shared(w, me, c) is int mineToTake && mineToTake >= 0 && t.Id != mineToTake) k *= c.TeamAssign;
            if (t.Type != me.Type) k *= me.Type == AircraftType.RateJet ? c.TeamOtherRate : c.TeamOtherRadius;
            foreach (var m in w.Aircraft)
            {
                if (!m.Alive || m.Team != me.Team || m == me) continue;
                Vector3 toMate = m.Position - t.Position;
                if (toMate.Length() < c.TeamSaveRange && SimMath.Angle(t.Forward, toMate) < 0.7f) k *= c.TeamSave * (c.TeamGuard != 1f ? SimMath.Lerp(c.TeamGuard, 1f, SimMath.Clamp01(m.Flares / (float)Math.Max(m.Def.Flares, 1))) : 1f); // on a teammate, and not minding us
                if (LooksOn(w, m)?.Id != t.Id) continue;
                k *= c.TeamFocus;
                if (Claim(m, t) < mine) k *= c.TeamSort; // theirs before it is ours
            }
            Vector3 toMe = me.Position - t.Position;
            float off = SimMath.Angle(t.Forward, toMe);
            k *= SimMath.Lerp(1f, c.TeamRear, off / MathF.PI);
            if (off < 0.5f && toMe.Length() < c.TeamThreatRange) k *= threat;
            if (c.TeamDry > 0f) k *= MathF.Exp(-c.TeamDry * (1f - FlaresLeft(t) / (float)Math.Max(t.Def.Flares, 1)));
            k *= SimMath.Lerp(c.TeamHurt, 1f, SimMath.Clamp01(t.Health / 100f));
            if (choose > 0f && Vector3.Distance(me.Position, t.Position) < 5000f) k *= MathF.Exp(-choose * SimMath.Lerp(1f, SimMath.Clamp01((off - 0.5f) / 1.5f), rear) * Prospect(w, me, t));
            if (c.TeamMissile != 1f && TeamMissilesOn(w, me, t) > MissilesOn(w, me, t)) k *= c.TeamMissile;
            if (c.PassLead != 1f) k *= LeadWorth(w, me, t, c);
            if (c.TeamTail > 0f) k *= MathF.Exp(-c.TeamTail * (off - SimMath.Angle(me.Forward, t.Position - me.Position)) / MathF.PI);
            return k;
        }

        private float _sideUntil = -1f;
        private int _sideFoe = -1;
        /// <summary>A break against the gun of one we are not fighting (Cfg.SideRange): turn into it while it comes into reach, then back to our own fight.</summary>
        private bool SideBreak(World w, Aircraft me, Aircraft target, Vector3 lead, out Vector3 way)
        {
            var c = Cfg.Now;
            way = me.Forward;
            if (!_team) return false;
            Vector3 f = SimMath.SafeNormalize(me.Velocity, me.Forward);
            var foe = w.Time < _sideUntil ? See(w, _sideFoe) : null;
            if (foe == null || !foe.Alive)
            {
                if (SimMath.Angle(me.Forward, lead) < c.SidePress * SimMath.Deg2Rad && Vector3.Distance(me.Position, target.Position) < c.GunRange) return false;
                float soonest = c.SideTime;
                foreach (var id in me.KnownContacts)
                {
                    var e = See(w, id);
                    if (e == null || !e.Alive || e == target) continue;
                    Vector3 to = me.Position - e.Position; float d = Math.Max(to.Length(), 1f), closing = Vector3.Dot(e.Velocity - me.Velocity, to) / d;
                    float t = d <= c.SideRange ? 0f : closing > 1f ? (d - c.SideRange) / closing : 99f;
                    if (t > soonest || SimMath.Angle(e.Forward, Gunnery.Aim(e, me, out _)) > c.SideCone * SimMath.Deg2Rad) continue;
                    if (SimMath.Angle(me.Forward, -to) < 0.6f) continue; // nose to nose it is the gun fight's business
                    soonest = t; foe = e;
                }
                if (foe == null) return false;
                _sideFoe = foe.Id; _sideUntil = w.Time + c.SideHold;
            }
            Vector3 at = foe.Position - me.Position, into = at - f * Vector3.Dot(at, f);
            into = SimMath.SafeNormalize(into.Length() < 0.1f * at.Length() ? me.Up - f * Vector3.Dot(me.Up, f) : into, me.Up);
            Vector3 x = Vector3.Transform(into, Quaternion.CreateFromAxisAngle(f, c.SideRoll * SimMath.Deg2Rad)), y = Vector3.Transform(into, Quaternion.CreateFromAxisAngle(f, -c.SideRoll * SimMath.Deg2Rad));
            bool lowRoom = Autopilot.Room(w, me) < c.BotVerticalFloor;
            _over |= c.SideOver > 0.5f && _dark < c.DarkMost;
            way = SimMath.SafeNormalize(f + ((x.Y > y.Y) == lowRoom ? x : y) * 2f, me.Forward);
            return true;
        }

        private readonly Dictionary<int, int> _burned = new Dictionary<int, int>();
        private int _lastFlare = -1;
        /// <summary>Counts the flares every enemy burns while the team has it in sight, as players can and would say.</summary>
        private void CountFlares(World w, Aircraft me)
        {
            int newest = _lastFlare;
            foreach (var f in w.Flares)
            {
                if (f.Id <= _lastFlare) continue;
                newest = Math.Max(newest, f.Id);
                if (!me.KnownContacts.Contains(f.OwnerId)) continue;
                _burned.TryGetValue(f.OwnerId, out int n); _burned[f.OwnerId] = n + 1;
            }
            _lastFlare = newest;
        }
        private int FlaresLeft(Aircraft t) => Math.Max(0, t.Def.Flares - (_burned.TryGetValue(t.Id, out int n) ? n : 0));
        private bool Dry(Aircraft me, Aircraft t) => My(me).DryAt > 0f && FlaresLeft(t) <= My(me).DryAt;

        /// <summary>Any enemy we know of getting its nose on us, not only the one we fight: the burner off for them too.</summary>
        private bool AnyLiningUp(World w, Aircraft me)
        {
            foreach (var id in me.KnownContacts)
            {
                var e = See(w, id);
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
                var e = See(w, id);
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
            int victim = c.VictimSeek > 0f || c.VictimLock != 1f ? Victim(w, me) : -1;
            var mate = c.CoverSeek > 0f ? NearMate(w, me) : null;
            // the seeker alone, while we fly our own fight: for the one after our teammate, and for the one the team strips of its flares
            float More(Aircraft e) => (e.Id == victim ? c.VictimSeek : 0f) + (mate != null && After(e, mate, c) ? c.CoverSeek : 0f);
            float most = target != null ? Seeker(me, target) + c.TeamLockAny + More(target) : 0f;
            foreach (var id in me.KnownContacts)
            {
                var e = See(w, id);
                if (e == null || !e.Alive || e == target) continue;
                float d = Vector3.Distance(e.Position, me.Position);
                if (c.TeamSnap && Style.Guns && d < Math.Min(Cfg.Now.GunRange, WeaponDefs.Gun.FarRange) && SimMath.Angle(me.Forward, Lead(me, e, out _)) < Level.GunCone * SimMath.Deg2Rad) input.FireGun = true;
                if (c.TeamLockAny <= 0f || me.Missiles <= 0 || d > 6000f) continue;
                float s = Seeker(me, e); s = s <= 0f ? 0f : s + (me.LockTargetId == id ? 0.5f * c.TeamLockAny : 0f) + More(e);
                if (s > most) { most = s; best = e; }
            }
            if (best != null && best != target && !input.FireMissile) input.Designated = best.Id + 1;
        }

        /// <summary>How fast our seeker would lock it, 0 to 1.</summary>
        private static float Seeker(Aircraft me, Aircraft t)
        {
            Vector3 to = t.Position - me.Position;
            if (Cfg.Now.LockNow > 0f) return World.InLockCone(me, t) ? World.AspectShare(SimMath.Angle(me.Forward, t.Forward)) : 0f;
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
            _ahead.Help = c.TeamHelp;
            if (!_team) return;
            if (c.TeamHelp > 0f || c.TeamBusy > 0f || c.TeamHome > 0f)
            {
                float mine = SimMath.Angle(target.Forward, me.Position - target.Position);
                bool chased = c.TeamHome > 0f && mine < 1f && SimMath.Angle(me.Forward, target.Position - me.Position) > 1.6f;
                if (chased) _ahead.Help = c.TeamHome;
                foreach (var m in w.Aircraft)
                {
                    if (!m.Alive || m.Team != me.Team || m == me) continue;
                    Vector3 to = m.Position - target.Position;
                    if (to.Length() > 4000f) continue;
                    if (SimMath.Angle(target.Forward, to) < Math.Min(mine, 1f)) _ahead.Busy = c.TeamBusy;
                    if (chased || c.TeamHelp > 0f && LooksOn(w, m)?.Id == target.Id) _ahead.AddMate(new Ghost(m, false));
                }
            }
            if (c.TeamSee <= 0f) return;
            foreach (var id in me.KnownContacts)
            {
                var e = See(w, id);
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
            float ground = Eyes.Ground(w, me.Position), top = float.MinValue;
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
        public float Busy, Help;
        private readonly Ghost[] _mates = new Ghost[MostOthers];

        public void AddMate(in Ghost g) { if (Mates < MostOthers) _mates[Mates++] = g; }

        public void AddOther(in Ghost g) { if (Others < MostOthers) _others[Others++] = g; }

        /// <summary>The others, going on as they are.</summary>
        private void FlyOthers(int n, float dt, in Ghost us, Cfg c)
        {
            for (int k = 0; k < Others; k++)
            {
                var g = _others[k];
                Vector3 off = us.P - g.P;
                if (c.TeamSeeTurn > 0f && Quick.Acos(Vector3.Dot(g.F, off) / Math.Max(off.Length(), 1f)) < c.TeamSeeTurn * SimMath.Deg2Rad)
                {
                    var me = us; // coming for us: after us where we are heading now
                    for (int i = 0; i < n; i++)
                    {
                        me.Fly(me.Load, false, dt);
                        Vector3 to = me.P - g.P;
                        g.Toward(SimMath.SafeNormalize(to + (me.V - g.V) * Math.Min(to.Length() / 1000f, 2f), g.F), g.Jet.MaxG, g.Speed < g.Best, dt);
                        _otherPaths[k, i] = g;
                    }
                    continue;
                }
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

        private readonly Ghost[] _hunters = new Ghost[MostOthers];
        /// <summary>The others that look at us come after us, step by step with our move (Cfg.TeamHunt).</summary>
        private void Hunt(in Ghost me, int i, float dt)
        {
            for (int k = 0; k < Others; k++)
            {
                ref Ghost g = ref _hunters[k];
                Vector3 to = me.P - g.P; float d = to.Length();
                if (Vector3.Dot(_others[k].F, me.P - _others[k].P) < 0.5f * Vector3.Distance(me.P, _others[k].P)) continue; // not after us: as it goes
                g.Toward(SimMath.SafeNormalize(to + (me.V - g.V) * Math.Min(d / 1000f, 1.5f), g.F), g.Jet.MaxG, g.Speed < g.Best * 1.3f, dt);
                _otherPaths[k, i] = g;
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
                v += _k.Lock * (c.LockNow > 0f ? LockSoft(Quick.Acos(Vector3.Dot(nose, to) / d)) * NoseShare(nose, foe.Nose) : Lock(Quick.Acos(Vector3.Dot(nose, to) / d), Quick.Acos(-Vector3.Dot(foe.Nose, to) / d)));
            }
            return v * Help;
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
                if (c.TeamShotAt > 0f) v -= c.TeamShotAt * ShotKills(o, me, b, d);
                if (c.TeamShot > 0f) v -= c.TeamShot * _k.Threat * SimMath.Clamp01(1.5f - 1.5f * d / c.TeamShotFar) * SimMath.Clamp01(1.5f - b / 0.4f) * NoseShare(mine, theirs);
                if (d < 1500f) v += c.TeamPrey * _k.Gun * Gun(me, o, mine, d, c) - c.TeamGunned * _k.Threat * Gun(o, me, theirs, d, c);
                if (c.LockNow > 0f) v += (c.TeamPrey * _k.Lock * LockSoft(a) - 0.2f * c.TeamLocked * _k.Threat * LockSoft(b)) * NoseShare(mine, theirs);
                else v += c.TeamPrey * _k.Lock * Lock(a, b) - 0.2f * c.TeamLocked * _k.Threat * Lock(b, a);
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
        public float OwnStepVRate = 0f, OwnTrailVRate = 0f; // m: radius jets against only rate jets: each next one this much higher, and this far behind the one before
        public float OwnHighVRadius = 0f; // m: a rate jet's height against a team of radius jets only; 0: OwnHighRate
        public float OwnHighSolo = 0f;  // m: OwnHighVRate or OwnHighVRadius in 1v1; 0: the same
        public float OwnMatchTeam = 0f, OwnMatchTeamOver = 0f, OwnMatchTeamStep = 0f; // m: the same in teams, and the second jet of a pair this much higher than the first
        public float OwnMatch = 0f, OwnMatchOver = 0f; // m: 1v1, a jet on its way in goes to the height of the other kind of jet seen inside this, and this much over it: far above or below, the pass opens it to a shot; 0: off
        public float OwnMatchSpeed = 1.7f; // x best turn speed, on the way there
        public float OwnMatchOverDive = 0f;
        public float OwnMatchLead = 0f; // x: that height is the one it will have at the pass, by its climb or dive now; 0: the one it has
        public float OwnHighVRate = 0f; // m: a radius jet's height against a team of rate jets only (the lobby shows every jet); 0: none of these three, the common ones
        public float OwnSideVRate = 0f, OwnSpacingVRate = 1600f; // m: OwnSide and OwnSpacing then
        public float OwnSpeedRate = 250f, OwnSpeedRadius = 250f; // m/s
        public float OwnSide = 0f, OwnBehindRate = 0f, OwnBehindRadius = 0f; // m: the whole team off to one side; for a point this far behind them
        public float OwnCommitRate = 0f, OwnCommitRadius = 0f; // m: OwnCommit for one kind of jet; 0, the common one
        public bool OwnBurner = false, OwnBurnerRadius = false, OwnRear = false; // on the burner; no fight until behind their wing line
        public float TeamAssign = 1f;        // of one that is not ours when the enemies are shared out over the team at once (above 1: keep to it)
        public float AssignKeep = 0.8f;      // in the sharing out: of the one we are on already (below 1: keep it)
        public float AssignFace = 1f, AssignFaceRange = 4000f; // of one with its nose on us (below 1: it is ours); m
        public float TeamOtherRate = 1f, TeamOtherRadius = 1f; // a rate jet's, a radius jet's eye for the other kind of jet
        public float TeamAngle = 0f;         // more for one ahead of us than behind
        public float TeamStick = 1f;         // x the score of who we were on already (below 1: stay)
        public float TeamSort = 1f;          // of one a teammate has the better claim to (above 1: spread out)
        public float TeamFocus = 1f;         // for each teammate on it (below 1: gang up)
        public float TeamSave = 1f, TeamSaveRange = 4000f; // of one with its nose on a teammate
        public float TeamRear = 1f;          // of one facing dead away from us, less the more it faces us
        public float TeamThreat = 1f, TeamThreatRange = 3000f; // of one with its nose on us
        public float TeamDry = 0f;           // go for the one that has burned its flares: x e to the minus this for one with none left, less the more it has (0: off)
        public float TeamHurt = 1f;          // of one shot nearly to pieces
        public bool TeamCool = false;        // the burner off for anyone lining up on us
        public float TeamAvoidTime = 1.5f, TeamAvoidMiss = 40f; // s, m: a collision with a teammate, seen this far ahead and given this much room
        public bool TeamSnap = false;        // the gun at anyone who crosses its lead
        public float TeamLockAny = 0f;       // the seeker on someone else when it would lock that much faster (0 to 1); 0: never
        public float TeamPile = 1f;          // x the lock a shot needs at one with a teammate's missile on it already (below 1: shoot too, above: leave it)
        public float TeamMissile = 1f;       // in who to go for: of one with a teammate's missile on it (below 1: ours too, above: another)
        public int TeamShots = 9;            // the most missiles the team has on one jet
        public float TeamLeave = 0f, TeamLeaveMin = 2500f, TeamLeaveNose = 60f; // m: outnumbered inside this, go to a teammate; not with a nose this near on us
        // In the look ahead: the other enemies inside TeamSee, 0 for none
        public float TeamSee = 0f;
        public float TeamSeeTurn = 0f;       // deg: one of them with its nose this near us is flown on as chasing us, not as going on as it is; 0: never
        public float TeamShot = 0f, TeamShotFar = 1500f; // x WThreat: one of them in missile range with its nose on us, in full inside a third of this (m)
        public float TeamWary = 0f;          // x WAngle: their noses toward us
        public float TeamGunned = 1f, TeamLocked = 1f; // x WThreat: their guns on us; x a fifth of it: their seekers
        public float TeamPrey = 0f;          // x WGun, WLock: ours on them
        public float TeamHome = 0f;          // TeamHelp's while this one is on our tail, with any teammate within 4 km: drag it past their nose (0: off)
        public float TeamHelp = 0f;          // x WGun, WLock: a teammate's gun and seeker on the one we both fight, as our move turns it
        public float TeamChoose = 0f;        // go for the one the next seconds look best against
        public float TeamChooseRate = -1f, TeamChooseRearRate = -1f, TeamThreatRate = -1f; // the rate jet's own TeamChoose, TeamChooseRear and TeamThreat (below 0: the common ones)
        public float TeamChooseRear = 0f;    // 0 to 1: how far TeamChoose only counts for one whose nose is off us (from 30 deg, in full from 115)
        public float TeamTail = 0f;          // go for the one whose tail we are nearest: its nose off us, ours on it
        public float TeamBusy = 0f;          // 0 to 1: how far to take an enemy with its nose on a teammate as not minding us
    }
}
