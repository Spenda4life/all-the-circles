using System;
using System.Numerics;
using AllTheCircles.Sim;

namespace AllTheCircles.Gens.P12
{
    public sealed partial class Cfg
    {
        // A rate fighter's own moves (RateFight.cs), each off at 0.
        // The drag out: most rate jets die to a slower radius jet sitting about 480 m behind in the same turn. Before that, spend the speed on distance instead of on the turn.
        public float SlipFrom = 0f;       // m: with them behind us nearer than this; 0: never
        public float SlipNear = 0f;       // m: ...and farther than this: nearer, going straight is a gift
        public float SlipNose = 45f, SlipOff = 90f; // deg: their nose this near us, ours this far off them
        public float SlipFast = 1f;       // only when flying this many times as fast as they do
        public float SlipPull = 3f;       // g held in it, round the way it goes already: 1 is straight on
        public float SlipUp = 0f;         // tilt of that pull: 1 is all up, -1 all down
        public float SlipTo = 1000f;      // m: done at this distance
        public float SlipLast = 6f, SlipRest = 4f; // s: the longest one, and from one to the next
        // The zoom: speed and thrust they haven't got, turned into height above them, then down on top of them.
        public float ZoomAt = 0f;         // x best turn speed from which it goes up; 0: never
        public float ZoomOff = 70f;       // deg: our nose at least this far off them: nothing to give up
        public float ZoomSafe = 700f;     // m: their gun at least this far away, or their nose well off
        public float ZoomFast = 1.1f;     // only when this many times as fast as they are
        public float ZoomSlope = 60f;     // deg of climb
        public float ZoomSlow = 0.7f;     // x best turn speed: over the top from here
        public float ZoomLast = 12f, ZoomRest = 10f; // s
        public float ZoomFrom = 4000f;    // m: inside this
        // No one-circle fight: turning the other way from them, with no nose on anyone, reverse at once into two circles.
        public float DenyOff = 0f;        // deg: both noses at least this far off; 0: never
        public float DenyFrom = 2500f;    // m: inside this
        public float DenyAfter = 0.5f;    // s it has been so
        public float DenyLast = 4f, DenyRest = 6f; // s
        public float DenyTilt = 0f;       // of the new turn, up or down
        // Burner on with them behind (the cold engine saves a few flares and gives away the speed that keeps their gun out of reach):
        public float HotRange = 0f;       // m: an enemy behind nearer than this, the burner stays on even as it lines up; 0: never
        public float HotSpeed = 1.1f;     // x best turn speed: while slower than this
        public float HotEvade = 0f;       // 1: also with its missile on the way
        public float HotFlares = 30f;     // with at least so many flares left
        // The missile that leaves no time to answer: a lock built from the side stays while they turn to face us in the cone, so it can be kept for the moment they close.
        public float FireTime = 0f;       // s: no missile that flies longer than this; 0: never mind
        public float FireTimeDry = 0f;    // s: the same at an enemy with FireTimeAt flares or fewer left, by those seen; 0: FireTime
        public float FireTimeAt = 40f;
        // Room behind: what the look ahead pays for an enemy behind us nearer than RoomAt, all of it with their nose on us.
        public float WRoom = 0f, RoomAt = 1000f;
    }

    public sealed partial class BotBrain
    {
        private int _rfFoe = -1; private float _slipSince = -1f, _slipNext, _zoomSince = -1f, _zoomNext, _denySince = -1f, _denyUntil = -1f, _denyNext, _denyWay;
        /// <summary>How often each was flown, for the Arena's counts.</summary>
        public static int Slips, Zooms, Denials;

        private static bool Hot(Aircraft me, Aircraft foe)
        {
            var c = Cfg.Now;
            if (c.HotRange <= 0f || foe == null || me.Flares < c.HotFlares || me.Speed > me.BestTurnSpeed * c.HotSpeed) return false;
            Vector3 to = foe.Position - me.Position;
            return to.Length() < c.HotRange && Vector3.Dot(me.Forward, to) < 0f && Vector3.Dot(foe.Forward, to) < 0f;
        }

