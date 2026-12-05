using AllTheCircles.Sim;
using Godot;
using MathF = System.MathF;

namespace AllTheCircles.Game
{
    /// <summary>All game audio, synthesised: continuous tones from player state, one-shots from sim events.</summary>
    public partial class Sfx : Node
    {
        public GameRoot Root;

        private const int Sr = 32000, N = 256, MaxVoices = 48;
        private const float Inv = 1f / Sr, BlockDt = N * Inv, Tau = MathF.PI * 2f;

        /// <summary>Control value: smoothed per block, linear inside it.</summary>
        private struct Ramp
        {
            public float Target, Cur, V, Step;
            public void Begin(float tau)
            {
                V = Cur;
                Cur += (Target - Cur) * (1f - MathF.Exp(-BlockDt / tau));
                if (MathF.Abs(Target - Cur) < 1e-4f) Cur = Target;
                Step = (Cur - V) / N;
            }
            public float Next() => V += Step;
            public bool Silent => V == 0f && Cur == 0f;
        }

        private struct Voice
        {
            public bool On, Flat;
            public int Prio;
            public float Delay, T, Dur, Attack;
            public float Tone, Harm, Phase, F, FMul;   // Harm = 3rd/5th harmonic amount
            public float Noise, Lp, A, AStep;          // one-pole coefficient sweep
            public float GL, GR;
        }

        private readonly Voice[] _v = new Voice[MaxVoices];
        private readonly Vector2[] _out = new Vector2[N];
        private readonly float[] _l = new float[N], _r = new float[N];
        private AudioStreamPlayer _player;
        private AudioStreamGeneratorPlayback _pb;
        private int _capacity;
        private float _peakDt = 0.016f;
        private uint _rng = 0x9E3779B9;

        private Ramp _gate, _bed, _duckLock, _duckWarn, _duckMsl, _under;
        private Ramp _lockG, _lockF, _lockRate, _lockSolid, _lockTrem;
        private Ramp _warnG, _warnRate, _warnPan;
        private Ramp _mslG, _mslF, _mslRate, _mslPan;
        private Ramp _engG, _engF, _burnG, _windG, _gunG, _gunHeat;
        private float _lockPh, _lockPulse, _tremPh, _warnPh, _warnLfo, _mslPh, _mslPulse;
        private float _engPh, _engLp, _burnPh, _burnLp, _windLp, _gunPulse, _gunLp, _gunPh;

        private World _seenWorld;
        private Aircraft _seenPlayer;
        private bool _wasHot, _wasBingo;
        private float _cueDuck, _dryClick, _lastChime = -1f;

        public override void _Ready()
        {
            ProcessMode = ProcessModeEnum.Always;
            _player = new AudioStreamPlayer { Stream = new AudioStreamGenerator { MixRate = Sr, BufferLength = 0.2f } };
            AddChild(_player);
            _under.Target = 1f;
            StartStream();
        }

        private void StartStream()
        {
            _player.Play();
            _pb = _player.GetStreamPlayback() as AudioStreamGeneratorPlayback;
            _capacity = _pb?.GetFramesAvailable() ?? 0;
            _under.Cur = 0f;
        }

        // ------------------------------------------------------------ frame

        public void Tick(float dt)
        {
            if (_player == null || Root == null) return;
            if (!_player.Playing || _pb == null) StartStream();
            if (_pb == null) return;
            UpdateTargets(dt);

            _peakDt = Mathf.Max(dt, _peakDt - dt * 0.02f);
            int want = (int)(Mathf.Clamp(_peakDt * 2.5f, 0.06f, 0.15f) * Sr);
            int avail = _pb.GetFramesAvailable(), queued = _capacity - avail;
            if (queued <= 0) _under.Cur = 0f; // starved: fade back in
            while (queued < want && avail >= N)
            {
                RenderBlock();
                _pb.PushBuffer(_out);
                queued += N; avail -= N;
            }
        }

