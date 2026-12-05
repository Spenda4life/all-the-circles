#if GODOT
using AllTheCircles.Sim;
using Godot;
#endif
using MathF = System.MathF;

namespace AllTheCircles.Game
{
    /// <summary>
    /// All game audio, synthesised: continuous layers from player state, one-shots from sim events.
    /// The synthesis half of this class uses no Godot types, so the same file can be compiled by a plain
    /// command-line project and rendered to WAV files to audition sounds offline. The Godot half (inside
    /// <c>#if GODOT</c>) reads the game and decides what plays.
    /// </summary>
#if GODOT
    public partial class Sfx : Node
#else
    public partial class Sfx
#endif
    {
        private const int Sr = 32000, N = 256, MaxVoices = 64;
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

        /// <summary>Quad: smooth fade over the whole length. Exp: a hard hit that dies fast (-60 dB at the end). Flat: a beep.</summary>
        private enum Env : byte { Quad, Exp, Flat }
        private enum Filt : byte { LP, BP, HP }

        private struct Voice
        {
            public bool On;
            public Env Env;
            public Filt Filt;
            public int Prio, Delay;                    // Delay in samples
            public float T, Dur, Attack, E, Decay;
            public float Tone, Harm, Phase, F, FMul;   // Harm = 3rd/5th harmonic amount
            public float Noise, Crackle, G, GMul, K, S1, S2; // noise through a swept two-pole filter; Crackle = pops per sample
            public float Drive, Send, GL, GR, DGL, DGR;
        }

        private readonly Voice[] _v = new Voice[MaxVoices];
        private readonly float[] _l = new float[N], _r = new float[N], _rv = new float[N];
        private uint _rng = 0x9E3779B9;
        private float _gunRate = 30f;

        private Ramp _gate, _bed, _duckLock, _duckWarn, _duckMsl, _under;
        private Ramp _lockG, _lockF, _lockRate, _lockSolid, _lockTrem;
        private Ramp _warnG, _warnRate, _warnPan;
        private Ramp _mslG, _mslF, _mslRate, _mslPan;
        private Ramp _engG, _engF, _whineG, _whineF, _burnG, _windG, _windF, _buffG, _gunG, _gunHeat;
        private float _lockPh, _lockPh2, _lockPulse, _tremPh, _warnPh, _warnLfo, _mslPh, _mslPulse, _mslLast;
        private bool _mslAlt;
        private float _engPh, _engLp, _whinePh, _whinePh2, _burnPh, _burnLp, _burnSub, _popLp, _windLp, _buffLp, _buffPh;
        private float _gunPulse, _gunLast, _gunLp, _gunPh;
        private float _cueDuck;

        // Reverb: four damped combs and two allpasses per side (a small Freeverb), fed by the voices' Send.
        // It only runs for a few seconds after something was sent to it.
        private const float RvFeedback = 0.84f, RvDamp = 0.35f, RvWet = 0.30f;
        private readonly float[][] _comb = { new float[810], new float[862], new float[927], new float[984],
                                             new float[827], new float[879], new float[944], new float[1001] };
        private readonly float[][] _ap = { new float[403], new float[320], new float[420], new float[337] };
        private readonly int[] _combI = new int[8], _apI = new int[4];
        private readonly float[] _combLp = new float[8];
        private int _rvLive;
        private bool _rvFed;

        // ------------------------------------------------------------ recordings

        /// <summary>
        /// Recorded sound slots. Each is one optional WAV in assets/audio/&lt;name&gt;.wav (see assets/audio/CREDITS.md).
        /// A slot with no file falls back to the synthesised sound, so the game sounds complete with the folder empty.
        /// Avionics (lock, missile warning, flare count, chimes) are always synthesised. Loops come first.
        /// </summary>
        private enum Slot
        {
            EngineLoop, BurnerLoop, WindLoop, GunLoop, MissileMotorLoop, JetLoop,
            FlareClick, MissileLaunch, ExplosionNear, ExplosionFar, HitMetal, HitOnMe, Flyby, BurnerLight, Flameout, GunTail,
            Count,
        }
        private static readonly string[] SlotFile =
        {
            "engine_loop", "burner_loop", "wind_loop", "gun_loop", "missile_motor_loop", "jet_loop",
            "flare_click", "missile_launch", "explosion_near", "explosion_far", "hit_metal", "hit_on_me", "flyby", "burner_light",
            "flameout", "gun_tail",
        };
        private static bool IsLoop(Slot s) => s <= Slot.JetLoop;

        /// <summary>A recording at 32 kHz. Loops are levelled to a set loudness (RMS), one-shots to a set peak.</summary>
        private sealed class Clip
        {
            public float[] L, R;   // R is the same array as L for mono
            public int Len;
            public float PeakT;    // seconds to the loudest moment (a fly-by is timed so this lands at closest approach)
        }
        private const float LoopRms = 0.25f, ShotPeak = 0.9f;
        private readonly Clip[] _clips = new Clip[(int)Slot.Count];
        private Clip ClipOf(Slot s) => _clips[(int)s];

        /// <summary>A one-shot recording playing: rate is pitch (1 = as recorded), Lp darkens it with distance.</summary>
        private struct SVoice
        {
            public bool On;
            public Clip C;
            public int Delay;
            public float Pos, Rate, GL, GR, DGL, DGR, Send, Lp, LpL, LpR;
        }
        private const int MaxSamples = 32;
        private readonly SVoice[] _sv = new SVoice[MaxSamples];

        // Loop playheads for the bed, and their pitch ramps (1 = as recorded).
        private float _engPos, _burnPos, _windPos, _gunPos;
        private Ramp _engRate = new Ramp { Target = 1f, Cur = 1f }, _burnRate = new Ramp { Target = 1f, Cur = 1f },
            _windRate = new Ramp { Target = 1f, Cur = 1f };
        // Loop levels, chosen so a levelled loop sits where the synth layer did.
        private const float KEng = 1.7f, KBurn = 1.9f, KWind = 0.8f, KGun = 1.9f, KJet = 1.0f, KMotor = 1.0f;

        /// <summary>
        /// Sounds out in the world that keep going: the two nearest other jets (0, 1) and the nearest burning missile (2).
        /// Pitch follows Doppler, level and brightness fall with distance.
        /// </summary>
        private struct Emitter
        {
            public Ramp G, Rate, Pan, Dark;
            public float Pos, LpL, LpR, Lp, Lp2, Ph;
        }
        private readonly Emitter[] _em = new Emitter[3];
        private const float SpeedOfSound = 340f;

        /// <summary>Delay for a sound this far away to reach us, capped so a distant kill is still heard in time.</summary>
        private static float SoundDelay(float d) => d < 100f ? 0f : MathF.Min(1.5f, d / SpeedOfSound);

        /// <summary>
        /// Points emitter k at a source d metres away, moving away from us at vr m/s (negative = closing).
        /// Pass d &lt; 0 to silence it.
        /// </summary>
        private void SetEmitter(int k, float d, float vr, float pan)
        {
            ref var e = ref _em[k];
            if (d < 0f) { e.G.Target = 0f; return; }
            float refD = k < 2 ? 350f : 250f, x = d / refD;
            float g = (k < 2 ? 0.35f : 0.30f) / (1f + x * x);
            e.G.Target = g < 0.004f ? 0f : g;
            e.Rate.Target = System.Math.Clamp(SpeedOfSound / (SpeedOfSound + vr), 0.6f, 1.8f);
            e.Pan.Target = pan;
            e.Dark.Target = 1f / (1f + d / 1200f);
            if (e.G.Cur == 0f) { e.Rate.Cur = e.Rate.Target; e.Pan.Cur = pan; e.Dark.Cur = e.Dark.Target; }
        }

        /// <summary>Seconds before closest approach at which to start the fly-by, so its loudest moment lands on the pass.</summary>
        private float FlybyLead => ClipOf(Slot.Flyby)?.PeakT ?? 0.45f;

        /// <summary>Plays a one-shot recording. False if the slot is empty (the caller then synthesises instead).</summary>
        private bool PlaySample(Slot s, float gain, float rate = 1f, float pan = 0f, float delay = 0f, float send = 0f,
            float dark = 1f, float pan1 = 9f)
        {
            var c = ClipOf(s);
            if (c == null) return false;
            int slot = -1;
            float oldest = -1f;
            for (int i = 0; i < MaxSamples; i++)
            {
                if (!_sv[i].On) { slot = i; break; }
                if (_sv[i].Pos > oldest) { oldest = _sv[i].Pos; slot = i; } // full: steal the one furthest through
            }
            if (pan1 > 1.5f) pan1 = pan;
            float n = MathF.Max(1f, c.Len / rate);
            float gl0 = gain * MathF.Min(1f, 1f - pan), gr0 = gain * MathF.Min(1f, 1f + pan);
            float gl1 = gain * MathF.Min(1f, 1f - pan1), gr1 = gain * MathF.Min(1f, 1f + pan1);
            _sv[slot] = new SVoice
            {
                On = true, C = c, Delay = (int)(delay * Sr), Rate = rate, Send = send,
                GL = gl0, GR = gr0, DGL = (gl1 - gl0) / n, DGR = (gr1 - gr0) / n,
                Lp = dark >= 0.99f ? 1f : Coef(400f + 15000f * dark * dark),
            };
            return true;
        }

        private void RenderSample(ref SVoice v)
        {
            int i = 0;
            if (v.Delay > 0)
            {
                if (v.Delay >= N) { v.Delay -= N; return; }
                i = v.Delay; v.Delay = 0;
            }
            var c = v.C;
            for (; i < N; i++)
            {
                int j = (int)v.Pos;
                if (j + 1 >= c.Len) { v.On = false; return; }
                float f = v.Pos - j;
                float l = c.L[j] + (c.L[j + 1] - c.L[j]) * f, r = c.R[j] + (c.R[j + 1] - c.R[j]) * f;
                if (v.Lp < 1f) { v.LpL += (l - v.LpL) * v.Lp; v.LpR += (r - v.LpR) * v.Lp; l = v.LpL; r = v.LpR; }
                l *= v.GL; r *= v.GR;
                _l[i] += l; _r[i] += r;
                if (v.Send > 0f) { _rv[i] += (l + r) * v.Send; _rvFed = true; }
                v.GL += v.DGL; v.GR += v.DGR;
                v.Pos += v.Rate;
            }
        }

        private static void LoopRead(Clip c, ref float pos, float rate, out float l, out float r)
        {
            int j = (int)pos;
            float f = pos - j;
            int k = j + 1 >= c.Len ? 0 : j + 1;
            l = c.L[j] + (c.L[k] - c.L[j]) * f;
            r = c.R[j] + (c.R[k] - c.R[j]) * f;
            pos += rate;
            while (pos >= c.Len) pos -= c.Len;
        }

        /// <summary>Loads a WAV file's bytes into a slot. Returns null on success, or why it was refused.</summary>
        private string LoadWav(Slot s, byte[] b)
        {
            if (b == null || b.Length < 44 || Tag(b, 0) != "RIFF" || Tag(b, 8) != "WAVE") return "not a RIFF/WAVE file";
            int pos = 12, fmt = 0, ch = 0, rate = 0, bits = 0, dataOff = -1, dataLen = 0;
            while (pos + 8 <= b.Length)
            {
                string id = Tag(b, pos);
                long len = (uint)I32(b, pos + 4);
                int body = pos + 8;
                if (id == "fmt " && body + 16 <= b.Length)
                {
                    fmt = U16(b, body); ch = U16(b, body + 2); rate = I32(b, body + 4); bits = U16(b, body + 14);
                    if (fmt == 0xFFFE && len >= 26 && body + 26 <= b.Length) fmt = U16(b, body + 24); // WAVE_FORMAT_EXTENSIBLE
                }
                else if (id == "data") { dataOff = body; dataLen = (int)System.Math.Min(len, b.Length - body); break; }
                pos = (int)System.Math.Min(int.MaxValue, body + len + (len & 1));
            }
            if (dataOff < 0 || ch < 1 || rate < 4000 || rate > 192000) return "no audio data";
            bool pcm = fmt == 1 && (bits == 8 || bits == 16 || bits == 24 || bits == 32), flt = fmt == 3 && bits == 32;
            if (!pcm && !flt) return $"unsupported format (tag {fmt}, {bits}-bit): save as 16-bit PCM";
            int bps = bits / 8, frame = bps * ch, frames = dataLen / frame;
            var l = new float[frames];
            var r = ch > 1 ? new float[frames] : l;
            for (int i = 0; i < frames; i++)
            {
                int o = dataOff + i * frame;
                l[i] = Sample(b, o, bits, flt);
                if (ch > 1) r[i] = Sample(b, o + bps, bits, flt);
            }
            return SetClip(s, l, r, rate);
        }

        /// <summary>Loads raw interleaved 16-bit PCM (what Godot keeps for an imported, uncompressed WAV).</summary>
        private string LoadPcm16(Slot s, byte[] b, int channels, int rate)
        {
            if (b == null || channels < 1 || rate < 4000) return "no audio data";
            int frames = b.Length / (2 * channels);
            var l = new float[frames];
            var r = channels > 1 ? new float[frames] : l;
            for (int i = 0; i < frames; i++)
            {
                int o = i * 2 * channels;
                l[i] = Sample(b, o, 16, false);
                if (channels > 1) r[i] = Sample(b, o + 2, 16, false);
            }
            return SetClip(s, l, r, rate);
        }

        private static string Tag(byte[] b, int o) => o + 4 > b.Length ? "" : new string(new[] { (char)b[o], (char)b[o + 1], (char)b[o + 2], (char)b[o + 3] });
        private static int U16(byte[] b, int o) => b[o] | b[o + 1] << 8;
        private static int I32(byte[] b, int o) => b[o] | b[o + 1] << 8 | b[o + 2] << 16 | b[o + 3] << 24;
        private static float Sample(byte[] b, int o, int bits, bool flt)
        {
            switch (bits)
            {
                case 8: return (b[o] - 128) / 128f;
                case 16: return (short)U16(b, o) / 32768f;
                case 24: return ((b[o] << 8 | b[o + 1] << 16 | b[o + 2] << 24) >> 8) / 8388608f;
                default: return flt ? System.BitConverter.Int32BitsToSingle(I32(b, o)) : I32(b, o) / 2147483648f;
            }
        }

        /// <summary>Resamples to 32 kHz, levels it, makes loops seamless, and stores it in the slot.</summary>
        private string SetClip(Slot s, float[] l, float[] r, int rate)
        {
            bool stereo = r != l;
            l = Resample(l, rate);
            r = stereo ? Resample(r, rate) : l;
            int len = l.Length;
            if (len < 256) return "too short";
            bool loop = IsLoop(s);
            if (loop)
            {
                // Crossfade the tail into the head so any recording loops without a click.
                int xf = System.Math.Min(Sr / 10, len / 4), nl = len - xf;
                for (int i = 0; i < xf; i++)
                {
                    float t = (i + 0.5f) / xf, a = MathF.Sin(t * MathF.PI * 0.5f), c = MathF.Cos(t * MathF.PI * 0.5f);
                    l[i] = l[i] * a + l[nl + i] * c;
                    if (stereo) r[i] = r[i] * a + r[nl + i] * c;
                }
                len = nl;
            }
            double sq = 0; float peak = 0f, best = 0f;
            int win = Sr / 20, peakAt = 0;
            double acc = 0;
            for (int i = 0; i < len; i++)
            {
                float m = 0.5f * (l[i] * l[i] + r[i] * r[i]);
                sq += m; acc += m;
                if (i >= win) acc -= 0.5f * (l[i - win] * l[i - win] + r[i - win] * r[i - win]);
                if (acc > best) { best = (float)acc; peakAt = i - win / 2; }
                peak = MathF.Max(peak, MathF.Max(MathF.Abs(l[i]), MathF.Abs(r[i])));
            }
            if (peak < 1e-5f) return "silent";
            float gain = loop ? LoopRms / (float)System.Math.Sqrt(sq / len) : ShotPeak / peak;
            gain = MathF.Min(gain, loop ? ShotPeak / peak : 50f); // never push a loop's peaks past full scale
            for (int i = 0; i < len; i++) { l[i] *= gain; if (stereo) r[i] *= gain; }
            _clips[(int)s] = new Clip { L = l, R = r, Len = len, PeakT = System.Math.Max(0, peakAt) * Inv };
            return null;
        }

        /// <summary>Linear-interpolation resampler, with an anti-alias low-pass first when coming down from a higher rate.</summary>
        private static float[] Resample(float[] x, int rate)
        {
            if (rate == Sr) return x;
            if (rate > Sr)
            {
                // Two passes of a Butterworth biquad at 0.45 x 32 kHz.
                double w = 2 * System.Math.PI * 0.45 * Sr / rate, cw = System.Math.Cos(w), al = System.Math.Sin(w) / (2 * 0.7071);
                double a0 = 1 + al, b0 = (1 - cw) / 2 / a0, b1 = (1 - cw) / a0, a1 = -2 * cw / a0, a2 = (1 - al) / a0;
                var y = new float[x.Length];
                System.Array.Copy(x, y, x.Length);
                for (int pass = 0; pass < 2; pass++)
                {
                    double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
                    for (int i = 0; i < y.Length; i++)
                    {
                        double xi = y[i], yi = b0 * xi + b1 * x1 + b0 * x2 - a1 * y1 - a2 * y2;
                        x2 = x1; x1 = xi; y2 = y1; y1 = yi;
                        y[i] = (float)yi;
                    }
                }
                x = y;
            }
            int n = (int)((long)x.Length * Sr / rate);
            var o = new float[n];
            double step = (double)rate / Sr;
            for (int i = 0; i < n; i++)
            {
                double p = i * step;
                int j = (int)p;
                float f = (float)(p - j);
                o[i] = j + 1 < x.Length ? x[j] + (x[j + 1] - x[j]) * f : x[x.Length - 1];
            }
            return o;
        }

        // ------------------------------------------------------------ one-shot sounds

        /// <summary>
        /// One dispense: a rapid-fire run of eight hard mechanical clicks, 30 to 40 ms apart, alternating left and right
        /// like the dispensers on each side of the jet. Each click is a bright snap, a short metallic ring and a small
        /// breech knock. A soft pyro pop and the flares whooshing away sit well underneath. The automatic program fires one
        /// of these every half second, so a missile defence is a staccato chatter of salvos.
        /// </summary>
        private void FlareSalvo()
        {
            const int clicks = 8;
            float t = 0f;
            for (int k = 0; k < clicks; k++)
            {
                float side = (k & 1) == 0 ? -1f : 1f, pan = side * (0.45f + 0.25f * Rand01());
                float acc = k == 0 ? 1.15f : 0.8f + 0.25f * Rand01();
                float ring = 2900f + 900f * Rand01();
                if (PlaySample(Slot.FlareClick, 0.8f * acc, rate: 0.94f + 0.12f * Rand01(), pan: pan, delay: t, send: 0.05f))
                {
                    t += 0.030f + 0.010f * Rand01();
                    continue;
                }
                Play(3, 0.95f * acc, 0.006f, noise: 1f, c0: 7000f, filt: Filt.HP, delay: t, attack: 0.0001f, env: Env.Exp, pan: pan);  // snap
                Play(3, 1.00f * acc, 0.022f, noise: 1f, c0: ring, c1: ring * 0.9f, q: 7f, filt: Filt.BP, delay: t, attack: 0.0002f,
                    env: Env.Exp, send: 0.05f, pan: pan);                                                                              // metal ring
                Play(3, 0.55f * acc, 0.030f, tone: 1f, f0: 240f, f1: 120f, delay: t, attack: 0.0004f, env: Env.Exp, pan: pan * 0.4f);  // knock
                t += 0.030f + 0.010f * Rand01();
            }
            Play(2, 0.22f, 0.09f, noise: 1f, c0: 1600f, c1: 300f, delay: 0.004f, attack: 0.002f, env: Env.Exp);                       // pyro pop
            Play(2, 0.09f, 0.5f, noise: 1f, c0: 2600f, c1: 700f, q: 1.2f, filt: Filt.BP, delay: 0.05f, attack: 0.05f, send: 0.15f,
                pan: -0.5f, pan1: 0.5f);                                                                                                // whoosh away
        }

        /// <summary>Someone else's flares: a distant, softened ripple of pops.</summary>
        private void FlareDistant(float g, float pan, float dark)
        {
            for (int k = 0; k < 4; k++)
                Play(0, 0.22f * g, 0.03f, noise: 1f, c0: 3500f * dark, q: 2f, filt: Filt.BP, delay: k * 0.04f, attack: 0.0005f,
                    env: Env.Exp, send: 0.2f, pan: pan);
        }

        /// <summary>The dispenser fires on an empty magazine: three dull dry clicks, then a low double buzz.</summary>
        private void FlaresEmptyCue()
        {
            _cueDuck = 0.5f;
            for (int k = 0; k < 3; k++)
            {
                float pan = (k & 1) == 0 ? -0.4f : 0.4f;
                Play(3, 0.35f, 0.012f, noise: 1f, c0: 1800f, q: 3f, filt: Filt.BP, delay: k * 0.045f, attack: 0.0002f, env: Env.Exp, pan: pan);
                Play(3, 0.25f, 0.025f, tone: 1f, f0: 180f, f1: 110f, delay: k * 0.045f, attack: 0.0004f, env: Env.Exp, pan: pan * 0.4f);
            }
            Play(3, 0.22f, 0.12f, tone: 1f, f0: 130f, f1: 130f, harm: 1f, delay: 0.18f, env: Env.Flat);
            Play(3, 0.22f, 0.25f, tone: 1f, f0: 98f, f1: 98f, harm: 1f, delay: 0.34f, env: Env.Flat);
        }

        /// <summary>How many pairs are left, read out as beeps after a salvo once the magazine runs low.</summary>
        private void FlaresRemaining(int pairs, int maxPairs, float d)
        {
            _cueDuck = MathF.Max(_cueDuck, d + (pairs == 0 ? 0.6f : 0.35f));
            if (pairs == 0) Play(3, 0.26f, 0.6f, tone: 1f, f0: 620f, f1: 150f, harm: 0.3f, delay: d, env: Env.Flat);
            else if (pairs == 1) Play(3, 0.26f, 0.35f, tone: 1f, f0: 440f, f1: 440f, harm: 0.2f, delay: d, env: Env.Flat);
            else if (pairs <= 3)
                for (int i = 0; i < pairs; i++)
                    Play(3, 0.22f, 0.06f, tone: 1f, f0: 700f, f1: 700f, harm: 0.15f, delay: d + i * 0.11f, env: Env.Flat);
            else Play(3, 0.16f, 0.16f, tone: 1f, f0: 800f + 600f * pairs / MathF.Max(1, maxPairs), delay: d);
        }

        private void DefeatedChime()
        {
            Play(3, 0.20f, 0.10f, tone: 1f, f0: 880f, f1: 880f, delay: 0.06f, send: 0.15f);
            Play(3, 0.22f, 0.30f, tone: 1f, f0: 1760f, f1: 1760f, delay: 0.15f, send: 0.25f);
        }

        /// <summary>
        /// Our missile: the rail lets go with a clunk, the motor lights with a hard crack, then a crackling roar that
        /// tears away and darkens as it leaves, with a long tail behind it.
        /// </summary>
        private void MissileLaunch()
        {
            if (PlaySample(Slot.MissileLaunch, 0.85f, send: 0.3f)) return;
            Play(2, 0.40f, 0.07f, tone: 1f, f0: 140f, f1: 60f, attack: 0.001f, env: Env.Exp);                                   // rail clunk
            Play(2, 0.30f, 0.05f, noise: 1f, c0: 900f, attack: 0.001f, env: Env.Exp);
            Play(2, 0.60f, 0.10f, noise: 1f, c0: 3500f, q: 0.8f, filt: Filt.BP, delay: 0.05f, attack: 0.0008f, env: Env.Exp,
                drive: 1.5f, send: 0.3f);                                                                                           // ignition crack
            Play(2, 0.50f, 1.5f, noise: 1f, c0: 2800f, c1: 300f, q: 0.9f, filt: Filt.BP, crackle: 250f, delay: 0.055f,
                attack: 0.015f, send: 0.4f);                                                                                        // motor roar
            Play(2, 0.35f, 1.1f, noise: 1f, c0: 260f, c1: 70f, delay: 0.05f, attack: 0.02f);                                       // rumble
        }

        private void LaunchDistant(float g, float pan, float dark)
        {
            if (PlaySample(Slot.MissileLaunch, 0.45f * g, pan: pan, send: 0.35f, dark: dark)) return;
            Play(0, 0.32f * g, 0.9f, noise: 1f, c0: 2200f * dark, c1: 300f, q: 0.9f, filt: Filt.BP, crackle: 150f, attack: 0.01f,
                send: 0.35f, pan: pan);
        }

        /// <summary>
        /// A recorded explosion: the near one close by, the far one (or the near one darkened) further out.
        /// False if neither recording exists.
        /// </summary>
        private bool ExplosionSample(float g, float pan, float dark, bool near, float delay, float rate)
        {
            bool closeBy = near || dark > 0.7f;
            if (closeBy && PlaySample(Slot.ExplosionNear, 0.9f * g, rate, pan, delay, 0.35f, dark)) return true;
            if (PlaySample(Slot.ExplosionFar, 0.9f * g, rate, pan, delay, 0.45f, dark)) return true;
            return PlaySample(Slot.ExplosionNear, 0.9f * g, rate, pan, delay, 0.45f, dark * 0.6f);
        }

        /// <summary>A warhead going off: crack, short boom, quick rumble.</summary>
        private void Burst(float g, float pan, float dark, float delay = 0f)
        {
            if (ExplosionSample(0.7f * g, pan, dark, false, delay, 1.15f)) return;
            Play(0, 0.55f * g, 0.05f, noise: 1f, c0: 7000f * dark, delay: delay, attack: 0.0005f, env: Env.Exp, pan: pan);
            Play(0, 0.55f * g, 0.45f, tone: 1f, f0: 110f, f1: 40f, delay: delay, attack: 0.001f, env: Env.Exp, drive: 2f, pan: pan * 0.5f);
            Play(0, 0.50f * g, 0.8f, noise: 1f, c0: 2500f * dark, c1: 200f, crackle: 60f, delay: delay, attack: 0.002f, send: 0.4f, pan: pan);
        }

        /// <summary>A jet blowing up: crack, a driven low boom, a long crackling rumble and debris, into the reverb.</summary>
        private void Explosion(float g, float pan, float dark, bool near, float delay = 0f)
        {
            if (ExplosionSample(g, pan, dark, near, delay, 1f)) return;
            int pr = near ? 2 : 0;
            Play(pr, 0.55f * g, 0.06f, noise: 1f, c0: 8000f * dark, delay: delay, attack: 0.0005f, env: Env.Exp, pan: pan);
            Play(pr, 0.70f * g, 1.3f, tone: 1f, f0: 75f, f1: 28f, delay: delay, attack: 0.002f, env: Env.Exp, drive: 2.2f, pan: pan * 0.5f);
            Play(pr, 0.60f * g, 2.2f, noise: 1f, c0: 1500f * dark, c1: 90f, crackle: 40f, delay: delay, attack: 0.004f, send: 0.45f, pan: pan);
            Play(pr, 0.18f * g, 1.0f, noise: 1f, c0: 3000f * dark, c1: 1500f * dark, q: 1f, filt: Filt.BP, crackle: 120f,
                delay: delay + 0.08f, env: Env.Exp, send: 0.3f, pan: -pan);
        }

        /// <summary>Our own jet dying: a huge low drop under the explosion.</summary>
        private void DeathBoom() => Play(2, 0.45f, 1.4f, tone: 1f, f0: 90f, f1: 25f, drive: 1.5f, send: 0.3f);

        /// <summary>Our rounds landing: a sharp metallic tick.</summary>
        private void HitConfirm()
        {
            if (PlaySample(Slot.HitMetal, 0.35f, rate: 0.9f + 0.2f * Rand01())) return;
            Play(1, 0.10f, 0.04f, tone: 1f, f0: 2300f, f1: 1500f, attack: 0.0003f, env: Env.Exp);
            Play(1, 0.16f, 0.02f, noise: 1f, c0: 4500f, q: 3f, filt: Filt.BP, attack: 0.0002f, env: Env.Exp);
        }

        /// <summary>Rounds hitting us: a gritty crunch and a thud through the airframe.</summary>
        private void HitTaken()
        {
            if (PlaySample(Slot.HitOnMe, 0.7f, rate: 0.95f + 0.1f * Rand01())) return;
            Play(2, 0.40f, 0.10f, noise: 1f, c0: 2200f, c1: 500f, q: 1.2f, filt: Filt.BP, crackle: 300f, attack: 0.0005f,
                env: Env.Exp, drive: 1.5f);
            Play(2, 0.35f, 0.08f, tone: 1f, f0: 170f, f1: 70f, attack: 0.001f, env: Env.Exp);
        }

        /// <summary>Out of fuel: the turbine whine winds down, the rumble sinks, and the engine coughs twice.</summary>
        private void FlameoutCue()
        {
            if (PlaySample(Slot.Flameout, 0.7f, send: 0.15f)) return;
            Play(2, 0.06f, 2.4f, tone: 1f, f0: 3000f, f1: 250f, attack: 0.01f);
            Play(2, 0.25f, 1.6f, tone: 1f, f0: 260f, f1: 30f, harm: 0.4f);
            for (int k = 0; k < 3; k++)
                Play(2, 0.32f - 0.08f * k, 0.14f, noise: 1f, c0: 700f, c1: 200f, crackle: 200f, delay: k * 0.24f, attack: 0.002f,
                    env: Env.Exp, drive: 2f, send: 0.2f);
        }

        /// <summary>Afterburner light-off: a deep "whoomp" that opens up into the roar.</summary>
        private void BurnerLight()
        {
            if (PlaySample(Slot.BurnerLight, 0.75f, send: 0.2f)) return;
            Play(2, 0.40f, 0.7f, noise: 1f, c0: 250f, c1: 1400f, crackle: 80f, attack: 0.025f, drive: 1.5f, send: 0.2f);
            Play(2, 0.35f, 0.5f, tone: 1f, f0: 65f, f1: 38f, attack: 0.01f, env: Env.Exp);
        }

        /// <summary>
        /// Another jet tearing past close by. g is its level, pan0 where it is now and pan1 where it will be after the pass.
        /// Started <see cref="FlybyLead"/> seconds before closest approach.
        /// </summary>
        private void Flyby(float g, float pan0, float pan1)
        {
            if (PlaySample(Slot.Flyby, 0.9f * g, pan: pan0, send: 0.25f, pan1: pan1)) return;
            // Synth: a rising rush on the way in, then the Doppler drop as it goes by.
            Play(1, 0.30f * g, 0.47f, noise: 1f, c0: 1500f, c1: 2600f, q: 0.9f, filt: Filt.BP, attack: 0.42f, env: Env.Flat, pan: pan0);
            Play(1, 0.40f * g, 1.3f, noise: 1f, c0: 2400f, c1: 450f, q: 0.8f, filt: Filt.BP, delay: 0.45f, attack: 0.02f, send: 0.3f,
                pan: 0.5f * (pan0 + pan1), pan1: pan1);
            Play(1, 0.30f * g, 1.2f, tone: 1f, f0: 120f, f1: 70f, harm: 0.5f, delay: 0.4f, attack: 0.06f, pan: pan1);
        }

        /// <summary>A missile has just appeared on us: two fast rising whoops before the warning settles in.</summary>
        private void MissileAlert(float pan)
        {
            for (int i = 0; i < 2; i++)
                Play(3, 0.20f, 0.11f, tone: 1f, f0: 1100f, f1: 2600f, harm: 0.5f, delay: i * 0.14f, attack: 0.004f, env: Env.Flat, pan: pan);
        }

        private void GunOverheatCue()
        {
            Play(2, 0.14f, 0.5f, noise: 1f, c0: 7000f, c1: 1500f);              // steam
            Play(2, 0.20f, 0.3f, tone: 1f, f0: 700f, f1: 180f, harm: 0.6f);     // wind-down
        }
        private void GunReady() => Play(1, 0.10f, 0.08f, tone: 1f, f0: 1500f, f1: 1500f);
        private void GunDry() => Play(1, 0.12f, 0.03f, noise: 1f, c0: 3000f, c1: 800f, attack: 0.0003f, env: Env.Exp);
        private void GunSpinDown()
        {
            if (PlaySample(Slot.GunTail, 0.6f, send: 0.2f)) return;
            Play(1, 0.05f, 0.35f, tone: 1f, f0: 700f, f1: 180f, harm: 0.4f);
        }

        private void BingoCue()
        {
            for (int i = 0; i < 2; i++)
            {
                Play(2, 0.18f, 0.18f, tone: 1f, f0: 740f, f1: 740f, delay: i * 0.5f, env: Env.Flat);
                Play(2, 0.18f, 0.28f, tone: 1f, f0: 494f, f1: 494f, delay: i * 0.5f + 0.2f, env: Env.Flat);
            }
        }

        private void SweepPing() => Play(0, 0.06f, 0.06f, tone: 1f, f0: 1250f, f1: 1100f);

        // ------------------------------------------------------------ voices

        private float Rand01() => 0.5f + 0.5f * Noise();

        private int CountVoices(int prio)
        {
            int n = 0;
            for (int i = 0; i < MaxVoices; i++) if (_v[i].On && _v[i].Prio == prio) n++;
            return n;
        }

        /// <param name="c0">Filter cutoff (or centre for BP) at the start, Hz; swept exponentially to c1.</param>
        /// <param name="crackle">Random pops per second fed through the same filter (rocket motors, fire, debris).</param>
        /// <param name="drive">Soft saturation for grit; 0 = clean.</param>
        /// <param name="send">Amount into the reverb.</param>
        /// <param name="pan1">Pan at the end (swept from pan); leave out to stay put.</param>
        private void Play(int prio, float gain, float dur, float tone = 0f, float f0 = 440f, float f1 = 0f, float harm = 0f,
            float noise = 0f, float c0 = 1000f, float c1 = 0f, float q = 0.707f, Filt filt = Filt.LP, float crackle = 0f,
            float delay = 0f, float attack = 0.003f, Env env = Env.Quad, float drive = 0f, float send = 0f,
            float pan = 0f, float pan1 = 9f)
        {
            int slot = -1, worst = prio;
            for (int i = 0; i < MaxVoices; i++)
            {
                if (!_v[i].On) { slot = i; break; }
                if (prio == 3 && _v[i].Prio < worst) { worst = _v[i].Prio; slot = i; }
            }
            if (slot < 0) return;
            if (f1 <= 0f) f1 = f0;
            if (c1 <= 0f) c1 = c0;
            if (pan1 > 1.5f) pan1 = pan;
            float n = MathF.Max(1f, dur * Sr);
            float g0 = FiltG(c0), g1 = FiltG(c1);
            float gl0 = gain * MathF.Min(1f, 1f - pan), gr0 = gain * MathF.Min(1f, 1f + pan);
            float gl1 = gain * MathF.Min(1f, 1f - pan1), gr1 = gain * MathF.Min(1f, 1f + pan1);
            _v[slot] = new Voice
            {
                On = true, Env = env, Filt = filt, Prio = prio, Delay = (int)(delay * Sr), Dur = dur, Attack = MathF.Max(attack, Inv),
                E = 1f, Decay = MathF.Exp(-6.9f / n),
                Tone = tone, Harm = harm, F = f0, FMul = MathF.Pow(f1 / f0, 1f / n),
                Noise = noise, Crackle = crackle * Inv, G = g0, GMul = MathF.Pow(g1 / g0, 1f / n), K = 1f / q,
                Drive = drive, Send = send, GL = gl0, GR = gr0, DGL = (gl1 - gl0) / n, DGR = (gr1 - gr0) / n,
            };
        }

        private static float Coef(float fc) => 1f - MathF.Exp(-Tau * fc / Sr);
        private static float FiltG(float fc) => MathF.Tan(MathF.PI * System.Math.Clamp(fc, 20f, 0.44f * Sr) / Sr);

        // ------------------------------------------------------------ synthesis

        private float Noise()
        {
            _rng ^= _rng << 13; _rng ^= _rng >> 17; _rng ^= _rng << 5;
            return (int)_rng * (1f / 2147483648f);
        }
        private static float Adv(ref float ph, float f) { ph += f * Inv; if (ph >= 1f) ph -= 1f; return ph; }
        private static float Sin(float ph) => MathF.Sin(ph * Tau);
        private static float Buzz(float ph) => Sin(ph) + 0.33f * MathF.Sin(ph * 3f * Tau) + 0.2f * MathF.Sin(ph * 5f * Tau);
        private static float Smooth(float x) { x = System.Math.Clamp(x, 0f, 1f); return x * x * (3f - 2f * x); }
        /// <summary>1 during the first `duty` of the cycle, soft edges of width e, zero at both ends.</summary>
        private static float Pulse(float ph, float duty, float e) => Smooth(ph / e) * Smooth((duty - ph) / e);

        /// <summary>Renders one block into _l/_r, already soft-clipped and gated: ready to send.</summary>
        private void RenderBlock()
        {
            _gate.Begin(0.03f); _under.Begin(0.01f);
            System.Array.Clear(_l); System.Array.Clear(_r);
            if (_gate.Silent) return;

            _bed.Begin(0.06f); _duckLock.Begin(0.03f); _duckWarn.Begin(0.03f); _duckMsl.Begin(0.03f);
            _lockG.Begin(0.015f); _lockF.Begin(0.015f); _lockRate.Begin(0.05f); _lockSolid.Begin(0.008f); _lockTrem.Begin(0.02f);
            _warnG.Begin(0.05f); _warnRate.Begin(0.1f); _warnPan.Begin(0.1f);
            _mslG.Begin(0.01f); _mslF.Begin(0.02f); _mslRate.Begin(0.05f); _mslPan.Begin(0.1f);
            _engG.Begin(0.2f); _engF.Begin(0.2f); _whineG.Begin(0.3f); _whineF.Begin(0.3f);
            _burnG.Begin(0.12f); _windG.Begin(0.2f); _windF.Begin(0.2f); _buffG.Begin(0.08f);
            _gunG.Begin(0.01f); _gunHeat.Begin(0.05f);
            _engRate.Begin(0.2f); _burnRate.Begin(0.12f); _windRate.Begin(0.2f);

            // Own lock: a pulsing seeker tone that climbs and quickens, then a steady high tone with a faint shimmer.
            if (!_lockG.Silent)
                for (int i = 0; i < N; i++)
                {
                    float solid = _lockSolid.Next();
                    float pulse = Pulse(Adv(ref _lockPulse, _lockRate.Next()), 0.5f, 0.06f);
                    float env = pulse + (1f - pulse) * solid;
                    float trem = 1f - _lockTrem.Next() * (0.5f + 0.5f * Sin(Adv(ref _tremPh, 20f))) * 0.8f;
                    float f = _lockF.Next();
                    float ph = Adv(ref _lockPh, f);
                    float tone = Sin(ph) + 0.12f * MathF.Sin(2f * ph * Tau) + 0.10f * solid * Sin(Adv(ref _lockPh2, f * 2.004f));
                    float s = tone * env * trem * _lockG.Next() * _duckLock.Next();
                    _l[i] += s; _r[i] += s;
                }

            if (!_warnG.Silent)
                for (int i = 0; i < N; i++)
                {
                    float w = System.Math.Clamp(Sin(Adv(ref _warnLfo, _warnRate.Next())) * 4f, -1f, 1f);
                    float s = Buzz(Adv(ref _warnPh, 340f + 50f * w)) * _warnG.Next() * _duckWarn.Next();
                    float pan = _warnPan.Next();
                    _l[i] += s * MathF.Min(1f, 1f - pan); _r[i] += s * MathF.Min(1f, 1f + pan);
                }

            // Missile warning: a hard-edged hi-lo two-tone, quickening as it closes until it becomes a frantic warble.
            if (!_mslG.Silent)
                for (int i = 0; i < N; i++)
                {
                    float ph = Adv(ref _mslPulse, _mslRate.Next());
                    if (ph < _mslLast) _mslAlt = !_mslAlt;
                    _mslLast = ph;
                    float env = Pulse(ph, 0.6f, 0.04f);
                    float x = Adv(ref _mslPh, _mslF.Next() * (_mslAlt ? 0.8f : 1f) * (1f - 0.08f * ph));
                    float s = Buzz(x) * 0.8f * env * _mslG.Next() * _duckMsl.Next();
                    float pan = _mslPan.Next();
                    _l[i] += s * MathF.Min(1f, 1f - pan); _r[i] += s * MathF.Min(1f, 1f + pan);
                }

            if (!(_engG.Silent && _whineG.Silent && _burnG.Silent && _windG.Silent && _buffG.Silent && _gunG.Silent))
            {
                float cEng = Coef(220f), cBurn = Coef(500f), cPop = Coef(900f), cBuff = Coef(70f);
                float cWind = Coef(_windF.Cur);
                float popP = 70f * Inv;
                Clip ce = ClipOf(Slot.EngineLoop), cb = ClipOf(Slot.BurnerLoop), cw = ClipOf(Slot.WindLoop), cg = ClipOf(Slot.GunLoop);
                for (int i = 0; i < N; i++)
                {
                    float n = Noise(), a, b, sl = 0f, sr = 0f;
                    _engLp += (n - _engLp) * cEng;
                    _burnLp += (n - _burnLp) * cBurn;
                    _windLp += (n - _windLp) * cWind;
                    _buffLp += (n - _buffLp) * cBuff;

                    // Engine: low turbine growl and rumble, plus a thin whine that rises with spool.
                    float s, eg = _engG.Next();
                    if (ce != null)
                    {
                        LoopRead(ce, ref _engPos, _engRate.Next(), out a, out b);
                        sl += a * eg * KEng; sr += b * eg * KEng;
                        s = 0f;
                    }
                    else
                    {
                        s = (0.45f * Buzz(Adv(ref _engPh, _engF.Next())) + 3f * _engLp) * eg;
                        float wf = _whineF.Next();
                        s += (Sin(Adv(ref _whinePh, wf)) + 0.35f * Sin(Adv(ref _whinePh2, wf * 1.52f))) * _whineG.Next();
                    }

                    // Burner: a deep throbbing roar with a sub and random pops of flame.
                    float bg = _burnG.Next(), br = _burnRate.Next();
                    if (bg > 0f)
                    {
                        if (cb != null)
                        {
                            LoopRead(cb, ref _burnPos, br, out a, out b);
                            sl += a * bg * KBurn; sr += b * bg * KBurn;
                        }
                        else
                        {
                            float pop = Rand01() < popP ? (n > 0f ? 5f : -5f) : 0f;
                            _popLp += (pop - _popLp) * cPop;
                            s += (_burnLp * 4f * (0.8f + 0.2f * Sin(Adv(ref _burnPh, 38f))) + 0.35f * Sin(Adv(ref _burnSub, 34f))
                                + 0.25f * _popLp) * bg;
                        }
                    }
                    // Wind gets brighter as well as louder with speed; buffet is a low lumpy shudder.
                    float wg = _windG.Next(), wr = _windRate.Next();
                    if (cw != null)
                    {
                        if (wg > 0f) { LoopRead(cw, ref _windPos, wr, out a, out b); sl += a * wg * KWind; sr += b * wg * KWind; }
                    }
                    else s += (_windLp - _engLp) * wg;
                    s += _buffLp * 6f * (0.6f + 0.4f * Sin(Adv(ref _buffPh, 7f))) * _buffG.Next();

                    // Gun: each round a sharp crack, a punchy body and a dropping low thump, saturated together.
                    float gg = _gunG.Next(), heat = _gunHeat.Next();
                    float gp = Adv(ref _gunPulse, _gunRate);
                    if (gp < _gunLast) _gunPh = 0f;
                    _gunLast = gp;
                    if (gg > 0f)
                    {
                        if (cg != null)
                        {
                            LoopRead(cg, ref _gunPos, 1f - 0.04f * heat, out a, out b);
                            sl += a * gg * KGun; sr += b * gg * KGun;
                        }
                        else
                        {
                            float tr = gp / _gunRate;
                            _gunLp += (n - _gunLp) * (0.25f + 0.15f * heat);
                            float crack = (n - _gunLp) * MathF.Exp(-tr * 450f);
                            float body = _gunLp * MathF.Exp(-tr * 70f);
                            float thump = Sin(Adv(ref _gunPh, 65f + 110f * MathF.Exp(-tr * 60f) - 15f * heat)) * MathF.Exp(-tr * 45f);
                            s += MathF.Tanh((0.9f * crack + 1.4f * body + thump) * Smooth(tr * 2000f) * 1.6f) * gg;
                        }
                    }

                    float bed = _bed.Next();
                    _l[i] += (s + sl) * bed; _r[i] += (s + sr) * bed;
                }
            }
            else if (_gunG.Cur == 0f) _gunPos = 0f; // the next burst starts from the top of the gun loop

            RenderEmitters();

            System.Array.Clear(_rv);
            _rvFed = false;
            for (int k = 0; k < MaxVoices; k++) if (_v[k].On) RenderVoice(ref _v[k]);
            for (int k = 0; k < MaxSamples; k++) if (_sv[k].On) RenderSample(ref _sv[k]);
            if (_rvFed) _rvLive = 3 * Sr;
            if (_rvLive > 0) { Reverb(); _rvLive -= N; }

            for (int i = 0; i < N; i++)
            {
                float m = _gate.Next() * _under.Next();
                _l[i] = MathF.Tanh(_l[i]) * m; _r[i] = MathF.Tanh(_r[i]) * m;
            }
        }

        /// <summary>Other jets and missiles nearby: their loop (or a synth roar) with Doppler pitch, distance level and darkening.</summary>
        private void RenderEmitters()
        {
            for (int k = 0; k < _em.Length; k++)
            {
                ref var e = ref _em[k];
                e.G.Begin(0.08f); e.Rate.Begin(0.05f); e.Pan.Begin(0.08f); e.Dark.Begin(0.1f);
                if (e.G.Silent) continue;
                bool jet = k < 2;
                Clip c = jet ? ClipOf(Slot.JetLoop) ?? ClipOf(Slot.EngineLoop) : ClipOf(Slot.MissileMotorLoop);
                float dk = e.Dark.Cur, cDark = Coef(400f + 15000f * dk * dk);
                float cSyn = Coef((jet ? 500f + 900f * dk : 900f + 3000f * dk) * e.Rate.Cur), cSyn2 = Coef(jet ? 60f : 500f);
                float bed = _bed.Cur, k0 = jet ? KJet : KMotor, popP = 150f * Inv;
                for (int i = 0; i < N; i++)
                {
                    float g = e.G.Next() * bed, rate = e.Rate.Next(), pan = e.Pan.Next(), l, r;
                    if (c != null)
                    {
                        LoopRead(c, ref e.Pos, rate, out l, out r);
                        e.LpL += (l - e.LpL) * cDark; e.LpR += (r - e.LpR) * cDark;
                        l = e.LpL * g * k0; r = e.LpR * g * k0;
                    }
                    else
                    {
                        // Synth roar: band of noise whose brightness follows Doppler, plus a low turbine buzz for jets
                        // or flame pops for a rocket motor.
                        float n = Noise();
                        if (!jet && Rand01() < popP) n += n > 0f ? 6f : -6f;
                        e.Lp += (n - e.Lp) * cSyn; e.Lp2 += (e.Lp - e.Lp2) * cSyn2;
                        float s = jet ? (e.Lp - e.Lp2) * 1.8f + 0.07f * Buzz(Adv(ref e.Ph, 85f * rate)) : (e.Lp - e.Lp2) * 1.5f;
                        l = r = s * g;
                    }
                    _l[i] += l * MathF.Min(1f, 1f - pan); _r[i] += r * MathF.Min(1f, 1f + pan);
                }
            }
        }

        private void RenderVoice(ref Voice v)
        {
            int i = 0;
            if (v.Delay > 0)
            {
                if (v.Delay >= N) { v.Delay -= N; return; }
                i = v.Delay; v.Delay = 0;
            }
            for (; i < N; i++)
            {
                if (v.T >= v.Dur) { v.On = false; return; }
                float env = v.T < v.Attack ? v.T / v.Attack : 1f;
                if (v.Env == Env.Quad) { float x = 1f - v.T / v.Dur; env *= x * x; }
                else if (v.Env == Env.Exp) { env *= v.E; v.E *= v.Decay; }
                else env *= MathF.Min(1f, (v.Dur - v.T) / 0.008f);
                float s = 0f;
                if (v.Tone > 0f)
                {
                    float ph = Adv(ref v.Phase, v.F);
                    s += Sin(ph) * v.Tone;
                    if (v.Harm > 0f) s += v.Harm * (0.33f * MathF.Sin(ph * 3f * Tau) + 0.2f * MathF.Sin(ph * 5f * Tau));
                    v.F *= v.FMul;
                }
                if (v.Noise > 0f || v.Crackle > 0f)
                {
                    // Two-pole state-variable filter (trapezoidal), cutoff swept per sample.
                    float x = Noise() * v.Noise * 1.8f;
                    if (v.Crackle > 0f && Rand01() < v.Crackle) x += Noise() > 0f ? 6f : -6f;
                    float g = v.G, a1 = 1f / (1f + g * (g + v.K)), a2 = g * a1, a3 = g * a2;
                    float v3 = x - v.S2, v1 = a1 * v.S1 + a2 * v3, v2 = v.S2 + a2 * v.S1 + a3 * v3;
                    v.S1 = 2f * v1 - v.S1; v.S2 = 2f * v2 - v.S2;
                    s += v.Filt == Filt.LP ? v2 : v.Filt == Filt.BP ? v1 * v.K : x - v.K * v1 - v2;
                    v.G *= v.GMul;
                }
                if (v.Drive > 0f) s = MathF.Tanh(s * v.Drive);
                s *= env;
                _l[i] += s * v.GL; _r[i] += s * v.GR;
                if (v.Send > 0f) { _rv[i] += s * v.Send * (v.GL + v.GR); _rvFed = true; }
                v.GL += v.DGL; v.GR += v.DGR;
                v.T += Inv;
            }
        }

        private void Reverb()
        {
            for (int i = 0; i < N; i++)
            {
                float x = _rv[i] * 0.25f, l = 0f, r = 0f;
                for (int c = 0; c < 8; c++)
                {
                    var buf = _comb[c];
                    int j = _combI[c];
                    float y = buf[j];
                    _combLp[c] = y * (1f - RvDamp) + _combLp[c] * RvDamp;
                    buf[j] = x + _combLp[c] * RvFeedback;
                    _combI[c] = j + 1 == buf.Length ? 0 : j + 1;
                    if (c < 4) l += y; else r += y;
                }
                l = Allpass(0, Allpass(1, l));
                r = Allpass(2, Allpass(3, r));
                _l[i] += l * RvWet; _r[i] += r * RvWet;
            }
        }

        private float Allpass(int a, float x)
        {
            var buf = _ap[a];
            int j = _apI[a];
            float b = buf[j];
            buf[j] = x + b * 0.5f;
            _apI[a] = j + 1 == buf.Length ? 0 : j + 1;
            return b - x;
        }

#if GODOT
        // ------------------------------------------------------------ Godot side: reads the game, decides what plays

        public GameRoot Root;

        private readonly Vector2[] _out = new Vector2[N];
        private AudioStreamPlayer _player;
        private AudioStreamGeneratorPlayback _pb;
        private int _capacity;
        private float _peakDt = 0.016f;

        private World _seenWorld;
        private Aircraft _seenPlayer;
        private bool _wasHot, _wasBingo, _wasBurner, _wasMsl, _wasFiring;
        private float _dryClick, _lastChime = -1f;
        private readonly int[] _emId = { -1, -1 };
        private readonly System.Collections.Generic.Dictionary<int, float> _flybyAt = new System.Collections.Generic.Dictionary<int, float>();

        /// <summary>
        /// Loads every slot that has a file in res://assets/audio/. Reads the WAV bytes directly when the project folder
        /// is there (editor and Play.ps1 runs); in an exported build, where only Godot's imported copy exists, it takes the
        /// PCM from the imported AudioStreamWav instead (needs the import's Compress Mode set to Disabled).
        /// </summary>
        private void LoadRecordings()
        {
            var loaded = new System.Text.StringBuilder();
            for (int i = 0; i < (int)Slot.Count; i++)
            {
                string path = "res://assets/audio/" + SlotFile[i] + ".wav", err;
                if (FileAccess.FileExists(path)) err = LoadWav((Slot)i, FileAccess.GetFileAsBytes(path));
                else if (ResourceLoader.Exists(path) && ResourceLoader.Load(path) is AudioStreamWav w)
                    err = w.Format == AudioStreamWav.FormatEnum.Format16Bits
                        ? LoadPcm16((Slot)i, w.Data, w.Stereo ? 2 : 1, w.MixRate)
                        : "imported compressed: set its Compress Mode to Disabled and reimport";
                else continue;
                if (err == null) loaded.Append(' ').Append(SlotFile[i]);
                else GD.PushWarning($"Sfx: {path} not used ({err}); using the synth for it.");
            }
            if (loaded.Length > 0) GD.Print("Sfx recordings:" + loaded);
        }

        public override void _Ready()
        {
            ProcessMode = ProcessModeEnum.Always;
            _player = new AudioStreamPlayer { Stream = new AudioStreamGenerator { MixRate = Sr, BufferLength = 0.2f } };
            AddChild(_player);
            _under.Target = 1f;
            _gunRate = WeaponDefs.Gun.RoundsPerSecond;
            LoadRecordings();
            StartStream();
        }

        private void StartStream()
        {
            _player.Play();
            _pb = _player.GetStreamPlayback() as AudioStreamGeneratorPlayback;
            _capacity = _pb?.GetFramesAvailable() ?? 0;
            _under.Cur = 0f;
        }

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
                for (int i = 0; i < N; i++) _out[i] = new Vector2(_l[i], _r[i]);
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
                _wasHot = _wasBingo = _wasBurner = _wasMsl = _wasFiring = false; _lastChime = -1f; _cueDuck = 0f;
                _emId[0] = _emId[1] = -1; _flybyAt.Clear();
            }

