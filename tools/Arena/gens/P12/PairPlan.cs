using System;
using System.Numerics;
using AllTheCircles.Sim;

namespace AllTheCircles.Gens.P12
{
    // Two jets flown as a pair (2027-01-02, rate pair tactics). Everything here is off as it stands.
    public sealed partial class Cfg
    {
        /// <summary>The numbers of a jet short of flares (Low.x): this set with those on top, at LowAt flares or fewer; null: the same as ever.</summary>
        public Cfg Low;
        public float LowAt = 40f;
        /// <summary>The numbers of a jet out of missiles (Bare.x), alone too: only the gun is left, and sitting slow behind an enemy that still has missiles loses; null: the same as ever.</summary>
        public Cfg Bare;
        /// <summary>The numbers of the wingman (Two.x), the one of a pair with the higher number, while the other lives: two jets with two jobs.</summary>
        public Cfg Two;
        public float OwnStepRate = 0f, OwnTrail2Rate = 0f; // m: the way in: the second rate jet this much higher, and this far behind the first (lead and trail: who turns on the first has the second behind it)
        // The free fighter: the teammate is the one this enemy minds, so don't turn with it: fly fast to a point behind it and attack from there.
        public float FreeBack = 0f;       // m behind it; 0: never
        public float FreeFrom = 4500f, FreeNear = 700f; // m: only between these ranges
        public float FreeNose = 60f;      // deg: its nose at least this far off us, and every other enemy's near us too
        public float FreeIn = 50f;        // deg off its tail: behind enough, attack
        public float FreeUp = 0f;         // m above it
        // Bingo: no more than this many flares left, a teammate alive and no enemy close with its nose on us: stay out of missile reach until we are needed.
        public float BingoAt = 0f, BingoNear = 1500f, BingoFar = 7000f;
        // The split: for SplitFor s after the first pass each of the two turns its own way, away from the other, so that each enemy shows its tail to one of them.
        public float SplitFor = 0f, SplitUp = 0f;
        // The weave (Thach): an enemy within WeaveFar m behind one of us, and the two turn hard at each other: its chaser flies into the other's nose. 0: never
        public float WeaveFar = 0f, WeaveMate = 5000f, WeaveMin = 500f; // m: the teammate no farther and no nearer than this
        public float WeaveLast = 8f;      // s
        public float FirePull = 0f;       // no missile at one turning harder than this share of its full turn: a hard turn makes its flares count for more; 0: never mind
        public float PassToTime = 0f;     // s: the wide pass (BotBrain.cs) ends this long before the pass at the speed it closes, not at PassTo m; 0: at PassTo
        public float PassOut = 0f;        // the side of the wide pass in teams: 1: the one away from the nearest other enemy, -1: toward it, 0: the one it drifts to
        // Shoot and leave: for LeaveFor s after our missile at it, while it defends: out of the turn on dry power, LeaveOut of the way straight from it. Not with our gun near, or its nose within LeaveNose deg.
        public float LeaveFor = 0f, LeaveOut = 0.5f, LeaveNose = 60f;
        public float TeamGap = 0f;        // s: no missile at one a teammate's went at less than this ago (a burst of flares serves for all that come together)
        public float LastKeep = 0f, LastLock = 300f; // the last this many missiles are kept while two enemies fly, unless the lock is this much
        public float MatchTeam = 0f, MatchStep = 0f; // 1: OwnMatch in a team match too, the second of the pair (the higher number) this much over the first
        public float ArmWait = 0f;        // no missile that would be there sooner than this x its arming time (0: never asked; the bots fired from too near when it armed later)
        public float ShotRest = 0f;       // s between any two of this jet's own missiles, whoever they are for
        // The drag: the first of the two (the lower number, in front with OwnTrail) doesn't turn at the pass but flies on for DragFor s: who turns after it shows its tail to the second. Over once no enemy within DragFar m has its nose within DragNose deg of it, after DragMin s.
        public float DragFor = 0f, DragMin = 3f, DragFar = 5000f, DragNose = 60f, DragUp = 0f, DragCold = 0f, DragBoth = 0f; // DragCold 1: burner off
        public float TeamGuard = 1f;      // in who to go for: of one with its nose on a teammate that is out of flares, less with more left
    }

    public sealed partial class BotBrain
    {
        private static Aircraft Mate(World w, Aircraft me)
        {
            Aircraft best = null; float near = float.MaxValue;
            foreach (var a in w.Aircraft)
                if (a.Alive && a.Team == me.Team && a != me && Vector3.Distance(a.Position, me.Position) is float d && d < near) { near = d; best = a; }
            return best;
        }