        private void UpdateTargets(float dt)
        {
            var p = Root.Player;
            bool running = Root.World != null && (Root.Phase == Phase.Playing || Root.Phase == Phase.Over);
            _gate.Target = running ? 1f : 0f;
            if (Root.Phase == Phase.Menu && _gate.Cur == 0f)
                for (int i = 0; i < MaxVoices; i++) _v[i].On = false;

            if (Root.World != _seenWorld || p != _seenPlayer)
            {
                _seenWorld = Root.World; _seenPlayer = p;
                _wasHot = _wasBingo = false; _lastChime = -1f; _cueDuck = 0f;
            }

            _lockG.Target = _warnG.Target = _mslG.Target = 0f;
            _engG.Target = _burnG.Target = _windG.Target = _gunG.Target = 0f;
            bool msl = false, warn = false, locking = false, solid = false;

            if (running && Root.Phase == Phase.Playing && p != null && p.Alive)
            {
                // Own lock
                float q = p.LockProgress;
                locking = p.LockTargetId >= 0 && q > 0.01f && p.Missiles > 0;
                if (locking)
                {
                    bool full = q >= 1f;
                    bool blocked = full && Root.World.ShotBlocker(p) != null;
                    solid = full;
                    if (_lockG.Cur == 0f) _lockPulse = 0f;
                    _lockG.Target = full ? 0.20f : 0.12f + 0.06f * q;
                    _lockF.Target = blocked ? 880f : full ? 1320f : 500f * MathF.Pow(2f, 1.2f * q);
                    _lockRate.Target = 3f + 11f * q * MathF.Sqrt(q);
                    _lockSolid.Target = full ? 1f : 0f;
                    _lockTrem.Target = blocked ? 1f : 0f;
                }
                // Missile
                msl = p.Threat != null;
                if (msl)
                {
                    if (_mslG.Cur == 0f) _mslPulse = 0f;
                    float u = 1f - Mathf.Clamp((p.ThreatTime - 1f) / 9f, 0f, 1f);
                    _mslG.Target = 0.18f + 0.10f * u;
                    _mslRate.Target = 2f + 10f * u * MathF.Sqrt(u);
                    _mslF.Target = p.ThreatTime <= 2.5f ? 2500f : 1900f;
                    _mslPan.Target = PanOf(p.ThreatDirection.G());
                }
                // Airframe
                float s = Mathf.Clamp(p.Speed / 400f, 0f, 1.2f);
                bool fuel = p.Fuel > 0f;
                float brake = p.Engine == EngineState.Brake ? 0.5f : 1f;
                _engG.Target = fuel ? (0.05f + 0.03f * s) * brake : 0f;
                _engF.Target = 55f + 50f * s;
                _burnG.Target = fuel && p.Engine == EngineState.Burner ? 0.22f : 0f;
                _windG.Target = 0.05f * s * s * (p.Engine == EngineState.Brake ? 2f : 1f);

                bool firing = p.Input.FireGun && !p.GunOverheated;
                if (firing && _gunG.Cur == 0f) _gunPulse = 0f;
                _gunG.Target = firing ? 0.30f : 0f;
                _gunHeat.Target = p.GunHeat;

                // Edges
                if (p.GunOverheated && !_wasHot)
                {
                    Play(2, 0.14f, 0.5f, noise: 1f, c0: 7000f, c1: 1500f);              // steam
                    Play(2, 0.20f, 0.3f, tone: 1f, f0: 700f, f1: 180f, harm: 0.6f);     // wind-down
                }
                if (!p.GunOverheated && _wasHot) Play(1, 0.10f, 0.08f, tone: 1f, f0: 1500f, f1: 1500f);
                _wasHot = p.GunOverheated;
                _dryClick -= dt;
                if (p.GunOverheated && p.Input.FireGun && _dryClick <= 0f)
                {
                    _dryClick = 0.25f;
                    Play(1, 0.10f, 0.03f, noise: 1f, c0: 3000f, c1: 800f);
                }
                bool bingo = p.FuelFraction < SimConfig.BingoFraction;
                if (bingo && !_wasBingo && fuel)
                    for (int i = 0; i < 2; i++)
                    {
                        Play(2, 0.18f, 0.18f, tone: 1f, f0: 740f, f1: 740f, delay: i * 0.5f, flat: true);
                        Play(2, 0.18f, 0.28f, tone: 1f, f0: 494f, f1: 494f, delay: i * 0.5f + 0.2f, flat: true);
                    }
                _wasBingo = bingo;
            }

            // Mix priorities
            if (running) _cueDuck = Mathf.Max(0f, _cueDuck - dt);
            float cue = _cueDuck > 0f ? 0.4f : 1f;
            _duckMsl.Target = cue;
            _duckLock.Target = cue * (msl ? 0.55f : 1f);
            _duckWarn.Target = cue * (msl ? 0.35f : solid ? 0.7f : 1f);
            _bed.Target = (cue < 1f ? 0.5f : 1f) * (msl ? 0.55f : warn || locking ? 0.75f : 1f) * (Root.MapOpen ? 0.35f : 1f);
        }

