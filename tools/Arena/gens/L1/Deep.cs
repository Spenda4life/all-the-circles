using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using AllTheCircles.Sim;
using V = System.Runtime.Intrinsics.Vector256<float>;

namespace AllTheCircles.Gens.L1
{
    /// <summary>
    /// The look ahead as a game of two: every plan of ours is flown against every answer the enemy has, both jets moving, each
    /// scored from its own seat. How likely each answer is comes from how good it would be for them and from which answers have
    /// told where this enemy really went so far in the fight. Then the best plan is polished: a little more round the clock,
    /// a softer pull, a longer or shorter turn, another move after it. All from what anyone in the fight can see.
    /// </summary>
    public struct Plan
    {
        public Foresight.Move A, B;
        public float Clock, Depth, First; // deg added to A's way round the clock; share of the pull; s that A lasts
    }

    public sealed unsafe partial class Foresight
    {
        private const int L = 8, Answers = 16;
        /// <summary>The enemy's answers; Keeping on as it is goes by Move.Unload's seat in the table below, flown with <see cref="Coast"/>.</summary>
        private static readonly Move[] Answer = { Coast, Move.Pure, Move.Lead, Move.Lag, Move.Pull0, Move.Pull90, Move.Pull180, Move.Pull270, Move.Keep, Move.Pull45, Move.Pull135, Move.Pull225, Move.Pull315, Move.HighYoYo, Move.LowYoYo, Move.Extend };
        private const Move Coast = (Move)99;
        private const int MaxPlans = 64;
        private readonly Plan[] _plans = new Plan[MaxPlans];
        private readonly float[,] _a = new float[MaxPlans, Answers], _b = new float[MaxPlans, Answers];
        private readonly float[] _q = new float[Answers], _p = new float[MaxPlans], _val = new float[MaxPlans], _seen = new float[Answers];
        // What each answer said the enemy would do, to compare with what it did.
        private readonly Vector3[] _said = new Vector3[Answers], _saying = new Vector3[Answers];
        private float _saidFor = -1f;
        private int _m = Answers; // answers in play
        private readonly Wants[] _theirs1 = new Wants[Answers / L], _theirs2 = new Wants[Answers / L];
        public Plan Chosen;
        private Weights _t; // what they weigh, from their seat

        public Plan PickDeep(World w, Aircraft me, Aircraft foe, Cfg c, bool mayOver)
        {
            if (w.Time < _next && _foe == foe.Id) return Chosen;
            bool same = _foe == foe.Id;
            if (!same) { Array.Clear(_seen); _saidFor = -1f; }
            _foe = foe.Id; _next = w.Time + c.PlanEvery;
            var m0 = new Ghost(me, true); var f0 = new Ghost(foe, false);
            var fc = c.Foe ?? c;
            _k = new Weights(c, m0, f0); _t = new Weights(fc, f0, m0);
            _m = c.DeepWide ? Answers : L;
            Span<Plan> theirs = stackalloc Plan[L];
            for (int j = 0; j < _m; j += L)
            {
                for (int k = 0; k < L; k++) theirs[k] = Answer[j + k] is Move.Pure or Coast ? new Plan { A = Answer[j + k], B = Answer[j + k], Depth = 1f } : Whole(Answer[j + k], fc);
                _theirs1[j / L] = new Wants(theirs, false, fc, f0.Jet.MaxG); _theirs2[j / L] = new Wants(theirs, true, fc, f0.Jet.MaxG);
            }
            Learn(w, foe, c);
            bool brake = c.PlanBrake > 0f && m0.Speed > m0.Best * c.PlanBrake;
            int n = 0;
            for (int i = 0; i < Moves; i++)
            {
                var mv = (Move)i;
                if (IsOver(mv) && !mayOver || i >= Plain && !brake) continue;
                _plans[n++] = Whole(mv, c);
            }
            int old = -1;
            if (same && (!IsOver(Chosen.A) || mayOver) && (!Brakes(Chosen.A) || brake)) { old = n; _plans[n++] = Chosen; }
            Against(w, m0, f0, c, fc, 0, n);
            Weigh(c, n, old);
            int best = Top(n);
            for (int round = 0; round < (int)c.DeepPolish; round++)
            {
                int from = n;
                Vary(c, _plans[best], round, ref n, mayOver, brake);
                Against(w, m0, f0, c, fc, from, n);
                for (int i = from; i < n; i++) _val[i] = Worth(c, i);
                best = Top(n);
            }
            Value = _val[best];
            Chosen = _plans[best]; Best = Chosen.A;
            // What each answer says about where they are heading a little later.
            if (_saidFor < 0f) { for (int j = 0; j < _m; j++) _said[j] = _saying[j]; _saidFor = w.Time + SayAfter; }
            return Chosen;
        }

