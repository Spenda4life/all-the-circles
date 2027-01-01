using System;
using System.Collections.Generic;
using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// Attack and defend (<see cref="World.Airfield"/>). An attacker flies in low or high, bombs the field on its way over, makes gun runs
    /// on it and turns back for more; one in three escorts them, taking on defenders from further out. A defender circles
    /// over the field until its team's radar shows an attacker, takes one of its own, meets it and runs it down if it gets past.
    /// </summary>
    public sealed partial class BotBrain
    {
        private enum Pass { In, Dive, Out }
        private Pass _pass;
        /// <summary>This tick flies the last of a gun run: the only time a bot flies at the ground on purpose, on its own pull-out check.</summary>
        private bool _diving;
        private bool _engaged, _striking, _low;
        private float? _lane;
        private float _engagedAt, _ignoreUntil;
        private float _fieldShare = 1f, _alarmUntil;
        private readonly Dictionary<int, (Vector3 Position, Vector3 Velocity, float Time)> _lastSeen = new(); // a defender's attackers, by id
        private Vector3? _lookAt; // where a defender that sees nobody should look for one

        private bool Attacking(World w, Aircraft me) => me.Team != w.DefendingTeam;

        /// <summary>Whom to fight, or null to fly the mission.</summary>
        private Aircraft AirfieldTarget(World w, Aircraft me, Aircraft nearest)
        {
            if (!Attacking(w, me)) return DefendersFoe(w, me);
            if (!Strikes(w, me)) return nearest; // a wingman in formation fights as in any match
            return AttackersFoe(w, me, nearest);
        }

        // ---------------------------------------------------------------- attacking

        /// <summary>This jet's place among its team's jets still flying: who does what follows from it, so there is always a first.</summary>
        private static int Place(World w, Aircraft me)
        {
            int before = 0;
            foreach (var a in w.Aircraft) if (a.Alive && a.Team == me.Team && a.Id < me.Id) before++;
            return before;
        }

        /// <summary>How far to the right of the straight way in it flies, in shares of the widest: teammates fan out in the order they start abreast; alone, its own.</summary>
        private float Lane(World w, Aircraft me)
        {
            int n = w.AliveCount(me.Team);
            if (n < 2) return _tacticOffset / 6000f;
            float wide = BotNumbers.Now.BotFieldAbreast > 0f ? Math.Min(1f, BotNumbers.Now.BotFieldAbreast * (n - 1) * 0.5f / BotNumbers.Now.BotFieldFlank) : 1f; // near enough to help each other
            return (2f * Place(w, me) / (n - 1) - 1f) * wide;
        }

        /// <summary>From <see cref="BotNumbers.BotFieldEscortFrom"/> attackers on, one in three goes for defenders first and the field second; the others strike.</summary>
        private static bool Escort(World w, Aircraft me) => w.AliveCount(me.Team) >= BotNumbers.Now.BotFieldEscortFrom && Place(w, me) % 3 == 1;

        /// <summary>
        /// The defender worth leaving the field for: any near one for an escort, for a striker only one close by with its nose
        /// coming onto it. A striker that has fought a while without settling it goes back to the field.
        /// </summary>
        private Aircraft AttackersFoe(World w, Aircraft me, Aircraft foe)
        {
            if (foe == null) { _engaged = false; return null; }
            Vector3 to = me.Position - foe.Position;
            float d = to.Length();
            bool noseOn = SimMath.Angle(foe.Forward, to) < BotNumbers.Now.BotFieldThreatAngle * SimMath.Deg2Rad;
            bool escort = Escort(w, me);
            if (BotNumbers.Now.BotFieldPress > 0f)
            {
                // Near the field its bomb comes first, as long as the team's bombs can still finish it; once its own is gone, the defenders.
                if (me.Bombs == 0) escort = true;
                else if (!escort && !_engaged && SimMath.Flat(w.Airfield.Position - me.Position).Length() < BotNumbers.Now.BotFieldPress && BombsEnough(w, me)) return null;
            }
            float range = escort ? BotNumbers.Now.MergeRange : BotNumbers.Now.BotFieldThreat;
            if (_engaged)
            {
                bool gone = d > range * 1.3f;
                bool stale = !escort && w.Time - _engagedAt > BotNumbers.Now.BotFieldFight && !noseOn;
                if (!gone && !stale) return foe;
                _engaged = false;
                _pass = Pass.In;
                if (stale) _ignoreUntil = w.Time + BotNumbers.Now.BotFieldFight;
                return null;
            }
            // In the dive the field comes first.
            if (_pass == Pass.Dive || d > range || !escort && (!noseOn || w.Time < _ignoreUntil)) return null;
            _engaged = true;
            _engagedAt = w.Time;
            return foe;
        }

        /// <summary>Whether this attacker goes for the field: a person's wingman only once their leader is near it.</summary>
        private bool Strikes(World w, Aircraft me)
        {
            var leader = me.LeaderId >= 0 ? w.Get(me.LeaderId) : null;
            if (leader == null || !leader.Alive) return true;
            float d = SimMath.Flat(leader.Position - w.Airfield.Position).Length();
            return _striking = d < BotNumbers.Now.BotFieldJoin * (_striking ? 1.5f : 1f);
        }

        /// <summary>In to the field, a dive on it with the gun and at the end its bomb, out past it, and round again.</summary>
        private Vector3 Strike(World w, Aircraft me, float dt, ref ControlInput input, ref float speed, ref bool burner, ref float maxG)
        {
            var field = w.Airfield;
            Vector3 to = field.AimPoint - me.Position, flat = SimMath.Flat(to);
            float d = to.Length(), ground = flat.Length();
            Vector3 way = SimMath.SafeNormalize(flat, me.Forward);
            if (_lane == null)
            {
                // Settled at the start, so nobody swaps as the team thins.
                _lane = Lane(w, me);
                _low = w.AliveCount(me.Team) < 2 ? _tacticOffset > 0f : Place(w, me) % 2 == 0;
            }
            input.Designated = field.Id + 1;
            speed = Escort(w, me) ? BotNumbers.Now.BotFieldEscortSpeed : BotNumbers.Now.BotFieldSpeed;
            burner = me.Speed < me.BestTurnSpeed; // out of a slow fight: dry power alone never gets the speed back
            maxG = 6f;

            if (_pass == Pass.Out)
            {
                // A fast jet's pull-out starts just before its bomb would reach the field: let it go as the mark crosses.
                if (ground < BotNumbers.Now.BotFieldDive && WantsBomb(w, me) && Bombing.Impact(w, me, out Vector3 mark, out _)
                    && SimMath.Flat(field.Position - mark).Length() < BotNumbers.Now.BotFieldBombError) input.FireMissile = true;
                if (ground < BotNumbers.Now.BotFieldTurnBack) return Transit(w, me, SimMath.SafeNormalize(SimMath.Flat(me.Velocity), me.Forward), _low, 0f);
                _pass = Pass.In;
            }

            bool clear = d < WeaponDefs.Lock.Range && ClearLine(w, me.Position, field.AimPoint);
            Vector3 at = default;
            bool bomb = _pass != Pass.Out && ground < BotNumbers.Now.BotFieldDive && WantsBomb(w, me) && Bombing.Impact(w, me, out at, out _);
            Vector3 miss = bomb ? SimMath.Flat(field.Position - at) : Vector3.Zero;
            if (bomb && miss.Length() < BotNumbers.Now.BotFieldBombError) input.FireMissile = true;
            float off = SimMath.Angle(me.Forward, to);
            if (_pass == Pass.In)
            {
                if (ground < BotNumbers.Now.BotFieldDive)
                {
                    if (clear && off < 0.5f) _pass = Pass.Dive;
                    else if (ground < BotNumbers.Now.BotFieldDive * 0.6f) _pass = Pass.Out; // never got the nose on it: go round
                }
            }
            if (_pass == Pass.Dive)
            {
                Vector3 lead = Gunnery.Aim(me.Position + me.Forward * 8f, me.Velocity, field.AimPoint, Vector3.Zero, Vector3.Zero, out float tof);
                if (Autopilot.PulloutMargin(w, me) < BotNumbers.Now.BotFieldClearance || off > 0.8f) _pass = Pass.Out;
                else
                {
                    maxG = 9f;
                    _diving = true;
                    if (bomb && ground < BotNumbers.Now.BotFieldBombDive)
                    {
                        _gunOn = 0f;
                        return SimMath.SafeNormalize(to + miss * Math.Min(1f, 600f / Math.Max(miss.Length(), 1f)), way);
                    }
                    Wobble(w);
                    float nose = SimMath.Angle(me.Forward, lead);
                    bool on = Style.Guns && clear && tof < WeaponDefs.Gun.Lifetime && nose < MathF.Atan(field.Radius * 0.6f / d);
                    _gunOn = on ? _gunOn + dt : 0f;
                    input.FireGun = on && _gunOn >= Level.GunDelay;
                    return SimMath.SafeNormalize(lead + me.Right * _aimYaw * 0.3f + me.Up * _aimPitch * 0.3f, lead);
                }
            }
            // The way in: off to one side until the last few km, and down to the dive's height as it nears.
            float aside = _lane.Value * BotNumbers.Now.BotFieldFlank * SimMath.Clamp01((ground - 5000f) / 8000f);
            return Transit(w, me, flat + SimMath.Yaw(way, MathF.PI * 0.5f) * aside, _low, ground);
        }

        /// <summary>Level flight on the way in or out: a low one under the ground radar where the land allows, a high one down a slope to the dive's height.</summary>
        private static Vector3 Transit(World w, Aircraft me, Vector3 heading, bool low, float left)
        {
            if (!low) return Autopilot.HoldHeight(w, me, heading, BotNumbers.Now.BotFieldHeight + Math.Clamp((left - BotNumbers.Now.BotFieldDive) * 0.25f, 0f, 3000f));
            return Autopilot.HoldAltitude(w, me, heading, SimConfig.SweepFloor - 300f);
        }

        /// <summary>It has a bomb, and the field needs more than the bombs already falling on it.</summary>
        private static bool WantsBomb(World w, Aircraft me)
        {
            if (me.Bombs <= 0 || me.MissileCooldown > 0f) return false;
            return Falling(w) < w.Airfield.Health;
        }

        /// <summary>The damage the bombs now falling on the field will do.</summary>
        private static float Falling(World w)
        {
            float coming = 0f;
            foreach (var m in w.Missiles) if (m.Alive && m.IsBomb && m.TargetId == w.Airfield.Id) coming += GroundDefs.Airfield.BombDamage;
            return coming;
        }

        /// <summary>The bombs its team still carries, with those falling, would destroy what is left of the field.</summary>
        private static bool BombsEnough(World w, Aircraft me)
        {
            int bombs = 0;
            foreach (var a in w.Aircraft) if (a.Alive && a.Team == me.Team) bombs += a.Bombs;
            return Falling(w) + bombs * GroundDefs.Airfield.BombDamage >= w.Airfield.Health;
        }

        /// <summary>No ground in the way of a shot from here to there.</summary>
        private static bool ClearLine(World w, Vector3 from, Vector3 to)
        {
            Vector3 line = to - from;
            float length = line.Length();
            for (float s = 100f; s < length - AirfieldDef.HitRadius; s += 100f)
            {
                Vector3 p = from + line * (s / length);
                if (p.Y < w.Surface(p)) return false;
            }
            return true;
        }

        // ---------------------------------------------------------------- defending

        /// <summary>The attacker a defender goes for. With none to be seen, <see cref="_lookAt"/> is where to look for one, if anything says so.</summary>
        private Aircraft DefendersFoe(World w, Aircraft me)
        {
            Vector3 field = w.Airfield.Position;
            Aircraft best = null;
            float bestScore = float.MaxValue;
            _lookAt = null;
            if (w.Airfield.Share < _fieldShare) _alarmUntil = w.Time + BotNumbers.Now.BotFieldAlarm;
            _fieldShare = w.Airfield.Share;
            Aircraft mine = Mine(w, me);
            foreach (var t in w.Aircraft)
            {
                if (t.Team == me.Team) continue;
                if (!t.Alive) { _lastSeen.Remove(t.Id); continue; }
                bool seen = me.KnownContacts.Contains(t.Id);
                var look = See(w, t.Id);
                Vector3 at = look.Position, velocity = look.Velocity;
                if (seen) _lastSeen[t.Id] = (at, velocity, w.Time);
                else if (!Remembered(w, me, t.Id, out at, out velocity)) continue;
                Vector3 toField = field - at;
                float d = Vector3.Distance(me.Position, at);
                // An old mark counts from further out: it is only a place to look.
                if (toField.Length() > (seen ? BotNumbers.Now.BotFieldLeash : BotNumbers.Now.BotFieldLook) && d > SimConfig.VisualRange) continue;
                float score = d + toField.Length();
                if (SimMath.Angle(velocity, toField) < 0.5f) score *= 0.7f; // flying at the field
                if (seen && mine != null && t != mine) score *= BotNumbers.Now.BotFieldNotMine;
                if (t.Id == me.LockTargetId) score *= 0.75f;
                if (!seen) score *= 1.3f;
                if (score >= bestScore) continue;
                bestScore = score;
                best = seen ? look : null;
                _lookAt = seen ? null : at + velocity * Math.Min(d / 500f, 40f);
            }
            // The base was just hit and nobody is in sight: they are over it.
            if (best == null && _lookAt == null && w.Time < _alarmUntil) _lookAt = field;
            return best;
        }

        /// <summary>Where an attacker out of sight should be by now: from its last contact, or from the ground radar's blip if that is newer.</summary>
        private bool Remembered(World w, Aircraft me, int id, out Vector3 at, out Vector3 velocity)
        {
            at = velocity = Vector3.Zero;
            float age = float.MaxValue;
            if (_lastSeen.TryGetValue(id, out var last) && w.Time - last.Time < BotNumbers.Now.BotFieldMemory)
            {
                age = w.Time - last.Time;
                (at, velocity) = (last.Position, SimMath.Flat(last.Velocity));
            }
            if (w.Sweep[me.Team].TryGetValue(id, out var blip) && w.Time - blip.Time < Math.Min(age, SimConfig.SweepPeriod))
            {
                age = w.Time - blip.Time;
                (at, velocity) = (blip.Position + SimMath.Up * BotNumbers.Now.BotFieldPostHeight, blip.Heading * BotNumbers.Now.BotFieldSpeed);
            }
            if (age == float.MaxValue) return false;
            at += velocity * age;
            return true;
        }

        /// <summary>
        /// One each: the nearest pair of defender and attacker first, then the nearest of those left. Every defender reckons it
        /// from the team's one radar picture, so they agree without a word. Null: a spare, who helps whom it likes.
        /// </summary>
        private static Aircraft Mine(World w, Aircraft me)
        {
            var ours = new List<Aircraft>();
            var theirs = new List<Aircraft>();
            foreach (var a in w.Aircraft)
                if (!a.Alive) continue;
                else if (a.Team == me.Team) ours.Add(a);
                else if (me.KnownContacts.Contains(a.Id)) theirs.Add(a);
            while (ours.Count > 0 && theirs.Count > 0)
            {
                Aircraft one = null, foe = null;
                float nearest = float.MaxValue;
                foreach (var o in ours)
                    foreach (var t in theirs)
                    {
                        float d = Vector3.Distance(o.Position, t.Position) * (o.LockTargetId == t.Id ? 0.7f : 1f); // no swapping back and forth
                        if (d < nearest) (nearest, one, foe) = (d, o, t);
                    }
                if (one == me) return foe;
                ours.Remove(one);
                theirs.Remove(foe);
            }
            return null;
        }

        /// <summary>
        /// An attacker that is past us, or never minded us, and flies on at the field isn't in a dogfight: round after it with all
        /// the pull there is, then full power. With a missile left the nose goes right on it, where lock builds fastest.
        /// </summary>
        private void RunDown(World w, Aircraft me, Aircraft t, ref Vector3 desired, ref float speed, ref bool burner, ref float maxG)
        {
            Vector3 to = t.Position - me.Position;
            float d = to.Length();
            if (d < BotNumbers.Now.BotFieldGunFight || SimMath.Angle(t.Forward, SimMath.Flat(w.Airfield.Position - t.Position)) > 0.6f
                || SimMath.Angle(t.Forward, -to) < 1.4f) return;
            Extending = false;
            _extendUntil = 0f;
            bool turning = SimMath.Angle(me.Forward, to) > 0.8f, missile = me.Missiles > 0 && d > 1100f;
            desired = SimMath.SafeNormalize(missile ? to : to + t.Velocity * Math.Min(d / 600f, 4f), me.Forward);
            maxG = 9f;
            speed = turning ? me.BestTurnSpeed * 1.1f : 1000f;
            burner = me.Speed < speed;
        }

        /// <summary>
        /// Nobody close enough to fight: out to meet one we see, else to where one should be by now, else a figure of eight over the
        /// field, so the radar looks every way in turn; teammates are spread evenly along it. Nobody knows which way they come
        /// from until something shows it, a bot no more than a person.
        /// </summary>
        private Vector3 Guard(World w, Aircraft me, Aircraft target, ref float speed, ref bool burner)
        {
            burner = me.Speed < me.BestTurnSpeed;
            Vector3 field = SimMath.Flat(w.Airfield.Position), at = SimMath.Flat(me.Position);
            if (target != null || _lookAt is { } place && Vector3.Distance(place, me.Position) > 1500f)
            {
                speed = BotNumbers.Now.BotFieldSpeed; // no faster: it would overshoot the turn after the pass
                if (target == null) return Autopilot.HoldHeight(w, me, SimMath.Flat(_lookAt.Value) - at, BotNumbers.Now.BotFieldPostHeight);
                return Autopilot.HoldAltitude(w, me, SimMath.Flat(target.Position + target.Velocity * 5f) - at, target.Altitude);
            }
            float reach = BotNumbers.Now.BotFieldLookout;
            float along = w.Time * speed / reach + 2f * MathF.PI * Place(w, me) / Math.Max(1, w.AliveCount(me.Team));
            Vector3 goal = field + new Vector3(MathF.Sin(along), 0f, MathF.Sin(2f * along) * 0.5f) * reach * 1.3f;
            return Autopilot.HoldHeight(w, me, goal - at, BotNumbers.Now.BotFieldPostHeight);
        }
    }
}