        // ------------------------------------------------------------ events

        public void OnEvent(SimEvent e)
        {
            if (Root?.World == null) return;
            var p = Root.Player;
            bool mine = p != null && e.ActorId == p.Id;
            bool onMe = p != null && e.TargetId == p.Id;
            Vector3 pos = e.Position.G();
            switch (e.Type)
            {
                case SimEventType.Flares:
                    if (!mine) { WorldNoise(pos, 0.14f, 0.5f, 6000f, 1800f, 700f, 0f); break; }
                    _cueDuck = Mathf.Max(_cueDuck, 0.12f);
                    FlarePair();
                    if (p.Flares <= 6) Remaining(p, 0.25f);
                    break;
                case SimEventType.FlaresEmpty:
                    if (!mine) break;
                    _cueDuck = 0.5f;
                    Play(3, 0.45f, 0.06f, tone: 1f, f0: 130f, f1: 80f);
                    Play(3, 0.45f, 0.06f, tone: 1f, f0: 130f, f1: 80f, delay: 0.11f);
                    Play(3, 0.22f, 0.25f, tone: 1f, f0: 98f, f1: 98f, harm: 1f, delay: 0.24f, flat: true);
                    break;
                case SimEventType.MissileDefeated:
                    if (!onMe || !p.Alive || e.Time == _lastChime) break;
                    _lastChime = e.Time;
                    Play(3, 0.20f, 0.10f, tone: 1f, f0: 880f, f1: 880f, delay: 0.06f);
                    Play(3, 0.22f, 0.30f, tone: 1f, f0: 1760f, f1: 1760f, delay: 0.15f);
                    break;
                case SimEventType.MissileLaunched:
                    if (mine)
                    {
                        Play(2, 0.40f, 0.9f, noise: 1f, c0: 3500f, c1: 300f, attack: 0.03f);
                        Play(2, 0.25f, 0.3f, tone: 1f, f0: 150f, f1: 50f);
                    }
                    else WorldNoise(pos, 0.25f, 0.8f, 2500f, 250f, 500f, 0f);
                    break;
                case SimEventType.MissileHit: WorldNoise(pos, 0.5f, 0.25f, 6000f, 900f, 900f, mine ? 0.3f : 0f); break;
                case SimEventType.Kill:
                    WorldNoise(pos, 0.7f, 1.4f, 1400f, 90f, 1200f, mine || onMe ? 0.3f : 0f);
                    if (onMe) Play(2, 0.6f, 1.2f, tone: 1f, f0: 90f, f1: 25f);
                    break;
                case SimEventType.GunHit:
                    if (mine) Play(1, 0.15f, 0.04f, tone: 1f, f0: 2100f, f1: 1200f);
                    else if (onMe) Play(2, 0.35f, 0.09f, noise: 1f, c0: 1800f, c1: 300f);
                    break;
                case SimEventType.Flameout:
                    if (!mine) break;
                    Play(2, 0.25f, 1.4f, tone: 1f, f0: 300f, f1: 35f, harm: 0.4f);
                    Play(2, 0.25f, 0.5f, noise: 1f, c0: 900f, c1: 100f);
                    break;
                case SimEventType.Sweep:
                    if (Root.MapOpen && Root.Phase == Phase.Playing) Play(0, 0.06f, 0.06f, tone: 1f, f0: 1250f, f1: 1100f);
                    break;
            }
        }

