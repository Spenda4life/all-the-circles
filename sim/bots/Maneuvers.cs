using System;
using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// Basic fighter maneuvers: who is behind whom, and what a pilot does about it. Behind (Off): pursuit ahead of or behind the
    /// lead, yo-yos, no deeper pull than keeps the advantage. Neither (Even): the same choices with their own numbers. In front
    /// (Def): the break, guns defence, scissors. And from any of them an extension when slow and unwatched. How each is flown is
    /// <see cref="BotNumbers"/>'s, one set for each jet against each jet.
    /// </summary>
    public sealed partial class BotBrain
    {
        private enum Man { None, Off, Even, Def }

        private Vector3 _dodge;      // guns defence: the way pulled
        private float _dodgeUntil = -1f;
        private bool _unloading;

        private bool _onTail;
        /// <summary>Whether an enemy is on our tail: near, and its nose much nearer us than ours is to it.</summary>
        private bool OnTail(Aircraft me, Aircraft target)
        {
            if (target == null) return _onTail = false;
            Vector3 to = target.Position - me.Position;
            var c = BotNumbers.Now;
            float behind = (SimMath.Angle(me.Forward, to) - SimMath.Angle(target.Forward, -to)) / MathF.PI;
            return _onTail = to.Length() < c.TailRange * (_onTail ? 1.2f : 1f) && behind > (_onTail ? c.TailOut : c.TailAt);
        }

        private bool _behind;
        /// <summary>The same the other way about: whether we are on theirs.</summary>
        private bool Behind(Aircraft me, Aircraft target)
        {
            if (target == null) return _behind = false;
            Vector3 to = target.Position - me.Position;
            var c = BotNumbers.Now;
            float ahead = (SimMath.Angle(target.Forward, -to) - SimMath.Angle(me.Forward, to)) / MathF.PI;
            return _behind = to.Length() < c.AheadRange * (_behind ? 1.2f : 1f) && ahead > (_behind ? c.AheadOut : c.AheadAt);
        }

        private int _chaser = -1;
        /// <summary>In teams, another enemy behind us: the one to fight now. Null: none, or our own shot comes first. Only enemies this jet knows of.</summary>
        private Aircraft Chaser(World w, Aircraft me, Aircraft target)
        {
            var c = _against ?? _numbers;
            if (c.TailSoon > 0f) return Soon(w, me, target, c);
            if (c.TailPick <= 0f || SimMath.Angle(me.Forward, target.Position - me.Position) * SimMath.Rad2Deg < c.TailGive) { _chaser = -1; return null; }
            Aircraft worst = null; float near = float.MaxValue;
            foreach (var id in me.KnownContacts)
            {
                var e = See(w, id);
                if (e == null || !e.Alive) continue;
                Vector3 to = e.Position - me.Position; float d = to.Length(); bool was = id == _chaser;
                float behind = (SimMath.Angle(me.Forward, to) - SimMath.Angle(e.Forward, -to)) / MathF.PI;
                if (d > c.TailPick * (was ? 1.2f : 1f) || behind < (was ? c.TailOut : c.TailAt)) continue;
                if (was) d *= 0.7f; // no flicker between two
                if (d < near) { near = d; worst = e; }
            }
            _chaser = worst?.Id ?? -1;
            return worst;
        }

        private bool _anyTail;
        /// <summary>In teams, whether any enemy this jet knows of is on its tail, the one it fights or another.</summary>
        private bool AnyOnTail(World w, Aircraft me)
        {
            var c = BotNumbers.Now; bool was = _anyTail; _anyTail = false;
            foreach (var id in me.KnownContacts)
            {
                var e = See(w, id);
                if (e == null || !e.Alive) continue;
                Vector3 to = e.Position - me.Position;
                float behind = (SimMath.Angle(me.Forward, to) - SimMath.Angle(e.Forward, -to)) / MathF.PI;
                if (to.Length() < c.TailRange * (was ? 1.2f : 1f) && behind > (was ? c.TailOut : c.TailAt)) return _anyTail = true;
            }
            return false;
        }

        private float _soonUntil = -1f, _stale; private int _dropped = -1; private float _droppedUntil = -1f;
        /// <summary>The one about to be in gun range behind us while we look at another (BotNumbers.TailSoon).</summary>
        private Aircraft Soon(World w, Aircraft me, Aircraft target, BotNumbers c)
        {
            float reach = WeaponDefs.Gun.FarRange;
            Vector3 mine = target.Position - me.Position; float dt = mine.Length(), off = SimMath.Angle(me.Forward, mine) * SimMath.Rad2Deg;
            if (dt < reach && off < c.SoonGive) { _chaser = -1; return null; }
            var was = _chaser >= 0 && w.Time < _soonUntil ? See(w, _chaser) : null;
            if (was != null && was.Alive) return was;
            _chaser = -1; Aircraft worst = null; float soonest = c.TailSoon;
            foreach (var id in me.KnownContacts)
            {
                var e = See(w, id);
                if (e == null || !e.Alive || e.Id == target.Id) continue;
                Vector3 to = e.Position - me.Position; float d = Math.Max(to.Length(), 1f);
                if (SimMath.Angle(e.Forward, -to) * SimMath.Rad2Deg > c.SoonNose || SimMath.Angle(me.Forward, to) * SimMath.Rad2Deg < c.SoonOff) continue;
                float closing = Vector3.Dot(me.Velocity - e.Velocity, to) / d, t = d <= reach ? 0f : closing > 5f ? (d - reach) / closing : 99f;
                if (t <= soonest) { soonest = t; worst = e; }
            }
            if (worst != null) { _chaser = worst.Id; _soonUntil = w.Time + c.SoonHold; }
            return worst;
        }

        /// <summary>A chase that isn't closing: the one we point at without reaching it is let go for a while (BotNumbers.ChaseMost).</summary>
        private void WatchChase(World w, Aircraft me, Aircraft target)
        {
            var c = _against ?? _numbers;
            if (c.ChaseMost <= 0f || target == null) return;
            Vector3 to = target.Position - me.Position; float d = Math.Max(to.Length(), 1f);
            bool vain = d > WeaponDefs.Gun.FarRange && d < 2500f && SimMath.Angle(me.Forward, to) < 0.6f && SimMath.Angle(target.Forward, -to) > 1f && Vector3.Dot(me.Velocity - target.Velocity, to) / d < 15f;
            _stale = vain ? _stale + SimConfig.Dt : Math.Max(0f, _stale - 2f * SimConfig.Dt);
            if (_stale < c.ChaseMost) return;
            _stale = 0f; _dropped = target.Id; _droppedUntil = w.Time + 8f;
        }

        private float _chasedFor, _backUntil = -1f;

        /// <summary>
        /// Chased round and round with the range not changing is a slow loss, and the energy we have over them does nothing. A pilot
        /// with room behind spends it in one hard turn back into them: a fresh pass, nose to nose.
        /// </summary>
        private bool TurnBack(World w, Aircraft me, Aircraft target, float d, Vector3 dir, float closing, float offNose, ref float speed, ref bool burner, ref float maxG, out Vector3 way)
        {
            var c = BotNumbers.Now;
            way = me.Forward;
            if (c.BackAfter <= 0f) return false;
            if (w.Time >= _backUntil)
            {
                bool chased = SimMath.Angle(target.Forward, -dir) < 0.7f && offNose > 1.4f && Math.Abs(closing) < 120f && d < c.BackFar;
                _chasedFor = chased ? _chasedFor + SimConfig.Dt : Math.Max(0f, _chasedFor - 2f * SimConfig.Dt);
                if (_chasedFor < c.BackAfter || d < c.BackNear || me.EnergyHeight - target.EnergyHeight < c.BackEnergy
                    || me.Speed < me.BestTurnSpeed * c.BackSpeed || Autopilot.Room(w, me) < 1000f) return false;
                _backUntil = w.Time + 15f; _chasedFor = 0f;
            }
            if (offNose < c.BackNose * SimMath.Deg2Rad || d < 600f) { _backUntil = -1f; return false; }
            speed = me.BestTurnSpeed; burner = me.Speed < speed * 0.8f; maxG = me.Body.Fbw.MaxG;
            _over = c.BackOver > 0.5f && _dark < c.DarkMost;
            way = SimMath.SafeNormalize(dir + new Vector3(0f, c.BackUp, 0f), dir);
            return true;
        }

        private bool _planning;

        /// <summary>Rules to build the advantage, the look-ahead to use it: only once we are this far ahead in angles (BotNumbers.PlanEdge), until well behind that again.</summary>
        private bool PlansNow(Aircraft me, Aircraft target, Vector3 dir, float offNose)
        {
            var c = BotNumbers.Now;
            if (c.PlanEdge <= -1f) return true;
            float ahead = (SimMath.Angle(target.Forward, -dir) - offNose) / MathF.PI;
            float fast = me.Speed / me.BestTurnSpeed;
            return _planning = ahead > c.PlanEdge - (_planning ? 0.15f : 0f) && fast > c.PlanFast - (_planning ? 0.15f : 0f);
        }

        /// <summary>Whose nose is nearer whom. None: out of range, or the gun is nearly on, which is shooting.</summary>
        private Man Situation(Aircraft me, Aircraft target, float d, Vector3 dir, Vector3 lead, float offNose)
        {
            var c = BotNumbers.Now;
            float leadOff = SimMath.Angle(me.Forward, lead) * SimMath.Rad2Deg;
            if (leadOff < c.DeepCone && leadOff > 2f && d < c.DeepRange && me.Speed > me.BestTurnSpeed * c.DeepFloor && _dark < c.DarkMost)
                _over = true;
            if (d > c.ManRange || leadOff < c.ManShot && d < 1600f) return Man.None;
            float ahead = (SimMath.Angle(target.Forward, -dir) - offNose) / MathF.PI;
            return ahead > c.OffAt ? Man.Off : ahead < -c.DefAt ? Man.Def : Man.Even;
        }

        /// <summary>Their gun is coming on: roll the lift out of the plane they are tracking in and pull, so the lead they hold is wrong.</summary>
        private bool GunsDefence(World w, Aircraft me, Aircraft target, float d, Vector3 dir, Vector3 lead, out Vector3 way)
        {
            var c = BotNumbers.Now;
            way = me.Forward;
            if (c.GunsDCone <= 0f || d > c.GunsDRange) { _dodgeUntil = -1f; return false; }
            if (SimMath.Angle(me.Forward, lead) < c.GunsDPress * SimMath.Deg2Rad) return false; // ours is as near: shoot
            if (w.Time >= _dodgeUntil)
            {
                if (SimMath.Angle(target.Forward, Gunnery.Aim(target, me, out _)) > c.GunsDCone * SimMath.Deg2Rad) return false;
                // Each new dodge rolls on from the lift as it is, down first (gravity helps), then the other way.
                Vector3 f = SimMath.SafeNormalize(me.Velocity, me.Forward), up = SimMath.SafeNormalize(me.Up - f * Vector3.Dot(me.Up, f), me.Up);
                Vector3 a = Vector3.Transform(up, Quaternion.CreateFromAxisAngle(f, c.GunsDRoll * SimMath.Deg2Rad)), b = Vector3.Transform(up, Quaternion.CreateFromAxisAngle(f, -c.GunsDRoll * SimMath.Deg2Rad));
                bool low = Autopilot.Room(w, me) < c.BotVerticalFloor;
                _dodge = (a.Y < b.Y) != low ? a : b;
                _dodgeUntil = w.Time + c.GunsDHold;
            }
            way = SimMath.SafeNormalize(me.Forward + _dodge * 2f, me.Forward);
            if (c.GunsDOver > 0f && me.Speed > me.BestTurnSpeed * c.GunsDOver && _dark < c.DarkMost && Vector3.Dot(me.Up, _dodge) > 0.5f) _over = true; // the wings are round: all the lift there is
            return true;
        }

        private Vector3 _duck; private float _duckUntil = -1f;
        /// <summary>In teams: guns defence against an enemy we are not fighting, whose gun comes on while we are busy with ours (TailDodge). Our own shot first.</summary>
        private bool DodgeOther(World w, Aircraft me, Aircraft target, Vector3 lead, out Vector3 way)
        {
            var c = BotNumbers.Now;
            way = me.Forward;
            if (!_team || c.TailDodge <= 0f || SimMath.Angle(me.Forward, lead) < c.TailDodgePress * SimMath.Deg2Rad) return false;
            if (w.Time >= _duckUntil)
            {
                Aircraft by = null;
                foreach (var id in me.KnownContacts)
                {
                    if (id == target.Id) continue;
                    var e = See(w, id);
                    if (e == null || !e.Alive || Vector3.Distance(e.Position, me.Position) > c.TailDodgeRange) continue;
                    if (SimMath.Angle(me.Forward, e.Position - me.Position) > 1f && SimMath.Angle(e.Forward, Gunnery.Aim(e, me, out _)) < c.TailDodge * SimMath.Deg2Rad) by = e;
                }
                if (by == null) return false;
                // Turn across its nose: of the pulls round the clock, the one that gives it the most angle, not toward the ground when low.
                Vector3 f = SimMath.SafeNormalize(me.Velocity, me.Forward), up = SimMath.SafeNormalize(me.Up - f * Vector3.Dot(me.Up, f), me.Up);
                Vector3 to = by.Position - me.Position, side = SimMath.SafeNormalize(to - f * Vector3.Dot(to, f), up);
                _duck = SimMath.SafeNormalize(side + up * 0.5f - Vector3.UnitY * (Autopilot.Room(w, me) < c.BotVerticalFloor ? -0.3f : 0.3f), up);
                _duckUntil = w.Time + c.TailDodgeHold;
            }
            way = SimMath.SafeNormalize(me.Forward + _duck * 2f, me.Forward);
            return true;
        }

        /// <summary>An extension inside the fight: slow, their nose well off us: unload, a little nose low, until the speed is back or their nose comes round.</summary>
        private bool Unload(World w, Aircraft me, Aircraft target, float d, Vector3 dir, Man man, ref float speed, ref bool burner, ref float maxG, out Vector3 way)
        {
            var c = BotNumbers.Now;
            way = me.Forward;
            float share = me.Speed / me.BestTurnSpeed;
            if (man == Man.None || SimMath.Angle(target.Forward, -dir) < c.UnloadNose * SimMath.Deg2Rad || Autopilot.Room(w, me) < c.BotVerticalFloor) { _unloading = false; return false; }
            if (share < c.UnloadBelow) _unloading = true;
            else if (share > Math.Max(c.UnloadUntil, c.UnloadBelow)) _unloading = false;
            if (!_unloading) return false;
            speed = 1000f; burner = true; maxG = Math.Min(maxG, c.UnloadG);
            way = SimMath.SafeNormalize(SimMath.SafeNormalize(SimMath.Flat(me.Forward), me.Forward) - Vector3.UnitY * c.UnloadDown, me.Forward);
            return true;
        }

        /// <summary>They are behind, close and closing: get slower than they are, so they slide out in front, and keep turning into them.</summary>
        private static bool Scissors(Aircraft target, float d, float closing, Man man, ref float speed, ref bool burner)
        {
            var c = BotNumbers.Now;
            if (man != Man.Def || d > c.ScissorRange || closing < 0f) return false;
            speed = target.Speed * c.ScissorSpeed; burner = false;
            return true;
        }

        /// <summary>The turn itself: where along their path to point, how far up or down to tilt it, how deep to pull and how fast to fly.</summary>
        private static Vector3 Maneuver(World w, Aircraft me, Aircraft target, float d, Vector3 dir, Vector3 aim, Man man, bool keepSpeed, ref float speed, ref bool burner, ref float maxG)
        {
            var c = BotNumbers.Now;
            float best = me.BestTurnSpeed, share = me.Speed / best;
            float Pick(float off, float even, float def) => man == Man.Off ? off : man == Man.Def ? def : even;
            float hold = Pick(c.SpeedOff, c.SpeedEven, c.SpeedDef);
            if (!keepSpeed && hold > 0f && !(speed < best * 0.99f)) { speed = best * hold; burner = me.Speed < speed * c.BurnAt || burner && me.Speed < speed; }
            float pull = Pick(c.PullOff, c.PullEven, c.PullDef);
            if (pull < 1f) maxG = Math.Min(maxG, Math.Max(1.2f, pull * Math.Min(me.Body.Fbw.MaxG, Autopilot.LiftG(me, me.Body.WorkAlpha))));
            float along = Pick(c.PursueOff, c.PursueEven, c.PursueDef);
            if (along != 0f) aim = SimMath.SafeNormalize(aim + target.Velocity * (along / Math.Max(d, 200f)), aim);
            float up = Pick(c.UpOff, c.UpEven, c.UpDef) + Pick(c.UpFastOff, c.UpFastEven, c.UpFastDef) * (share - 1f);
            if (up < 0f && Autopilot.Room(w, me) < c.BotVerticalFloor) up = 0f;
            if (up != 0f) aim = SimMath.SafeNormalize(aim + new Vector3(0f, SimMath.Clamp(up, -1.5f, 1.5f), 0f), aim);
            return aim;
        }
    }
}
