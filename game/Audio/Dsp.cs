using System;

namespace AllTheCircles.Game.Audio
{
    /// <summary>
    /// Signal-processing building blocks for the synthesised sound. No Godot types, so the same code runs in the
    /// game and in tools/SoundLab, which renders sounds to WAV files for auditioning.
    /// </summary>
    public static class Dsp
    {
        public const int Sr = 44100;
        public const float Inv = 1f / Sr, Tau = MathF.PI * 2f;

        public static float Db(float db) => MathF.Pow(10f, db / 20f);
        public static float Clamp01(float x) => x < 0f ? 0f : x > 1f ? 1f : x;
        public static float Smooth(float x) { x = Clamp01(x); return x * x * (3f - 2f * x); }
        /// <summary>One-pole smoothing coefficient for a time constant in seconds.</summary>
        public static float Follow(float tau) => 1f - MathF.Exp(-Inv / MathF.Max(tau, 1e-5f));

        /// <summary>
        /// One step of a one-pole follower toward <paramref name="target"/>, snapping onto it once within 1e-6. Without
        /// the snap a value decaying to 0 sinks into subnormal floats, which cost the CPU several times a normal one.
        /// </summary>
        public static float Toward(float x, float target, float c)
        {
            x += (target - x) * c;
            return MathF.Abs(target - x) < 1e-6f ? target : x;
        }

        /// <summary>Zero for anything too small to hear, so filter states never decay into subnormal floats.</summary>
        public static float Flush(float x) => MathF.Abs(x) < 1e-15f ? 0f : x;
        /// <summary>One-pole low-pass coefficient for a cutoff in Hz.</summary>
        public static float OnePole(float fc) => 1f - MathF.Exp(-Tau * MathF.Min(fc, Sr * 0.45f) * Inv);
        /// <summary>Soft saturation that leaves small signals alone and rounds off peaks.</summary>
        public static float Sat(float x, float drive)
        {
            if (drive <= 0f) return x;
            return MathF.Tanh(x * (1f + drive)) / MathF.Tanh(1f + drive);
        }

        /// <summary>PolyBLEP correction for a band-limited edge at phase 0 (dt = f / Sr).</summary>
        public static float Blep(float t, float dt)
        {
            if (t < dt) { t /= dt; return t + t - t * t - 1f; }
            if (t > 1f - dt) { t = (t - 1f) / dt; return t * t + t + t + 1f; }
            return 0f;
        }

        /// <summary>Band-limited pulse wave, -1..1 with a DC offset that depends on duty; ph in [0,1).</summary>
        public static float Pulse(float ph, float duty, float dt)
        {
            float v = ph < duty ? 1f : -1f;
            v += Blep(ph, dt);
            float p2 = ph - duty; if (p2 < 0f) p2 += 1f;
            v -= Blep(p2, dt);
            return v - (2f * duty - 1f); // remove DC
        }

        /// <summary>Band-limited saw, -1..1.</summary>
        public static float Saw(float ph, float dt) => 2f * ph - 1f - Blep(ph, dt);

        public static float Adv(ref float ph, float f)
        {
            ph += f * Inv;
            if (ph >= 1f) ph -= MathF.Floor(ph);
            return ph;
        }

        public static void Pan(float pan, out float l, out float r)
        {
            // Constant-power pan, -1 left .. +1 right.
            float a = (Math.Clamp(pan, -1f, 1f) + 1f) * 0.25f * MathF.PI;
            l = MathF.Cos(a) * 1.4142f; r = MathF.Sin(a) * 1.4142f;
            if (l > 1f) l = 1f; if (r > 1f) r = 1f;
        }
    }

    /// <summary>Fast white noise, xorshift.</summary>
    public sealed class Rng
    {
        private uint _s;
        public Rng(uint seed) { _s = seed == 0 ? 0x9E3779B9u : seed; }
        public float Next() { _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5; return (int)_s * (1f / 2147483648f); }
        /// <summary>Uniform [0,1).</summary>
        public float Uni() => (Next() + 1f) * 0.5f * 0.9999999f;
        public float Range(float a, float b) => a + (b - a) * Uni();
        public bool Chance(float p) => Uni() < p;
    }

    /// <summary>Topology-preserving state-variable filter: stable when swept fast. Lp, Bp, Hp after each Tick.</summary>
    public struct Svf
    {
        private float _ic1, _ic2, _g, _k, _a1, _a2, _a3, _fc, _q;
        public float Lp, Bp, Hp;

        public void Set(float fc, float q)
        {
            fc = Math.Clamp(fc, 10f, Dsp.Sr * 0.45f);
            if (fc == _fc && q == _q) return;
            _fc = fc; _q = q;
            _g = MathF.Tan(MathF.PI * fc * Dsp.Inv);
            _k = 1f / MathF.Max(q, 0.05f);
            _a1 = 1f / (1f + _g * (_g + _k));
            _a2 = _g * _a1;
            _a3 = _g * _a2;
        }

        public float Tick(float x)
        {
            float v3 = x - _ic2;
            float v1 = _a1 * _ic1 + _a2 * v3;
            float v2 = _ic2 + _a2 * _ic1 + _a3 * v3;
            _ic1 = Dsp.Flush(2f * v1 - _ic1);
            _ic2 = Dsp.Flush(2f * v2 - _ic2);
            Lp = v2; Bp = v1; Hp = x - _k * v1 - v2;
            return v2;
        }

        /// <summary>Band-pass normalised to unity gain at the centre.</summary>
        public float BpN => Bp * _k;
    }

    /// <summary>Stereo buffer used to build one-shot sounds offline.</summary>
    public sealed class Buf
    {
        public float[] L, R;
        public int Length => L.Length;
        public Buf(int n) { L = new float[n]; R = new float[n]; }
        public Buf(float seconds) : this((int)(seconds * Dsp.Sr)) { }

