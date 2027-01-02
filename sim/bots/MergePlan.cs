using System;
using System.Numerics;

namespace AllTheCircles.Sim
{
    public sealed partial class BotNumbers
    {
        // The merge (MergePlan.cs): a plan for the pass and the whole turn after it, thought through to the next time the noses meet. 0: none, as before.
        public float MergeFrom = 0f;      // m: plans the pass from here on
        public float MergeAngle = 35f;    // deg off the nose it may hold them on the way in, for turning room to a side
        public float MergeLead = 1.5f;    // s before the pass it may start the turn
        public float MergeAhead = 14f, MergeEvery = 0.8f; // s: how far it thinks, how often
        public float MergeEdge = 50f;     // deg: one nose this much nearer than the other: the merge is over, the look ahead takes it from there
        public float MergeOnto = 45f;     // deg: the nose this near them in the turn: pull it on
        public float MergeBehind = 60f;   // deg: with their nose up to this far off us it is still a pass to plan: more, and the turn onto a tail we have half won is planned too
        public float MergeNear = 2000f;   // m: angles count half this far away
        public float MergeGun = 1f, MergeThreat = 2f, MergeMute = 60f; // what a gun on them, and theirs on us, is worth; ours counts for nothing nose to nose inside MergeMute deg
        public float MergeEnergy = 0.2f, MergeSpeed = 0.5f, MergeWant = 0.8f; // ending with more height and speed than they; ending slower than MergeWant x best turn speed
        public float MergeSoft = 0f;      // 0: the plan is flown as it is; else what a move of the look ahead along the plan is worth: the plan guides, the look ahead still takes shots and dodges guns
        public float MergeChase = 1f;     // how much the enemy that comes after us counts, beside each of the two that turn away
        public float MergeWary = 0.5f, MergeKeep = 0.03f;
        public float MergeOne = 0f;       // what a plan is worth for turning against the way they turn now (one circle, nose to nose); below 0: with them (two circles)
        public float MergeOver = 0f;      // x best turn speed: after the pass, turning against the way they turn (one circle) and faster than this, the plan is flown as it is with the limiter off, for the first nose on (0: never)
        public float MergeArrive = 0f;    // x best turn speed: faster than this on the way in, idle and the speed brake, for a tight first turn (0: never)
        public float MergeAfter = 0f;     // s after the two first met: planned only from then on, when the quick kill didn't come; 0: from the first pass
        public float MergeTwo = 0f;       // what a turn the same way round as theirs is worth, two circles (below 0: one circle); before they turn: the side they pass on, which they turn to as well
    }

    /// <summary>
    /// The merge: how to come in (straight, or wide to one side for turning room), when to start the turn (at the pass or before it, a lead turn), which
    /// way round (with theirs two circles, against it one), how far up or down to tilt it, and whether to pull all there is or only what the engine holds. Each
    /// plan is flown on in the head for the whole turn against an enemy that comes after us, and ones that turn away left and right.
    /// </summary>
    public sealed partial class Foresight
    {
        private struct Plan { public int In; public float Lead; public Vector3 N; public int Way; public float Tilt; public bool Hold; }
        private static readonly float[] Tilts = { -0.4f, 0.25f, 0.9f };
        private Plan _plan; private bool _turning; private float _mergeNext, _mergeSince = -100f, _mergeMet = -1f; private int _mergeFoe = -1; private bool _merging;
        /// <summary>The merge plan's way, for the next <see cref="Pick"/>; zero: none.</summary>
        public Vector3 Guide;
        /// <summary>Back in after flying out (Reattack.cs): every pass from here on is planned, whatever MergeAfter says.</summary>
        public bool Again;
        /// <summary>The pass is behind us, or the turn begun before it.</summary>
        public bool Turning => _turning;
        /// <summary>Turn begun, against the way they turn: one circle.</summary>
        public bool OneCircle => _turning && _plan.Way * _theirWay < -0.3f;
        private float _theirWay; // the way they turn now, 1 all of it to their right, -1 left
        private readonly Ghost[][] _runs = { new Ghost[64], new Ghost[64] };

