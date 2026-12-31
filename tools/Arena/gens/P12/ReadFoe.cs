using System;
using System.Numerics;
using AllTheCircles.Sim;

namespace AllTheCircles.Gens.P12
{
    public sealed partial class Cfg
    {
        /// <summary>
        /// The numbers against an enemy that keeps its speed (Fast.x, by pairing, not in teams unless given there): this set with those on top; null: the same as ever.
        /// Read after the first turn (ReadFoe.cs): one that slowed is there to be pressed, one still fast has to be fought with energy.
        /// </summary>
        public Cfg Fast;
        public float ReadAt = 1f;         // x its best turn speed: this fast after the first pass, it is a fast one...
        public float ReadLess = 0.1f;     // ...until it is this much slower than that
        public float ReadAfter = 3f;      // s after the first pass the look is taken
        public float ReadOver = 1.5f;     // s its speed is averaged over
    }

    public sealed partial class BotBrain
    {
        private int _readFoe = -1; private float _readMet = -1f, _readSpeed; private bool _readFast;

        private bool FastFoe(World w, Aircraft me, Aircraft foe, float dt)
        {
            var c = Cfg.Now;
            if (_readFoe != foe.Id) { _readFoe = foe.Id; _readMet = -1f; _readFast = false; }
            Vector3 to = foe.Position - me.Position;
            if (_readMet < 0f) { if (to.Length() < 1500f && Vector3.Dot(me.Velocity - foe.Velocity, to) < 0f) _readMet = w.Time; else return false; }
            float now = foe.Speed / Math.Max(foe.BestTurnSpeed, 1f), t = w.Time - _readMet;
            _readSpeed = t < dt * 1.5f ? now : _readSpeed + (now - _readSpeed) * Math.Min(dt / Math.Max(c.ReadOver, dt), 1f);
            if (t < c.ReadAfter) return false;
            return _readFast = _readSpeed > c.ReadAt - (_readFast ? c.ReadLess : 0f);
        }
    }
}