        /// <summary>
        /// A dispenser salvo: four cartridges fired in quick succession, alternating sides, each a hard mechanical "chk"
        /// with a pyro pop and a thump you feel through the seat. A short hiss of burning flares trails off underneath.
        /// The automatic program fires one every half second, so a missile defence is a staccato burst of these.
        /// </summary>
        private void FlarePair()
        {
            const int shots = 4;
            const float gap = 0.055f;
            for (int k = 0; k < shots; k++)
            {
                float d = k * gap + Rand01() * 0.006f, pan = (k % 2 == 0 ? -1f : 1f) * 0.55f;
                Play(3, 0.34f, 0.006f, noise: 1f, c0: 15000f, c1: 12000f, delay: d, attack: 0.0005f, pan: pan);          // the click
                Play(3, 0.40f, 0.035f, noise: 1f, c0: 4200f, c1: 900f, delay: d + 0.002f, attack: 0.001f, pan: pan);    // the pop
                Play(3, 0.50f, 0.05f, tone: 1f, f0: 320f, f1: 70f, delay: d, attack: 0.001f, pan: pan * 0.5f);        // the thump
            }
            // The flares burning away, both sides.
            Play(2, 0.12f, 0.55f, noise: 1f, c0: 7000f, c1: 1500f, delay: 0.05f, attack: 0.03f, pan: -0.6f);
            Play(2, 0.12f, 0.55f, noise: 1f, c0: 7000f, c1: 1500f, delay: 0.08f, attack: 0.03f, pan: 0.6f);
        }

        private float Rand01() => 0.5f + 0.5f * Noise();

        private void Remaining(Aircraft p, float d)
        {
            int n = p.Flares / 2; // pairs left
            _cueDuck = Mathf.Max(_cueDuck, d + (n == 0 ? 0.6f : 0.35f));
            if (n == 0) Play(3, 0.26f, 0.6f, tone: 1f, f0: 620f, f1: 150f, harm: 0.3f, delay: d, flat: true);
            else if (n == 1) Play(3, 0.26f, 0.35f, tone: 1f, f0: 440f, f1: 440f, harm: 0.2f, delay: d, flat: true);
            else if (n <= 3)
                for (int i = 0; i < n; i++)
                    Play(3, 0.22f, 0.06f, tone: 1f, f0: 700f, f1: 700f, delay: d + i * 0.11f, flat: true);
            else Play(3, 0.16f, 0.16f, tone: 1f, f0: 800f + 600f * n / Mathf.Max(1, p.Def.Flares / 2), delay: d);
        }

        private Camera3D Cam() => GetViewport()?.GetCamera3D();

        private float PanOf(Vector3 dir)
        {
            var c = Cam();
            return c == null || Root.MapOpen ? 0f : Mathf.Clamp(dir.Dot(c.GlobalBasis.X), -1f, 1f) * 0.6f;
        }

        private void WorldNoise(Vector3 pos, float gain, float dur, float c0, float c1, float refDist, float floor)
        {
            var p = Root.Player;
            var cam = Cam();
            Vector3 ear = p != null && p.Alive ? p.Position.G() : cam != null ? cam.GlobalPosition : pos;
            Vector3 to = pos - ear;
            float d = to.Length(), x = d / refDist;
            float g = Mathf.Max(floor, 1f / (1f + x * x));
            if (g < 0.02f) return;
            if (Root.TimeScale > 1f)
            {
                int low = 0;
                for (int i = 0; i < MaxVoices; i++) if (_v[i].On && _v[i].Prio == 0) low++;
                if (low >= 4) return;
            }
            float dark = 1f / (1f + d / 2500f);
            Play(0, gain * g, dur, noise: 1f, c0: c0 * dark, c1: c1, pan: d > 1f ? PanOf(to / d) : 0f);
        }

