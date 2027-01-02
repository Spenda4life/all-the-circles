using System;
using System.Numerics;
using AllTheCircles.Sim;

namespace AllTheCircles.Gens.P12
{
    public sealed partial class Cfg
    {
        // Facing an attacker (FaceUp.cs): one that comes at us from the side or behind is turned into early enough to have the nose on it as it comes into gun range, whoever we were after.
        public float FaceMargin = 0f;     // x the time the turn takes: begun when they are that far from gun range; 0: never
        public float FaceFar = 4000f;     // m: not for one farther than this
        public float FaceCone = 20f;      // deg: their nose this near us
        public float FaceOff = 50f;       // deg: our nose at least this far off them
        public float FaceRate = 20f;      // deg/s the turn is counted at
        public float FaceReach = 650f;    // m: their gun range
        public float FaceOn = 20f;        // deg: nose this near them, the turn is done
        public float FaceKeep = 3f;       // s it stays the one we fight then
        public float FaceOver = 0.7f;     // limiter off while faster than this x the best turn speed (9: never)
        public float FacePress = 12f;     // deg: not with our own gun this near the lead on one in range
        public float FaceLost = 0f;       // 1: also when it is too late already
    }

    public sealed partial class BotBrain
    {
        private int _faceFoe = -1; private float _faceUntil = -1f, _faceKept = -1f; private bool _facing;

        /// <summary>The attacker to turn into, null for none. Kept until the nose is on it, and FaceKeep s more.</summary>
        private Aircraft Attacker(World w, Aircraft me, Aircraft target)
        {
            var c = _against ?? Cfg.Now ?? Cfg; _facing = false;
            if (c.FaceMargin <= 0f) return null;
            var old = _faceFoe >= 0 ? See(w, _faceFoe) : null;
            if (old != null && old.Alive)
            {
                if (w.Time < _faceKept) return old;
                float off = SimMath.Angle(me.Forward, old.Position - me.Position), his = SimMath.Angle(old.Forward, me.Position - old.Position);
                if (w.Time < _faceUntil && his < 1.2f) { if (off > c.FaceOn * SimMath.Deg2Rad) { _facing = true; return old; } _faceKept = w.Time + c.FaceKeep; _faceUntil = -1f; return old; }
            }
            _faceFoe = -1;
            if (target != null && Vector3.Distance(me.Position, target.Position) < c.GunRange && SimMath.Angle(me.Forward, Lead(me, target, out _)) < c.FacePress * SimMath.Deg2Rad) return null;
            float soonest = float.MaxValue; Aircraft best = null;
            foreach (var id in me.KnownContacts)
            {
                var e = See(w, id); if (e == null || !e.Alive) continue;
                Vector3 to = e.Position - me.Position; float d = Math.Max(to.Length(), 1f), off = SimMath.Angle(me.Forward, to) * SimMath.Rad2Deg;
                if (d > c.FaceFar || off < c.FaceOff || SimMath.Angle(e.Forward, -to) > c.FaceCone * SimMath.Deg2Rad) continue;
                float t = (d - c.FaceReach) / Math.Max(Vector3.Dot(me.Velocity - e.Velocity, to) / d + 60f, 30f), turn = (off - c.FaceOn) / c.FaceRate;
                if (t > turn * c.FaceMargin || c.FaceLost < 0.5f && t < turn * 0.4f || t > soonest) continue;
                soonest = t; best = e;
            }
            if (best == null) return null;
            _faceFoe = best.Id; _faceUntil = w.Time + 10f; _facing = true; return best;
        }
    }
}