        private bool RateFight(World w, Aircraft me, Aircraft foe, float d, Vector3 dir, ref float g, out Vector3 way)
        {
            var c = Cfg.Now; way = dir;
            if (_rfFoe != foe.Id) { _rfFoe = foe.Id; _slipSince = _zoomSince = _denySince = _denyUntil = -1f; _slipNext = _zoomNext = _denyNext = 0f; }
            float best = me.BestTurnSpeed, now = w.Time, mine = SimMath.Angle(me.Forward, dir) * SimMath.Rad2Deg, theirs = SimMath.Angle(foe.Forward, -dir) * SimMath.Rad2Deg;
            Vector3 f = SimMath.SafeNormalize(me.Velocity, me.Forward);
            if (c.SlipFrom > 0f)
            {
                bool behind = mine > c.SlipOff && theirs < c.SlipNose;
                if (_slipSince < 0f) { if (now >= _slipNext && behind && d < c.SlipFrom && d > c.SlipNear && me.Speed > foe.Speed * c.SlipFast) { _slipSince = now; System.Threading.Interlocked.Increment(ref Slips); } }
                else if (d > c.SlipTo || now - _slipSince > c.SlipLast || mine < c.SlipOff - 20f || theirs > c.SlipNose + 40f) { _slipSince = -1f; _slipNext = now + c.SlipRest; }
                if (_slipSince >= 0f)
                {
                    Vector3 lift = me.Acceleration + new Vector3(0f, SimMath.G, 0f); lift = SimMath.SafeNormalize(lift - f * Vector3.Dot(lift, f), me.Up);
                    Vector3 side = SimMath.SafeNormalize(SimMath.Flat(lift), me.Right) * (1f - MathF.Abs(c.SlipUp)) + new Vector3(0f, c.SlipUp, 0f);
                    g = Math.Max(c.SlipPull, 1f);
                    way = SimMath.SafeNormalize(f + side * (0.1f * g), f);
                    return true;
                }
            }
            if (c.ZoomAt > 0f)
            {
                if (_zoomSince < 0f)
                {
                    if (now >= _zoomNext && d < c.ZoomFrom && me.Speed > best * c.ZoomAt && me.Speed > foe.Speed * c.ZoomFast && mine > c.ZoomOff && (d > c.ZoomSafe || theirs > 60f)) { _zoomSince = now; System.Threading.Interlocked.Increment(ref Zooms); }
                }
                else if (me.Speed < best * c.ZoomSlow || now - _zoomSince > c.ZoomLast || theirs < 25f && d < c.ZoomSafe) { _zoomSince = -1f; _zoomNext = now + c.ZoomRest; }
                if (_zoomSince >= 0f)
                {
                    Vector3 on = SimMath.SafeNormalize(SimMath.Flat(f), SimMath.Flat(me.Forward));
                    float a = c.ZoomSlope * SimMath.Deg2Rad; g = me.Body.Fbw.MaxG;
                    way = SimMath.SafeNormalize(on * MathF.Cos(a) + new Vector3(0f, MathF.Sin(a), 0f), f);
                    return true;
                }
            }
            if (c.DenyOff > 0f)
            {
                if (now >= _denyUntil)
                {
                    float his = Vector3.Cross(foe.Velocity, foe.Acceleration).Y, ours = Vector3.Cross(me.Velocity, me.Acceleration).Y;
                    bool one = d < c.DenyFrom && mine > c.DenyOff && theirs > c.DenyOff && Math.Abs(his) > 2000f && Math.Abs(ours) > 2000f && Math.Sign(his) != Math.Sign(ours);
                    if (!one || now < _denyNext) _denySince = -1f;
                    else if (_denySince < 0f) _denySince = now;
                    if (_denySince >= 0f && now - _denySince >= c.DenyAfter) { _denyUntil = now + c.DenyLast; _denyNext = _denyUntil + c.DenyRest; _denyWay = Math.Sign(his); _denySince = -1f; System.Threading.Interlocked.Increment(ref Denials); }
                }
                if (now < _denyUntil)
                {
                    if (mine < 60f || theirs < 30f) { _denyUntil = now; return false; }
                    Vector3 right = SimMath.SafeNormalize(Vector3.Cross(SimMath.Up, f), me.Right);
                    g = me.Body.Fbw.MaxG;
                    way = SimMath.SafeNormalize(right * _denyWay + new Vector3(0f, c.DenyTilt, 0f) + f * 0.3f, f);
                    return true;
                }
            }
            return false;
        }
    }
}
