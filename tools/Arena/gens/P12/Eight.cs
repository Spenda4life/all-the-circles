using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using AllTheCircles.Sim.Flight;
using AllTheCircles.Sim;
using V = System.Runtime.Intrinsics.Vector256<float>;

namespace AllTheCircles.Gens.P12
{
    /// <summary>Eight vectors at once.</summary>
    struct V3
    {
        public V X, Y, Z;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public V3(V x, V y, V z) { X = x; Y = y; Z = z; }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public V3(Vector3 v) { X = Vector256.Create(v.X); Y = Vector256.Create(v.Y); Z = Vector256.Create(v.Z); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static V3 operator +(in V3 a, in V3 b) => new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static V3 operator -(in V3 a, in V3 b) => new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static V3 operator *(in V3 a, V k) => new V3(a.X * k, a.Y * k, a.Z * k);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static V Dot(in V3 a, in V3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly V Length() => Vector256.Sqrt(X * X + Y * Y + Z * Z);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static V3 If(V mask, in V3 a, in V3 b) => new V3(Vector256.ConditionalSelect(mask, a.X, b.X), Vector256.ConditionalSelect(mask, a.Y, b.Y), Vector256.ConditionalSelect(mask, a.Z, b.Z));
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static V3 Unit(in V3 a, in V3 or)
        {
            V l = a.Length();
            return If(Vector256.GreaterThan(l, Vector256.Create(1e-6f)), a * (Vector256<float>.One / l), or);
        }
    }

    static unsafe class E
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static V C(float x) => Vector256.Create(x);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static V If(V m, V a, V b) => Vector256.ConditionalSelect(m, a, b);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static V Clamp01(V x) => Vector256.Min(Vector256.Max(x, V.Zero), V.One);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static V Acos(V x)
        {
            V a = Vector256.Min(Vector256.Abs(x), V.One);
            V r = (((C(-0.0187293f) * a + C(0.0742610f)) * a - C(0.2121144f)) * a + C(1.5707288f)) * Vector256.Sqrt(V.One - a);
            return If(Vector256.LessThan(x, V.Zero), C(MathF.PI) - r, r);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static V Sin(V x) { V q = x * x; return x * (V.One - q * (C(1f / 6f) - q * C(1f / 120f))); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static V Cos(V x) { V q = x * x; return V.One - q * (C(0.5f) - q * C(1f / 24f)); }
        /// <summary>Between the entries of a table with at least one entry after the last index.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static V Table(float* t, Vector256<int> i, V u) { V a = Get(t, i), b = Get(t + 1, i); return a + (b - a) * u; }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static V Get(float* t, Vector256<int> i)
        {
            if (Avx2.IsSupported) return Avx2.GatherVector256(t, i, 4);
            return Vector256.Create(t[i.GetElement(0)], t[i.GetElement(1)], t[i.GetElement(2)], t[i.GetElement(3)], t[i.GetElement(4)], t[i.GetElement(5)], t[i.GetElement(6)], t[i.GetElement(7)]);
        }
    }

    /// <summary>Eight of <see cref="Ghost"/> flown side by side, the same arithmetic on each: the look ahead in a quarter of the time.</summary>
    unsafe struct Ghosts
    {
        public JetSense Jet;
        public V3 P, V, U, F;
        public V Speed, Load, Alpha, Over, Brake, Switch;
        public float Mass, Best, RateV, RateG, RadiusV, RadiusG;

        public Ghosts(in Ghost g)
        {
            Jet = g.Jet; P = new V3(g.P); V = new V3(g.V); U = new V3(g.U); F = new V3(g.F);
            Speed = E.C(g.Speed); Load = E.C(g.Load); Alpha = E.C(g.Alpha); Over = Brake = Vector256<float>.Zero; Mass = g.Mass; Best = g.Best; RateV = g.RateV; RateG = g.RateG; RadiusV = g.RadiusV; RadiusG = g.RadiusG; Switch = E.C(g.Switch);
        }


        public readonly V3 Nose => F * E.Cos(Alpha) + U * E.Sin(Alpha);

        /// <summary>The lift that turns the path toward <paramref name="want"/>, and its size (m/s²).</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly void LiftToward(in V3 want, out V3 lift, out V size)
        {
            V c = V3.Dot(F, want);
            V3 perp = want - F * c;
            V s = perp.Length();
            V turn = Vector256.Min(E.Acos(c) * E.C(2.2f), E.C(1.2f)) * Speed;
            lift = V3.If(Vector256.GreaterThan(s, E.C(1e-4f)), perp * (Vector256<float>.One / s), U) * turn;
            V along = E.C(SimMath.G) * F.Y;
            lift = lift - F * along;
            lift.Y += E.C(SimMath.G);
            size = Vector256.Max(lift.Length(), E.C(1e-3f));
            lift = lift * (Vector256<float>.One / size);
        }


        public void Roll(in V3 lift, float dt)
        {
            V one = Vector256<float>.One;
            V c = Vector256.Min(Vector256.Max(V3.Dot(U, lift), -one), one);
            float most = Jet.Roll * Ghost.RollShare * dt;
            V there = Vector256.GreaterThan(c, E.C(0.9999f)) | Vector256.LessThanOrEqual(E.Acos(c), E.C(most));
            V3 side = lift - U * c;
            V l2 = V3.Dot(side, side);
            var cross = new V3(F.Y * U.Z - F.Z * U.Y, F.Z * U.X - F.X * U.Z, F.X * U.Y - F.Y * U.X);
            side = V3.If(Vector256.GreaterThan(l2, E.C(1e-8f)), side * (one / Vector256.Sqrt(l2)), cross);
            U = V3.If(there, lift, U * E.C(Quick.Cos(most)) + side * E.C(Quick.Sin(most)));
        }


        public readonly V Share(in V3 lift) => E.C(0.25f) + E.C(0.75f) * Vector256.Max(Vector256<float>.Zero, V3.Dot(U, lift));


        /// <summary><see cref="Ghost"/>'s, in eight lanes.</summary>
        private readonly V HoldCl(V qs, float w, V lapse, V mach, V burner, out V want)
        {
            V rate = Vector256.GreaterThan(Speed, Switch), v = E.If(rate, E.C(RateV), E.C(RadiusV)), holds = E.If(rate, E.C(RateG), E.C(RadiusG));
            V zero = Vector256<float>.Zero, left = Jet.Thrust(lapse, mach, Alpha, burner) - qs * Jet.Drag(zero, mach), spare = want = E.C(Mass) * ((v - Speed) * E.C(1f / HeldTurn.Settle) - E.C(SimMath.G) * Vector256.Max(-F.Y, zero));
            V slow = Vector256.GreaterThan(spare, zero);
            spare = E.If(slow, Vector256.Min(spare, E.C(HeldTurn.SpareShare) * Vector256.Max(left, zero)), spare);
            V cl = Vector256.Sqrt(Vector256.Max(left - spare, zero) / (qs * E.C(Jet.Polar)));
            V least = E.C(w) / qs * E.If(slow, Vector256<float>.One, Vector256.Max(Vector256<float>.One, holds * Speed / v));
            return Vector256.Min(Vector256.Max(cl, least), E.C(Jet.ClWork));
        }

        public void Fly(V n, V burner, float dt)
        {
            V one = Vector256<float>.One, zero = Vector256<float>.Zero;
            JetSense.Air(P.Y, out V rho, out V lapse, out V sound);
            float w = Mass * SimMath.G;
            V qs = E.C(0.5f * Jet.Area) * rho * Speed * Speed, mach = Speed / sound;
            V want = zero;
            if (RateV > 0f) Switch = E.If(Over, E.C(float.MaxValue), Switch);
            V cap = E.If(Over, Vector256.Min(E.C(Jet.OverG), qs * E.C(Jet.ClMax / w)), Vector256.Min(E.C(Jet.MaxG), RateV > 0f ? HoldCl(qs, w, lapse, mach, Vector256.AndNot(burner, Brake), out want) * qs * E.C(1f / w) : qs * E.C(Jet.ClWork / w)));
            V full = RateV > 0f ? Vector256.AndNot(Vector256.AndNot(Vector256.GreaterThanOrEqual(n, cap), Over), Brake) : zero;
            if (RateV > 0f && Cfg.Now.GateCool > 0f) burner = Vector256.AndNot(burner, full & Vector256.GreaterThan(Speed, E.If(Vector256.GreaterThan(Speed, Switch), E.C(RateV), E.C(RadiusV)) * E.C(Cfg.Now.GateCool)));
            n = Vector256.Min(Vector256.Max(n, zero), cap);
            Load += (n - Load) * E.C(Math.Min(1f, dt * 3f));
            Alpha = Jet.AlphaFor(Load * E.C(w) / Vector256.Max(qs, one));
            V thrust = Jet.Thrust(lapse, mach, Alpha, Vector256.AndNot(burner, Brake)), drag = Jet.Drag(Alpha, mach) + (Brake & E.C(Jet.BrakeCd));
            thrust = E.If(Brake, thrust * E.C(0.05f), thrust);
            thrust = E.If(Vector256.AndNot(full, burner), Vector256.Min(thrust, Vector256.Max(want + qs * drag, zero)), thrust);
            V along = (thrust * E.Cos(Alpha) - qs * drag) * E.C(1f / Mass);
            V3 acc = F * along + U * (Load * E.C(SimMath.G));
            acc.Y -= E.C(SimMath.G);
            V step = E.C(dt);
            V += acc * step;
            P += V * step;
            Speed = Vector256.Max(V.Length(), one);
            F = V * (one / Speed);
            U = V3.Unit(U - F * V3.Dot(U, F), U);
        }
    }

    public sealed unsafe partial class JetSense
    {
        private float* _clP, _cdP, _alphaP;
        private static float[] Pinned(float[] of) { var t = GC.AllocateArray<float>(of.Length, true); of.CopyTo(t, 0); return t; }
        private static float* At(float[] pinned) => (float*)Unsafe.AsPointer(ref pinned[0]);
        private float[] _cdT, _alphaT;
        private void Pin() { _cdT = Pinned(_cd); _alphaT = Pinned(_alphaFor); _cdP = At(_cdT); _alphaP = At(_alphaT); }


        private static V Of(float* t, V x)
        {
            x = E.Clamp01(x) * E.C(N);
            var i = Vector256.Min(Vector256.ConvertToInt32(Vector256.Floor(x)), Vector256.Create(N - 1));
            return E.Table(t, i, x - Vector256.ConvertToSingle(i));
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public V AlphaFor(V cl) => Of(_alphaP, cl * E.C(1f / ClMax));
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public V Drag(V alpha, V mach) => Of(_cdP, alpha * E.C(1f / AlphaMax)) + E.C(_f.WaveDrag) * E.Clamp01((mach - E.C(0.88f)) * E.C(4f));
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public V Thrust(V lapse, V mach, V alpha, V burner)
        {
            V one = Vector256<float>.One;
            V ram = E.Clamp01(mach * E.C(1f / _f.RamMach)), slow = (one - ram) * (one - ram);
            V t = E.C(_f.DryThrust) * (one - E.C(1f - _f.StaticDryShare) * slow);
            V clean = one - E.Clamp01((alpha - E.C(_f.BoostFadeAlpha)) * E.C(1f / Math.Max(_f.LeadingEdgeStart - _f.BoostFadeAlpha, 0.01f)));
            V more = E.C(_f.BurnerThrust - _f.DryThrust) * (one - E.C(1f - _f.StaticBurnerShare) * slow + E.C(_f.BurnerBoost * 4f) * ram * (one - ram) * clean);
            return (t + (more & burner)) * lapse;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void Air(V h, out V rho, out V lapse, out V sound)
        {
            V x = Vector256.Min(Vector256.Max(h * E.C(1f / 250f), Vector256<float>.Zero), E.C(100f));
            var i = Vector256.ConvertToInt32(Vector256.Floor(x));
            V u = x - Vector256.ConvertToSingle(i);
            rho = E.Table(At(Rho), i, u); lapse = E.Table(At(Lap), i, u); sound = E.Table(At(Snd), i, u);
        }
    }

    public sealed partial class Foresight
    {
        /// <summary>What eight moves ask for (<see cref="Direct"/>), one in each lane.</summary>
        private struct Asks
        {
            public V Trail, Back, High, Lead, Lag, Flat, Straight, Pull, Up, CosO, SinO, G, Held, Burner, Over, Brake, Rolls;
            public Asks(ReadOnlySpan<Move> mv, Cfg c, float maxG)
            {
                const int L = 8;
                Span<float> trail = stackalloc float[L], back = stackalloc float[L], high = stackalloc float[L], lead = stackalloc float[L], lag = stackalloc float[L], flat = stackalloc float[L], straight = stackalloc float[L], pull = stackalloc float[L], up = stackalloc float[L],
                    co = stackalloc float[L], si = stackalloc float[L], g = stackalloc float[L], held = stackalloc float[L], burn = stackalloc float[L], over = stackalloc float[L], brake = stackalloc float[L], rolls = stackalloc float[L];
                float yes = BitConverter.Int32BitsToSingle(-1);
                for (int i = 0; i < L; i++)
                {
                    var m = mv[i];
                    lead[i] = m is Move.Lead or Move.Keep or Move.OverLead or Move.BrakeLead ? yes : 0f;
                    trail[i] = Trails(m) ? yes : 0f; back[i] = m == Move.TrailFar ? c.TrailBack * 2.5f : c.TrailBack;
                    high[i] = m == Move.TrailHigh ? c.TrailUp : m == Move.TrailLow ? -c.TrailUp : 0f;
                    lag[i] = m is Move.Lag or Move.BrakeLag ? yes : 0f;
                    up[i] = m == Move.HighYoYo ? c.YoYo : m == Move.LowYoYo ? -c.YoYo * 0.6f : 0f;
                    flat[i] = m == Move.Extend ? yes : 0f;
                    straight[i] = m is Move.Unload or Move.Wait ? yes : 0f;
                    if (m == Move.Wait) up[i] = 0.02f; else if (m == Move.Unload) up[i] = -0.1f;
                    bool pulls = m is >= Move.Pull0 and <= Move.Hold315 or > Move.OverLead and <= Move.Over270 or >= Move.Brake0 and <= Move.Brake225;
                    pull[i] = pulls ? yes : 0f;
                    float o = !pulls ? 0f : Spin(m) != 0 ? Spin(m) * c.TailSpin * SimMath.Deg2Rad : Clock(m) * SimMath.Deg2Rad;
                    rolls[i] = Spin(m) != 0 ? yes : 0f;
                    co[i] = MathF.Cos(o); si[i] = MathF.Sin(o);
                    bool h = m == Move.Keep || m is >= Move.Hold45 and <= Move.Hold315;
                    held[i] = h ? yes : 0f;
                    g[i] = IsOver(m) ? maxG * 1.5f : m == Move.Extend ? 5f : m == Move.Unload ? 1.5f : m == Move.Wait ? 1.2f : maxG;
                    burn[i] = h || m is Move.LowYoYo or Move.Extend or Move.Unload ? yes : 0f;
                    over[i] = IsOver(m) ? yes : 0f;
                    brake[i] = Brakes(m) ? yes : 0f;
                }
                Trail = Vector256.Create<float>(trail); Back = Vector256.Create<float>(back); High = Vector256.Create<float>(high);
                Lead = Vector256.Create<float>(lead); Lag = Vector256.Create<float>(lag); Flat = Vector256.Create<float>(flat); Straight = Vector256.Create<float>(straight);
                Pull = Vector256.Create<float>(pull); Up = Vector256.Create<float>(up); CosO = Vector256.Create<float>(co); SinO = Vector256.Create<float>(si);
                G = Vector256.Create<float>(g); Held = Vector256.Create<float>(held); Burner = Vector256.Create<float>(burn); Over = Vector256.Create<float>(over); Brake = Vector256.Create<float>(brake); Rolls = Vector256.Create<float>(rolls);
            }
        }

        /// <summary>As <see cref="Look"/>, eight moves at a time.</summary>
        private void Look8(World w, in Ghost m0, in Ghost f0, ReadOnlySpan<Move> mv, Ghost[] path, Cfg c, float ground0, Span<float> v)
        {
            V one = Vector256<float>.One, zero = Vector256<float>.Zero;
            float dt = c.PlanStep, weight = 0f, fade = 1f, keep = MathF.Exp(-dt / c.PlanFade);
            int steps = Math.Min(_path.Length, (int)(c.PlanAhead / dt)), first = (int)(c.PlanFirst / dt);
            Span<float> gr = stackalloc float[8];
            Span<Move> after = stackalloc Move[8];
            for (int i = 0; i < 8; i++) after[i] = mv[i] is Move.Extend or Move.Unload or Move.TrailOn ? mv[i] : Sells(mv[i], c) ? Move.OverLead : c.ThenKeep ? Move.Keep : Move.Lead;
            var now = new Asks(mv, c, m0.Jet.MaxG); var then = new Asks(after, c, m0.Jet.MaxG);
            var me = new Ghosts(m0); var foe = new Ghosts(f0);
            V sum = zero, worst = E.C(float.MaxValue), ground = E.C(ground0), step = E.C(dt);
            V3 mine = me.Nose; _aimOurs8 = _aimTheirs8 = zero; _barOurs8 = E.C(_theirSeat ? _bar1 : _bar0); _barTheirs8 = E.C(_theirSeat ? _bar0 : _bar1);
            for (int i = 0; i < steps; i++)
            {
                if (i == first) now = then;
                V3 to = foe.P - me.P;
                V dist = to.Length(), d = Vector256.Max(dist, one);
                V3 dir = to * (one / d);
                // What each lane's move asks for.
                V t = Vector256.Min(d * E.C(0.001f), E.C(2f));
                V3 chase = to + (foe.V - V3.If(Vector256.LessThan(d, E.C(1600f)), me.V, default)) * t + foe.U * (foe.Load * E.C(SimMath.G) * E.C(0.5f) * t * t);
                V3 yo = dir; yo.Y += now.Up;
                V3 want = V3.If(now.Lead, chase, V3.If(now.Lag, to - foe.V * E.C(c.LagTime), yo));
                want = V3.If(now.Flat, new V3(-dir.X, E.C(0.05f), -dir.Z), want);
                want = V3.If(now.Straight, new V3(me.F.X, me.F.Y + now.Up, me.F.Z), want);
                if (c.PlanTrail > 0f) { V3 tr = Trail8(to, foe, now.Back); tr.Y += now.High; want = V3.If(now.Trail, tr, want); }
                want = V3.Unit(want, dir);
                me.LiftToward(want, out V3 lift, out V size);
                V3 right = V3.Unit(new V3(me.F.Z, zero, -me.F.X), new V3(SimMath.Right));
                var up = new V3(me.F.Y * right.Z, me.F.Z * right.X - me.F.X * right.Z, -me.F.Y * right.X);
                // A barrel roll goes on from the wings as they are, not from the horizon.
                right = V3.If(now.Rolls, new V3(me.U.Y * me.F.Z - me.U.Z * me.F.Y, me.U.Z * me.F.X - me.U.X * me.F.Z, me.U.X * me.F.Y - me.U.Y * me.F.X), right);
                up = V3.If(now.Rolls, me.U, up);
                lift = V3.If(now.Pull, V3.Unit(up * now.CosO + right * now.SinO, me.U), lift);
                V g = now.G;
                JetSense.Air(me.P.Y, out V rho, out _, out _);
                V hold = Vector256.Max(E.C(1.2f), E.C(0.62f * 0.5f * m0.Jet.Area * m0.Jet.ClWork / (m0.Mass * SimMath.G)) * rho * me.Speed * me.Speed);
                g = E.If(now.Held, hold, g);
                V burner = now.Burner | Vector256.LessThan(me.Speed, E.C(m0.Best * c.BurnBelow));
                me.Over = now.Over; me.Brake = now.Brake;
                if (c.PlanCash)
                {
                    V cash = now.Lead & Vector256.LessThan(d, E.C(c.CashRange)) & Vector256.GreaterThan(me.Speed, E.C(m0.Best * c.CashFloor)) & Vector256.GreaterThan(V3.Dot(me.Nose, want), E.C(MathF.Cos(c.CashAngle * SimMath.Deg2Rad)));
                    me.Over |= cash; g = E.If(cash, E.C(m0.Jet.MaxG * 1.5f), g);
                }
                V3 meV = me.V;
                me.Roll(lift, dt);
                me.Fly(E.If(now.Pull, g, Vector256.Min(size * E.C(1f / SimMath.G), g)) * me.Share(lift), burner, dt);
                if (path == null)
                {
                    V3 at = V3.Unit(me.V * Vector256.Min(dist * E.C(1f / 900f), one) - to, foe.F);
                    foe.LiftToward(at, out V3 fl, out V fs);
                    V fb = Vector256.LessThan(foe.Speed, E.C(f0.Best));
                    foe.Roll(fl, dt);
                    foe.Fly(Vector256.Min(fs * E.C(1f / SimMath.G), E.C(f0.Jet.MaxG)) * foe.Share(fl), fb, dt);
                }
                else foe = new Ghosts(path[i]);
                if (i % 4 == 3) { for (int k = 0; k < 8; k++) gr[k] = Eyes.Ground(w, new Vector3(me.P.X.GetElement(k), 0f, me.P.Z.GetElement(k))); ground = Vector256.Create<float>(gr); }
                worst = Vector256.Min(worst, me.P.Y + me.V.Y * E.C(1.5f) - ground);
                sum += E.C(fade) * Judge8(me, foe, c);
                weight += fade;
                fade *= keep;
            }
            V value = sum * E.C(1f / weight);
            V energy = (me.P.Y - foe.P.Y + (me.Speed * me.Speed - foe.Speed * foe.Speed) * E.C(1f / (2f * SimMath.G))) * E.C(1f / 1500f);
            value += E.C(_k.Speed) * Vector256.Min(zero, me.Speed * E.C(1f / m0.Best) - E.C(c.SpeedWant));
            value -= E.C(3f / c.PlanFloor) * Vector256.Max(zero, E.C(c.PlanFloor) - worst);
            if (c.PlanReserve > 0f) value -= E.C(3f / c.PlanReserve) * Vector256.Max(zero, E.C(c.PlanReserve) - (me.P.Y - ground + me.Speed * me.Speed * E.C(1f / (2f * SimMath.G))));
            for (int k = 0; k < 8; k++) v[k] = value.GetElement(k) + _k.Energy * MathF.Tanh(energy.GetElement(k));
        }


        private V Judge8(in Ghosts me, in Ghosts foe, Cfg c)
        {
            V one = Vector256<float>.One;
            V3 to = foe.P - me.P;
            V d = Vector256.Max(to.Length(), one);
            V3 dir = to * (one / d), mine = me.Nose, theirs = foe.Nose;
            V a = E.Acos(V3.Dot(mine, dir)), b = E.Acos(-V3.Dot(theirs, dir));
            V near = one / (one + d * E.C(1f / c.PlanNear));
            V v = E.C(_k.Angle / MathF.PI) * (b - a) * near - E.C(_k.Range / 3000f) * d;
            V ours = E.C(_k.Gun) * Gun8(me, foe, to, mine, d, c, false, ref _aimOurs8), other = E.C(_k.Threat) * Gun8(foe, me, default(V3) - to, theirs, d, c, true, ref _aimTheirs8);
            if (_k.Mute > 0f) ours = Vector256.ConditionalSelect(Vector256.LessThan(b, E.C(_k.Mute)), V.Zero, ours);
            if (_k.FoeMute > 0f) other = Vector256.ConditionalSelect(Vector256.LessThan(a, E.C(_k.FoeMute)), V.Zero, other);
            v += ours - other;
            V lockOurs = Lock8(a, b), lockOther = Lock8(b, a);
            if (c.LockReal > 0f || c.LockedReal > 0f)
            {
                V between = E.Acos(V3.Dot(mine, theirs));
                lockOurs += (LockNow8(a, between, d) - lockOurs) * E.C(c.LockReal); lockOther += (LockNow8(b, between, d) - lockOther) * E.C(c.LockedReal);
            }
            v += E.C(_k.Lock) * lockOurs - E.C(_k.Locked) * lockOther;
            if (c.WBar > 0f || c.WBarred > 0f)
            {
                V between = E.Acos(V3.Dot(mine, theirs)), edge = E.C(WeaponDefs.Lock.Cone * SimMath.Deg2Rad), drain = E.C(WeaponDefs.Lock.Drain * c.PlanStep); float build = WeaponDefs.Lock.Build * c.PlanStep;
                _barOurs8 = Vector256.Max(V.Zero, _barOurs8 + LockNow8(a, between, d) * E.C(build * (_theirSeat ? _heat0 : _heat1)) - (drain & Vector256.GreaterThan(a, edge)));
                _barTheirs8 = Vector256.Max(V.Zero, _barTheirs8 + LockNow8(b, between, d) * E.C(build * (_theirSeat ? _heat1 : _heat0)) - (drain & Vector256.GreaterThan(b, edge)));
                V x = Vector256.Min(_barOurs8 * E.C(1f / c.BarFull), one), y = Vector256.Min(_barTheirs8 * E.C(1f / c.BarFull), one);
                v += E.C(c.WBar * (_theirSeat ? _barredWorth : _barWorth)) * x * x - E.C(c.WBarred * (_theirSeat ? _barWorth : _barredWorth)) * y * y;
            }
            if (c.WRoom > 0f) v -= E.C(c.WRoom) * E.Clamp01(a * E.C(2f / MathF.PI) - one) * E.Clamp01(one - b * E.C(2f / MathF.PI)) * E.Clamp01(E.C(2f) - d * E.C(2f / c.RoomAt));
            if (_k.Zone != 0f || _k.Past != 0f)
            {
                V behind = E.Clamp01(b * E.C(2f / MathF.PI) - one), away = (d - E.C(c.ZoneAt)) * E.C(1f / c.ZoneWide);
                v += E.C(_k.Zone) * behind * (one - a * E.C(1f / MathF.PI)) / (one + away * away);
                V over = V3.Dot(me.V - foe.V, dir) - Vector256.Max(V.Zero, d - E.C(c.ZoneAt)) * E.C(1f / c.PastTime);
                v -= E.C(_k.Past) * E.Clamp01(behind * E.C(4f)) * E.Clamp01(over * E.C(0.005f)) * E.Clamp01(E.C(2f) - d * E.C(0.001f));
            }
            return v;
        }


        private V _aimOurs8, _aimTheirs8, _barOurs8, _barTheirs8;

        /// <summary>As <see cref="Hits"/>.</summary>
        private static V Hits8(in Ghosts t, in V3 dir, V d, V near, float dt, ref V aim)
        {
            var g = WeaponDefs.Gun; V one = Vector256<float>.One, zero = Vector256<float>.Zero, step = E.C(dt);
            V tail = V3.Dot(t.Nose, dir), build = E.Clamp01((E.C(g.FarRange) - d) * E.C(1f / (g.FarRange - g.CloseRange))) * E.Clamp01((E.Acos(-tail) - E.C(1.833f)) * E.C(1f / 0.5236f)) * near;
            V top = Vector256.Min(one, build * build * E.C(GunDef.FullLock));
            aim = E.If(Vector256.LessThan(aim, top), Vector256.Min(top, aim + build * step), Vector256.Max(top, aim - step));
            V up = V3.Dot(t.U, dir), side2 = Vector256.Max(zero, one - tail * tail - up * up);
            V size = Vector256.Sqrt(E.C(734f) * tail * tail + E.C(18350f) * up * up + E.C(1249f) * side2), cone = (E.C(g.SpreadRadians) + E.C(g.TightSpread - g.SpreadRadians) * aim) * d * E.C(2f);
            return size / (size + cone * cone) * E.Clamp01((E.C(g.FarRange + 50f) - d) * E.C(0.01f));
        }

        private static V Gun8(in Ghosts s, in Ghosts t, in V3 to, in V3 nose, V d, Cfg c, bool threat, ref V aim)
        {
            float real = threat ? c.ThreatReal : c.GunReal;
            float wide = threat && c.ThreatWide > 0f ? c.ThreatWide : c.GunWide, far = threat && c.ThreatFar > 0f ? c.ThreatFar : c.GunFar;
            V one = Vector256<float>.One, time = d * E.C(1f / 1050f);
            V3 lead = to + (t.V - s.V) * time + t.U * (t.Load * E.C(0.5f * SimMath.G) * time * time);
            V off = E.Acos(V3.Dot(nose, lead) / Vector256.Max(lead.Length(), one)) * E.C(1f / (wide * SimMath.Deg2Rad));
            V inside = E.C(far) - d;
            V plain = E.Clamp01(inside * E.C(1f / c.GunFade)) * (one + E.C(c.GunClose) * E.Clamp01(inside * E.C(1f / (far - 152f)))) / (one + off * off);
            if (real <= 0f) return plain;
            V near = one / (one + off * off);
            return plain + (Hits8(t, to * (one / d), d, near, c.PlanStep, ref aim) * E.C(1f + c.GunClose) * near - plain) * E.C(real);
        }


        /// <summary>As <see cref="Trail"/>.</summary>
        private static V3 Trail8(in V3 to, in Ghosts foe, V back)
        {
            V one = Vector256<float>.One;
            V v2 = Vector256.Max(V3.Dot(foe.V, foe.V), one);
            V3 f = foe.V * (one / Vector256.Sqrt(v2)), n = foe.U * (foe.Load * E.C(SimMath.G));
            n = n - f * V3.Dot(n, f);
            V a = Vector256.Max(n.Length(), one), r = v2 / a, turn = Vector256.Min(back / r, E.C(1.2f)), si = E.Sin(turn), co = E.Cos(turn);
            n = n * (one / a);
            return to - f * (r * si) + n * (r * (one - co)) + (f * co - n * si) * (E.C(TrailOnward) - (back - turn * r));
        }

        private static V LockNow8(V off, V between, V d)
        {
            var k = WeaponDefs.Lock;
            return E.Clamp01(E.C((k.Cone + 5f) * 0.1f) - off * E.C(SimMath.Rad2Deg * 0.1f)) * E.Clamp01(Vector256<float>.One - between * E.C(SimMath.Rad2Deg / k.NoAspect)) * (Vector256<float>.One - E.C(1f - k.BuildFar) * E.Clamp01((d - E.C(k.BuildNear)) * E.C(1f / (k.TopFar - k.BuildNear))));
        }

        private static V Lock8(V off, V aspect)
        {
            V x = Vector256.Max(Vector256<float>.Zero, Vector256<float>.One - off * E.C(SimMath.Rad2Deg / 20f)), r = aspect * E.C(1f / MathF.PI);
            return x * x * (E.C(0.05f) + E.C(0.95f) * r * r * r);
        }
    }
}
