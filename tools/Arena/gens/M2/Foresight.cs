using System;
using System.Collections.Concurrent;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Gens.M2
{
    /// <summary>What a pilot knows of a jet type by heart: how much lift and drag each angle of attack gives, and its engine.</summary>
    public sealed class JetSense
    {
        private const int N = 64;
        private readonly float[] _cl = new float[N + 1], _cd = new float[N + 1], _alphaFor = new float[N + 1];
        public readonly float AlphaMax, ClMax, Area, MaxG, Roll;
        private readonly Airframe _f;

        private static readonly ConcurrentDictionary<(Airframe, float), JetSense> All = new ConcurrentDictionary<(Airframe, float), JetSense>();
        public static JetSense Of(Aircraft a) => All.GetOrAdd((a.Body.Frame, a.Body.WorkAlpha), k => new JetSense(k.Item1, a.Body.Fbw, k.Item2));

        private JetSense(Airframe f, FlyByWire fbw, float alphaMax)
        {
            _f = f; AlphaMax = alphaMax; Area = f.WingArea; MaxG = fbw.MaxG; Roll = fbw.RollRate;
            for (int i = 0; i <= N; i++)
            {
                float al = alphaMax * i / N;
                _cl[i] = f.Lift.Steady(al);
                _cd[i] = f.CD(new AeroState { Alpha = al, Attached = f.Lift.SteadyAttached(al) });
            }
            ClMax = _cl[N];
            for (int i = 0, k = 0; i <= N; i++)
            {
                float cl = ClMax * i / N;
                while (k < N - 1 && _cl[k + 1] < cl) k++;
                _alphaFor[i] = alphaMax * (k + SimMath.Clamp01((cl - _cl[k]) / Math.Max(_cl[k + 1] - _cl[k], 1e-6f))) / N;
            }
        }

        private static float At(float[] t, float x) { x = SimMath.Clamp(x, 0f, 1f) * N; int i = Math.Min((int)x, N - 1); return t[i] + (t[i + 1] - t[i]) * (x - i); }
        public float AlphaFor(float cl) => At(_alphaFor, cl / ClMax);
        public float Drag(float alpha, float mach) => At(_cd, alpha / AlphaMax) + _f.WaveDrag * SimMath.Clamp01((mach - 0.88f) / 0.25f);
        /// <summary>N, with the engine wound up.</summary>
        public float Thrust(float lapse, float mach, float alpha, bool burner)
        {
            float ram = SimMath.Clamp01(mach / _f.RamMach), slow = (1f - ram) * (1f - ram);
            float t = _f.DryThrust * (1f - (1f - _f.StaticDryShare) * slow);
            if (burner)
            {
                float clean = 1f - SimMath.Clamp01((alpha - _f.BoostFadeAlpha) / Math.Max(_f.LeadingEdgeStart - _f.BoostFadeAlpha, 0.01f));
                t += (_f.BurnerThrust - _f.DryThrust) * (1f - (1f - _f.StaticBurnerShare) * slow + _f.BurnerBoost * 4f * ram * (1f - ram) * clean);
            }
            return t * lapse;
        }

        // Air by height, every 250 m to 25 km.
        private static readonly float[] Rho = Air(Atmosphere.Density), Lap = Air(h => FlightBody.Lapse(Atmosphere.Density(h))), Snd = Air(Atmosphere.SpeedOfSound);
        private static float[] Air(Func<float, float> of) { var t = new float[102]; for (int i = 0; i < t.Length; i++) t[i] = of(i * 250f); return t; }
        public static void Air(float h, out float rho, out float lapse, out float sound)
        {
            float x = SimMath.Clamp(h / 250f, 0f, 100f); int i = (int)x; float u = x - i;
            rho = Rho[i] + (Rho[i + 1] - Rho[i]) * u; lapse = Lap[i] + (Lap[i + 1] - Lap[i]) * u; sound = Snd[i] + (Snd[i + 1] - Snd[i]) * u;
        }
    }

    /// <summary>
    /// A jet as a pilot pictures it a few seconds ahead: a point that flies where its lift, thrust and weight take it, rolls no
    /// faster than it can and pulls no harder than its wing or its limit. Nothing here is the simulation's own state but the
    /// start, which is what anyone in the fight can see.
    /// </summary>
    public struct Ghost
    {
        public JetSense Jet;
        public Vector3 P, V, U, F; // place, velocity, lift direction, flight path (unit)
        public float Speed, Load, Alpha, Mass, Best;

        public Ghost(Aircraft a, bool mine)
        {
            Jet = JetSense.Of(a);
            P = a.Position; V = a.Velocity; Speed = Math.Max(V.Length(), 1f); F = V / Speed;
            Mass = a.Body.Mass; Best = a.BestTurnSpeed;
            Vector3 lift = a.Acceleration + new Vector3(0, SimMath.G, 0);
            lift -= F * Vector3.Dot(lift, F);
            Load = Math.Min(lift.Length() / SimMath.G, Jet.MaxG * 1.5f);
            Vector3 up = mine || Load < 1.5f ? a.Up : lift;
            U = SimMath.SafeNormalize(up - F * Vector3.Dot(up, F), a.Up);
            Alpha = a.Body.Alpha;
        }

        // Flown for real, a move starts late: the stick, the ailerons and the roll take their time. Measured (Arena ghost): this halves the error.
        private const float RollShare = 0.27f;

        public readonly Vector3 Nose => F * MathF.Cos(Alpha) + U * MathF.Sin(Alpha);

        /// <summary>One step toward flying along <paramref name="want"/> (unit), pulling at most <paramref name="g"/>.</summary>
        public void Toward(Vector3 want, float g, bool burner, float dt)
        {
            float c = Vector3.Dot(F, want);
            Vector3 perp = want - F * c;
            float s = perp.Length();
            Vector3 weight = new Vector3(0, -SimMath.G, 0) + F * (SimMath.G * F.Y); // across the path
            float turn = Math.Min(MathF.Atan2(s, c) * 2.2f, 1.2f) * Speed;
            Vector3 lift = (s > 1e-4f ? perp / s : U) * turn - weight;
            float size = Math.Max(lift.Length(), 1e-3f);
            lift /= size;
            Roll(lift, dt);
            float n = Math.Min(size / SimMath.G, g) * (0.25f + 0.75f * Math.Max(0f, Vector3.Dot(U, lift)));
            Fly(n, burner, dt);
        }

        /// <summary>One step pulling <paramref name="g"/> with the lift rolled toward <paramref name="lift"/> (a direction across the path).</summary>
        public void Pull(Vector3 lift, float g, bool burner, float dt)
        {
            lift = SimMath.SafeNormalize(lift - F * Vector3.Dot(lift, F), U);
            Roll(lift, dt);
            Fly(g * (0.25f + 0.75f * Math.Max(0f, Vector3.Dot(U, lift))), burner, dt);
        }

        private void Roll(Vector3 lift, float dt)
        {
            float c = SimMath.Clamp(Vector3.Dot(U, lift), -1f, 1f);
            if (c > 0.9999f) { U = lift; return; }
            float angle = MathF.Acos(c), most = Jet.Roll * RollShare * dt;
            if (angle <= most) { U = lift; return; }
            Vector3 side = lift - U * c;
            side = side.LengthSquared() > 1e-8f ? Vector3.Normalize(side) : Vector3.Cross(F, U);
            U = U * MathF.Cos(most) + side * MathF.Sin(most);
        }

        /// <summary>One step at this load factor with the wings where they are.</summary>
        public void Fly(float n, bool burner, float dt)
        {
            JetSense.Air(P.Y, out float rho, out float lapse, out float sound);
            float qs = 0.5f * rho * Speed * Speed * Jet.Area, w = Mass * SimMath.G, mach = Speed / sound;
            n = SimMath.Clamp(n, 0f, Math.Min(Jet.MaxG, qs * Jet.ClMax / w));
            Load += (n - Load) * Math.Min(1f, dt * 3f);
            Alpha = Jet.AlphaFor(Load * w / Math.Max(qs, 1f));
            float along = (Jet.Thrust(lapse, mach, Alpha, burner) * MathF.Cos(Alpha) - qs * Jet.Drag(Alpha, mach)) / Mass;
            V += (F * along + U * (Load * SimMath.G) - new Vector3(0, SimMath.G, 0)) * dt;
            P += V * dt;
            Speed = Math.Max(V.Length(), 1f);
            F = V / Speed;
            U = SimMath.SafeNormalize(U - F * Vector3.Dot(U, F), U);
        }
    }

    /// <summary>
    /// Looking ahead: each of a pilot's moves flown a few seconds on in the head, against an enemy that goes on as it is and one
    /// that turns to fight, and the one that comes out best is flown. What "best" weighs is <see cref="Cfg"/>'s.
    /// </summary>
    public sealed class Foresight
    {
        /// <summary>The moves: three pursuits, eight full pulls round the clock, four at the pull the engine holds, and leaving.</summary>
        public enum Move { Lead, Pure, Lag, HighYoYo, LowYoYo, Pull0, Pull45, Pull90, Pull135, Pull180, Pull225, Pull270, Pull315, Hold45, Hold90, Hold270, Hold315, Extend, Unload }
        private const int Moves = 19;

        public Move Best { get; private set; } = Move.Lead;
        private readonly float[] _calm = new float[Moves];
        private readonly int[] _order = new int[Moves];
        private float _next;
        private int _foe = -1;
        public float Value { get; private set; }

        /// <summary>The move to fly now, thought over every <see cref="Cfg.PlanEvery"/> s.</summary>
        public Move Pick(World w, Aircraft me, Aircraft foe, Cfg c)
        {
            if (w.Time < _next && _foe == foe.Id) return Best;
            bool same = _foe == foe.Id;
            _foe = foe.Id; _next = w.Time + c.PlanEvery;
            var m0 = new Ghost(me, true); var f0 = new Ghost(foe, false);
            float ground = w.Surface(me.Position);
            Move best = Best; float top = float.MinValue;
            // Every move against an enemy that goes on as it is, then the promising ones against one that turns to fight.
            for (int i = 0; i < Moves; i++) { _calm[i] = Look(w, m0, f0, (Move)i, false, c, ground) + (same && (Move)i == Best ? c.PlanKeep : 0f); _order[i] = i; }
            Array.Sort(_order, (x, y) => _calm[x] != _calm[y] ? _calm[y].CompareTo(_calm[x]) : x.CompareTo(y));
            for (int k = 0; k < Math.Min(Moves, (int)c.PlanDeep); k++)
            {
                int i = _order[k];
                float a = _calm[i], b = Look(w, m0, f0, (Move)i, true, c, ground) + (same && (Move)i == Best ? c.PlanKeep : 0f);
                float v = (a + b) * 0.5f * (1f - c.PlanWary) + Math.Min(a, b) * c.PlanWary;
                if (v > top) { top = v; best = (Move)i; }
            }
            Value = top;
            return Best = best;
        }

        private static float Look(World w, Ghost me, Ghost foe, Move mv, bool fights, Cfg c, float ground)
        {
            float dt = c.PlanStep, sum = 0f, weight = 0f, fade = 1f, keep = MathF.Exp(-dt / c.PlanFade);
            int steps = (int)(c.PlanAhead / dt), first = (int)(c.PlanFirst / dt);
            float worst = float.MaxValue;
            for (int i = 0; i < steps; i++)
            {
                Vector3 to = foe.P - me.P;
                Apply(ref me, foe, i < first ? mv : mv >= Move.Extend ? mv : Move.Lead, to, c, dt);
                if (fights)
                {
                    float dd = to.Length();
                    foe.Toward(SimMath.SafeNormalize(-to + me.V * Math.Min(dd / 900f, 1f), foe.F), foe.Jet.MaxG, foe.Speed < foe.Best, dt);
                }
                else foe.Fly(foe.Load, false, dt);
                if (i % 4 == 3) ground = w.Surface(me.P);
                worst = Math.Min(worst, me.P.Y + me.V.Y * 1.5f - ground);
                sum += fade * Judge(me, foe, c);
                weight += fade;
                fade *= keep;
            }
            float v = sum / weight;
            float energy = me.P.Y - foe.P.Y + (me.Speed * me.Speed - foe.Speed * foe.Speed) / (2f * SimMath.G);
            v += c.WEnergy * MathF.Tanh(energy / 1500f);
            v += c.WSpeed * Math.Min(0f, me.Speed / me.Best - c.SpeedWant);
            if (worst < 300f) v -= 3f * (300f - worst) / 300f;
            return v;
        }

        /// <summary>How good a moment is: guns and locks either way, whose nose is nearer whom, and the distance.</summary>
        private static float Judge(in Ghost me, in Ghost foe, Cfg c)
        {
            Vector3 to = foe.P - me.P;
            float d = Math.Max(to.Length(), 1f);
            Vector3 dir = to / d, mine = me.Nose, theirs = foe.Nose;
            float a = MathF.Acos(SimMath.Clamp(Vector3.Dot(mine, dir), -1f, 1f)), b = MathF.Acos(SimMath.Clamp(-Vector3.Dot(theirs, dir), -1f, 1f));
            float near = 1f / (1f + d / c.PlanNear);
            float v = c.WAngle * (b - a) / MathF.PI * near - c.WRange * d / 3000f;
            if (d < 1500f)
            {
                v += c.WGun * Gun(me, foe, mine, d, c) - c.WThreat * Gun(foe, me, theirs, d, c);
            }
            v += c.WLock * Lock(a, b) - c.WLocked * Lock(b, a);
            return v;
        }

        private static float Gun(in Ghost s, in Ghost t, Vector3 nose, float d, Cfg c)
        {
            float time = d / 1050f;
            Vector3 lead = t.P - s.P + (t.V - s.V) * time + (t.U * t.Load * SimMath.G) * (0.5f * time * time);
            float off = MathF.Acos(SimMath.Clamp(Vector3.Dot(nose, lead) / Math.Max(lead.Length(), 1f), -1f, 1f)) / (c.GunWide * SimMath.Deg2Rad);
            return SimMath.Clamp01((1300f - d) / 500f) / (1f + off * off);
        }

        /// <summary>How fast a heat seeker would lock, 0 to 1: the other in the cone off the nose, from behind it.</summary>
        private static float Lock(float off, float aspect)
        {
            float x = 1f - off * SimMath.Rad2Deg / 20f;
            if (x <= 0f) return 0f;
            float r = aspect / MathF.PI;
            return x * x * (0.05f + 0.95f * r * r * r);
        }

        public static void Test(ref Ghost me, in Ghost foe, Move mv, Cfg c, float dt) => Apply(ref me, foe, mv, foe.P - me.P, c, dt);

        private static void Apply(ref Ghost me, in Ghost foe, Move mv, Vector3 to, Cfg c, float dt)
        {
            Direct(mv, me.P, me.V, me.F, me.Speed, me.Best, me.Load, foe.P, foe.V, foe.U * (foe.Load * SimMath.G), to, c, me.Jet.MaxG, out Vector3 want, out bool pull, out float g, out bool burner);
            if (g < 0f) g = Held(me);
            if (pull) me.Pull(want, g, burner, dt); else me.Toward(want, g, burner, dt);
        }

        /// <summary>The load factor at the edge of the buffet: about what the engine can hold.</summary>
        private static float Held(in Ghost j)
        {
            JetSense.Air(j.P.Y, out float rho, out _, out _);
            return Math.Max(1.2f, 0.62f * 0.5f * rho * j.Speed * j.Speed * j.Jet.Area * j.Jet.ClMax / (j.Mass * SimMath.G));
        }

        /// <summary>
        /// What a move asks for at a moment: a direction to fly (<paramref name="pull"/> false) or a side to pull to, how hard
        /// (below 0: what the engine holds) and whether on the burner. Flown the same in the head and at the stick.
        /// </summary>
        public static void Direct(Move mv, Vector3 p, Vector3 v, Vector3 f, float speed, float best, float load, Vector3 fp, Vector3 fv, Vector3 fa, Vector3 to, Cfg c, float maxG,
            out Vector3 want, out bool pull, out float g, out bool burner)
        {
            float d = Math.Max(to.Length(), 1f);
            Vector3 dir = to / d;
            pull = false; g = maxG; burner = speed < best * c.BurnBelow;
            switch (mv)
            {
                case Move.Lead:
                {
                    float t = Math.Min(d / 1000f, 2f);
                    want = SimMath.SafeNormalize(to + (fv - (d < 1600f ? v : Vector3.Zero)) * t + fa * (0.5f * t * t), dir);
                    return;
                }
                case Move.Pure: want = dir; return;
                case Move.Lag: want = SimMath.SafeNormalize(to - fv * c.LagTime, dir); return;
                case Move.HighYoYo: want = SimMath.SafeNormalize(dir + new Vector3(0, c.YoYo, 0), dir); return;
                case Move.LowYoYo: want = SimMath.SafeNormalize(dir - new Vector3(0, c.YoYo * 0.6f, 0), dir); burner = true; return;
                case Move.Extend: want = SimMath.SafeNormalize(SimMath.Flat(-dir) + new Vector3(0, 0.05f, 0), f); burner = true; g = 5f; return;
                case Move.Unload: want = SimMath.SafeNormalize(f - new Vector3(0, 0.1f, 0), f); burner = true; g = 1.5f; return;
            }
            // Round the clock, seen along the path: 0 is straight up, 90 to the right.
            float o = mv switch { Move.Pull0 => 0f, Move.Pull45 => 45f, Move.Pull90 => 90f, Move.Pull135 => 135f, Move.Pull180 => 180f, Move.Pull225 => 225f, Move.Pull270 => 270f, Move.Pull315 => 315f,
                                  Move.Hold45 => 45f, Move.Hold90 => 80f, Move.Hold270 => 280f, _ => 315f } * SimMath.Deg2Rad;
            Vector3 right = SimMath.SafeNormalize(Vector3.Cross(SimMath.Up, f), SimMath.Right);
            Vector3 up = Vector3.Cross(f, right);
            want = up * MathF.Cos(o) + right * MathF.Sin(o);
            pull = true;
            if (mv >= Move.Hold45) { g = -1f; burner = true; }
        }
    }
}