        private static Plan Whole(Move mv, Cfg c) => new Plan { A = mv, B = mv is Move.Extend or Move.Unload ? mv : c.ThenKeep ? Move.Keep : Move.Lead, Clock = 0f, Depth = 1f, First = c.PlanFirst };
        private int Top(int n) { int b = 0; for (int i = 1; i < n; i++) if (_val[i] > _val[b]) b = i; return b; }

        private void Vary(Cfg c, in Plan p, int round, ref int n, bool mayOver, bool brake)
        {
            float turn = c.DeepTurn / (1 << round);
            bool pull = Pulls(p.A);
            void Add(ref int m, Plan x) { if (m < MaxPlans) _plans[m++] = x; }
            if (pull)
            {
                Add(ref n, p with { Clock = p.Clock + turn }); Add(ref n, p with { Clock = p.Clock - turn });
            }
            float less = 1f - 0.25f / (1 << round);
            Add(ref n, p with { Depth = Math.Max(p.Depth * less, 0.3f) });
            if (p.Depth < 1f) Add(ref n, p with { Depth = Math.Min(p.Depth / less, 1f) });
            Add(ref n, p with { First = Math.Max(p.First * (round == 0 ? 0.5f : 0.75f), 0.3f) });
            Add(ref n, p with { First = Math.Min(p.First * (round == 0 ? 1.6f : 1.25f), c.PlanAhead) });
            if (round == 0)
            {
                Add(ref n, p with { B = p.B == Move.Lead ? Move.Keep : Move.Lead });
                Add(ref n, p with { B = Move.Lag });
            }
        }

        private const float SayAfter = 0.3f;
        /// <summary>Which answers told where the enemy went.</summary>
        private void Learn(World w, Aircraft foe, Cfg c)
        {
            if (_saidFor < 0f || w.Time < _saidFor - 0.04f) return;
            float late = w.Time - _saidFor;
            _saidFor = -1f;
            if (late > 0.2f || c.DeepLearn <= 0f) return;
            Vector3 v = foe.Velocity - foe.Acceleration * late;
            float least = float.MaxValue;
            for (int j = 0; j < _m; j++)
            {
                float off = Vector3.Distance(_said[j], v) / 12f; // m/s: about how well any of them can tell
                _seen[j] = _seen[j] * c.DeepMemory - 0.5f * Math.Min(off * off, 8f);
                least = Math.Min(least, -_seen[j]);
            }
            for (int j = 0; j < _m; j++) _seen[j] += least;
        }

