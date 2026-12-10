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
    /// The missile's seeker tone (our own lock). While it hunts it growls: a low, rough, wandering buzz chopped by
    /// the seeker's reticle and smeared by background noise. As it settles on the target the growl steadies
    /// and brightens; on a solid lock it becomes a loud, clean, high tone. A shot that is blocked (a friend in the
    /// way) stutters.
    /// </summary>
    public sealed class SeekerTone
    {
        // Inputs, set each frame.
        public bool Active;
        public float Progress;   // 0..1
        public bool Locked, Blocked;
        public float Level = 1f;

        private float _g, _q, _lock, _block;
        private float _ph, _ph2, _jit, _jit2, _rough, _ret, _stut, _vib;
        private Svf _formant, _hissBand;
        private readonly Rng _r = new Rng(0xA5A5_1234);

        public bool Silent => !Active && _g < 1e-4f;

        public void Render(float[] l, float[] r, int n, float duck)
        {
            float cG = Dsp.Follow(0.012f), cQ = Dsp.Follow(0.08f), cLock = Dsp.Follow(0.025f), cBlock = Dsp.Follow(0.02f);
            float cJit = Dsp.OnePole(9f), cJit2 = Dsp.OnePole(55f), cRough = Dsp.OnePole(70f);
            float target = Active ? Level * (Locked ? 0.075f : 0.11f + 0.06f * Progress) : 0f;
            for (int i = 0; i < n; i++)
            {
                _g += (target * duck - _g) * cG;
                if (_g < 1e-5f && !Active) { _g = 0f; continue; }
                _q = Dsp.Toward(_q, Progress, cQ);
                _lock = Dsp.Toward(_lock, Locked ? 1f : 0f, cLock);
                _block = Dsp.Toward(_block, Blocked ? 1f : 0f, cBlock);

                float wild = (1f - _q) * (1f - _lock);
                _jit += (_r.Next() - _jit) * cJit;
                _jit2 += (_r.Next() - _jit2) * cJit2;
                _rough += (_r.Next() - _rough) * cRough;

                // Pitch: a growl near 300 Hz that barely climbs as the seeker settles (the owner tuned the rise to 0.1 octave
                // on the growl builder page, 2026-12-10), then jumps to the high lock tone.
                float growlF = 300f * MathF.Pow(2f, 0.1f * _q);
                float lockF = 1210f;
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
    /// Radar warning receiver: defensive tones, deliberately unlike the seeker growl. Everything is a buzzy radar
    /// pulse train, the way an RWR turns a radar's pulses into sound.
    /// <list type="bullet">
    /// <item>Tracked: an enemy jet we can see has its missile seeker on us. Short bursts, a scan sweeping over us, that lengthen and quicken
    /// until they fuse into one continuous buzz when the lock is solid.</item>
    /// <item>Launch: a missile is on us. A high, rapid two-tone warble that speeds up as it closes, frantic inside
    /// the countermeasure window. It opens with fast rising chirps.</item>
    /// </list>
    /// </summary>
    public sealed class Rwr
    {
        public float Track;      // 0..1, an enemy seeker holding us (Aircraft.Tracked)
        public bool Launch;
        public float Urgency;    // 0..1, missile closing
        public bool Window;      // inside the flare window (last 2.5 s)
        public float Pan;
        public float Level = 1f;

        private float _gT, _gL, _tr, _urg, _pan, _win;
        private float _scan, _prf, _prf2, _alt, _chirpT = 9f, _chirpPh, _jit;
        private bool _wasLaunch;
        private Svf _body;
        private readonly Rng _r = new Rng(0x5EED_0042);

        public bool Silent => Track <= 0.02f && !Launch && _gT < 1e-4f && _gL < 1e-4f && _chirpT > 0.5f;

        public void Render(float[] l, float[] r, int n, float duckTrack, float duckLaunch)
        {
            if (Launch && !_wasLaunch) _chirpT = 0f;
            _wasLaunch = Launch;
            // Quiet: skip the loop and park every follower at rest, so nothing idles on subnormal floats.
            if (Silent) { _gT = _gL = 0f; return; }
            float cG = Dsp.Follow(0.01f), cP = Dsp.Follow(0.08f), cJ = Dsp.OnePole(30f);
            _body.Set(1900f, 0.9f);
            float tTrack = Track > 0.02f ? Level * (0.06f + 0.10f * Track) : 0f;
            float tLaunch = Launch ? Level * 0.15f : 0f;
            for (int i = 0; i < n; i++)
            {
                _gT = Dsp.Toward(_gT, tTrack * duckTrack, cG);
                _gL = Dsp.Toward(_gL, tLaunch * duckLaunch, cG);
                _tr = Dsp.Toward(_tr, Track, cP);
                _urg = Dsp.Toward(_urg, Urgency, cP);
                _win = Dsp.Toward(_win, Window ? 1f : 0f, cP);
                _pan = Dsp.Toward(_pan, Pan, cP);
                _jit += (_r.Next() - _jit) * cJ;
                float s = 0f;

                if (_gT > 1e-5f)
                {
                    // Scan bursts: rate and length grow with the lock until continuous.
                    float rate = 2.2f + 5f * _tr;
                    float duty = 0.12f + 0.88f * _tr * _tr * _tr;
                    float ph = Dsp.Adv(ref _scan, rate);
                    float gate = duty >= 0.97f ? 1f : Dsp.Smooth(ph / rate / 0.004f) * Dsp.Smooth((duty - ph) / rate / 0.006f);
                    // Within a burst the beam sweeps across: slight swell.
                    float swell = duty >= 0.97f ? 1f : 0.6f + 0.4f * MathF.Sin(MathF.PI * Dsp.Clamp01(ph / duty));
                    float f = 980f * (1f + _jit * 0.02f);
                    s += Buzz(ref _prf, f, 0.1f) * gate * swell * _gT;
                }

                if (_gL > 1e-5f || _chirpT < 0.5f)
                {
                    float sl = 0f;
                    if (_chirpT < 0.36f)
                    {
                        // Onset: three quick rising chirps.
                        float c = _chirpT % 0.12f;
                        float f = 900f * MathF.Pow(2.6f, c / 0.09f);
                        float e = c < 0.09f ? Dsp.Smooth(c / 0.004f) : 0f;
                        sl += Buzz(ref _chirpPh, f, 0.2f) * e * Level * 0.17f * duckLaunch;
                    }
                    else
                    {
                        float altRate = 7f + 9f * _urg + 6f * _win;
                        float a = Dsp.Adv(ref _alt, altRate);
                        bool hi = a < 0.5f;
                        float f = hi ? 1680f + 120f * _win : 1240f;
                        float half = hi ? a * 2f : (a - 0.5f) * 2f;
                        float gate = Dsp.Smooth(half / 0.05f) * Dsp.Smooth((0.94f - half) / 0.05f);
                        sl += Buzz(ref _prf2, f, 0.22f) * gate * _gL;
                    }
                    s += sl;
                }
                _chirpT += Dsp.Inv;

                _body.Tick(s);
                s = s * 0.7f + _body.BpN * 0.5f;
                Dsp.Pan(_pan * 0.7f, out float gl, out float gr);
                l[i] += s * gl; r[i] += s * gr;
            }
        }

        private static float Buzz(ref float ph, float f, float duty)
        {
            float p = Dsp.Adv(ref ph, f);
            return Dsp.Pulse(p, duty, f * Dsp.Inv) * 0.55f;
        }
    }
}
