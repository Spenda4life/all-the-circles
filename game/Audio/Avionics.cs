using System;

namespace AllTheCircles.Game.Audio
{
    /// <summary>
    /// Headset audio path: what the pilot hears is band-limited by the intercom and slightly driven, which is a big
    /// part of why real cockpit tones sound like equipment and not like a synthesiser. One per channel.
    /// </summary>
    public struct Comms
    {
        private Svf _hp1, _hp2, _lp1, _lp2, _presence;
        public float Tick(float x)
        {
            _hp1.Set(320f, 0.6f); _hp2.Set(320f, 0.9f);
            _lp1.Set(4200f, 0.6f); _lp2.Set(4200f, 0.9f);
            _presence.Set(2400f, 1.2f);
            _hp1.Tick(x); _hp2.Tick(_hp1.Hp);
            float y = _hp2.Hp;
            _presence.Tick(y);
            y += _presence.BpN * 0.35f;
            y = Dsp.Sat(y * 1.2f, 1.2f) * 0.85f;
            _lp1.Tick(y); return _lp2.Tick(_lp1.Lp);
        }
    }

    /// <summary>
    /// The missile's seeker tone, driven by the threat we have built. Below the good-shot line it growls: a low, rough,
    /// wandering buzz chopped by the seeker's reticle and smeared by background noise, steadier and higher as threat
    /// builds. At the line it becomes a loud, clean, high tone, which keeps climbing in pitch and loudness the better the
    /// shot gets (owner, 2026-12-16). A shot that is blocked (a friend in the way) stutters.
    /// </summary>
    public sealed class SeekerTone
    {
        // Inputs, set each frame.
        public bool Active;
        public float Progress;   // 0..1: threat up to the good-shot line
        public float Excess;     // 0..1: threat past the line, up to the most a shot can carry
        public bool Locked, Blocked;
        public float Level = 1f;

        private float _g, _q, _x, _lock, _block;
        private float _ph, _ph2, _jit, _jit2, _rough, _ret, _stut, _vib;
        private Svf _formant, _hissBand;
        private readonly Rng _r = new Rng(0xA5A5_1234);

        public bool Silent => !Active && _g < 1e-4f;

        public void Render(float[] l, float[] r, int n, float duck)
        {
            float cG = Dsp.Follow(0.012f), cQ = Dsp.Follow(0.08f), cLock = Dsp.Follow(0.025f), cBlock = Dsp.Follow(0.02f);
            float cJit = Dsp.OnePole(9f), cJit2 = Dsp.OnePole(55f), cRough = Dsp.OnePole(70f);
            float target = Active ? Level * (Locked ? 0.075f * (1f + 0.6f * Excess) : 0.11f + 0.06f * Progress) : 0f;
            for (int i = 0; i < n; i++)
            {
                _g += (target * duck - _g) * cG;
                if (_g < 1e-5f && !Active) { _g = 0f; continue; }
                _q = Dsp.Toward(_q, Progress, cQ);
                _x = Dsp.Toward(_x, Excess, cQ);
                _lock = Dsp.Toward(_lock, Locked ? 1f : 0f, cLock);
                _block = Dsp.Toward(_block, Blocked ? 1f : 0f, cBlock);

                float wild = (1f - _q) * (1f - _lock);
                _jit += (_r.Next() - _jit) * cJit;
                _jit2 += (_r.Next() - _jit2) * cJit2;
                _rough += (_r.Next() - _rough) * cRough;

                // Pitch: a growl near 300 Hz that climbs as threat builds (0.1 octave on the owner's growl builder page,
                // 2026-12-10; now 0.3 so the threat can be heard rising), then jumps to the high lock tone, which climbs up
                // to half an octave more with the threat past the line.
                float growlF = 300f * MathF.Pow(2f, 0.3f * _q);
                float lockF = 1210f * MathF.Pow(2f, 0.5f * _x);
                float f = growlF + (lockF - growlF) * _lock;
                // Filtered noise is small; scale to roughly unit size (one-pole: sigma ~ sqrt(pi fc / Sr)).
                float jit = Math.Clamp(_jit * 40f, -2.5f, 2.5f), jit2 = Math.Clamp(_jit2 * 16f, -2.5f, 2.5f);
                f *= 1f + jit * (0.006f + 0.035f * wild) + jit2 * 0.012f * wild;
                f *= 1f + 0.0035f * MathF.Sin(Dsp.Adv(ref _vib, 5.5f) * Dsp.Tau) * _lock;

                float dt = f * Dsp.Inv;
                float p = Dsp.Adv(ref _ph, f);
                float p2 = Dsp.Adv(ref _ph2, f * 2.003f);
                // Growl: a narrow nasal pulse through a formant; lock: rounder, more sine.
                float duty = 0.18f + 0.3f * _lock;
                float raw = Dsp.Pulse(p, duty, dt) * 0.5f;
                _formant.Set(f * (2.4f - 0.9f * _lock), 1.6f);
                _formant.Tick(raw);
                float tone = raw * (0.35f + 0.25f * _lock) + _formant.BpN * 0.8f + MathF.Sin(p2 * Dsp.Tau) * 0.15f * _lock
                             + MathF.Sin(p * Dsp.Tau) * 0.45f * _lock;

                // Reticle chop and noise roughness, strongest while hunting.
                float reticle = 0.5f + 0.5f * MathF.Sin(Dsp.Adv(ref _ret, 31f + 9f * _q) * Dsp.Tau);
                float am = 1f - wild * (0.3f * reticle + Math.Clamp(_rough * 6f, -0.35f, 0.35f) + 0.3f);
                _hissBand.Set(f * 3f, 2.5f);
                _hissBand.Tick(_r.Next());
                float s = tone * am + _hissBand.BpN * (0.25f + 0.5f * MathF.Abs(_rough * 14f)) * wild;

                // Blocked: a fast stutter on the lock tone.
                if (_block > 0.001f)
                {
                    float st = Dsp.Adv(ref _stut, 9f);
                    s *= 1f - _block * (st < 0.45f ? 0f : 0.92f);
                }

                s *= _g;
                l[i] += s; r[i] += s;
            }
        }
    }