        /// <summary>How likely each answer is, given plans that are as likely as they are good; then what each plan is worth.</summary>
        private void Weigh(Cfg c, int n, int old)
        {
            for (int i = 0; i < n; i++) _p[i] = 1f / n;
            float cool = 1f / Math.Max(c.DeepTemp, 0.001f);
            Span<float> u = stackalloc float[Answers], pn = stackalloc float[MaxPlans];
            for (int round = 0; round < 6; round++)
            {
                float top = float.MinValue;
                for (int j = 0; j < _m; j++)
                {
                    float s = 0f;
                    for (int i = 0; i < n; i++) s += _p[i] * _b[i, j];
                    u[j] = s / Math.Max(_t.Angle, 0.1f) * cool + _seen[j] * c.DeepLearn;
                    top = Math.Max(top, u[j]);
                }
                float sum = 0f;
                for (int j = 0; j < _m; j++) sum += u[j] = MathF.Exp(u[j] - top);
                float mix = round == 0 ? 1f : 0.5f;
                for (int j = 0; j < _m; j++) _q[j] += (u[j] / sum - _q[j]) * mix;
                top = float.MinValue;
                for (int i = 0; i < n; i++) { _val[i] = Worth(c, i); top = Math.Max(top, _val[i]); }
                sum = 0f;
                float ours = 1f / Math.Max(_k.Angle * c.DeepOurs, 0.001f);
                for (int i = 0; i < n; i++) sum += pn[i] = MathF.Exp((_val[i] - top) * ours);
                for (int i = 0; i < n; i++) _p[i] += (pn[i] / sum - _p[i]) * mix;
            }
            for (int i = 0; i < n; i++) _val[i] = Worth(c, i);
            if (old >= 0) _val[old] += c.PlanKeep;
        }

        /// <summary>A plan against the answers as likely as they are, and part of it against the worse of the plain three: on as they are, pure pursuit, their best.</summary>
        private float Worth(Cfg c, int i)
        {
            float mean = 0f;
            for (int j = 0; j < _m; j++) mean += _q[j] * _a[i, j];
            float a = _a[i, 0], b = _a[i, 1];
            float all = 1f + c.DeepPlain;
            float least = Math.Min(mean, Math.Min(a, b));
            float v = (mean + (a + b) * 0.5f * c.DeepPlain) / all;
            v = v * (1f - c.PlanWary) + least * c.PlanWary;
            return v + (a - v) * Busy;
        }

        private void Against(World w, in Ghost m0, in Ghost f0, Cfg c, Cfg fc, int from, int to)
        {
            Span<float> va = stackalloc float[L], vb = stackalloc float[L];
            Span<Plan> ours = stackalloc Plan[L];
            float gm = w.Surface(m0.P), gf = w.Surface(f0.P);
            for (int i = from; i < to; i++)
            {
                ours.Fill(_plans[i]);
                var one = new Wants(ours, false, c, m0.Jet.MaxG); var two = new Wants(ours, true, c, m0.Jet.MaxG);
                for (int j = 0; j < _m; j += L)
                {
                    Duel8(w, m0, f0, _plans[i].First, one, two, _theirs1[j / L], _theirs2[j / L], c, fc, gm, gf, va, vb, i == 0 ? _saying.AsSpan(j, L) : default);
                    for (int k = 0; k < L; k++) { _a[i, j + k] = va[k]; _b[i, j + k] = vb[k]; }
                }
            }
        }

        public static bool Pulls(Move m) => m is >= Move.Pull0 and <= Move.Hold315 or > Move.OverLead and <= Move.Over270 or >= Move.Brake0 and <= Move.Brake315;