        private void Play(int prio, float gain, float dur, float tone = 0f, float f0 = 440f, float f1 = 0f, float harm = 0f,
            float noise = 0f, float c0 = 1000f, float c1 = 1000f, float delay = 0f, float attack = 0.003f, bool flat = false, float pan = 0f)
        {
            int slot = -1, worst = prio;
            for (int i = 0; i < MaxVoices; i++)
            {
                if (!_v[i].On) { slot = i; break; }
                if (prio == 3 && _v[i].Prio < worst) { worst = _v[i].Prio; slot = i; }
            }
            if (slot < 0) return;
            if (f1 <= 0f) f1 = f0;
            float a0 = Coef(c0), a1 = Coef(c1);
            _v[slot] = new Voice
            {
                On = true, Flat = flat, Prio = prio, Delay = delay, Dur = dur, Attack = attack,
                Tone = tone, Harm = harm, F = f0, FMul = MathF.Pow(f1 / f0, 1f / (dur * Sr)),
                Noise = noise, A = a0, AStep = (a1 - a0) / (dur * Sr),
                GL = gain * MathF.Min(1f, 1f - pan), GR = gain * MathF.Min(1f, 1f + pan),
            };
        }

        private static float Coef(float fc) => 1f - MathF.Exp(-Tau * fc / Sr);

        // ------------------------------------------------------------ synthesis

        private float Noise()
        {
            _rng ^= _rng << 13; _rng ^= _rng >> 17; _rng ^= _rng << 5;
            return (int)_rng * (1f / 2147483648f);
        }
        private static float Adv(ref float ph, float f) { ph += f * Inv; if (ph >= 1f) ph -= 1f; return ph; }
        private static float Sin(float ph) => MathF.Sin(ph * Tau);
        private static float Buzz(float ph) => Sin(ph) + 0.33f * MathF.Sin(ph * 3f * Tau) + 0.2f * MathF.Sin(ph * 5f * Tau);
        private static float Smooth(float x) { x = Mathf.Clamp(x, 0f, 1f); return x * x * (3f - 2f * x); }
        /// <summary>1 during the first `duty` of the cycle, soft edges of width e, zero at both ends.</summary>
        private static float Pulse(float ph, float duty, float e) => Smooth(ph / e) * Smooth((duty - ph) / e);

