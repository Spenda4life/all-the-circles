using System.Threading.Tasks;
using AllTheCircles.Game.Audio;
using AllTheCircles.Sim;
using Godot;
using MathF = System.MathF;

namespace AllTheCircles.Game
{
    /// <summary>
    /// All game audio, synthesised: continuous tones from player state, one-shots from sim events. In the debrief's follow
    /// view the player is the followed one, as the recording has it (<see cref="DebriefEars"/>).
    /// The weapon sounds (missiles, flares, explosions) are rendered once at startup by
    /// <see cref="SoundBank"/> and played back here with distance; the lock and warning tones are
    /// <see cref="SeekerTone"/> and <see cref="MasterCaution"/> through the headset pak. Both live in game/Audio,
    /// which tools/SoundLab also compiles to render WAVs for auditioning.
    /// </summary>
    public partial class Sfx : Node
    {
        public GameRoot Root;

        private const int Sr = Dsp.Sr, N = 256, MaxVoices = 32, MaxSamples = 20;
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
            public int Fade;     // samples left in a fade-out once cut (0 = not cut)
        }

        private readonly Voice[] _v = new Voice[MaxVoices];
        private readonly Vector2[] _out = new Vector2[N];
        private readonly float[] _l = new float[N], _r = new float[N];
        private AudioStreamPlayer _player;
        private AudioStreamGeneratorPlayback _pb;
        private int _capacity;
        private float _peakDt = 0.016f;
        private uint _rng = 0x9E3779B9;

        private Ramp _gate, _bed, _under;
        private Ramp _engG, _engF, _burnG, _windG, _gunG, _gunHeat;
        private float _engPh, _engLp, _burnPh, _burnLp, _windLp, _gunPulse, _gunLp, _gunPh;

        // Avionics: seeker tone (our lock) and master caution (a missile on us), through the headset.
        private readonly SeekerTone _seeker = new SeekerTone();
        private readonly MasterCaution _caution = new MasterCaution();
        private readonly StallHorn _horn = new StallHorn();
        private readonly Buffet _buffet = new Buffet();
        private readonly CockpitVoice _voice = new CockpitVoice();
        private readonly GroundWarning _ground = new GroundWarning();
        private GroundWarning.Call _called;
        private int _voiceLoaded = -1;
        private Comms _commsL, _commsR;
        private readonly float[] _al = new float[N], _ar = new float[N];
        private float _duckSeeker = 1f, _duckCaution = 1f, _duckVoice = 1f;

        /// <summary>A pre-rendered one-shot playing, with its distance applied (level, darkening, delay).</summary>
        private struct SVoice
        {
            public Buf B;
            public int Pos, Delay, Kind;
            public float GL, GR, Lp, SL, SR;
            public int Fade;     // samples left in a fade-out once cut (0 = not cut)
            public bool Mine;
        }
        private const int KindOther = 0, KindFlares = 1;
        /// <summary>Own flare pairs allowed to sound at once. Held, the button drops a pair every 0.1 s.</summary>
        private const int MaxOwnFlares = 2;
        private const int FadeLen = Sr / 50; // 20 ms
        private readonly SVoice[] _sv = new SVoice[MaxSamples];

        private sealed class Bank
        {
            public Buf[] Launch, LaunchFar, Pair, Hit, Boom;
            public Buf Empty;
        }
        // Written once by the render task, read by the audio code. Null until it lands, and for good if it fails:
        // the one-shots then fall back to the plain synk.
        private volatile Bank _bank;
        private int _pick;
        private readonly System.Random _rand = new System.Random();

        /// <summary>The debrief is open, so what is heard is the match it shows, not our own.</summary>
        private bool InDebrief => Root.Phase == Phase.Debrief;
        /// <summary>Whose ears: the player's, or the followed one's. Null when the debrief lets no sound through.</summary>
        private Aircraft Me => InDebrief ? Root.DebriefView.Ears?.Me : Root.Player;
        private bool _wasDebrief;
        private float _ringOut; // seconds the sounds still run on under a closed gate, so none is left over for later