    /// <summary>
    /// Master caution: the one defensive alarm. It plays while an enemy heat-seeker we have seen is homing on us
    /// (<c>Aircraft.Threat</c>) and stops when it is gone; nothing in the cockpit silences it. A short phrase of
    /// alternating notes, repeated, through the same box resonance as a cockpit speaker. The owner picked the sound by
    /// ear from rendered takes, in the style of a fighter's missile warning.
    /// </summary>
    public sealed class MasterCaution
    {
        public bool On;
        public float Level = 1f;

        // The owner's pick (take C of five, 2026-12-10): a low, buzzy two-note warble, about 13 note changes a second.
        public float F1 = 900f, F2 = 1250f;       // Hz, the notes alternate F1, F2, F1...
        public int Notes = 2;                     // notes per round
        public float Len = 0.075f, Gap = 0f;      // s
        public float Period = 0.15f;              // s, start of one round to the next
        public int Repeats = 0;                   // rounds, then quiet; 0 = until the missile is gone
        public float Attack = 0.002f, Release = 0.005f;
        public float Buzz = 0.6f, Duty = 0.25f, Harm = 0f;
        public float BodyF = 1900f, BodyQ = 0.9f, BodyMix = 0.6f;
        public float Gain = 0.15f;

        private float _t, _ph, _ph3;
        private bool _was;
        private int _ring;          // samples the body filter keeps ringing after the last note
        private Svf _body;

        public bool Silent => !On && _ring <= 0;

        public void Render(float[] l, float[] r, int n, float duck)
        {
            if (On && !_was) _t = 0f; // each new missile starts the caution from its first note
            _was = On;
            if (Silent) return;
            _body.Set(BodyF, BodyQ);
            float step = Len + Gap;
            for (int i = 0; i < n; i++)
            {
                float s = 0f;
                int round = (int)MathF.Floor(_t / Period);
                float c = _t - round * Period;
                int k = (int)MathF.Floor(c / step);
                float u = c - k * step;
                if (On && (Repeats < 1 || round < Repeats) && k < Notes && u < Len)
                {
                    float f = k % 2 == 0 ? F1 : F2;
                    _ph += f * Dsp.Inv; if (_ph >= 1f) _ph -= MathF.Floor(_ph);
                    _ph3 += 3f * f * Dsp.Inv; if (_ph3 >= 1f) _ph3 -= MathF.Floor(_ph3);
                    float env = Dsp.Smooth(u / Attack) * Dsp.Smooth((Len - u) / Release);
                    float tone = MathF.Sin(_ph * Dsp.Tau) * (1f - Buzz) + Dsp.Pulse(_ph, Duty, f * Dsp.Inv) * 0.55f * Buzz
                                 + MathF.Sin(_ph3 * Dsp.Tau) * Harm * MathF.Exp(-u * 12f);
                    s = tone * env * Gain * Level * duck;
                    _ring = Dsp.Sr / 4;
                }
                else { _ph = _ph3 = 0f; _ring--; } // every note starts on the same phase, so it clicks the same way each time
                _t += Dsp.Inv;
                _body.Tick(s);
                s = s * 0.7f + _body.BpN * BodyMix;
                l[i] += s; r[i] += s;
            }
        }
    }
    /// <summary>
    /// Stall horn: a low, buzzy horn, only with the limiter off, from short of the alpha limit (FlightBody.StallWarning). Slow pulses first,
    /// faster toward the stall, and one steady blare once the jet is in the deep stall, so the ear knows to back off long
    /// before it is too late, and knows it is too late when it is.
    /// </summary>
    public sealed class StallHorn
    {
        /// <summary>0 off; above 0 sounding, 0.85 at the stall angle, 1 in the deep stall.</summary>
        public float Depth;
        public float Level = 1f;
        public float F = 420f;                     // Hz: lower than the master caution, so the two never sound alike
        public float SlowRate = 2.5f, FastRate = 10f; // pulses a second at the first warning and at the stall
        public float Gain = 0.13f;

        private float _ph, _pulse, _env;

        public bool Silent => Depth <= 0f && _env < 1e-4f;

        public void Render(float[] l, float[] r, int n, float duck)
        {
            if (Silent) { _ph = _pulse = 0f; return; }
            float d = Dsp.Clamp01(Depth);
            float rate = SlowRate + (FastRate - SlowRate) * d;
            float duty = 0.5f + 0.5f * Dsp.Smooth((d - 0.86f) / 0.12f); // only the deep stall closes the gaps into one blare
            float atk = Dsp.Follow(0.004f);
            for (int i = 0; i < n; i++)
            {
                _pulse += rate * Dsp.Inv; if (_pulse >= 1f) _pulse -= 1f;
                float want = Depth > 0f && _pulse < duty ? 1f : 0f;
                _env += (want - _env) * atk;
                _ph += F * Dsp.Inv; if (_ph >= 1f) _ph -= 1f;
                float tone = MathF.Sin(_ph * Dsp.Tau) * 0.5f + Dsp.Pulse(_ph, 0.3f, F * Dsp.Inv) * 0.4f;
                float s = tone * _env * Gain * Level * duck;
                l[i] += s; r[i] += s;
            }
        }
    }
}