        private void RenderBlock()
        {
            _gate.Begin(0.03f); _under.Begin(0.01f);
            System.Array.Clear(_l); System.Array.Clear(_r);
            if (_gate.Silent) { System.Array.Clear(_out); return; }

            _bed.Begin(0.06f); _duckLock.Begin(0.03f); _duckWarn.Begin(0.03f); _duckMsl.Begin(0.03f);
            _lockG.Begin(0.015f); _lockF.Begin(0.015f); _lockRate.Begin(0.05f); _lockSolid.Begin(0.008f); _lockTrem.Begin(0.02f);
            _warnG.Begin(0.05f); _warnRate.Begin(0.1f); _warnPan.Begin(0.1f);
            _mslG.Begin(0.01f); _mslF.Begin(0.02f); _mslRate.Begin(0.05f); _mslPan.Begin(0.1f);
            _engG.Begin(0.2f); _engF.Begin(0.2f); _burnG.Begin(0.12f); _windG.Begin(0.2f);
            _gunG.Begin(0.01f); _gunHeat.Begin(0.05f);

            if (!_lockG.Silent)
                for (int i = 0; i < N; i++)
                {
                    float solid = _lockSolid.Next();
                    float pulse = Pulse(Adv(ref _lockPulse, _lockRate.Next()), 0.5f, 0.06f);
                    float env = pulse + (1f - pulse) * solid;
                    float trem = 1f - _lockTrem.Next() * (0.5f + 0.5f * Sin(Adv(ref _tremPh, 20f))) * 0.8f;
                    float s = Sin(Adv(ref _lockPh, _lockF.Next())) * env * trem * _lockG.Next() * _duckLock.Next();
                    _l[i] += s; _r[i] += s;
                }

            if (!_warnG.Silent)
                for (int i = 0; i < N; i++)
                {
                    float w = Mathf.Clamp(Sin(Adv(ref _warnLfo, _warnRate.Next())) * 4f, -1f, 1f);
                    float s = Buzz(Adv(ref _warnPh, 340f + 50f * w)) * _warnG.Next() * _duckWarn.Next();
                    float pan = _warnPan.Next();
                    _l[i] += s * MathF.Min(1f, 1f - pan); _r[i] += s * MathF.Min(1f, 1f + pan);
                }

            if (!_mslG.Silent)
                for (int i = 0; i < N; i++)
                {
                    float ph = Adv(ref _mslPulse, _mslRate.Next());
                    float env = Pulse(ph, 0.6f, 0.06f);
                    float x = Adv(ref _mslPh, _mslF.Next() * (1f - 0.35f * ph));
                    float s = (Sin(x) + 0.3f * MathF.Sin(2f * x * Tau)) * env * _mslG.Next() * _duckMsl.Next();
                    float pan = _mslPan.Next();
                    _l[i] += s * MathF.Min(1f, 1f - pan); _r[i] += s * MathF.Min(1f, 1f + pan);
                }

            if (!(_engG.Silent && _burnG.Silent && _windG.Silent && _gunG.Silent))
            {
                float cEng = Coef(300f), cBurn = Coef(550f), cWind = Coef(1800f);
                for (int i = 0; i < N; i++)
                {
                    float n = Noise();
                    _engLp += (n - _engLp) * cEng;
                    _burnLp += (n - _burnLp) * cBurn;
                    _windLp += (n - _windLp) * cWind;
                    float s = (0.5f * Buzz(Adv(ref _engPh, _engF.Next())) + 3f * _engLp) * _engG.Next();
                    s += _burnLp * 4f * (0.8f + 0.2f * Sin(Adv(ref _burnPh, 38f))) * _burnG.Next();
                    s += (_windLp - _engLp) * _windG.Next();

                    float heat = _gunHeat.Next();
                    float gp = Adv(ref _gunPulse, WeaponDefs.Gun.RoundsPerSecond);
                    float ge = (1f - gp) * (1f - gp); ge *= ge * Smooth(gp * 60f);
                    _gunLp += (n - _gunLp) * (0.35f + 0.3f * heat);
                    s += (_gunLp * 1.3f + 0.7f * Sin(Adv(ref _gunPh, 95f + 60f * heat))) * ge * _gunG.Next();

                    s *= _bed.Next();
                    _l[i] += s; _r[i] += s;
                }
            }

            for (int k = 0; k < MaxVoices; k++) if (_v[k].On) RenderVoice(ref _v[k]);

            for (int i = 0; i < N; i++)
            {
                float m = _gate.Next() * _under.Next();
                _out[i] = new Vector2(MathF.Tanh(_l[i]) * m, MathF.Tanh(_r[i]) * m);
            }
        }

        private void RenderVoice(ref Voice v)
        {
            for (int i = 0; i < N; i++)
            {
                if (v.Delay > 0f) { v.Delay -= Inv; continue; }
                if (v.T >= v.Dur) { v.On = false; return; }
                float env = MathF.Min(1f, v.T / v.Attack);
                if (v.Flat) env *= MathF.Min(1f, (v.Dur - v.T) / 0.008f);
                else { float x = 1f - v.T / v.Dur; env *= x * x; }
                float s = 0f;
                if (v.Tone > 0f)
                {
                    float ph = Adv(ref v.Phase, v.F);
                    s += Sin(ph) * v.Tone;
                    if (v.Harm > 0f) s += v.Harm * (0.33f * MathF.Sin(ph * 3f * Tau) + 0.2f * MathF.Sin(ph * 5f * Tau));
                    v.F *= v.FMul;
                }
                if (v.Noise > 0f)
                {
                    v.Lp += (Noise() - v.Lp) * v.A;
                    v.A += v.AStep;
                    s += v.Lp * v.Noise * 1.5f;
                }
                _l[i] += s * env * v.GL; _r[i] += s * env * v.GR;
                v.T += Inv;
            }
        }
    }
}