        private World _seenWorld;
        private Aircraft _seenPlayer;
        private bool _wasHot;
        private float _cueDuck, _dryClick, _lastChime = -1f;

        public override void _Ready()
        {
            ProcessMode = ProcessModeEnum.Always;
            _player = new AudioStreamPlayer { Stream = new AudioStreamGenerator { MixRate = Sr, BufferLength = 0.2f } };
            AddChild(_player);
            _under.Target = 1f;
            // Rendering the one-shots takes about a second: do it off the main thread. Until it lands, and if it fails,
            // the one-shots use the plain synth instead (see OnEvent).
            Task.Run(() =>
            {
                try
                {
                    _bank = new Bank
                    {
                        Launch = new[] { SoundBank.MissileLaunch(101u, true), SoundBank.MissileLaunch(202u, true), SoundBank.MissileLaunch(303u, true) },
                        LaunchFar = new[] { SoundBank.MissileLaunch(77u, false), SoundBank.MissileLaunch(88u, false) },
                        Pair = new[] { SoundBank.FlarePair(31u), SoundBank.FlarePair(62u), SoundBank.FlarePair(93u), SoundBank.FlarePair(124u) },
                        Hit = new[] { SoundBank.Explosion(5u, false), SoundBank.Explosion(6u, false) },
                        Boom = new[] { SoundBank.Explosion(9u, true), SoundBank.Explosion(10u, true) },
                        Empty = SoundBank.DispenserEmpty(3u),
                    };
                }
                catch (System.Exception ex)
                {
                    string msg = "Sfx: rendering the sound bank failed; missiles, flares and explosions fall back to the plain synk.\n" + ex;
                    GD.PushError(msg);
                    GD.PrintErr(msg);
                }
            });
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
            var p = Me;
            var ears = InDebrief ? Root.DebriefView.Ears : null;
            bool running = InDebrief ? ears != null && ears.On : Root.World != null && (Root.Phase == Phase.Playing || Root.Phase == Phase.Over);
            bool flying = InDebrief ? running && ears.Playing : running && Root.Phase == Phase.Playing;
            _gate.Target = running ? 1f : 0f;
            if (Root.Phase == Phase.Menu && _gate.Cur == 0f)
            {
                for (int i = 0; i < MaxVoices; i++) _v[i].On = false;
                for (int i = 0; i < MaxSamples; i++) _sv[i].B = null;
            }

            if (Root.World != _seenWorld || p != _seenPlayer)
            {
                _seenWorld = Root.World; _seenPlayer = p;
                _wasHot = false; _lastChime = -1f; _cueDuck = 0f;
            }

            if (InDebrief != _wasDebrief || (ears != null && ears.Cut))
            {
                CutAll();
                _wasHot = p != null && p.GunOverheated;
                _wasDebrief = InDebrief;
            }
            _ringOut -= dt;
            if (_voiceLoaded != VoiceClips.Choice && !_voice.Talking)
            {
                _voiceLoaded = VoiceClips.Choice;
                _voice.Altitude = VoiceClips.Load(_voiceLoaded, "altitude");
                _voice.PullUp = VoiceClips.Load(_voiceLoaded, "pull_up");
            }

            _seeker.Active = false;
            _caution.On = false;
            _horn.Depth = 0f;
            _buffet.Light = _buffet.Deep = 0f;
            _engG.Target = _burnG.Target = _windG.Target = _gunG.Target = 0f;
            bool msl = false, locking = false;

            if (flying && p != null && p.Alive)
            {
                // Own lock: the growl up to the good-shot line, then the lock tone climbing with the lock past it.
                float q = p.LockProgress;
                locking = p.LockTargetId >= 0 && q > 0.01f && p.Missiles > 0;
                if (locking)
                {
                    bool full = q >= 1f;
                    var k = WeaponDefs.Lock;
                    _seeker.Active = true;
                    _seeker.Progress = q;
                    _seeker.Excess = Mathf.Clamp((p.Lock - k.Tone) / Mathf.Max(k.Max - k.Tone, 1f), 0f, 1f);
                    _seeker.Locked = full;
                    _seeker.Blocked = full && (ears?.World ?? Root.World).ShotBlocker(p) != null;
                }
                // Master caution: an enemy heat-seeker we have seen is homing on us. The owner's call: one alarm, no
                // "tracked" tone and no countdown in the sound (see docs/decisions.md, 2026-12-10).
                msl = p.Incoming != null;
                _caution.On = msl;
                // Stall horn, only with the limiter off: from short of the alpha limit, faster toward the stall, one blare in it.
                _horn.Depth = p.Body.StallWarning;
                if (StallFeel.New) { _buffet.Light = StallFeel.Light(p.Body); _buffet.Deep = StallFeel.Deep(p.Body); _buffet.Level = StallFeel.Volume; }
                // Airframe
                float s = Mathf.Clamp(p.Speed / 400f, 0f, 1.2f);
                float brake = p.Input.Stick.Brake; // idle and speed brake: the engine drops away and the air roars
                _engG.Target = (0.05f + 0.03f * s) * (1f - 0.5f * brake);
                _engF.Target = 55f + 50f * s;
                _burnG.Target = p.Engine == EngineState.Burner ? 0.22f : 0f;
                _windG.Target = 0.05f * s * s * (1f + brake);

                bool firing = p.Input.FireGun && !p.GunOverheated && p.Rounds != 0;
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
                if ((p.GunOverheated || p.Rounds == 0) && p.Input.FireGun && _dryClick <= 0f)
                {
                    _dryClick = 0.25f;
                    Play(1, 0.10f, 0.03f, noise: 1f, c0: 3000f, c1: 800f);
                }
            }

            // The spoken ground warnings. With a missile coming only the one that can't wait is said: the caution has the ear.
            if (flying && p != null && p.Alive && _voice.PullUp != null)
            {
                var call = _ground.Tick(ears?.World ?? Root.World, p);
                _voice.PullUpOn = call == GroundWarning.Call.PullUp;
                if (call == GroundWarning.Call.Altitude && !msl) _voice.SayAltitude();
                if (call != _called && call != GroundWarning.Call.None) GD.Print($"[voice] {call}");
                _called = call;
            }
            else { _ground.Reset(); _voice.Cut(); _called = GroundWarning.Call.None; }

            // Mix priorities
            if (running) _cueDuck = Mathf.Max(0f, _cueDuck - dt);
            float cue = _cueDuck > 0f ? 0.4f : 1f;
            _duckCaution = cue;
            _duckVoice = msl ? 0.8f : 1f;
            _duckSeeker = cue * (msl ? 0.55f : 1f) * (_voice.Talking ? 0.6f : 1f);
            _bed.Target = (cue < 1f || _voice.Talking ? 0.5f : 1f) * (msl ? 0.55f : locking ? 0.75f : 1f); // the voice never turns the caution down
        }