        public void Add(int i, float s, float gl, float gr)
        {
            if ((uint)i >= (uint)L.Length) return;
            L[i] += s * gl; R[i] += s * gr;
        }

        public void Mix(Buf src, float gain = 1f)
        {
            int n = Math.Min(Length, src.Length);
            for (int i = 0; i < n; i++) { L[i] += src.L[i] * gain; R[i] += src.R[i] * gain; }
        }

        public float Peak()
        {
            float p = 0f;
            for (int i = 0; i < Length; i++) p = MathF.Max(p, MathF.Max(MathF.Abs(L[i]), MathF.Abs(R[i])));
            return p;
        }

        public void Scale(float g) { for (int i = 0; i < Length; i++) { L[i] *= g; R[i] *= g; } }
        public void Normalize(float peak) { float p = Peak(); if (p > 1e-6f) Scale(peak / p); }

        /// <summary>Cuts the silent end off (below floor) and fades the last few ms.</summary>
        public Buf Trim(float floor = 0.0003f)
        {
            int end = Length;
            while (end > 1 && MathF.Abs(L[end - 1]) < floor && MathF.Abs(R[end - 1]) < floor) end--;
            end = Math.Min(Length, end + 64);
            var b = new Buf(end);
            Array.Copy(L, b.L, end); Array.Copy(R, b.R, end);
            int fade = Math.Min(end, Dsp.Sr / 100);
            for (int i = 0; i < fade; i++) { float g = i / (float)fade; b.L[end - 1 - i] *= g; b.R[end - 1 - i] *= g; }
            return b;
        }
    }

    /// <summary>
    /// Outdoor-sounding reverb: a few early echoes (ground, terrain) then a diffuse Freeverb-style tail with a
    /// darkening high end. Mono in, stereo out.
    /// </summary>
    public sealed class Reverb
    {
        private static readonly int[] CombT = { 1557, 1617, 1491, 1422, 1277, 1356, 1188, 1116 };
        private static readonly int[] ApT = { 556, 441, 341, 225 };
        private const int Spread = 23;
        private readonly float[][] _cL = new float[8][], _cR = new float[8][], _aL = new float[4][], _aR = new float[4][];
        private readonly int[] _ciL = new int[8], _ciR = new int[8], _aiL = new int[4], _aiR = new int[4];
        private readonly float[] _fL = new float[8], _fR = new float[8];
        private readonly float[] _er;
        private int _erI;
        private readonly int[] _erTap; private readonly float[] _erG, _erPan;
        private float _feedback, _damp, _inLp, _inLpC;

        /// <param name="size">0..1, tail length.</param>
        /// <param name="damp">0..1, how fast the highs die.</param>
        public Reverb(float size = 0.82f, float damp = 0.45f, float scale = 1.4f)
        {
            for (int i = 0; i < 8; i++)
            {
                _cL[i] = new float[(int)(CombT[i] * scale)];
                _cR[i] = new float[(int)((CombT[i] + Spread) * scale)];
            }
            for (int i = 0; i < 4; i++)
            {
                _aL[i] = new float[(int)(ApT[i] * scale)];
                _aR[i] = new float[(int)((ApT[i] + Spread) * scale)];
            }
            _feedback = 0.7f + 0.28f * size;
            _damp = damp;
            _inLpC = Dsp.OnePole(6000f);
            _er = new float[Dsp.Sr];
            // Ground bounce, then a couple of slaps off distant terrain.
            _erTap = new[] { (int)(0.011f * Dsp.Sr), (int)(0.037f * Dsp.Sr), (int)(0.083f * Dsp.Sr), (int)(0.19f * Dsp.Sr), (int)(0.31f * Dsp.Sr), (int)(0.52f * Dsp.Sr) };
            _erG = new[] { 0.55f, 0.32f, 0.26f, 0.22f, 0.15f, 0.09f };
            _erPan = new[] { 0f, -0.6f, 0.7f, -0.3f, 0.5f, -0.8f };
        }

        public void Process(float x, out float l, out float r)
        {
            _inLp += (x - _inLp) * _inLpC;
            _er[_erI] = _inLp;
            float el = 0f, er = 0f;
            for (int t = 0; t < _erTap.Length; t++)
            {
                int j = _erI - _erTap[t]; if (j < 0) j += _er.Length;
                float s = _er[j] * _erG[t];
                el += s * (1f - _erPan[t]) * 0.5f; er += s * (1f + _erPan[t]) * 0.5f;
            }
            _erI = (_erI + 1) % _er.Length;

            float input = (_inLp + (el + er) * 0.5f) * 0.03f;
            float ol = 0f, or = 0f;
            for (int i = 0; i < 8; i++)
            {
                ol += Comb(_cL[i], ref _ciL[i], ref _fL[i], input);
                or += Comb(_cR[i], ref _ciR[i], ref _fR[i], input);
            }
            for (int i = 0; i < 4; i++)
            {
                ol = Allpass(_aL[i], ref _aiL[i], ol);
                or = Allpass(_aR[i], ref _aiR[i], or);
            }
            l = ol + el; r = or + er;
        }

        private float Comb(float[] b, ref int i, ref float f, float x)
        {
            float y = b[i];
            f = y * (1f - _damp) + f * _damp;
            b[i] = x + f * _feedback;
            if (++i >= b.Length) i = 0;
            return y;
        }

        private static float Allpass(float[] b, ref int i, float x)
        {
            float y = b[i];
            b[i] = x + y * 0.5f;
            if (++i >= b.Length) i = 0;
            return y - x;
        }
    }
}
