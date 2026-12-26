using System;
using System.Numerics;

namespace AllTheCircles.Sim
{
    /// <summary>
    /// Attack and defend (<see cref="World.Airfield"/>). An attacker flies in low or high, shoots missiles at the field, makes gun runs
    /// on it and turns back for more; one in three escorts them, taking on defenders from further out. A defender waits
    /// between the field and the attackers, meets the one nearest the field and isn't drawn far from it.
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
        private bool _outbound = true;
        private float _fieldShare = 1f, _alarmUntil;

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
            return n < 2 ? _tacticOffset / 6000f : 2f * Place(w, me) / (n - 1) - 1f;
        }

        /// <summary>Of three or more attackers one in three goes for defenders first and the field second; the others, and any pair, strike.</summary>
        private static bool Escort(World w, Aircraft me) => w.AliveCount(me.Team) > 2 && Place(w, me) % 3 == 1;

        /// <summary>
        /// The defender worth leaving the field for: any near one for an escort, for a striker only one close by with its nose
        /// coming onto it. A striker that has fought a while without settling it goes back to the field.
        /// </summary>
        private Aircraft AttackersFoe(World w, Aircraft me, Aircraft foe)
        {
            if (foe == null) { _engaged = false; return null; }
            Vector3 to = me.Position - foe.Position;
            float d = to.Length();
            bool noseOn = SimMath.Angle(foe.Forward, to) < SimConfig.BotFieldThreatAngle * SimMath.Deg2Rad;
            bool escort = Escort(w, me);
            float range = escort ? SimConfig.MergeRange : SimConfig.BotFieldThreat;
            if (_engaged)
            {
                bool gone = d > range * 1.3f;
                bool stale = !escort && w.Time - _engagedAt > SimConfig.BotFieldFight && !noseOn;
                if (!gone && !stale) return foe;
                _engaged = false;
                _pass = Pass.In;
                if (stale) _ignoreUntil = w.Time + SimConfig.BotFieldFight;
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
            return _striking = d < SimConfig.BotFieldJoin * (_striking ? 1.5f : 1f);
        }

        /// <summary>In to the field, missiles, a dive on it with the gun, out past it, and round again.</summary>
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
            speed = Escort(w, me) ? SimConfig.BotFieldEscortSpeed : SimConfig.BotFieldSpeed;
            burner = me.Speed < me.BestTurnSpeed; // out of a slow fight: dry power alone never gets the speed back
            maxG = 6f;

            if (_pass == Pass.Out)
            {
                if (ground < SimConfig.BotFieldTurnBack) return Transit(w, me, SimMath.SafeNormalize(SimMath.Flat(me.Velocity), me.Forward), _low, 0f);
                _pass = Pass.In;
            }

            bool clear = d < WeaponDefs.Lock.Range && ClearLine(w, me.Position, field.AimPoint);
            if (clear) ShootField(w, me, ref input);
            float off = SimMath.Angle(me.Forward, to);
            if (_pass == Pass.In)
            {
                if (ground < SimConfig.BotFieldDive)
                {
                    if (clear && off < 0.5f) _pass = Pass.Dive;
                    else if (ground < SimConfig.BotFieldDive * 0.6f) _pass = Pass.Out; // never got the nose on it: go round
                }
            }
            if (_pass == Pass.Dive)
            {
                Vector3 lead = Gunnery.Aim(me.Position + me.Forward * 8f, me.Velocity, field.AimPoint, Vector3.Zero, Vector3.Zero, out float tof);
                if (Autopilot.PulloutMargin(w, me) < SimConfig.BotFieldClearance || off > 0.8f) _pass = Pass.Out;
                else
                {
                    Wobble(w);
                    float nose = SimMath.Angle(me.Forward, lead);
                    bool on = Style.Guns && clear && tof < WeaponDefs.Gun.Lifetime && nose < MathF.Atan(field.Radius * 0.6f / d);
                    _gunOn = on ? _gunOn + dt : 0f;
                    input.FireGun = on && _gunOn >= Level.GunDelay;
                    maxG = 9f;
                    _diving = true;
                    return SimMath.SafeNormalize(lead + me.Right * _aimYaw * 0.3f + me.Up * _aimPitch * 0.3f, lead);
                }
            }
            if (clear && d < SimConfig.BotFieldShot && me.Missiles > 0) return Vector3.Normalize(to); // the nose on it for the lock
            // The way in: off to one side until the last few km, and down to the dive's height as it nears.
            float aside = _lane.Value * SimConfig.BotFieldFlank * SimMath.Clamp01((ground - 5000f) / 8000f);
            return Transit(w, me, flat + SimMath.Yaw(way, MathF.PI * 0.5f) * aside, _low, ground);
        }

        /// <summary>Level flight on the way in or out: a low one under the ground radar where the land allows, a high one down a slope to the dive's height.</summary>
        private static Vector3 Transit(World w, Aircraft me, Vector3 heading, bool low, float left)
        {
            if (!low) return Autopilot.HoldHeight(w, me, heading, SimConfig.BotFieldHeight + Math.Clamp((left - SimConfig.BotFieldDive) * 0.25f, 0f, 3000f));
            return Autopilot.HoldAltitude(w, me, heading, SimConfig.SweepFloor - 300f);
        }

        private void ShootField(World w, Aircraft me, ref ControlInput input)
        {
            var field = w.Airfield;
            // Some are kept for the defenders, while there are any.
            int keep = w.AliveCount(w.DefendingTeam) > 0 ? SimConfig.BotFieldKeep : 0;
            if (!Style.Missiles || me.Missiles <= keep || me.LockTargetId != field.Id || !me.LockInRange || me.LockProgress < 1f
                || Vector3.Distance(me.Position, field.Position) > SimConfig.BotFieldShot || w.ShotBlocker(me) != null) { _fireAt = 0f; return; }
            if (_fireAt <= 0f) _fireAt = w.Time + _rng.Range(0.2f, 1f) * Level.MissileThink;
            float coming = 0f;
            foreach (var m in w.Missiles) if (m.Alive && m.Homing(field.Id)) coming += GroundDefs.Airfield.MissileDamage;
            if (w.Time < _fireAt || coming >= field.Health) return;
            input.FireMissile = true;
            _fireAt = 0f;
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

        /// <summary>
        /// The attacker a defender goes for: the one nearest the field, or nearest itself, one flying at the field before one
        /// flying off, and one no teammate is nearer to. One far from the field is left alone unless it is on top of us.
        /// </summary>
        private Aircraft DefendersFoe(World w, Aircraft me)
        {
            Vector3 field = w.Airfield.Position;
            Aircraft best = null;
            float bestScore = float.MaxValue;
            // The base being hit says where they are, as its smoke and their tracers do to a person.
            if (w.Airfield.Share < _fieldShare) _alarmUntil = w.Time + SimConfig.BotFieldAlarm;
            _fieldShare = w.Airfield.Share;
            foreach (var t in w.Aircraft)
            {
                if (!t.Alive || t.Team == me.Team) continue;
                Vector3 toField = field - t.Position;
                if (!me.KnownContacts.Contains(t.Id) && (w.Time > _alarmUntil || toField.Length() > SimConfig.BotFieldSeen)) continue;
                int id = t.Id;
                float d = Vector3.Distance(me.Position, t.Position);
                if (toField.Length() > SimConfig.BotFieldLeash && d > SimConfig.VisualRange) continue;
                float score = d + toField.Length() * SimConfig.BotFieldGuard;
                if (SimMath.Angle(t.Forward, toField) < 0.5f) score *= 0.7f;
                foreach (var a in w.Aircraft)
                    if (a != me && a.Alive && a.Team == me.Team && Vector3.Distance(a.Position, t.Position) < d) score *= 1.3f;
                if (id == me.LockTargetId) score *= 0.75f;
                if (score < bestScore) { bestScore = score; best = t; }
            }
            return best;
        }

        /// <summary>Nobody to fight yet: out to meet one we see coming, else to and fro between the field and where they should be, the nose on them all the way out.</summary>
        private Vector3 Guard(World w, Aircraft me, Aircraft target, ref float speed, ref bool burner)
        {
            burner = me.Speed < me.BestTurnSpeed;
            Vector3 field = SimMath.Flat(w.Airfield.Position), at = SimMath.Flat(me.Position);
            if (target != null)
            {
                speed = SimConfig.BotFieldSpeed;
                return Autopilot.HoldAltitude(w, me, SimMath.Flat(target.Position + target.Velocity * 5f) - at, target.Altitude);
            }
            Vector3 toward = SimMath.SafeNormalize(EnemyGuess(w, me, null) - field, me.Forward);
            float side = Place(w, me) % 2 == 1 ? 0.5f : -0.5f; // two posts, so two pairs of eyes
            if (w.AliveCount(me.Team) < 2) side = 0f;
            float reach = Vector3.Dot(at - field, SimMath.Yaw(toward, side));
            if (reach > SimConfig.BotFieldPost) _outbound = false;
            else if (reach < SimConfig.BotFieldPost * 0.25f) _outbound = true;
            Vector3 post = field + SimMath.Yaw(toward, side) * SimConfig.BotFieldPost * (_outbound ? 1.6f : -0.4f);
            return Autopilot.HoldHeight(w, me, post - at, SimConfig.BotFieldPostHeight);
        }
    }
}