        /// <summary>What eight plans' moves ask for, as <see cref="Asks"/> with the plan's changes.</summary>
        private struct Wants
        {
            public V Lead, Pure, Lag, Flat, Straight, Pull, Up, CosO, SinO, G, Held, Burner, Over, Brake, Coast, Depth;
            public Wants(ReadOnlySpan<Plan> ps, bool second, Cfg c, float maxG)
            {
                Span<float> t = stackalloc float[16 * L];
                t.Clear();
                float yes = BitConverter.Int32BitsToSingle(-1);
                for (int i = 0; i < L; i++)
                {
                    ref readonly Plan p = ref ps[i];
                    var m = second ? p.B : p.A;
                    if (m is Move.Lead or Move.Keep or Move.OverLead or Move.BrakeLead) t[i] = yes;
                    if (m is Move.Pure) t[L + i] = yes;
                    if (m is Move.Lag or Move.BrakeLag) t[2 * L + i] = yes;
                    if (m == Move.Extend) t[3 * L + i] = yes;
                    if (m == Move.Unload) t[4 * L + i] = yes;
                    bool pulls = Pulls(m), coast = m == Foresight.Coast, h = m == Move.Keep || m is >= Move.Hold45 and <= Move.Hold315;
                    if (pulls) t[5 * L + i] = yes;
                    t[6 * L + i] = m == Move.HighYoYo ? c.YoYo : m == Move.LowYoYo ? -c.YoYo * 0.6f : 0f;
                    float o = pulls ? (Clock(m) + (second ? 0f : p.Clock)) * SimMath.Deg2Rad : 0f;
                    t[7 * L + i] = MathF.Cos(o); t[8 * L + i] = MathF.Sin(o);
                    bool over = !coast && IsOver(m), brake = !coast && Brakes(m);
                    t[9 * L + i] = over ? maxG * 1.5f : m == Move.Extend ? 5f : m == Move.Unload ? 1.5f : maxG;
                    if (h) t[10 * L + i] = yes;
                    if (h || m is Move.LowYoYo or Move.Extend or Move.Unload) t[11 * L + i] = yes;
                    if (over) t[12 * L + i] = yes;
                    if (brake) t[13 * L + i] = yes;
                    if (coast) t[14 * L + i] = yes;
                    t[15 * L + i] = second ? 1f : p.Depth;
                }
                Lead = Of(t, 0); Pure = Of(t, 1); Lag = Of(t, 2); Flat = Of(t, 3); Straight = Of(t, 4); Pull = Of(t, 5); Up = Of(t, 6); CosO = Of(t, 7); SinO = Of(t, 8);
                G = Of(t, 9); Held = Of(t, 10); Burner = Of(t, 11); Over = Of(t, 12); Brake = Of(t, 13); Coast = Of(t, 14); Depth = Of(t, 15);
            }
            private static V Of(Span<float> t, int k) => Vector256.Create<float>(t.Slice(k * L, L));
        }

        /// <summary>One side's step of one duel in each lane.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void Step8(ref Ghosts me, in V3 to, V dist, in V3 dir, in Ghosts foe, in Wants now, Cfg c, float best, V load0, float dt)
        {
            V one = Vector256<float>.One, zero = Vector256<float>.Zero;
            V t = Vector256.Min(dist * E.C(0.001f), E.C(2f));
            V3 chase = to + (foe.V - V3.If(Vector256.LessThan(dist, E.C(1600f)), me.V, default)) * t + foe.U * (foe.Load * E.C(SimMath.G) * E.C(0.5f) * t * t);
            V3 yo = dir; yo.Y += now.Up;
            V3 want = V3.If(now.Lead, chase, V3.If(now.Lag, to - foe.V * E.C(c.LagTime), yo));
            want = V3.If(now.Pure, to + foe.V * Vector256.Min(dist * E.C(1f / 900f), one), want);
            want = V3.If(now.Flat, new V3(-dir.X, E.C(0.05f), -dir.Z), want);
            want = V3.If(now.Straight, new V3(me.F.X, me.F.Y - E.C(0.1f), me.F.Z), want);
            want = V3.Unit(want, dir);
            me.LiftToward(want, out V3 lift, out V size);
            V3 right = V3.Unit(new V3(me.F.Z, zero, -me.F.X), new V3(SimMath.Right));
            var up = new V3(me.F.Y * right.Z, me.F.Z * right.X - me.F.X * right.Z, -me.F.Y * right.X);
            lift = V3.If(now.Pull, V3.Unit(up * now.CosO + right * now.SinO, me.U), lift);
            lift = V3.If(now.Coast, me.U, lift);
            JetSense.Air(me.P.Y, out V rho, out _, out _);
            V q = E.C(0.5f * me.Jet.Area * me.Jet.ClWork / (me.Mass * SimMath.G)) * rho * me.Speed * me.Speed;
            V g = E.If(now.Held, Vector256.Max(E.C(1.2f), E.C(0.62f) * q), now.G);
            V burner = now.Burner | Vector256.LessThan(me.Speed, E.C(best * c.BurnBelow));
            burner = Vector256.AndNot(burner, now.Coast);
            me.Over = now.Over; me.Brake = now.Brake;
            me.Roll(lift, dt);
            V n = E.If(now.Pull, g, Vector256.Min(size * E.C(1f / SimMath.G), g));
            n = E.If(Vector256.LessThan(now.Depth, E.C(0.999f)), Vector256.Min(n, E.If(now.Over, n, Vector256.Min(q, E.C(me.Jet.MaxG))) * now.Depth), n);
            n = E.If(now.Coast, load0, n * me.Share(lift));
            me.Fly(n, burner, dt);
        }