        // ------------------------------------------------------------ events

        public void OnEvent(SimEvent e)
        {
            if (Root == null || (Root.World == null && !InDebrief)) return;
            var p = Me;
            bool mine = p != null && e.ActorId == p.Id;
            bool onMe = p != null && e.TargetId == p.Id;
            Vector3 pos = e.Position.G();
            switch (e.Type)
            {
                case SimEventType.Flares:
                    // One pair per event, every 0.1 s while held: a rapid string of pops, at most two of ours at once.
                    if (!mine)
                    {
                        if (_bank != null) WorldSample(Pick(_bank.Pair), pos, 0.5f, 500f, kind: KindFlares);
                        else WorldNoise(pos, 0.2f, 0.25f, 9000f, 2500f, 500f, 0f);
                        break;
                    }
                    _cueDuck = Mathf.Max(_cueDuck, 0.15f);
                    if (_bank != null) { CutOwnFlares(MaxOwnFlares - 1); Sample(Pick(_bank.Pair), 0.8f, KindFlares); }
                    else
                    {
                        Play(3, 0.30f, 0.08f, tone: 1f, f0: 220f, f1: 60f);
                        Play(3, 0.25f, 0.25f, noise: 1f, c0: 9000f, c1: 2500f);
                    }
                    if (p.Flares == 20 || p.Flares == 10 || (p.Flares > 0 && p.Flares <= 4)) Remaining(p, 0.25f); // marks on the way down, not every pair
                    break;
                case SimEventType.FlaresEmpty:
                    if (!mine) break;
                    _cueDuck = 0.5f;
                    if (_bank != null) Sample(_bank.Empty, 0.8f);
                    else
                    {
                        Play(3, 0.45f, 0.06f, tone: 1f, f0: 130f, f1: 80f);
                        Play(3, 0.45f, 0.06f, tone: 1f, f0: 130f, f1: 80f, delay: 0.11f);
                    }
                    Play(3, 0.20f, 0.25f, tone: 1f, f0: 98f, f1: 98f, harm: 1f, delay: 0.26f, flat: true);
                    break;
                case SimEventType.MissileDefeated:
                    // Any missile that stops chasing us (decoyed, lost us, out of energy, into the ground) is beaten.
                    if (!onMe || !p.Alive || e.Time == _lastChime) break;
                    _lastChime = e.Time;
                    Play(3, 0.20f, 0.10f, tone: 1f, f0: 880f, f1: 880f, delay: 0.06f);
                    Play(3, 0.22f, 0.30f, tone: 1f, f0: 1760f, f1: 1760f, delay: 0.15f);
                    break;
                case SimEventType.MissileLaunched:
                    if (_bank != null)
                    {
                        if (mine) Sample(Pick(_bank.Launch), 0.9f);
                        else WorldSample(Pick(_bank.LaunchFar), pos, onMe ? 0.8f : 0.6f, 700f, onMe ? 0.12f : 0f);
                    }
                    else if (mine)
                    {
                        Play(2, 0.40f, 0.9f, noise: 1f, c0: 3500f, c1: 300f, attack: 0.03f);
                        Play(2, 0.25f, 0.3f, tone: 1f, f0: 150f, f1: 50f);
                    }
                    else WorldNoise(pos, 0.25f, 0.8f, 2500f, 250f, 500f, 0f);
                    break;
                case SimEventType.MissileHit:
                case SimEventType.MissileBurst:
                    if (_bank != null) WorldSample(Pick(_bank.Hit), pos, 0.8f, 900f, mine ? 0.15f : 0f);
                    else WorldNoise(pos, 0.5f, 0.25f, 6000f, 900f, 900f, mine ? 0.3f : 0f);
                    break;
                case SimEventType.BombDropped:
                    if (mine) Play(2, 0.45f, 0.16f, tone: 1f, noise: 0.4f, f0: 130f, f1: 55f, c0: 900f, c1: 200f); // the rack letting go
                    break;
                case SimEventType.BombBurst:
                    if (_bank != null) WorldSample(Pick(_bank.Boom), pos, 1f, 2500f, mine ? 0.35f : 0.1f);
                    else WorldNoise(pos, 0.8f, 1.8f, 1200f, 70f, 2500f, mine ? 0.35f : 0.1f);
                    break;
                case SimEventType.GroundKill:
                    // The airfield going up: heard wherever you are.
                    _cueDuck = Mathf.Max(_cueDuck, 1f);
                    for (int i = 0; i < 3; i++)
                        if (_bank != null) WorldSample(Pick(_bank.Boom), pos, 1f - 0.2f * i, 3500f, 0.4f, late: 0.45f * i);
                        else WorldNoise(pos, 0.8f, 2.2f, 1100f, 60f, 3500f, 0.4f);
                    Play(2, 0.6f, 2.5f, tone: 1f, f0: 60f, f1: 22f);
                    break;
                case SimEventType.Kill:
                    if (_bank != null) WorldSample(Pick(_bank.Boom), pos, 0.9f, 1200f, mine || onMe ? 0.25f : 0f);
                    else WorldNoise(pos, 0.7f, 1.4f, 1400f, 90f, 1200f, mine || onMe ? 0.3f : 0f);
                    if (onMe) Play(2, 0.6f, 1.2f, tone: 1f, f0: 90f, f1: 25f);
                    break;
                case SimEventType.GunHit:
                    if (mine) Play(1, 0.15f, 0.04f, tone: 1f, f0: 2100f, f1: 1200f);
                    else if (onMe) Play(2, 0.35f, 0.09f, noise: 1f, c0: 1800f, c1: 300f);
                    if (World.IsGround(e.TargetId)) WorldNoise(pos, 0.3f, 0.16f, 3200f, 400f, 500f, mine ? 0.12f : 0f); // rounds thudding into it
                    break;
                case SimEventType.Sweep:
                    if (e.TargetId >= 0) break; // the beam passing a jet; the tick is for its start
                    if (InDebrief ? Root.DebriefView.Ears.TsdLarge && p.Alive : Root.TsdLarge && Root.Phase == Phase.Playing) Play(0, 0.06f, 0.06f, tone: 1f, f0: 1250f, f1: 1100f);
                    break;
            }
        }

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
            return c == null ? 0f : Mathf.Clamp(dir.Dot(c.GlobalBasis.X), -1f, 1f) * 0.6f;
        }

        private Buf Pick(Buf[] set)
        {
            if (set == null || set.Length == 0) return null;
            // Never the same one twice running.
            int k = set.Length == 1 ? 0 : (_pick + 1 + _rand.Next(set.Length - 1)) % set.Length;
            _pick = k;
            return set[k];
        }

        /// <summary>A one-shot from our own jet: full level, no distance.</summary>
        private void Sample(Buf b, float gain, int kind = KindOther) => StartSample(b, gain, 0f, 0f, 1f, true, kind);

        /// <summary>Fades out the oldest of our own flare sounds until at most <paramref name="keep"/> still play.</summary>
        private void CutOwnFlares(int keep)
        {
            while (true)
            {
                int n = 0, oldest = -1;
                for (int i = 0; i < MaxSamples; i++)
                {
                    ref var v = ref _sv[i];
                    if (v.B == null || !v.Mine || v.Kind != KindFlares || v.Fade > 0) continue;
                    n++;
                    if (oldest < 0 || v.Pos > _sv[oldest].Pos) oldest = i;
                }
                if (n <= keep) return;
                _sv[oldest].Fade = FadeLen;
            }
        }

        /// <summary>The picture has jumped to another moment: every one-shot fades out at once, and the tones run out unheard if need be.</summary>
        private void CutAll()
        {
            for (int i = 0; i < MaxVoices; i++)
            {
                if (_v[i].Delay > 0f) _v[i].On = false;
                else if (_v[i].Fade == 0) _v[i].Fade = FadeLen;
            }
            for (int i = 0; i < MaxSamples; i++)
            {
                if (_sv[i].Delay > 0) _sv[i].B = null;
                else if (_sv[i].Fade == 0) _sv[i].Fade = FadeLen;
            }
            _cueDuck = 0f;
            _lastChime = -1f;
            _ground.Reset(); _voice.Cut();
            _ringOut = 1f;
        }

        /// <summary>The plain synth's distant noise burst: the fallback while the sound bank is missing.</summary>
        private void WorldNoise(Vector3 pos, float gain, float dur, float c0, float c1, float refDist, float floor)
        {
            var p = Me;
            var cam = Cam();
            Vector3 ear = p != null && p.Alive ? p.Position.G() : cam != null ? cam.GlobalPosition : pos;
            Vector3 to = pos - ear;
            float d = to.Length(), x = d / refDist;
            float g = Mathf.Max(floor, 1f / (1f + x * x));
            if (g < 0.02f) return;
            float dark = 1f / (1f + d / 2500f);
            Play(0, gain * g, dur, noise: 1f, c0: c0 * dark, c1: c1, pan: d > 1f ? PanOf(to / d) : 0f);
        }

        /// <summary>
        /// A one-shot out in the world: quieter with distance (floor keeps it audible), darker as the air eats the
        /// highs, and late by the time sound takes to get here (capped so a far kill is still heard in time).
        /// </summary>
        private void WorldSample(Buf b, Vector3 pos, float gain, float refDist, float floor = 0f, int kind = KindOther, float late = 0f)
        {
            if (b == null) return;
            var p = Me;
            var cam = Cam();
            Vector3 ear = p != null && p.Alive ? p.Position.G() : cam != null ? cam.GlobalPosition : pos;
            Vector3 to = pos - ear;
            float d = to.Length(), x = d / refDist;
            float g = Mathf.Max(floor, 0.8f / (1f + x * x) + 0.2f / (1f + x));
            if (g < 0.02f) return;
            float lp = Dsp.OnePole(14000f / (1f + d / 700f));
            float delay = late + Mathf.Min(d / 343f, 0.6f);
            StartSample(b, gain * g, d > 1f ? PanOf(to / d) : 0f, delay, lp, false, kind);
        }

        private void StartSample(Buf b, float gain, float pan, float delay, float lp, bool mine, int kind)
        {
            if (b == null) return;
            int slot = -1, oldest = -1, most = -1;
            for (int i = 0; i < MaxSamples; i++)
            {
                if (_sv[i].B == null) { slot = i; break; }
                if (!_sv[i].Mine && _sv[i].Pos > most) { most = _sv[i].Pos; oldest = i; }
            }
            if (slot < 0) slot = oldest;
            if (slot < 0) return;
            Dsp.Pan(pan, out float gl, out float gr);
            _sv[slot] = new SVoice { B = b, Delay = (int)(delay * Sr), GL = gain * gl, GR = gain * gr, Lp = lp, Mine = mine, Kind = kind };
        }

        private void RenderSample(ref SVoice v)
        {
            var b = v.B;
            float c = v.Lp;
            for (int i = 0; i < N; i++)
            {
                if (v.Delay > 0) { v.Delay--; continue; }
                if (v.Pos >= b.Length) { v.B = null; return; }
                float g = 1f;
                if (v.Fade > 0)
                {
                    g = v.Fade / (float)FadeLen;
                    if (--v.Fade == 0) { v.B = null; return; }
                }
                v.SL += (b.L[v.Pos] - v.SL) * c;
                v.SR += (b.R[v.Pos] - v.SR) * c;
                _l[i] += v.SL * v.GL * g; _r[i] += v.SR * v.GR * g;
                v.Pos++;
            }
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

        private void RenderBlock()
        {
            _gate.Begin(0.03f); _under.Begin(0.01f);
            System.Array.Clear(_l); System.Array.Clear(_r);
            if (_gate.Silent && _ringOut <= 0f) { System.Array.Clear(_out); return; }

            _bed.Begin(0.06f);
            _engG.Begin(0.2f); _engF.Begin(0.2f); _burnG.Begin(0.12f); _windG.Begin(0.2f);
            _gunG.Begin(0.01f); _gunHeat.Begin(0.05f);

            if (!_seeker.Silent || !_caution.Silent || !_horn.Silent || !_voice.Silent)
            {
                System.Array.Clear(_al); System.Array.Clear(_ar);
                _seeker.Render(_al, _ar, N, _duckSeeker);
                _caution.Render(_al, _ar, N, _duckCaution);
                _horn.Render(_al, _ar, N, _duckCaution * 0.8f);
                _voice.Render(_al, _ar, N, _duckVoice);
                for (int i = 0; i < N; i++) { _l[i] += _commsL.Tick(_al[i]); _r[i] += _commsR.Tick(_ar[i]); }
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

            _buffet.Render(_l, _r, N, _bed.Cur);

            for (int k = 0; k < MaxVoices; k++) if (_v[k].On) RenderVoice(ref _v[k]);
            for (int k = 0; k < MaxSamples; k++) if (_sv[k].B != null) RenderSample(ref _sv[k]);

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
                if (v.Fade > 0)
                {
                    env *= v.Fade / (float)FadeLen;
                    if (--v.Fade == 0) { v.On = false; return; }
                }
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