        private Aircraft OtherEnemy(World w, Aircraft me, Aircraft target)
        {
            Aircraft best = null; float near = float.MaxValue;
            foreach (var id in me.KnownContacts)
                if (See(w, id) is Aircraft e && e.Alive && e != target && e.Id != target.Id && Vector3.Distance(e.Position, me.Position) is float d && d < near) { near = d; best = e; }
            return best;
        }

        private static float MatchOver(World w, Aircraft me) =>
            Cfg.Now.OwnMatchOver + (Cfg.Now.MatchStep != 0f && Mate(w, me) is Aircraft m && m.Id < me.Id ? Cfg.Now.MatchStep : 0f);

        private Cfg Role2(World w, Aircraft me, Cfg c)
        {
            if (c.Low != null && me.Flares <= c.LowAt) return c.Low;
            if (c.Two != null && Mate(w, me) is Aircraft m && m.Id < me.Id) return c.Two;
            return c;
        }

        private bool _dragged;
        private float _pairMet = -1f, _splitWay, _weaveUntil = -1f, _weaveRest = -1f;

        /// <summary>One of the moves above, in place of the fight as it is. All the pull there is unless <paramref name="soft"/>.</summary>
        private bool PairMove(World w, Aircraft me, Aircraft target, float d, Vector3 dir, out Vector3 way, out bool soft, out bool cold)
        {
            var c = Cfg.Now; way = dir; soft = cold = false;
            if (!_team || c.FreeBack <= 0f && c.BingoAt <= 0f && c.SplitFor <= 0f && c.DragFor <= 0f && c.WeaveFar <= 0f && c.LeaveFor <= 0f) return false;
            var mate = Mate(w, me);
            if (mate == null) return false;
            Vector3 on = SimMath.SafeNormalize(me.Velocity, me.Forward);
            if (c.LeaveFor > 0f && _lastShot > 0f && w.Time - _lastShot < c.LeaveFor && d < 3500f && SimMath.Angle(target.Forward, -dir) * SimMath.Rad2Deg > c.LeaveNose
                && !(d < 900f && SimMath.Angle(me.Forward, dir) < 0.4f))
            {
                soft = cold = true;
                way = SimMath.SafeNormalize(Vector3.Lerp(on, -dir, c.LeaveOut), on);
                return true;
            }
            if (c.DragFor > 0f && (mate.Id > me.Id || c.DragBoth > 0f) && !_dragged)
            {
                if (_pairMet < 0f && d < 1800f && Vector3.Dot(me.Velocity - target.Velocity, dir) < 0f) _pairMet = w.Time;
                if (_pairMet >= 0f)
                {
                    float t = w.Time - _pairMet; bool chased = t < c.DragMin;
                    if (!chased) foreach (var id in me.KnownContacts)
                    {
                        var e = See(w, id); if (e == null || !e.Alive) continue;
                        Vector3 from = me.Position - e.Position; chased |= from.Length() < c.DragFar && SimMath.Angle(e.Forward, from) * SimMath.Rad2Deg < c.DragNose;
                    }
                    if (t < c.DragFor && chased) { soft = true; cold = c.DragCold > 0f; way = Autopilot.HoldHeight(w, me, SimMath.SafeNormalize(SimMath.Flat(on), me.Forward), MathF.Max(me.Altitude + c.DragUp, 300f)); return true; }
                    _dragged = true;
                }
            }
            if (c.SplitFor > 0f)
            {
                if (_pairMet < 0f && d < 1500f && Vector3.Dot(me.Velocity - target.Velocity, dir) < 0f)
                {
                    _pairMet = w.Time;
                    Vector3 flat = SimMath.SafeNormalize(SimMath.Flat(on), me.Forward), right = Vector3.Cross(Vector3.UnitY, flat);
                    float side = Vector3.Dot(SimMath.Flat(mate.Position - me.Position), right);
                    _splitWay = side > 0f ? -1f : 1f;
                }
                if (_pairMet >= 0f && w.Time - _pairMet < c.SplitFor && SimMath.Angle(me.Forward, dir) > 0.5f)
                {
                    Vector3 flat = SimMath.SafeNormalize(SimMath.Flat(on), me.Forward), right = Vector3.Cross(Vector3.UnitY, flat);
                    way = SimMath.SafeNormalize(right * _splitWay + new Vector3(0f, c.SplitUp, 0f) + flat * 0.1f, right);
                    return true;
                }
            }
            if (c.WeaveFar > 0f && w.Time > _weaveRest)
            {
                float apart = Vector3.Distance(me.Position, mate.Position);
                bool chased = apart < c.WeaveMate && apart > c.WeaveMin && (ChasedBy(w, me, me, c.WeaveFar) || ChasedBy(w, me, mate, c.WeaveFar));
                if (chased && _weaveUntil < w.Time) _weaveUntil = w.Time + c.WeaveLast;
                Vector3 toMate = mate.Position + mate.Velocity * MathF.Min(apart / 600f, 3f) - me.Position;
                bool shot = d < 1600f && SimMath.Angle(me.Forward, dir) < 0.35f; // our own shot first
                if (_weaveUntil >= w.Time && (apart < c.WeaveMin || !chased || shot)) { _weaveUntil = -1f; _weaveRest = w.Time + 3f; }
                else if (_weaveUntil >= w.Time && !shot) { way = SimMath.SafeNormalize(toMate, on); return true; }
            }
            if (c.BingoAt > 0f && me.Flares <= c.BingoAt)
            {
                Vector3 away = Vector3.Zero; bool close = false; float near = float.MaxValue;
                foreach (var id in me.KnownContacts)
                {
                    var e = See(w, id); if (e == null || !e.Alive) continue;
                    Vector3 from = me.Position - e.Position; float de = MathF.Max(from.Length(), 1f); near = MathF.Min(near, de);
                    close |= de < c.BingoNear && SimMath.Angle(e.Forward, from) < 1f;
                    away += from / (de * de);
                }
                if (!close && near < c.BingoFar)
                {
                    soft = true; cold = near < 4000f;
                    way = Autopilot.HoldHeight(w, me, SimMath.SafeNormalize(SimMath.Flat(away), on), 1500f);
                    return true;
                }
            }
            if (c.FreeBack > 0f && d < c.FreeFrom && d > c.FreeNear)
            {
                float nose = SimMath.Angle(target.Forward, -dir) * SimMath.Rad2Deg;
                if (nose < c.FreeNose || 180f - nose < c.FreeIn) return false;
                if (SimMath.Angle(target.Forward, mate.Position - target.Position) * SimMath.Rad2Deg > nose) return false; // it is us it turns on
                foreach (var id in me.KnownContacts)
                {
                    var e = See(w, id); if (e == null || !e.Alive || e.Id == target.Id) continue;
                    Vector3 from = me.Position - e.Position;
                    if (from.Length() < 2500f && SimMath.Angle(e.Forward, from) * SimMath.Rad2Deg < c.FreeNose) return false;
                }
                float t = MathF.Min(d / MathF.Max(me.Speed, 100f), 5f);
                Vector3 f = SimMath.SafeNormalize(target.Velocity, target.Forward);
                Vector3 at = target.Position + target.Velocity * t * 0.5f - f * c.FreeBack + new Vector3(0f, c.FreeUp, 0f);
                way = SimMath.SafeNormalize(at - me.Position, dir);
                return true;
            }
            return false;
        }

