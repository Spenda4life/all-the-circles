using System;
using System.Collections.Generic;
using System.Numerics;
using AllTheCircles.Sim;
using AllTheCircles.Sim.Flight;

namespace AllTheCircles.Gens.P12
{
    /// <summary>
    /// The enemy as a person would have it, not as the simulation does: late, not quite exact, and only while it is on radar or
    /// in sight. The rest of the bot is handed this picture in place of the jet and never knows. All of it is off unless the
    /// Fair numbers of <see cref="Cfg"/> are set; then the bot gets the jet itself, as before (tools/Arena/results/fairness.md).
    /// </summary>
    public sealed class Eyes
    {
        /// <summary>Marks a picture, and keeps what an <see cref="Aircraft"/> doesn't let one set.</summary>
        private sealed class Picture : IPilot
        {
            public float Alpha;
            public Aircraft Exact; // the same moment without the noise: what the gun pip on a player's HUD is worked out from
            public void Think(World world, Aircraft self, float dt, ref ControlInput input) { }
        }

        private struct Moment { public Vector3 P, V, A; public Quaternion R; public float Alpha, StoresMass, StoresDrag; public int Missiles, Flares; public float Health; }

        private sealed class Track
        {
            public readonly Moment[] Past = new Moment[Kept];
            public int First = -1, LastSeen = -1, FinalTick; // ticks
            public bool Lost;
            public Moment Final; // the last seen of it
            public Aircraft Shown, Exact;
            public readonly float[] Off = new float[8]; // the errors now, in standard deviations
        }

        private const int Kept = 64;         // ticks: about a second
        private const float Wander = 0.7f;   // s an error lasts: a misjudged angle stays misjudged a moment, it doesn't flicker
        // Standard deviations, for EyesNoise 1
        private const float Range = 0.05f, Speed = 0.05f, Course = 4f * SimMath.Deg2Rad, Pull = 0.2f, PullSide = 10f * SimMath.Deg2Rad, Nose = 3f * SimMath.Deg2Rad;
        private const float View = 55f * SimMath.Deg2Rad; // from the middle of the screen to its corner

        private readonly Dictionary<int, Track> _all = new Dictionary<int, Track>();
        private readonly SimRandom _rng;
        public Eyes(int seed) { _rng = new SimRandom(seed ^ 0x3c6ef372); }

        public static bool On(Cfg c) => c.EyesOn > 0f || c.EyesDelay > 0f || c.EyesNoise > 0f || c.EyesContact > 0f || c.DarkPays > 0f;

        /// <summary>The angle of attack of a jet or of its picture.</summary>
        public static float Alpha(Aircraft a) => a.Pilot is Picture p ? p.Alpha : a.Body.Alpha;
        /// <summary>For the gun pip: the picture without its noise.</summary>
        public static Aircraft Exact(Aircraft a) => a.Pilot is Picture p ? p.Exact : a;

        public Aircraft Of(Aircraft real) => _all.TryGetValue(real.Id, out var t) ? t.Shown : real;
        public Aircraft Fought(Aircraft real, Cfg c) => c.EyesFight > 0f ? Of(real) : Exact(Of(real));

        /// <summary>Once a tick, before anything looks at an enemy.</summary>
        public void Update(World w, Aircraft me, float dark, Cfg c)
        {
            foreach (var a in w.Aircraft)
            {
                if (a.Team == me.Team) continue;
                if (!_all.TryGetValue(a.Id, out var t)) _all[a.Id] = t = new Track { First = w.Ticks, LastSeen = w.Ticks, Shown = New(a), Exact = New(a) };
                t.Past[w.Ticks % Kept] = new Moment { P = a.Position, V = a.Velocity, A = a.Acceleration, R = a.Rotation, Alpha = a.Body.Alpha, StoresMass = a.Body.StoresMass, StoresDrag = a.Body.StoresDrag, Missiles = a.Missiles, Flares = a.Flares, Health = a.Health };
                t.Shown.Alive = t.Exact.Alive = a.Alive;
                if (!a.Alive) continue;

                Vector3 to = a.Position - me.Position;
                bool sees = c.EyesContact <= 0f || Shown(w, me.Team, a);
                // Blacked out from the edges in, as FlightHud draws it (half dark at the ring): what is outside the ring is lost.
                if (c.DarkPays > 0f && SimMath.Angle(me.Forward, to) > View * Math.Max(1.3f - 1.6f * dark, 0f)) sees = dark < 0.2f && sees;
                if (sees) t.LastSeen = w.Ticks;
                // Lost for longer than is kept: go on from what was last kept of it.
                if (t.LastSeen < w.Ticks) { if (!t.Lost) { t.Lost = true; t.Final = t.Past[Math.Max(t.LastSeen - Late(c), t.First) % Kept]; t.FinalTick = Math.Max(t.LastSeen - Late(c), t.First); } }
                else t.Lost = false;

                int at = t.Lost ? t.FinalTick : Math.Max(w.Ticks - Late(c), t.First);
                Moment m = t.Lost ? t.Final : t.Past[at % Kept];
                float gone = (w.Ticks - at) * SimConfig.Dt;
                if (gone > 0f && c.EyesCarry > 0f) Carry(ref m, gone);
                Set(t.Exact, m, m.Alpha);

                if (c.EyesNoise > 0f)
                {
                    float keep = MathF.Exp(-SimConfig.Dt / Wander), add = MathF.Sqrt(1f - keep * keep);
                    for (int i = 0; i < t.Off.Length; i++) t.Off[i] = t.Off[i] * keep + Normal() * add;
                    Blur(ref m, t.Off, me.Position, c);
                }
                Set(t.Shown, m, m.Alpha);
                ((Picture)t.Shown.Pilot).Exact = t.Exact;
            }
        }

