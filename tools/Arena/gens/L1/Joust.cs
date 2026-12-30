using System;
using System.Numerics;
using AllTheCircles.Sim;

namespace AllTheCircles.Gens.L1
{
    /// <summary>
    /// Nose to nose with both guns coming on, whoever only aims trades hits evenly: half the fights of bots that did ended there, on the
    /// toss of a coin. What to do instead, by <see cref="Cfg.Joust"/>.
    /// </summary>
    public sealed partial class BotBrain
    {
        private float _joustFrom = -1f; private Vector3 _joustWay;

        private bool Joust(World w, Aircraft me, Aircraft target, float d, Vector3 dir, Vector3 f, ref bool shot, ref float maxG, ref bool burner, ref float speed, out Vector3 away)
        {
            var c = Cfg.Now;
            away = f;
            float closing = Vector3.Dot(me.Velocity - target.Velocity, dir);
            bool on = d < c.JoustFar && d > c.JoustNear && closing > 250f && SimMath.Angle(target.Forward, -dir) < c.JoustCone * SimMath.Deg2Rad
                && me.Health < target.Health + c.JoustAhead * me.Def.Health;
            if (!on) { _joustFrom = -1f; return false; }
            Vector3 up = SimMath.SafeNormalize(me.Up - f * Vector3.Dot(me.Up, f), me.Up);
            if (_joustFrom < 0f) { _joustFrom = w.Time; _joustWay = up; }
            float t = w.Time - _joustFrom;
            switch ((int)c.Joust)
            {
                case 1: shot = false; return false;                       // the look ahead decides, not the aim
                case 2: break;                                            // out of their sights, the way the wings lie, until past JoustNear
                case 3: if (t % (2f * c.JoustHold) >= c.JoustHold) return false; break;      // pull and aim in turns
                case 4: if (t % (2f * c.JoustHold) < c.JoustHold) return false; break;       // aim first
                case 5:                                                   // one way, then the other
                    up = Vector3.Transform(_joustWay, Quaternion.CreateFromAxisAngle(f, (int)(t / c.JoustHold) % 2 * MathF.PI)); break;
            }
            maxG = me.Body.Fbw.MaxG * c.JoustPull; burner = me.Speed < me.BestTurnSpeed; speed = burner ? 1000f : me.BestTurnSpeed * 1.05f;
            _over = _brake = false;
            away = SimMath.SafeNormalize(up + f * 0.3f, up);
            return true;
        }
    }

    public sealed partial class Cfg
    {
        // The hands while the gun is nearly on (Autopilot.Steer): as elsewhere, but with numbers of their own. ShotGain 0: the same ones.
        public float ShotGain = 0f;      // 1/s: turn rate asked per radian of nose error
        public float ShotRoll = 3.3f;    // 1/s: the same for the bank
        public float ShotAhead = 0.54f;  // s: how far the aim is led by the speed at which it moves
        public float ShotBankTime = 0.5f, ShotBank = 0.6f, ShotRollFrom = 1.5f, ShotRollFull = 6f; // s, rad, deg, deg: small errors to a side
        public float Joust = 0f;         // 0: aim and nothing else
        public float JoustFar = 1300f, JoustNear = 300f; // m
        public float JoustCone = 12f;    // deg: their nose this near us
        public float JoustHold = 0.4f;   // s
        public float JoustPull = 1f;     // share of the g limit
        public float JoustAhead = 9f;    // share of full health: ahead by more than this, take the trade
    }
}