        /// <summary>One plan of ours against eight of theirs, scored from both seats.</summary>
        private void Duel8(World w, in Ghost m0, in Ghost f0, float firstOurs, in Wants m1, in Wants m2, in Wants f1, in Wants f2, Cfg c, Cfg fc, float gm0, float gf0, Span<float> va, Span<float> vb, Span<Vector3> say)
        {
            V zero = Vector256<float>.Zero, one = Vector256<float>.One;
            float dt = c.PlanStep, wa = 0f, wb = 0f, fa = 1f, fb = 1f, ka = MathF.Exp(-dt / c.PlanFade), kb = MathF.Exp(-dt / fc.PlanFade);
            int steps = Math.Min(64, (int)(c.PlanAhead / dt)), firstA = (int)(firstOurs / dt), firstB = (int)(fc.PlanFirst / dt);
            var wm = m1; var wf = f1;
            var me = new Ghosts(m0); var foe = new Ghosts(f0);
            V loadM = me.Load, loadF = foe.Load, sumA = zero, sumB = zero, worstA = E.C(float.MaxValue), worstB = worstA, gm = E.C(gm0), gf = E.C(gf0), half = E.C(1.5f);
            Span<float> gr = stackalloc float[L];
            V3 to = foe.P - me.P; V dist = to.Length();
            bool heeds = f0.P.Y - gf0 < 2500f;
            int sayAt = (int)(SayAfter / dt);
            for (int i = 0; i < steps; i++)
            {
                if (i == firstA) wm = m2;
                if (i == firstB) wf = f2;
                V3 dir = to * (one / Vector256.Max(dist, one)), back = default(V3) - to, rid = default(V3) - dir;
                var was = me;
                Step8(ref me, to, dist, dir, foe, wm, c, m0.Best, loadM, dt);
                Step8(ref foe, back, dist, rid, was, wf, fc, f0.Best, loadF, dt);
                if (i == sayAt && say.Length > 0)
                {
                    for (int k = 0; k < L; k++) say[k] = f0.V + (new Vector3(foe.V.X.GetElement(k), foe.V.Y.GetElement(k), foe.V.Z.GetElement(k)) - f0.V) * (SayAfter / ((sayAt + 1) * dt));
                }
                if (i % 4 == 3)
                {
                    for (int k = 0; k < L; k++) gr[k] = w.Surface(me.P.X.GetElement(k), me.P.Z.GetElement(k)); gm = Vector256.Create<float>(gr);
                    if (heeds) { for (int k = 0; k < L; k++) gr[k] = w.Surface(foe.P.X.GetElement(k), foe.P.Z.GetElement(k)); gf = Vector256.Create<float>(gr); }
                }
                worstA = Vector256.Min(worstA, me.P.Y + me.V.Y * half - gm);
                worstB = Vector256.Min(worstB, foe.P.Y + foe.V.Y * half - gf);
                to = foe.P - me.P; dist = to.Length();
                V d = Vector256.Max(dist, one);
                dir = to * (one / d);
                V3 nm = me.Nose, nf = foe.Nose;
                V a = E.Acos(V3.Dot(nm, dir)), b = E.Acos(-V3.Dot(nf, dir));
                V offA = GunOff(me, foe, to, nm, d), offB = GunOff(foe, me, default(V3) - to, nf, d), inside = E.Clamp01((E.C(1300f) - d) * E.C(1f / 500f));
                V lockA = Lock8(a, b), lockB = Lock8(b, a);
                sumA += E.C(fa) * Seat(_k, c, a, b, d, offA, offB, inside, lockA, lockB);
                sumB += E.C(fb) * Seat(_t, fc, b, a, d, offB, offA, inside, lockB, lockA);
                wa += fa; wb += fb; fa *= ka; fb *= kb;
            }
            V energy = (me.P.Y - foe.P.Y + (me.Speed * me.Speed - foe.Speed * foe.Speed) * E.C(1f / (2f * SimMath.G))) * E.C(1f / 1500f);
            V x = sumA * E.C(1f / wa), y = sumB * E.C(1f / wb);
            x += E.C(_k.Speed) * Vector256.Min(zero, me.Speed * E.C(1f / m0.Best) - E.C(c.SpeedWant));
            y += E.C(_t.Speed) * Vector256.Min(zero, foe.Speed * E.C(1f / f0.Best) - E.C(fc.SpeedWant));
            x -= E.C(3f / c.PlanFloor) * Vector256.Max(zero, E.C(c.PlanFloor) - worstA);
            y -= E.C(3f / fc.PlanFloor) * Vector256.Max(zero, E.C(fc.PlanFloor) - worstB);
            for (int k = 0; k < L; k++) { float e = MathF.Tanh(energy.GetElement(k)); va[k] = x.GetElement(k) + _k.Energy * e; vb[k] = y.GetElement(k) - _t.Energy * e; }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static V Seat(in Weights k, Cfg c, V a, V b, V d, V offMine, V offTheirs, V inside, V lockMine, V lockTheirs)
        {
            V one = Vector256<float>.One, wide = E.C(1f / (c.GunWide * SimMath.Deg2Rad));
            V v = E.C(k.Angle / MathF.PI) * (b - a) / (one + d * E.C(1f / c.PlanNear)) - E.C(k.Range / 3000f) * d;
            V x = offMine * wide, y = offTheirs * wide;
            v += inside * (E.C(k.Gun) / (one + x * x) - E.C(k.Threat) / (one + y * y));
            return v + E.C(k.Lock) * lockMine - E.C(k.Locked) * lockTheirs;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static V GunOff(in Ghosts s, in Ghosts t, in V3 to, in V3 nose, V d)
        {
            V time = d * E.C(1f / 1050f);
            V3 lead = to + (t.V - s.V) * time + t.U * (t.Load * E.C(0.5f * SimMath.G) * time * time);
            return E.Acos(V3.Dot(nose, lead) / Vector256.Max(lead.Length(), Vector256<float>.One));
        }
    }

    public sealed partial class Cfg
    {
        /// <summary>The numbers the enemy would have in its seat.</summary>
        public Cfg Foe;
        public float Deep = 0f;          // 1: the look ahead as a game of two (Deep.cs)
        public float DeepTemp = 0.05f;   // how far from their best an answer may be and still be likely (share of WAngle)
        public float DeepOurs = 0.03f;   // the same, for how they see our plans
        public float DeepLearn = 0f;     // how much what they did so far says about what they do next
        public float DeepMemory = 0.8f;
        public float DeepPlain = 1f;     // what the two plain answers (on as they are, pure pursuit) count beside the likely ones
        public float DeepPolish = 0f;    // rounds of polishing the best plan
        public bool DeepWide = false;    // sixteen answers of theirs, not eight
        public float DeepTurn = 20f;     // deg round the clock tried first
    }
}
