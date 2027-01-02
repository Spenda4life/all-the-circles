using System;
using System.Collections.Concurrent;
using System.Numerics;
using System.Runtime.Intrinsics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Gens.P12
{
    /// <summary>What a pilot knows of a jet type by heart: how much lift and drag each angle of attack gives, and its engine.</summary>
    public sealed partial class JetSense
    {
        private const int N = 64;
        /// <summary>Of the alpha limit: how deep a pull with the limiter off goes, a little short of it.</summary>
        public const float OverShare = 0.96f;
        private readonly float[] _cl = new float[N + 1], _cd = new float[N + 1], _alphaFor = new float[N + 1];
        public readonly float AlphaMax, ClMax, ClWork, Polar, Area, MaxG, OverG, Roll, BrakeCd;
        private readonly Airframe _f;

        private static readonly ConcurrentDictionary<(Airframe, float), JetSense> All = new ConcurrentDictionary<(Airframe, float), JetSense>();
        public static JetSense Of(Aircraft a) => All.GetOrAdd((a.Body.Frame, a.Body.WorkAlpha), k => new JetSense(k.Item1, a.Body.Fbw, k.Item2));

        private JetSense(Airframe f, FlyByWire fbw, float work)
        {
            float alphaMax = Math.Max(work, fbw.MaxAlpha * OverShare); // as deep as it goes with the limiter off, short of the stall
            OverG = fbw.MaxG * fbw.OverG; ClWork = f.Lift.Steady(work);
            _f = f; AlphaMax = alphaMax; Area = f.WingArea; BrakeCd = f.BrakeArea / f.WingArea; MaxG = fbw.MaxG; Roll = fbw.RollRate;
            for (int i = 0; i <= N; i++)
            {
                float al = alphaMax * i / N;
                _cl[i] = f.Lift.Steady(al);
                _cd[i] = f.CD(new AeroState { Alpha = al, Attached = f.Lift.SteadyAttached(al) });
            }
            ClMax = _cl[N];
            { int i = Math.Clamp((int)(N * 0.85f * work / alphaMax), 1, N); Polar = (_cd[i] - _cd[0]) / (_cl[i] * _cl[i]); } // drag due to lift over CL² most of the way to the limit
            for (int i = 0, k = 0; i <= N; i++)
            {
                float cl = ClMax * i / N;
                while (k < N - 1 && _cl[k + 1] < cl) k++;
                _alphaFor[i] = alphaMax * (k + SimMath.Clamp01((cl - _cl[k]) / Math.Max(_cl[k + 1] - _cl[k], 1e-6f))) / N;
            }
            Pin();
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
        private static float[] Air(Func<float, float> of) { var t = GC.AllocateArray<float>(102, true); for (int i = 0; i < t.Length; i++) t[i] = of(i * 250f); return t; }
        public static void Air(float h, out float rho, out float lapse, out float sound)
        {
            float x = SimMath.Clamp(h / 250f, 0f, 100f); int i = (int)x; float u = x - i;
            rho = Rho[i] + (Rho[i + 1] - Rho[i]) * u; lapse = Lap[i] + (Lap[i + 1] - Lap[i]) * u; sound = Snd[i] + (Snd[i + 1] - Snd[i]) * u;
        }
    }

    /// <summary>Quick angles, to a hundredth of a degree or so: a guess about the future needs no better, and they are most of the work.</summary>
    static class Quick
    {
        public static float Acos(float x)
        {
            float a = Math.Min(Math.Abs(x), 1f);
            float r = (((-0.0187293f * a + 0.0742610f) * a - 0.2121144f) * a + 1.5707288f) * MathF.Sqrt(1f - a);
            return x < 0f ? MathF.PI - r : r;
        }
        public static float Sin(float x) { float q = x * x; return x * (1f - q * (1f / 6f - q / 120f)); } // angles of attack: under a radian
        public static float Cos(float x) { float q = x * x; return 1f - q * (0.5f - q / 24f); }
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
        public float RateV, RateG, RadiusV, RadiusG; // the gates a full pull is caught at (HeldTurn); RateV 0: the fixed limit
        public float Switch; // m/s: above it the rate gate; infinite once the limiter was off, which leads to the radius gate
        public bool Over; // the limiter is off
        public bool Brake; // at idle with the speed brake out
        public float RollBy; // share of the roll rate it counts on; 0: RollShare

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
            Alpha = Eyes.Alpha(a);
            RateV = RateG = RadiusV = RadiusG = Switch = 0f;
            if (BotBrain.Gates) { var b = a.Body.BestHeld; RateV = b.Rate.Speed; RateG = b.Rate.G; RadiusV = b.Radius.Speed; RadiusG = b.Radius.G; Switch = a.Body.Gate == PullGate.RadiusLocked ? float.MaxValue : 0.5f * (RateV + RadiusV); }
        }

        // Flown for real, a move starts late: the stick, the ailerons and the roll take their time. Measured (Arena ghost): this halves the error.
        internal const float RollShare = 0.27f;

        public readonly Vector3 Nose => F * Quick.Cos(Alpha) + U * Quick.Sin(Alpha);

        /// <summary>One step toward flying along <paramref name="want"/> (unit), pulling at most <paramref name="g"/>.</summary>
        public void Toward(Vector3 want, float g, bool burner, float dt)
        {
            float c = Vector3.Dot(F, want);
            Vector3 perp = want - F * c;
            float s = perp.Length();
            Vector3 weight = new Vector3(0, -SimMath.G, 0) + F * (SimMath.G * F.Y); // across the path
            float turn = Math.Min(Quick.Acos(c) * 2.2f, 1.2f) * Speed;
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
            float angle = Quick.Acos(c), most = Jet.Roll * (RollBy > 0f ? RollBy : RollShare) * dt;
            if (angle <= most) { U = lift; return; }
            Vector3 side = lift - U * c;
            side = side.LengthSquared() > 1e-8f ? Vector3.Normalize(side) : Vector3.Cross(F, U);
            U = U * Quick.Cos(most) + side * Quick.Sin(most);
        }

        /// <summary>The lift coefficient of <see cref="HeldTurn.Limit"/>, near enough: drag as a parabola.</summary>
        private readonly float HoldCl(float qs, float w, float lapse, float mach, bool burner, out float want)
        {
            bool rate = Speed > Switch; float v = rate ? RateV : RadiusV, holds = rate ? RateG : RadiusG;
            float left = Jet.Thrust(lapse, mach, Alpha, burner) - qs * Jet.Drag(0f, mach), spare = want = Mass * ((v - Speed) / HeldTurn.Settle - SimMath.G * Math.Max(-F.Y, 0f));
            if (spare > 0f) spare = Math.Min(spare, HeldTurn.SpareShare * Math.Max(left, 0f));
            float cl = MathF.Sqrt(Math.Max(left - spare, 0f) / (qs * Jet.Polar));
            return Math.Min(Math.Max(cl, w / qs * Math.Max(1f, spare > 0f ? 1f : holds * Speed / v)), Jet.ClWork);
        }

        /// <summary>One step at this load factor with the wings where they are.</summary>
        public void Fly(float n, bool burner, float dt)
        {
            JetSense.Air(P.Y, out float rho, out float lapse, out float sound);
            float qs = 0.5f * rho * Speed * Speed * Jet.Area, w = Mass * SimMath.G, mach = Speed / sound;
            float want = 0f; bool gates = RateV > 0f && !Over;
            if (Over && RateV > 0f) Switch = float.MaxValue;
            float most = Math.Min(Over ? Jet.OverG : Jet.MaxG, qs * (Over ? Jet.ClMax : gates ? HoldCl(qs, w, lapse, mach, burner && !Brake, out want) : Jet.ClWork) / w);
            bool full = gates && n >= most;
            n = SimMath.Clamp(n, 0f, most);
            if (full && burner && Cfg.Now.GateCool > 0f && Speed > (Speed > Switch ? RateV : RadiusV) * Cfg.Now.GateCool) burner = false;
            Load += (n - Load) * Math.Min(1f, dt * 3f);
            Alpha = Jet.AlphaFor(Load * w / Math.Max(qs, 1f));
            float thrust = Jet.Thrust(lapse, mach, Alpha, burner && !Brake), drag = Jet.Drag(Alpha, mach);
            if (Brake) { thrust *= 0.05f; drag += Jet.BrakeCd; }
            else if (full && !burner) thrust = Math.Min(thrust, Math.Max(want + qs * drag, 0f)); // off the burner the throttle is the computer's at a gate: no more than holds its speed
            float along = (thrust * Quick.Cos(Alpha) - qs * drag) / Mass;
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
    public sealed partial class Foresight
    {
        /// <summary>The moves: three pursuits, eight full pulls round the clock, four at the pull the engine holds, leaving, chasing no harder than the engine holds, and five with the limiter off.</summary>
        public enum Move { Lead, Pure, Lag, HighYoYo, LowYoYo, Pull0, Pull45, Pull90, Pull135, Pull180, Pull225, Pull270, Pull315, Hold45, Hold90, Hold270, Hold315, Extend, Unload, Keep, OverLead, Over0, Over90, Over180, Over270,
            BrakeLead, BrakeLag, Brake0, Brake45, Brake90, Brake270, Brake315,
            // Defence, with an enemy behind (Cfg.TailMoves): barrel rolls to either side at a full pull, with the limiter off and at idle with the brake out, and a spiral down at idle.
            RollRight, RollLeft, OverRollRight, OverRollLeft, BrakeRollRight, BrakeRollLeft, Brake135, Brake225,
            // Attack, with Cfg.PlanTrail
            Trail, TrailOn, TrailFar, TrailHigh, TrailLow, Wait, TrailOver, TrailBrake }
        /// <summary>A barrel roll: the pull goes a little further round than the wings are, so the jet keeps rolling; 1 right, -1 left, 0 none.</summary>
        public static int Spin(Move mv) => mv is Move.RollRight or Move.OverRollRight or Move.BrakeRollRight ? 1 : mv is Move.RollLeft or Move.OverRollLeft or Move.BrakeRollLeft ? -1 : 0;
        /// <summary>The way a barrel roll pulls now, from the lift direction and the path (units).</summary>
        public static Vector3 Rolled(Vector3 up, Vector3 f, int spin, Cfg c)
        {
            up = SimMath.SafeNormalize(up - f * Vector3.Dot(up, f), SimMath.Up);
            float o = c.TailSpin * SimMath.Deg2Rad;
            return up * MathF.Cos(o) + Vector3.Cross(up, f) * (spin * MathF.Sin(o));
        }
        public static bool IsOver(Move mv) => mv is >= Move.OverLead and <= Move.Over270 or Move.OverRollRight or Move.OverRollLeft or Move.TrailOver;
        private static bool Sells(Move mv, Cfg c) => c.PlanSell > 0f && (c.PlanSell > 1.5f || IsOver(mv));
        /// <summary>Slowing down: idle and the speed brake, for an overshoot or a scissors (<see cref="Cfg.PlanBrake"/>).</summary>
        public static bool Brakes(Move mv) => mv is >= Move.BrakeLead and <= Move.Brake315 or >= Move.BrakeRollRight and <= Move.Brake225 or Move.TrailBrake;
        /// <summary>
        /// The attacker's own moves (<see cref="Cfg.PlanTrail"/>): not at the enemy but at the control point, a place behind it on the circle it is flying,
        /// then round with it. Then chases (Trail), all the way (TrailOn), farther back (TrailFar: to where it began its turn, the entry window), over
        /// or under it (a high yo-yo and a lag roll, a low yo-yo), straight on for now (Wait), with the limiter off, and slowing down.
        /// </summary>
        public static bool Trails(Move mv) => mv is >= Move.Trail and not Move.Wait;
        /// <summary>What counts, by whether it is winning or losing the fight: each weight times its Off or Def share as the noses say so.</summary>
        private struct Weights
        {
            public float Angle, Range, Gun, Threat, Lock, Locked, Energy, Speed, Zone, Past;
            /// <summary>Nose to nose inside this (radians) this seat's gun, or the other's, stays silent (<see cref="Cfg.BotNoHeadOn"/>): only ever ours.</summary>
            public float Mute, FoeMute;
            public Weights(Cfg c, in Ghost me, in Ghost foe, bool theirs = false)
            {
                Mute = theirs ? 0f : c.BotNoHeadOn * SimMath.Deg2Rad; FoeMute = theirs ? c.BotNoHeadOn * SimMath.Deg2Rad : 0f;
                Vector3 to = foe.P - me.P;
                float s = (SimMath.Angle(foe.Nose, -to) - SimMath.Angle(me.Nose, to)) / MathF.PI; // 1: on their tail, -1: they are on ours
                float off = SimMath.Clamp01(s * 2f), def = SimMath.Clamp01(-s * 2f);
                float By(float o, float d) => 1f + (o - 1f) * off + (d - 1f) * def;
                Angle = c.WAngle * By(c.OffAngle, c.DefAngle); Range = c.WRange * By(c.OffRange, c.DefRange);
                Gun = c.WGun * By(c.OffGun, c.DefGun); Threat = c.WThreat * By(c.OffThreat, c.DefThreat);
                Energy = c.WEnergy * By(c.OffEnergy, c.DefEnergy); Speed = c.WSpeed * By(c.OffSpeed, c.DefSpeed);
                Lock = c.WLock; Locked = c.WLocked; Zone = c.WZone; Past = c.WPast;
            }
        }
        private Weights _k;
        private const int Moves = 48, Plain = 25, Usual = 32, Defence = 40; // Plain: without the ones that brake, Usual: without those of defence, which end at Defence; then the attacker's

        public Move Best { get; private set; } = Move.Lead;
        private readonly Ghost[] _path = new Ghost[64]; // the enemy, going on as it is
        private readonly float[] _calm = new float[Moves];
        private readonly int[] _order = new int[Moves];
        private float _next;
        private int _foe = -1;
        /// <summary>The next look starts from nothing.</summary>
        public void Forget() { _foe = _mergeFoe = -1; _next = 0f; }
        public float Value { get; private set; }

        /// <summary>The move to fly now, thought over every <see cref="Cfg.PlanEvery"/> s.</summary>
        private readonly float[] _way = new float[Moves];

        /// <summary>What each move is worth for the way round it turns (<see cref="Cfg.WStay"/>, <see cref="Cfg.WCircle"/>), all of it with the nose 70 deg or more off them.</summary>
        private void Ways(Aircraft me, Aircraft foe, Cfg c)
        {
            Vector3 to = foe.Position - me.Position, f = SimMath.SafeNormalize(me.Velocity, me.Forward);
            float far = SimMath.Clamp01((SimMath.Angle(me.Forward, to) - 0.5f) / 0.7f);
            static float Round(Aircraft a) => SimMath.Clamp(Vector3.Cross(a.Velocity, a.Acceleration).Y / Math.Max(a.Speed, 1f) / 15f, -1f, 1f); // 1: right, all of it from 1.5 g across
            float value = far * (c.WStay * Round(me) + c.WCircle * Round(foe));
            for (int i = 0; i < Moves; i++)
            {
                Direct((Move)i, me.Position, me.Velocity, f, me.Speed, me.BestTurnSpeed, me.LoadFactor, foe.Position, foe.Velocity, foe.Acceleration, to, c, me.Body.Fbw.MaxG, out Vector3 want, out _, out _, out _);
                _way[i] = value * SimMath.Clamp(Vector3.Cross(f, want).Y * 1.5f, -1f, 1f) + (Guide != Vector3.Zero ? c.MergeSoft * Vector3.Dot(SimMath.SafeNormalize(want, f), Guide) : 0f);
            }
        }

        public Move Pick(World w, Aircraft me, Aircraft foe, Cfg c, bool mayOver)
        {
            if (w.Time < _next && _foe == foe.Id) return Best;
            bool same = _foe == foe.Id;
            _foe = foe.Id; _next = w.Time + c.PlanEvery;
            var m0 = new Ghost(me, true); var f0 = new Ghost(foe, false);
            float ground = Eyes.Ground(w, me.Position);
            _k = new Weights(c, m0, f0);
            if (c.LockBar > 0f) _k.Locked *= 1f + c.LockBar * Math.Min(me.LockOnMe / WeaponDefs.Lock.Tone, 2f);
            if (c.LockOwn > 0f) _k.Lock *= me.Missiles > 0 ? 1f + c.LockOwn * Math.Min(me.Lock / WeaponDefs.Lock.Tone, 1f) : 0f;
            _bar0 = me.LockTargetId == foe.Id ? me.Lock : 0f; _bar1 = me.LockOnMe; _heat0 = me.Heat; _heat1 = foe.Heat; _theirSeat = false;
            _barWorth = _barredWorth = 1f;
            if (c.Stores > 0f) { if (me.Missiles <= 0) _barWorth = Math.Max(0f, 1f - c.Stores); if (foe.Missiles <= 0) _barredWorth = Math.Max(0f, 1f - c.Stores); }
            if (c.ShortLock > 0f) _barWorth *= 1f + c.ShortLock * SimMath.Clamp01(1f - FoeFlares / (float)Math.Max(foe.Def.Flares, 1));
            if (c.ShortFear > 0f) _barredWorth *= 1f + c.ShortFear * SimMath.Clamp01(1f - me.Flares / (float)Math.Max(me.Def.Flares, 1));
            _k.Lock *= _barWorth; _k.Locked *= _barredWorth;
            if (c.SpendAt > 0f)
            {
                float more = me.EnergyHeight - foe.EnergyHeight, x = SimMath.Clamp01((more - c.SpendAt) / Math.Max(c.SpendOver, 1f)) * SimMath.Clamp01((c.SpendSlow - foe.Speed / foe.BestTurnSpeed) * 5f + 1f);
                float keep = 1f + (c.SpendKeep - 1f) * x; _k.Energy *= keep; _k.Speed *= keep; _k.Angle *= 1f + (c.SpendAngle - 1f) * x;
            }
            if (c.Careful != 1f) _k.Threat *= 1f + (c.Careful - 1f) * SimMath.Clamp01(2f - w.Time / c.CarefulTime);
            Move best = Best; float top = float.MinValue;
            int n = Math.Min(_path.Length, (int)(c.PlanAhead / c.PlanStep));
            var ghost = f0;
            for (int i = 0; i < n; i++) { ghost.Fly(ghost.Load, false, c.PlanStep); _path[i] = ghost; }
            FlyOthers(n, c.PlanStep, m0, c);
            _oneByOne = Others > 0 || Mates > 0 || c.WShotAt > 0f || c.WShoot > 0f; // the eight at a time know nothing of them
            int others = Others, mates = Mates; Others = Mates = 0;
            if (c.FoeThinks > 0f) GuessTheirs(w, m0, f0, same ? Best : Move.Lead, c, ground);
            Others = others; Mates = mates;
            // Every move against an enemy that goes on as it is, then the promising ones against one that turns to fight.
            bool brake = c.PlanBrake > 0f && m0.Speed > m0.Best * c.PlanBrake;
            float edge = (SimMath.Angle(f0.Nose, m0.P - f0.P) - SimMath.Angle(m0.Nose, f0.P - m0.P)) / MathF.PI; // -1: they are on our tail
            bool tail = c.TailMoves > 0f && edge < c.TailMoves - 1f, trail = c.PlanTrail > 0f;
            LookAll(w, m0, f0, AllMoves, trail ? Moves : tail ? Defence : brake ? Usual : Plain, _path, c, ground, _calm);
            bool ways = c.WStay != 0f || c.WCircle != 0f || Guide != Vector3.Zero;
            if (ways) Ways(me, foe, c);
            Guide = Vector3.Zero;
            for (int i = 0; i < Moves; i++)
            {
                if (ways) _calm[i] += _way[i];
                if (IsOver((Move)i) && !mayOver || Brakes((Move)i) && !brake || i >= Usual && i < Defence && !tail || i >= Defence && !trail || Banned((Move)i, (int)c.PlanNoYoYo)) _calm[i] = float.MinValue;
                else if (same && (Move)i == Best) _calm[i] += c.PlanKeep;
                _order[i] = i;
            }
            Array.Sort(_order, (x, y) => _calm[x] != _calm[y] ? _calm[y].CompareTo(_calm[x]) : x.CompareTo(y));
            int deep = Math.Min((mayOver ? Plain : (int)Move.OverLead) + (brake ? Usual - Plain : 0) + (tail ? 2 + (mayOver ? 2 : 0) + (brake ? 4 : 0) : 0) + (trail ? 6 : 0), (int)c.PlanDeep);
            for (int k = 0; k < deep; k++) _tried[k] = (Move)_order[k];
            LookAll(w, m0, f0, _tried, deep, null, c, ground, _fought);
            if (c.FoeThinks > 0f) LookAll(w, m0, f0, _tried, deep, _theirs, c, ground, _met);
            for (int k = 0; k < deep; k++)
            {
                int i = _order[k];
                float hold = (same && (Move)i == Best ? c.PlanKeep : 0f) + (ways ? _way[i] : 0f), a = _calm[i], b = _fought[k] + hold;
                float mean = (a + b) * 0.5f, least = Math.Min(a, b);
                if (c.FoeThinks > 0f)
                {
                    float t = _met[k] + hold;
                    mean = (a + b + t * c.FoeThinks) / (2f + c.FoeThinks);
                    least = Math.Min(least, t);
                }
                float v = mean * (1f - c.PlanWary) + least * c.PlanWary;
                v += (a - v) * Busy;
                if (v > top) { top = v; best = (Move)i; }
            }
            Value = top;
            return Best = best;
        }

        private static bool Banned(Move mv, int which) => (which & 1) != 0 && (mv == Move.HighYoYo || mv == Move.TrailHigh) || (which & 2) != 0 && (mv == Move.LowYoYo || mv == Move.TrailLow);

        /// <summary>
        /// What a good pilot over there would do now: the best of its own moves, by what we would weigh in its seat, against us
        /// going on with ours.
        /// </summary>
        private void GuessTheirs(World w, in Ghost m0, in Ghost f0, Move ours, Cfg c, float ground)
        {
            var kept = _k;
            Look(w, m0, f0, ours, _path, _ours, c, ground);
            if (c.Seat != null) c = c.Seat;
            _k = new Weights(c, f0, m0, true); _theirSeat = true;
            Move best = Move.Lead; float top = float.MinValue;
            LookAll(w, f0, m0, Theirs, Theirs.Length, _ours, c, ground, _fought);
            for (int k = 0; k < Theirs.Length; k++) if (_fought[k] > top) { top = _fought[k]; best = Theirs[k]; }
            Look(w, f0, m0, best, _ours, _theirs, c, ground);
            _k = kept; _theirSeat = false;
        }
        private static readonly Move[] Theirs = { Move.Lead, Move.Keep, Move.Lag, Move.Pull0, Move.Pull45, Move.Pull90, Move.Pull180, Move.Pull270, Move.Pull315, Move.Extend };
        private static readonly Move[] AllMoves = Enum.GetValues<Move>();
        private readonly Move[] _tried = new Move[Moves];
        private readonly float[] _fought = new float[Moves], _met = new float[Moves];
        private bool _oneByOne = false; // looks at one move at a time

        /// <summary>How each of some moves comes out.</summary>
        private void LookAll(World w, in Ghost m0, in Ghost f0, Move[] moves, int n, Ghost[] path, Cfg c, float ground, float[] v)
        {
            if (_oneByOne || !Vector256.IsHardwareAccelerated) { for (int i = 0; i < n; i++) v[i] = Look(w, m0, f0, moves[i], path, null, c, ground); return; }
            Span<Move> eight = stackalloc Move[8]; Span<float> r = stackalloc float[8];
            for (int i = 0; i < n; i += 8)
            {
                for (int k = 0; k < 8; k++) eight[k] = moves[Math.Min(i + k, n - 1)];
                Look8(w, m0, f0, eight, path, c, ground, r);
                for (int k = 0; k < 8 && i + k < n; k++)
                {
                    v[i + k] = r[k];
                }
            }
        }
        private readonly Ghost[] _ours = new Ghost[64], _theirs = new Ghost[64];

        /// <summary>How a move comes out against an enemy on <paramref name="path"/>, or with none, one that turns to fight; the way flown goes into <paramref name="record"/>.</summary>
        private float Look(World w, Ghost me, Ghost foe, Move mv, Ghost[] path, Ghost[] record, Cfg c, float ground)
        {
            float dt = c.PlanStep, sum = 0f, weight = 0f, fade = 1f, keep = MathF.Exp(-dt / c.PlanFade);
            int steps = Math.Min(_path.Length, (int)(c.PlanAhead / dt)), first = (int)(c.PlanFirst / dt);
            bool hunt = Others > 0 && c.TeamHunt > 0f;
            if (hunt) Array.Copy(_others, _hunters, Others);
            float worst = float.MaxValue; _aimOurs = _aimTheirs = 0f; _barOurs = _theirSeat ? _bar1 : _bar0; _barTheirs = _theirSeat ? _bar0 : _bar1;
            for (int i = 0; i < steps; i++)
            {
                Vector3 to = foe.P - me.P;
                Apply(ref me, foe, i < first ? mv : mv is Move.Extend or Move.Unload or Move.TrailOn ? mv : Sells(mv, c) ? Move.OverLead : c.ThenKeep ? Move.Keep : Move.Lead, to, c, dt);
                if (path == null)
                {
                    float dd = to.Length();
                    foe.Toward(SimMath.SafeNormalize(-to + me.V * Math.Min(dd / 900f, 1f), foe.F), foe.Jet.MaxG, foe.Speed < foe.Best, dt);
                }
                else foe = path[i];
                if (record != null) record[i] = me;
                if (hunt) Hunt(me, i, dt);
                if (i % 4 == 3) ground = Eyes.Ground(w, me.P);
                worst = Math.Min(worst, me.P.Y + me.V.Y * 1.5f - ground);
                sum += fade * (Judge(me, foe, c) + (Others > 0 ? JudgeOthers(me, i, c) : 0f) + (Mates > 0 ? JudgeHelp(foe, i, c) : 0f));
                weight += fade;
                fade *= keep;
            }
            float v = sum / weight;
            float energy = me.P.Y - foe.P.Y + (me.Speed * me.Speed - foe.Speed * foe.Speed) / (2f * SimMath.G);
            v += _k.Energy * MathF.Tanh(energy / 1500f);
            v += _k.Speed * Math.Min(0f, me.Speed / me.Best - c.SpeedWant);
            if (worst < c.PlanFloor) v -= 3f * (c.PlanFloor - worst) / c.PlanFloor;
            float left = me.P.Y - ground + me.Speed * me.Speed / (2f * SimMath.G);
            if (left < c.PlanReserve) v -= 3f * (c.PlanReserve - left) / c.PlanReserve;
            return v;
        }

        /// <summary>How good a moment is: guns and locks either way, whose nose is nearer whom, and the distance.</summary>
        private float Judge(in Ghost me, in Ghost foe, Cfg c)
        {
            Vector3 to = foe.P - me.P;
            float d = Math.Max(to.Length(), 1f);
            Vector3 dir = to / d, mine = me.Nose, theirs = foe.Nose;
            float a = Quick.Acos(Vector3.Dot(mine, dir)), b = Quick.Acos(-Vector3.Dot(theirs, dir));
            float near = 1f / (1f + d / c.PlanNear);
            float v = _k.Angle * (b - a) / MathF.PI * near - _k.Range * d / 3000f;
            if (d < 1500f)
            {
                v += (b < _k.Mute ? 0f : _k.Gun * Gun(me, foe, mine, d, c, false, ref _aimOurs)) - (a < _k.FoeMute ? 0f : _k.Threat * Gun(foe, me, theirs, d, c, true, ref _aimTheirs));
            }
            float ours = Lock(a, b), other = Lock(b, a);
            if (c.LockReal > 0f || c.LockedReal > 0f)
            {
                float between = Quick.Acos(Vector3.Dot(mine, theirs));
                ours += (LockNow(a, between, d) - ours) * c.LockReal; other += (LockNow(b, between, d) - other) * c.LockedReal;
            }
            v += _k.Lock * ours - _k.Locked * other;
            if (c.WShotAt > 0f || c.WShoot > 0f) v += _k.Lock / Math.Max(c.WLock, 0.01f) * c.WShoot * ShotKills(me, foe, a, d) - c.WShotAt * ShotKills(foe, me, b, d);
            if (c.WBar > 0f || c.WBarred > 0f)
            {
                float between = Quick.Acos(Vector3.Dot(mine, theirs)), build = WeaponDefs.Lock.Build * c.PlanStep, drain = WeaponDefs.Lock.Drain * c.PlanStep, edge = WeaponDefs.Lock.Cone * SimMath.Deg2Rad;
                _barOurs = Math.Max(0f, _barOurs + LockNow(a, between, d) * build * (_theirSeat ? _heat0 : _heat1) - (a > edge ? drain : 0f));
                _barTheirs = Math.Max(0f, _barTheirs + LockNow(b, between, d) * build * (_theirSeat ? _heat1 : _heat0) - (b > edge ? drain : 0f));
                float x = Math.Min(_barOurs / c.BarFull, 1f), y = Math.Min(_barTheirs / c.BarFull, 1f);
                v += c.WBar * (_theirSeat ? _barredWorth : _barWorth) * x * x - c.WBarred * (_theirSeat ? _barWorth : _barredWorth) * y * y;
            }
            if (c.WRoom > 0f) v -= c.WRoom * SimMath.Clamp01(a * (2f / MathF.PI) - 1f) * SimMath.Clamp01(1f - b * (2f / MathF.PI)) * SimMath.Clamp01(2f - 2f * d / c.RoomAt);
            if (_k.Zone != 0f || _k.Past != 0f)
            {
                float behind = SimMath.Clamp01(b * (2f / MathF.PI) - 1f), away = (d - c.ZoneAt) / c.ZoneWide;
                v += _k.Zone * behind * (1f - a / MathF.PI) / (1f + away * away);
                float over = Vector3.Dot(me.V - foe.V, dir) - Math.Max(0f, d - c.ZoneAt) / c.PastTime;
                v -= _k.Past * SimMath.Clamp01(behind * 4f) * SimMath.Clamp01(over * 0.005f) * SimMath.Clamp01(2f - d * 0.001f);
            }
            return v;
        }

        private float _bar0, _bar1, _heat0 = 1f, _heat1 = 1f, _barOurs, _barTheirs; private bool _theirSeat; // ours and theirs as the look begins; the bars along the way; whether the seat looked from is theirs
        private float _barWorth = 1f, _barredWorth = 1f;
        /// <summary>The flares the enemy still has, as far as the pilot saw.</summary>
        public int FoeFlares;
        private float _aimOurs, _aimTheirs; // the auto aim of each gun along the way now looked at, 0 to 1

        private static float Gun(in Ghost s, in Ghost t, Vector3 nose, float d, Cfg c, bool threat = false) { float none = 0f; return Gun(s, t, nose, d, c, threat, ref none); }
        private static float Gun(in Ghost s, in Ghost t, Vector3 nose, float d, Cfg c, bool threat, ref float aim)
        {
            float real = threat ? c.ThreatReal : c.GunReal;
            float wide = threat && c.ThreatWide > 0f ? c.ThreatWide : c.GunWide, far = threat && c.ThreatFar > 0f ? c.ThreatFar : c.GunFar;
            float time = d / 1050f;
            Vector3 lead = t.P - s.P + (t.V - s.V) * time + (t.U * t.Load * SimMath.G) * (0.5f * time * time);
            float off = Quick.Acos(Vector3.Dot(nose, lead) / Math.Max(lead.Length(), 1f)) / (wide * SimMath.Deg2Rad);
            float near = 1f / (1f + off * off), plain = SimMath.Clamp01((far - d) / c.GunFade) * (1f + c.GunClose * SimMath.Clamp01((far - d) / (far - 152f))) * near;
            return real <= 0f ? plain : plain + (Hits(t, (t.P - s.P) / d, d, near, c.PlanStep, ref aim) * (1f + c.GunClose) * near - plain) * real;
        }

        /// <summary>The chance of a round aimed well to hit, and the auto aim a step on: <see cref="GunDef"/>'s rules.</summary>
        private static float Hits(in Ghost t, Vector3 dir, float d, float near, float dt, ref float aim)
        {
            var g = WeaponDefs.Gun; Vector3 nose = t.Nose;
            float tail = Vector3.Dot(nose, dir), build = SimMath.Clamp01((g.FarRange - d) / (g.FarRange - g.CloseRange)) * SimMath.Clamp01((Quick.Acos(-tail) - 1.833f) / 0.5236f) * near;
            float top = Math.Min(1f, build * build * GunDef.FullLock);
            aim = aim < top ? Math.Min(top, aim + build * dt) : Math.Max(top, aim - dt);
            float up = Vector3.Dot(t.U, dir), side2 = Math.Max(0f, 1f - tail * tail - up * up);
            float size = MathF.Sqrt(734f * tail * tail + 18350f * up * up + 1249f * side2), cone = 2f * (g.SpreadRadians + (g.TightSpread - g.SpreadRadians) * aim) * d;
            return size / (size + cone * cone) * SimMath.Clamp01((g.FarRange + 50f - d) / 100f);
        }

        /// <summary>World.LockRate over its most, a little soft at the edge of the cone, where a guess at a nose is out by a few degrees.</summary>
        internal static float LockNow(float off, float between, float d)
        {
            var k = WeaponDefs.Lock;
            return SimMath.Clamp01((k.Cone + 5f) * 0.1f - off * (SimMath.Rad2Deg * 0.1f)) * SimMath.Clamp01(1f - between * (SimMath.Rad2Deg / k.NoAspect)) * (1f - (1f - k.BuildFar) * SimMath.Clamp01((d - k.BuildNear) / (k.TopFar - k.BuildNear)));
        }

        /// <summary>The lock rules since 2027-01-02 (Cfg.LockNow): anywhere in the cone alike, by the angle between the two noses. The edge a few degrees soft, for a look this coarse.</summary>
        internal static float LockSoft(float off) => SimMath.Clamp01((WeaponDefs.Lock.Cone + 3f - off * SimMath.Rad2Deg) / 6f);
        internal static float NoseShare(Vector3 mine, Vector3 theirs) => World.AspectShare(Quick.Acos(Vector3.Dot(mine, theirs)));

        /// <summary>How fast a heat seeker would lock, 0 to 1: the other in the cone off the nose, from behind it.</summary>
        private static float Lock(float off, float aspect)
        {
            float x = 1f - off * SimMath.Rad2Deg / 20f;
            if (x <= 0f) return 0f;
            float r = aspect / MathF.PI;
            return x * x * (0.05f + 0.95f * r * r * r);
        }

        /// <summary>Where round the clock a pull goes, degrees.</summary>
        private static float Clock(Move mv) => mv switch { Move.Pull0 or Move.Over0 or Move.Brake0 => 0f, Move.Pull45 or Move.Brake45 => 45f, Move.Pull90 or Move.Over90 or Move.Brake90 => 90f, Move.Pull135 or Move.Brake135 => 135f, Move.Pull180 or Move.Over180 => 180f, Move.Pull225 or Move.Brake225 => 225f, Move.Pull270 or Move.Over270 or Move.Brake270 => 270f, Move.Pull315 => 315f,
                                  Move.Hold45 => 45f, Move.Hold90 => 80f, Move.Hold270 => 280f, _ => 315f };

        public static void Test(ref Ghost me, in Ghost foe, Move mv, Cfg c, float dt) => Apply(ref me, foe, mv, foe.P - me.P, c, dt);

        private static void Apply(ref Ghost me, in Ghost foe, Move mv, Vector3 to, Cfg c, float dt)
        {
            Direct(mv, me.P, me.V, me.F, me.Speed, me.Best, me.Load, foe.P, foe.V, foe.U * (foe.Load * SimMath.G), to, c, me.Jet.MaxG, out Vector3 want, out bool pull, out float g, out bool burner);
            if (g < 0f) g = Held(me);
            me.Over = IsOver(mv); me.Brake = Brakes(mv);
            if (c.PlanCash && (mv is Move.Lead or Move.Keep or Move.BrakeLead) && to.LengthSquared() < c.CashRange * c.CashRange && me.Speed > me.Best * c.CashFloor && SimMath.Angle(me.Nose, want) < c.CashAngle * SimMath.Deg2Rad) { me.Over = true; g = me.Jet.MaxG * 1.5f; }
            if (Spin(mv) != 0) want = Rolled(me.U, me.F, Spin(mv), c);
            if (pull) me.Pull(want, g, burner, dt); else me.Toward(want, g, burner, dt);
        }

        /// <summary>From us to the point <paramref name="back"/> m behind them on the circle they fly, and a little on along it, so we come out on their path and not across it.</summary>
        private static Vector3 Trail(Vector3 to, Vector3 fv, Vector3 fa, float back)
        {
            float v2 = Math.Max(fv.LengthSquared(), 1f);
            Vector3 f = fv / MathF.Sqrt(v2), n = fa - f * Vector3.Dot(fa, f);
            float a = Math.Max(n.Length(), 1f), r = v2 / a, turn = Math.Min(back / r, 1.2f), si = Quick.Sin(turn), co = Quick.Cos(turn);
            n /= a;
            return to - f * (r * si) + n * (r * (1f - co)) + (f * co - n * si) * (TrailOnward - (back - turn * r));
        }
        private const float TrailOnward = 200f; // m

        /// <summary>The load factor at the edge of the buffet: about what the engine can hold.</summary>
        private static float Held(in Ghost j)
        {
            JetSense.Air(j.P.Y, out float rho, out _, out _);
            return Math.Max(1.2f, 0.62f * 0.5f * rho * j.Speed * j.Speed * j.Jet.Area * j.Jet.ClWork / (j.Mass * SimMath.G));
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
                case Move.Lead: case Move.Keep: case Move.OverLead: case Move.BrakeLead:
                {
                    float t = Math.Min(d / 1000f, 2f);
                    want = SimMath.SafeNormalize(to + (fv - (d < 1600f ? v : Vector3.Zero)) * t + fa * (0.5f * t * t), dir);
                    if (mv == Move.Keep) { g = -1f; burner = true; }
                    if (mv == Move.OverLead) g = maxG * 1.5f;
                    return;
                }
                case Move.Trail: case Move.TrailOn: case Move.TrailFar: case Move.TrailHigh: case Move.TrailLow: case Move.TrailOver: case Move.TrailBrake:
                    want = SimMath.SafeNormalize(Trail(to, fv, fa, mv == Move.TrailFar ? c.TrailBack * 2.5f : c.TrailBack)
                        + new Vector3(0f, mv == Move.TrailHigh ? c.TrailUp : mv == Move.TrailLow ? -c.TrailUp : 0f, 0f), dir);
                    if (mv == Move.TrailOver) g = maxG * 1.5f;
                    return;
                case Move.Wait: want = SimMath.SafeNormalize(f + new Vector3(0f, 0.02f, 0f), f); g = 1.2f; return;
                case Move.Pure: want = dir; return;
                case Move.Lag: case Move.BrakeLag: want = SimMath.SafeNormalize(to - fv * c.LagTime, dir); return;
                case Move.HighYoYo: want = SimMath.SafeNormalize(dir + new Vector3(0, c.YoYo, 0), dir); return;
                case Move.LowYoYo: want = SimMath.SafeNormalize(dir - new Vector3(0, c.YoYo * 0.6f, 0), dir); burner = true; return;
                case Move.Extend: want = SimMath.SafeNormalize(SimMath.Flat(-dir) + new Vector3(0, 0.05f, 0), f); burner = true; g = 5f; return;
                case Move.Unload: want = SimMath.SafeNormalize(f - new Vector3(0, 0.1f, 0), f); burner = true; g = 1.5f; return;
            }
            // Round the clock, seen along the path: 0 is straight up, 90 to the right.
            float o = Clock(mv) * SimMath.Deg2Rad;
            Vector3 right = SimMath.SafeNormalize(Vector3.Cross(SimMath.Up, f), SimMath.Right);
            Vector3 up = Vector3.Cross(f, right);
            want = up * MathF.Cos(o) + right * MathF.Sin(o);
            pull = true;
            if (IsOver(mv)) g = maxG * 1.5f;
            else if (Brakes(mv)) { }
            else if (mv >= Move.Hold45) { g = -1f; burner = true; }
        }
    }
}