        /// <summary>
        /// Whether a player on this team would have it now: known by the game's own rule (Sensors: inside 2 NM of one of us or on a
        /// jet's radar, with no ground in between, and a second longer), or passed by the ground radar's beam this tick.
        /// </summary>
        public static bool Shown(World w, int team, Aircraft a)
        {
            foreach (var m in w.Aircraft) if (m.Alive && m.Team == team && m.KnownContacts.Contains(a.Id)) return true;
            foreach (var blip in w.Sweep[team]) if (blip.Key == a.Id && w.Time - blip.Value.Time < 1.5f * SimConfig.Dt) return true;
            return false;
        }

        [ThreadStatic] public static Vector3 From; // where the pilot who is thinking is

        /// <summary>The ground at a place. Out of sight behind a ridge it is guessed as high as the ground under the pilot (<see cref="Cfg.GroundHidden"/>).</summary>
        public static float Ground(World w, Vector3 p)
        {
            float h = w.Surface(p);
            return Cfg.Now.GroundHidden > 0f && !w.InSight(From, new Vector3(p.X, h + 5f, p.Z)) ? w.Surface(From) : h;
        }

        /// <summary>A bar on the HUD read at a glance: off by up to <see cref="Cfg.BarBlur"/> of itself, the same for one missile all its way.</summary>
        public static float Read(float bar, int id, int which, Cfg c) => Read(bar, id, which, c.BarBlur);
        public static float Read(float bar, int id, int which, float blur) =>
            blur <= 0f ? bar : bar * (1f + blur * new SimRandom(id * 7919 + which * 104729 + 17).Range(-1f, 1f));

        private static int Late(Cfg c) => Math.Min((int)MathF.Round(c.EyesDelay * SimConfig.TickRate), Kept - 2);

        private static Aircraft New(Aircraft a)
        {
            var p = new Aircraft(a.Id, a.Team, a.Def) { MissileKind = a.MissileKind };
            p.Pilot = new Picture { Exact = p };
            return p;
        }

        private static void Set(Aircraft p, in Moment m, float alpha)
        {
            p.Position = m.P; p.Body.Velocity = m.V; p.Rotation = m.R; p.Acceleration = m.A;
            p.Body.StoresMass = m.StoresMass; p.Body.StoresDrag = m.StoresDrag; p.Missiles = m.Missiles; p.Flares = m.Flares; p.Health = m.Health;
            ((Picture)p.Pilot).Alpha = alpha;
        }

        /// <summary>Carried on to now, as anybody tracking a jet does without thinking: the turn it was in goes on, for a second at most, then straight.</summary>
        private static void Carry(ref Moment m, float t)
        {
            float bend = Math.Min(t, 1f), v2 = Math.Max(m.V.LengthSquared(), 1f);
            Vector3 turn = Vector3.Cross(m.V, m.A) / v2; // rad/s, round this axis
            float rate = turn.Length(), dv = Vector3.Dot(m.V, m.A) / v2 * bend;
            Vector3 v1 = m.V;
            if (rate > 1e-4f)
            {
                var q = Quaternion.CreateFromAxisAngle(turn / rate, rate * bend);
                v1 = Vector3.Transform(m.V, q);
                m.A = Vector3.Transform(m.A, q);
                m.R = Quaternion.Normalize(q * m.R);
            }
            v1 *= 1f + dv;
            m.P += (m.V + v1) * (0.5f * bend) + v1 * (t - bend);
            m.V = v1;
            if (t > 1f) m.A = Vector3.Zero;
        }