            _lockG.Target = _warnG.Target = _mslG.Target = 0f;
            _engG.Target = _whineG.Target = _burnG.Target = _windG.Target = _buffG.Target = _gunG.Target = 0f;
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
                    if (_mslG.Cur == 0f) { _mslPulse = 0f; _mslLast = 0f; _mslAlt = false; }
                    float u = 1f - Mathf.Clamp((p.ThreatTime - 1f) / 9f, 0f, 1f);
                    _mslG.Target = 0.18f + 0.10f * u;
                    _mslRate.Target = 2.5f + 10f * u * MathF.Sqrt(u);
                    _mslF.Target = p.ThreatTime <= 2.5f ? 2500f : 1900f;
                    _mslPan.Target = PanOf(p.ThreatDirection.G());
                    if (!_wasMsl) MissileAlert(_mslPan.Target);
                }
                _wasMsl = msl;
                // Airframe
                float s = Mathf.Clamp(p.Speed / 400f, 0f, 1.2f);
                bool fuel = p.Fuel > 0f;
                float power = fuel ? p.Body.Power : 0f, dry = Mathf.Clamp(power, 0f, 1f);
                float brake = p.Engine == EngineState.Brake ? 0.5f : 1f;
                _engG.Target = fuel ? (0.05f + 0.03f * s) * brake : 0f;
                _engF.Target = 45f + 30f * dry + 30f * s;
                _whineG.Target = fuel ? (0.006f + 0.012f * dry) * brake : 0f;
                _whineF.Target = 1500f + 1600f * dry + 500f * Mathf.Clamp(power - 1f, 0f, 1f);
                _burnG.Target = fuel ? 0.22f * Smooth((power - 1.02f) / 0.5f) : 0f;
                _windG.Target = 0.05f * s * s * (p.Engine == EngineState.Brake ? 2f : 1f);
                _windF.Target = 700f + 1900f * s;
                _buffG.Target = 0.06f * p.Body.Buffet * (0.3f + 0.7f * Mathf.Min(s, 1f));
                float burnFrac = Mathf.Clamp(power - 1f, 0f, 1f);
                _engRate.Target = 0.8f + 0.3f * dry + 0.1f * burnFrac + 0.05f * s;
                _burnRate.Target = 0.9f + 0.15f * burnFrac;
                _windRate.Target = 0.7f + 0.5f * s;

                bool burner = p.Engine == EngineState.Burner;
                if (burner && !_wasBurner) BurnerLight();
                _wasBurner = burner;

                bool firing = p.Input.FireGun && !p.GunOverheated;
                if (firing && _gunG.Cur == 0f) { _gunPulse = 0f; _gunLast = 0f; _gunPh = 0f; }
                _gunG.Target = firing ? 0.30f : 0f;
                _gunHeat.Target = p.GunHeat;
                if (!firing && _wasFiring) GunSpinDown();
                _wasFiring = firing;

                // Edges
                if (p.GunOverheated && !_wasHot) GunOverheatCue();
                if (!p.GunOverheated && _wasHot) GunReady();
                _wasHot = p.GunOverheated;
                _dryClick -= dt;
                if (p.GunOverheated && p.Input.FireGun && _dryClick <= 0f)
                {
                    _dryClick = 0.25f;
                    GunDry();
                }
                bool bingo = p.FuelFraction < SimConfig.BingoFraction;
                if (bingo && !_wasBingo && fuel) BingoCue();
                _wasBingo = bingo;
            }

            UpdateWorldSounds(running);

            // Mix priorities
            if (running) _cueDuck = Mathf.Max(0f, _cueDuck - dt);
            float cue = _cueDuck > 0f ? 0.4f : 1f;
            _duckMsl.Target = cue;
            _duckLock.Target = cue * (msl ? 0.55f : 1f);
            _duckWarn.Target = cue * (msl ? 0.35f : solid ? 0.7f : 1f);
            _bed.Target = (cue < 1f ? 0.5f : 1f) * (msl ? 0.55f : warn || locking ? 0.75f : 1f) * (Root.MapOpen ? 0.35f : 1f);
        }

        public void OnEvent(SimEvent e)
        {
            if (Root?.World == null) return;
            var p = Root.Player;
            bool mine = p != null && e.ActorId == p.Id;
            bool onMe = p != null && e.TargetId == p.Id;
            Vector3 pos = e.Position.G();
            float g, pan, dark, dist;
            switch (e.Type)
            {
                case SimEventType.Flares:
                    if (!mine)
                    {
                        if (Spatial(pos, 700f, 0f, out g, out pan, out dark)) FlareDistant(g, pan, dark);
                        break;
                    }
                    _cueDuck = Mathf.Max(_cueDuck, 0.15f);
                    FlareSalvo();
                    if (p.Flares <= 6) FlaresRemaining(p.Flares / 2, p.Def.Flares / 2, 0.32f);
                    break;
                case SimEventType.FlaresEmpty:
                    if (mine) FlaresEmptyCue();
                    break;
                case SimEventType.MissileDefeated:
                    if (!onMe || !p.Alive || e.Time == _lastChime) break;
                    _lastChime = e.Time;
                    DefeatedChime();
                    break;
                case SimEventType.MissileLaunched:
                    if (mine) MissileLaunch();
                    else if (Spatial(pos, 500f, 0f, out g, out pan, out dark)) LaunchDistant(g, pan, dark);
                    break;
                case SimEventType.MissileHit:
                    if (Spatial(pos, 900f, mine ? 0.3f : 0f, out g, out pan, out dark, out dist)) Burst(g, pan, dark, SoundDelay(dist));
                    break;
                case SimEventType.Kill:
                    if (Spatial(pos, 1200f, mine || onMe ? 0.3f : 0f, out g, out pan, out dark, out dist))
                        Explosion(g, pan, dark, mine || onMe, onMe ? 0f : SoundDelay(dist));
                    if (onMe) DeathBoom();
                    break;
                case SimEventType.GunHit:
                    if (mine) HitConfirm();
                    else if (onMe) HitTaken();
                    break;
                case SimEventType.Flameout:
                    if (mine) FlameoutCue();
                    break;
                case SimEventType.Sweep:
                    if (Root.MapOpen && Root.Phase == Phase.Playing) SweepPing();
                    break;
            }
        }

        /// <summary>
        /// Jets and missiles around us: the two nearest other jets and the nearest burning missile drive the Doppler
        /// emitters, and a jet about to pass within 300 m at speed gets a fly-by, timed to peak at closest approach.
        /// </summary>
        private void UpdateWorldSounds(bool running)
        {
            var w = Root.World;
            var p = Root.Player;
            // Only while we are flying: the ear rides with our jet, so Doppler is relative to it.
            if (!running || w == null || Root.Phase != Phase.Playing || p == null || !p.Alive)
            {
                for (int k = 0; k < _em.Length; k++) SetEmitter(k, -1f, 0f, 0f);
                return;
            }
            System.Numerics.Vector3 ear = p.Position, earV = p.Velocity;

            // Two nearest other jets, keeping each in the emitter it already had so its pitch doesn't jump.
            int a0 = -1, a1 = -1; float d0 = 3000f, d1 = 3000f;
            float lead = FlybyLead;
            for (int i = 0; i < w.Aircraft.Count; i++)
            {
                var a = w.Aircraft[i];
                if (!a.Alive || a == p) continue;
                var r = a.Position - ear;
                float d = r.Length();
                if (d < d0) { a1 = a0; d1 = d0; a0 = i; d0 = d; }
                else if (d < d1) { a1 = i; d1 = d; }

                // Fly-by
                var v = a.Velocity - earV;
                float vv = v.LengthSquared();
                if (d > 1500f || vv < 120f * 120f) continue;
                float tca = -System.Numerics.Vector3.Dot(r, v) / vv;
                if (tca <= 0f || tca > lead) continue;
                var at = r + v * tca;
                float miss = at.Length();
                if (miss > 300f || (_flybyAt.TryGetValue(a.Id, out float last) && w.Time - last < 4f)) continue;
                _flybyAt[a.Id] = w.Time;
                var after = r + v * (2f * tca);
                float gx = miss / 120f;
                Flyby(MathF.Max(0.25f, 1f / (1f + gx * gx)), PanOf(SimDir(r)), PanOf(SimDir(after)));
            }
            int j0 = a0, j1 = a1;
            if (j0 >= 0 && w.Aircraft[j0].Id == _emId[1] || j1 >= 0 && w.Aircraft[j1].Id == _emId[0]) { j0 = a1; j1 = a0; }
            for (int k = 0; k < 2; k++)
            {
                int idx = k == 0 ? j0 : j1;
                if (idx < 0) { SetEmitter(k, -1f, 0f, 0f); _emId[k] = -1; continue; }
                var a = w.Aircraft[idx];
                _emId[k] = a.Id;
                Aim(k, a.Position - ear, a.Velocity - earV);
            }

            // Nearest missile with its motor still burning (ours leaving, or one coming for us).
            Missile best = null; float bd = 2000f;
            foreach (var m in w.Missiles)
            {
                if (!m.Alive || !m.MotorBurning) continue;
                float d = (m.Position - ear).Length();
                if (d < bd) { bd = d; best = m; }
            }
            if (best == null) SetEmitter(2, -1f, 0f, 0f);
            else Aim(2, best.Position - ear, best.Velocity - earV);
        }

        private void Aim(int k, System.Numerics.Vector3 r, System.Numerics.Vector3 v)
        {
            float d = r.Length();
            var dir = d > 1f ? r / d : System.Numerics.Vector3.Zero;
            SetEmitter(k, d, System.Numerics.Vector3.Dot(v, dir), d > 1f ? PanOf(dir.G()) : 0f);
        }

        private static Vector3 SimDir(System.Numerics.Vector3 v)
        {
            float l = v.Length();
            return l > 1e-3f ? (v / l).G() : Vector3.Zero;
        }

        private Camera3D Cam() => GetViewport()?.GetCamera3D();

        private float PanOf(Vector3 dir)
        {
            var c = Cam();
            return c == null || Root.MapOpen ? 0f : Mathf.Clamp(dir.Dot(c.GlobalBasis.X), -1f, 1f) * 0.6f;
        }

        /// <summary>
        /// Distance gain, pan and darkness (high frequencies lost with distance) for a sound out in the world.
        /// False if it is too quiet to bother, or if fast-forward already has plenty of world sounds playing.
        /// </summary>
        private bool Spatial(Vector3 pos, float refDist, float floor, out float g, out float pan, out float dark)
            => Spatial(pos, refDist, floor, out g, out pan, out dark, out _);

        private bool Spatial(Vector3 pos, float refDist, float floor, out float g, out float pan, out float dark, out float d)
        {
            var p = Root.Player;
            var cam = Cam();
            Vector3 ear = p != null && p.Alive ? p.Position.G() : cam != null ? cam.GlobalPosition : pos;
            Vector3 to = pos - ear;
            d = to.Length();
            float x = d / refDist;
            g = Mathf.Max(floor, 1f / (1f + x * x));
            dark = 1f / (1f + d / 2500f);
            pan = d > 1f ? PanOf(to / d) : 0f;
            if (g < 0.02f) return false;
            return !(Root.TimeScale > 1f && CountVoices(0) >= 8);
        }
#endif
    }
}