        /// <summary>Whether a merge is on, and if so the way to fly it.</summary>
        public bool Merge(World w, Aircraft me, Aircraft foe, BotNumbers c, out Vector3 want, out bool pull, out bool hold)
        {
            want = me.Forward; pull = hold = false;
            Vector3 to = foe.Position - me.Position; float d = Math.Max(to.Length(), 1f); Vector3 dir = to / d;
            float a = SimMath.Angle(me.Forward, dir), b = SimMath.Angle(foe.Forward, -dir), closing = Vector3.Dot(me.Velocity - foe.Velocity, dir);
            if (_mergeFoe != foe.Id) { _merging = false; _mergeFoe = foe.Id; _mergeMet = -1f; }
            if (_mergeMet < 0f && d < 1500f) _mergeMet = w.Time;
            if (c.MergeAfter > 0f && !Again && (_mergeMet < 0f || w.Time - _mergeMet < c.MergeAfter)) return false;
            bool nose = a < 1.2f && b < c.MergeBehind * SimMath.Deg2Rad && closing > 100f && d < c.MergeFrom;
            if (!_merging)
            {
                if (!nose || d < closing * 0.8f) return false;
                _merging = true; _turning = false; _mergeSince = w.Time; _mergeNext = 0f; _plan = default;
            }
            if (_turning ? Math.Abs(a - b) > c.MergeEdge * SimMath.Deg2Rad || a < c.MergeOnto * SimMath.Deg2Rad && closing < 0f == false && w.Time - _mergeSince > 3f || w.Time - _mergeSince > c.MergeAhead
                         : d > c.MergeFrom * 1.2f || closing < 50f || a > 1.5f || b > (c.MergeBehind + 15f) * SimMath.Deg2Rad) { _merging = false; return false; }
            if (w.Time >= _mergeNext) { _mergeNext = w.Time + c.MergeEvery; Think(w, me, foe, c); }
            if (!_turning && d / Math.Max(closing, 1f) <= _plan.Lead) { _turning = true; _mergeSince = w.Time; _plan.N = Normal(SimMath.SafeNormalize(me.Velocity, me.Forward), _plan.Way, _plan.Tilt); }
            if (_turning) { want = Vector3.Cross(_plan.N, SimMath.SafeNormalize(me.Velocity, me.Forward)); pull = true; hold = _plan.Hold; }
            else want = Way(dir, _plan.In, c);
            return true;
        }

        /// <summary>The axis turned about: way 1 right, -1 left, tilted up by tilt (radians).</summary>
        private static Vector3 Normal(Vector3 f, int way, float tilt)
        {
            Vector3 right = SimMath.SafeNormalize(Vector3.Cross(SimMath.Up, f), SimMath.Right), up = Vector3.Cross(f, right);
            return Vector3.Cross(f, right * (way * MathF.Cos(tilt)) + up * MathF.Sin(tilt));
        }

        private static Vector3 Way(Vector3 dir, int side, BotNumbers c)
        {
            if (side == 0) return dir;
            Vector3 right = SimMath.SafeNormalize(Vector3.Cross(SimMath.Up, dir), SimMath.Right); float x = c.MergeAngle * SimMath.Deg2Rad;
            return dir * MathF.Cos(x) + right * (side * MathF.Sin(x));
        }

        private void Think(World w, Aircraft me, Aircraft foe, BotNumbers c)
        {
            const float dt = 0.4f;
            var m0 = new Ghost(me, true); var f0 = new Ghost(foe, false);
            int steps = Math.Min(64, (int)(c.MergeAhead / dt));
            _theirWay = SimMath.Clamp(Vector3.Cross(foe.Velocity, foe.Acceleration).Y / Math.Max(foe.Speed, 1f) / 15f, -1f, 1f);
            for (int r = 0; r < 2; r++) // the enemy turning away level to its right and its left at the pass, then back onto us: its own turn doesn't depend on ours
            {
                var g = f0; float pass = Vector3.Distance(m0.P, f0.P) / Math.Max((m0.V - f0.V).Length(), 1f); var n = Vector3.Zero;
                for (int i = 0; i < steps; i++)
                {
                    if (i * dt < pass && !_turning) g.Fly(1f, false, dt);
                    else { if (n == Vector3.Zero) n = Normal(g.F, r * 2 - 1, 0.2f); g.Pull(Vector3.Cross(n, g.F), g.Jet.MaxG, g.Speed < g.Best, dt); }
                    _runs[r][i] = g;
                }
            }
            float two = 0f;
            if (c.MergeTwo != 0f)
            {
                float round = Vector3.Cross(foe.Velocity, foe.Acceleration).Y / Math.Max(foe.Speed, 1f) / 15f; // 1: right, all of it from 1.5 g across
                Vector3 right = SimMath.SafeNormalize(Vector3.Cross(SimMath.Up, m0.F), SimMath.Right);
                if (Math.Abs(round) < 0.3f) round = Vector3.Dot(right, f0.P - m0.P + (f0.V - m0.V) * Math.Max(0f, Vector3.Distance(m0.P, f0.P) / Math.Max((m0.V - f0.V).Length(), 1f))) / 150f;
                two = c.MergeTwo * SimMath.Clamp(round, -1f, 1f);
            }
            Plan best = _plan; float top = _turning || _plan.Way != 0 ? Worth(w, m0, f0, _plan, _turning, steps, dt, c) + two * _plan.Way + c.MergeKeep : float.MinValue;
            for (int way = -1; way <= 1; way += 2) foreach (float tilt in Tilts)
            {
                if (_turning)
                    for (int h = 0; h < 2; h++) Try(new Plan { N = Normal(m0.F, way, tilt), Way = way, Tilt = tilt, Hold = h == 1 }, true);
                else
                    for (int side = c.MergeAngle > 0f ? -1 : 0; side <= (c.MergeAngle > 0f ? 1 : 0); side++) for (int l = 0; l < 2; l++) Try(new Plan { In = side, Lead = l * c.MergeLead + 0.1f, Way = way, Tilt = tilt }, false);
            }
            _plan = best;
            void Try(Plan p, bool turning) { float v = Worth(w, m0, f0, p, turning, steps, dt, c) + two * p.Way; if (v > top) { top = v; best = p; } }
        }