        /// <summary>Which way it is, a person sees exactly; how far, how fast, along what and how hard it pulls, only about.</summary>
        private static void Blur(ref Moment m, float[] e, Vector3 from, Cfg c)
        {
            float k = c.EyesNoise;
            m.P += (m.P - from) * (Range * k * c.BlurRange * e[0]);
            Vector3 f = SimMath.SafeNormalize(m.V, SimMath.Forward), side = SimMath.SafeNormalize(Vector3.Cross(SimMath.Up, f), SimMath.Right), up = Vector3.Cross(f, side);
            Quaternion Tilt(float yaw, float pitch) => Quaternion.CreateFromAxisAngle(up, yaw) * Quaternion.CreateFromAxisAngle(side, pitch);
            m.V = Vector3.Transform(m.V, Tilt(Course * k * c.BlurCourse * e[1], Course * k * c.BlurCourse * e[2])) * (1f + Speed * k * c.BlurCourse * e[3]);
            m.A = Vector3.Transform(m.A, Quaternion.CreateFromAxisAngle(f, PullSide * k * c.BlurPull * e[4])) * Math.Max(0f, 1f + Pull * k * c.BlurPull * e[5]);
            m.R = Quaternion.Normalize(Tilt(Nose * k * c.BlurNose * e[6], Nose * k * c.BlurNose * e[7]) * m.R);
        }

        private float Normal()
        {
            float a = Math.Max(_rng.Value(), 1e-7f), b = _rng.Value();
            return MathF.Sqrt(-2f * MathF.Log(a)) * MathF.Cos(2f * MathF.PI * b);
        }
    }

    /// <summary>The hand on the stick: it takes time to cross from stop to stop, and a button pressed stays pressed a moment.</summary>
    public sealed class Hand
    {
        private float _pitch, _roll, _gunAt = -1f, _overAt = -1f;
        private bool _gun, _over;

        public void Move(World w, ref ControlInput input, float dt, Cfg c)
        {
            if (c.HandSpeed > 0f)
            {
                float most = c.HandSpeed * dt;
                input.Pitch = _pitch += SimMath.Clamp(input.Pitch - _pitch, -most, most);
                input.Roll = _roll += SimMath.Clamp(input.Roll - _roll, -most, most);
            }
            if (c.HandHold > 0f)
            {
                Press(ref _gun, ref _gunAt, input.FireGun, w.Time, c.HandHold); input.FireGun = _gun;
                Press(ref _over, ref _overAt, input.OverPull, w.Time, c.HandHold); input.OverPull = _over;
            }
        }

        private static void Press(ref bool down, ref float at, bool want, float now, float hold)
        {
            if (want == down || now - at < hold) return;
            down = want; at = now;
        }
    }

    public sealed partial class Cfg
    {
        // Fair play (Eyes.cs): what a person at the stick could see, know and do. Everything 0: none of it.
        public float EyesOn = 0f;       // 1: the bot fights the picture even with nothing taken from it (to check that alone changes nothing)
        public float EyesContact = 0f;  // 1: an enemy that no player on the team would have (Eyes.Shown: the game's own contacts) is remembered, not known
        public float EyesDelay = 0f;    // s: how late the enemy is seen
        public float EyesCarry = 1f;    // 0: and not carried on to now by the turn it was in
        public float EyesNoise = 0f;    // x the errors of judging it by eye (range and speed 5%, course 4 deg, nose 3 deg, pull 20% and 10 deg)
        public float BlurRange = 1f, BlurCourse = 1f, BlurPull = 1f, BlurNose = 1f; // x each kind of error, to find which matters
        public float EyesDodge = 1f;    // 0: a collision is dodged by the jet itself all the same, neither late nor misjudged; to find what an error does where
        public float EyesFight = 1f;    // 0: and all but the dodge goes by the exact motion
        public float EyesPip = 1f;      // the lead stays exact where a player's HUD draws it (the gun pip: 1,800 m, 40 deg off the nose); 0: judged too
        public float StoresSecret = 0f; // 1: the enemy's missiles and flares are not counted: it is taken to have them all
        public float DarkPays = 0f;     // 1: in an over-pull the enemy is lost outside the ring the blackout leaves, and past DarkStop the limiter goes back on, whatever for
        public float DarkStop = 0.625f; // where the middle of the screen starts to go
        public float HandSpeed = 0f;    // of the stick's half throw a second at most; 0: no limit
        public float HandHold = 0f;     // s: the trigger and the limiter switch stay as they are at least this long
        public float GroundHidden = 0f; // 1: ground behind a ridge is not known but guessed (Eyes.Ground)
        public float AimHelpOff = 0f;   // 1: this bot's own auto aim never locks on, to find what it is worth
        public float NoseToNose = 0f;   // m: nearer than this it fires no missile at an enemy whose nose is within 60 deg of it: a trick, not flying (Michael, 2026-12-31)
        public float ShotHidden = 0f;   // 1: whether a missile can get there (Aircraft.LockInRange) is not known: no player's HUD shows it
        public float ShotLate = 0f;     // s: every missile is thought about at least this long, the quick second one too
        public float ShotBlur = 0f;     // share its own lock bar is misread by at most when it judges a shot
        public float BarBlur = 0f;      // share a missile's lock and its time to impact are misread by at most, when the flares are timed
    }
}