        /// <summary>The last LastKeep missiles stay on the wings while two enemies still fly (without them the last duel was lost 107 of 119), unless the lock is LastLock; and ShotRest s go by between any two of ours.</summary>
        private bool HeldBack(World w, Aircraft me)
        {
            var c = Cfg.Now; if (c.ShotRest > 0f && _lastShot > 0f && w.Time - _lastShot < c.ShotRest) return true;
            if (!_team || c.LastKeep <= 0f || me.Missiles > c.LastKeep || me.Lock >= c.LastLock) return false;
            int foes = 0; foreach (var a in w.Aircraft) if (a.Alive && a.Team != me.Team) foes++;
            return foes > 1;
        }

        private bool MateJustShot(World w, Aircraft me, Aircraft t)
        {
            if (HeldBack(w, me)) return true;
            if (Cfg.Now.TeamGap > 0f) foreach (var m in w.Missiles) if (m.Alive && m.Team == me.Team && m.ShooterId != me.Id && m.Age < Cfg.Now.TeamGap && m.Homing(t.Id)) return true;
            return false;
        }

        /// <summary>An enemy we know of behind this one of us with its nose on it.</summary>
        private bool ChasedBy(World w, Aircraft me, Aircraft who, float far)
        {
            foreach (var id in me.KnownContacts)
            {
                var e = See(w, id); if (e == null || !e.Alive) continue;
                Vector3 to = e.Position - who.Position;
                if (to.Length() < far && SimMath.Angle(e.Forward, -to) < 0.6f && SimMath.Angle(who.Forward, to) > 1.75f) return true;
            }
            return false;
        }
    }
}