        private float Worth(World w, in Ghost m0, in Ghost f0, in Plan p, bool turning, int steps, float dt, BotNumbers c)
        {
            float sum = 0f, least = float.MaxValue;
            for (int r = 0; r < 3; r++) { float v = Flown(w, m0, f0, p, turning, r < 2 ? _runs[r] : null, steps, dt, c); sum += r < 2 ? v : v * c.MergeChase; least = Math.Min(least, v); }
            return sum / (2f + c.MergeChase) * (1f - c.MergeWary) + least * c.MergeWary - c.MergeOne * p.Way * MathF.Cos(p.Tilt) * _theirWay;
        }

        private static float Flown(World w, Ghost me, Ghost foe, Plan p, bool turning, Ghost[] path, int steps, float dt, BotNumbers c)
        {
            float sum = 0f, worst = float.MaxValue, ground = Eyes.Ground(w, me.P); bool onto = false; int turned = 0;
            for (int i = 0; i < steps; i++)
            {
                Vector3 to = foe.P - me.P; float d = Math.Max(to.Length(), 1f); Vector3 dir = to / d;
                float closing = Vector3.Dot(me.V - foe.V, dir);
                if (!turning && d / Math.Max(closing, 1f) <= p.Lead + dt * 0.5f) { turning = true; p.N = Normal(me.F, p.Way, p.Tilt); }
                if (!turning) me.Toward(Way(dir, p.In, c), me.Jet.MaxG, me.Speed < me.Best * c.BurnBelow, dt);
                else if (onto || turned++ > 4 && Vector3.Dot(me.F, dir) > MathF.Cos(c.MergeOnto * SimMath.Deg2Rad)) { onto = true; me.Toward(SimMath.SafeNormalize(to + foe.V * Math.Min(d / 1000f, 2f) * 0.5f, dir), me.Jet.MaxG, me.Speed < me.Best * c.BurnBelow, dt); }
                else me.Pull(Vector3.Cross(p.N, me.F), p.Hold ? Held(me) : me.Jet.MaxG, p.Hold || me.Speed < me.Best * c.BurnBelow, dt);
                if (path != null) foe = path[i]; else foe.Toward(SimMath.SafeNormalize(-to + me.V * Math.Min(d / 1000f, 2f) * 0.5f, foe.F), foe.Jet.MaxG, foe.Speed < foe.Best, dt);
                if (i % 4 == 3) ground = Eyes.Ground(w, me.P);
                worst = Math.Min(worst, me.P.Y + me.V.Y * 1.5f - ground);
                to = foe.P - me.P; d = Math.Max(to.Length(), 1f); dir = to / d;
                Vector3 mine = me.Nose, theirs = foe.Nose;
                float a = Quick.Acos(Vector3.Dot(mine, dir)), b = Quick.Acos(-Vector3.Dot(theirs, dir));
                sum += (b - a) / MathF.PI / (1f + d / c.MergeNear);
                if (d < 1500f) sum += (b < c.MergeMute * SimMath.Deg2Rad ? 0f : c.MergeGun * Gun(me, foe, mine, d, c)) - c.MergeThreat * Gun(foe, me, theirs, d, c);
            }
            float v = sum / steps, energy = me.P.Y - foe.P.Y + (me.Speed * me.Speed - foe.Speed * foe.Speed) / (2f * SimMath.G);
            v += c.MergeEnergy * MathF.Tanh(energy / 1500f) + c.MergeSpeed * Math.Min(0f, me.Speed / me.Best - c.MergeWant);
            if (worst < c.PlanFloor) v -= 3f * (c.PlanFloor - worst) / c.PlanFloor;
            return v;
        }
    }
}
