using System;
using System.Numerics;
using AllTheCircles.Sim;

namespace AllTheCircles.Gens.P12
{
    public sealed partial class Cfg
    {
        // First nose on (NoseOn.cs): at the pass the jet with the tight turn spends its speed on one turn with the limiter off, one circle, and has its nose back on first.
        public float NoseFor = 0f;        // s after a pass it may last; 0: never
        public float NosePass = 1200f;    // m: a pass is one that came this near
        public float NoseLead = 0f;       // s before the pass it may begin
        public float NoseFloor = 0.7f;    // x best turn speed: slower than this, no limiter off
        public float NoseUp = 0f;         // deg the turn is tilted up (below 0: down), for a smaller circle over the ground
        public float NoseWay = 1f;        // 1: against the way they turn (one circle), -1: with them, 0: whichever way they are nearer
        public float NoseEnd = 30f;       // deg: the nose this near them, the look ahead takes it
        public float NoseFast = 0f;       // x best turn speed: only when faster than this at the pass
        public float NoseEvery = 15f;     // s between two
        public float NoseOver = 1f;       // 0: the limiter stays on, a full pull the other way round and no more
        public float NoseRoom = 900f;     // m of height needed for a turn tilted down
    }

    public sealed partial class BotBrain
    {
        private float _noseUntil = -1f, _noseNext, _noseSide, _noseClosing; private int _noseFoe = -1; private Vector3 _noseAxis;

        private bool NoseOn(World w, Aircraft me, Aircraft foe, float d, Vector3 dir, float closing, float best, out Vector3 way)
        {
            var c = Cfg.Now; way = dir;
            if (_noseFoe != foe.Id) { _noseFoe = foe.Id; _noseUntil = -1f; _noseClosing = 0f; }
            float was = _noseClosing; _noseClosing = closing;
            Vector3 f = SimMath.SafeNormalize(me.Velocity, me.Forward);
            if (w.Time >= _noseUntil)
            {
                bool facing = Vector3.Dot(f, foe.Forward) < -0.3f;
                bool now = c.NoseLead > 0f ? closing > 100f && d / closing < c.NoseLead && Vector3.Dot(f, dir) > 0f : was > 0f && closing <= 0f;
                if (!now || !facing || d > c.NosePass || w.Time < _noseNext || me.Speed < best * Math.Max(c.NoseFast, c.NoseOver > 0f ? c.NoseFloor : 0f)) return false;
                Vector3 right = SimMath.SafeNormalize(Vector3.Cross(SimMath.Up, f), me.Right), up = Vector3.Cross(f, right);
                float theirs = Vector3.Dot(foe.Acceleration, right); // where they pull, seen from our seat: to go the same way in space is one circle
                _noseSide = c.NoseWay != 0f && Math.Abs(theirs) > 15f ? Math.Sign(theirs * c.NoseWay) : Vector3.Dot(dir, right) >= 0f ? 1f : -1f;
                float tilt = (c.NoseUp < 0f && Autopilot.Room(w, me) < c.NoseRoom ? 0f : c.NoseUp) * SimMath.Deg2Rad;
                _noseAxis = Vector3.Cross(f, right * (_noseSide * MathF.Cos(tilt)) + up * MathF.Sin(tilt));
                _noseUntil = w.Time + c.NoseFor; _noseNext = w.Time + c.NoseEvery;
            }
            if (SimMath.Angle(me.Forward, dir) < c.NoseEnd * SimMath.Deg2Rad && closing > 0f && w.Time > _noseNext - c.NoseEvery + 1f + c.NoseLead) { _noseUntil = -1f; return false; }
            Vector3 turn = Vector3.Cross(_noseAxis, f);
            way = SimMath.SafeNormalize(turn + f * 0.3f, turn);
            return true;
        }
    }
}
