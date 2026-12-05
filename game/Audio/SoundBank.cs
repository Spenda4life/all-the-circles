using System;

namespace AllTheCircles.Game.Audio
{
    /// <summary>
    /// One-shot sounds, synthesised once at startup into stereo buffers. Each is built from physically motivated
    /// layers (an impulse, a resonant body, turbulent noise, distance and air absorption, outdoor reverb) rather
    /// than plain beeps and sweeps. Several seeds of each give variation so repeats don't sound identical.
    /// </summary>
    public static class SoundBank
    {
        // ------------------------------------------------------------ building blocks

        /// <summary>A sound being built: a dry stereo buffer and a mono send into the reverb.</summary>
        private sealed class Mix
        {
            public readonly Buf Dry;
            public readonly float[] Send;
            public readonly Rng R;
            public Mix(float seconds, uint seed) { Dry = new Buf(seconds); Send = new float[Dry.Length]; R = new Rng(seed); }
            public int N => Dry.Length;

            public void Put(int i, float s, float gl, float gr, float send)
            {
                if ((uint)i >= (uint)Dry.Length) return;
                Dry.L[i] += s * gl; Dry.R[i] += s * gr;
                Send[i] += s * send;
            }

            /// <param name="drive">Soft-limits the peaks (the first transient) so the body of the sound can sit louder.</param>
            public Buf Finish(float wet, float size = 0.82f, float damp = 0.45f, float peak = 0.9f, float drive = 0f)
            {
                var rv = new Reverb(size, damp);
                var b = Dry;
                for (int i = 0; i < N; i++)
                {
                    rv.Process(Send[i], out float l, out float r);
                    b.L[i] += l * wet; b.R[i] += r * wet;
                }
                if (drive > 0f)
                {
                    b.Normalize(1f);
                    for (int i = 0; i < N; i++) { b.L[i] = Dsp.Sat(b.L[i], drive); b.R[i] = Dsp.Sat(b.R[i], drive); }
                }
                b.Normalize(peak);
                return b.Trim();
            }
        }

        private static int At(float t) => (int)(t * Dsp.Sr);

        /// <summary>A sine kick whose pitch falls from f0 to f1: the body of a hit or a pressure wave.</summary>
        private static void Thump(Mix m, float t0, float f0, float f1, float tau, float gain, float pan, float send, float drive = 0f)
        {
            Dsp.Pan(pan, out float gl, out float gr);
            int s0 = At(t0), n = At(tau * 7f);
            float ph = m.R.Uni();
            for (int k = 0; k < n; k++)
            {
                float t = k * Dsp.Inv;
                float f = f1 + (f0 - f1) * MathF.Exp(-t / (tau * 0.5f));
                Dsp.Adv(ref ph, f);
                float env = (1f - MathF.Exp(-t / 0.0007f)) * MathF.Exp(-t / tau);
                float s = Dsp.Sat(MathF.Sin(ph * Dsp.Tau) * env, drive);
                m.Put(s0 + k, s * gain, gl, gr, send);
            }
        }

        private enum Band { Lp, Bp, Hp }

        /// <summary>A filtered noise burst: attack, exponential decay, cutoff swept exponentially from fc0 to fc1.</summary>
        private static void Burst(Mix m, float t0, float attack, float tau, float gain, float pan, float send,
            Band band, float fc0, float fc1, float q = 0.7f, float drive = 0f, float width = 0f)
        {
            Dsp.Pan(pan, out float gl, out float gr);
            int s0 = At(t0), n = At(attack + tau * 7f);
            var fl = new Svf(); var fr = new Svf();
            var rw = new Rng((uint)(m.R.Uni() * 1e9f) + 1u);
            for (int k = 0; k < n; k++)
            {
                float t = k * Dsp.Inv;
                float env = (attack > 0f ? Dsp.Smooth(t / attack) : 1f) * MathF.Exp(-MathF.Max(0f, t - attack) / tau);
                float fc = fc0 * MathF.Pow(fc1 / fc0, Dsp.Clamp01(t / (attack + tau * 3f)));
                fl.Set(fc, q); fr.Set(fc, q);
                float c = m.R.Next();
                float nl = c, nr = c;
                if (width > 0f) { float w = rw.Next(); nl = c * (1f - width) + w * width; nr = c * (1f - width) - w * width; }
                float a = Pick(ref fl, nl, band), b = Pick(ref fr, nr, band);
                a = Dsp.Sat(a * env, drive) * gain; b = Dsp.Sat(b * env, drive) * gain;
                int i = s0 + k;
                if ((uint)i >= (uint)m.N) break;
                m.Dry.L[i] += a * gl; m.Dry.R[i] += b * gr;
                m.Send[i] += (a + b) * 0.5f * send;
            }
        }

        private static float Pick(ref Svf f, float x, Band b)
        {
            f.Tick(x);
            return b == Band.Lp ? f.Lp : b == Band.Hp ? f.Hp : f.BpN;
        }

        /// <summary>Damped sine partials: metal ringing.</summary>
        private static void Modes(Mix m, float t0, float[] freqs, float tau, float gain, float pan, float send, float detune = 0.03f)
        {
            Dsp.Pan(pan, out float gl, out float gr);
            int s0 = At(t0);
            foreach (float f0 in freqs)
            {
                float f = f0 * (1f + m.R.Range(-detune, detune));
                float tk = tau * m.R.Range(0.6f, 1.4f) * MathF.Sqrt(1000f / f);
                float g = gain * m.R.Range(0.5f, 1f) / freqs.Length;
                float ph = m.R.Uni();
                int n = At(tk * 7f);
                for (int k = 0; k < n; k++)
                {
                    float t = k * Dsp.Inv;
                    float s = MathF.Sin((ph + f * t) * Dsp.Tau) * MathF.Exp(-t / tk) * (1f - MathF.Exp(-t / 0.0003f));
                    m.Put(s0 + k, s * g, gl, gr, send);
                }
            }
        }

        // ------------------------------------------------------------ missiles

        /// <summary>
        /// A missile leaving the rail, heard from the cockpit (near) or from another jet (far, before distance is
        /// applied). Near: the launcher lets go with a metallic clunk, the motor lights with a hard crack and a
        /// pressure thump, then a crackling, turbulent roar tears away. As it accelerates ahead the roar drops in
        /// pitch (Doppler), loses its top end to the air and falls into an outdoor echo.
        /// </summary>
        public static Buf MissileLaunch(uint seed, bool near)
        {
            var m = new Mix(near ? 6.5f : 5f, seed);
            var r = m.R;
            float ign = 0f;
            if (near)
            {
                // Rail release: latch snap, launcher ring, a knock through the airframe.
                Burst(m, 0f, 0f, 0.004f, 0.55f, 0f, 0.05f, Band.Bp, 3200f, 2400f, 1.4f);
                Modes(m, 0.001f, new[] { 610f, 1190f, 1740f, 2630f, 3870f, 5210f }, 0.07f, 0.5f, 0.1f, 0.05f);
                Thump(m, 0f, 140f, 60f, 0.03f, 0.45f, 0f, 0.05f, 0.5f);
                ign = 0.085f + r.Range(0f, 0.015f);
            }

            // Ignition: crack and pressure wave.
            float crack = near ? 1.0f : 0.5f;
            Burst(m, ign, 0f, 0.006f, 1.1f * crack, 0f, 0.4f, Band.Hp, 400f, 400f, 0.7f, 1.5f, 0.3f);
            Burst(m, ign, 0.002f, 0.045f, 0.8f * crack, 0f, 0.5f, Band.Lp, near ? 4000f : 1600f, 500f, 0.8f, 1f, 0.4f);
            Thump(m, ign, 95f, 38f, 0.11f, 0.85f * crack, 0f, 0.4f, 1.5f);

            // Motor roar, moving away from us.
            float len = near ? 4.2f : 2.8f;
            int s0 = At(ign), n = At(len);
            var cl = new RoarChain(); var cr = new RoarChain();
            var nA = new Rng(seed * 7u + 3u); var nB = new Rng(seed * 13u + 5u);
            float turb = 0f, turb2 = 0f, cTurb = Dsp.OnePole(22f), cTurb2 = Dsp.OnePole(4f);
            for (int k = 0; k < n; k++)
            {
                float t = k * Dsp.Inv;
                // Relative to our own jet: it starts beside us and accelerates away at ~15 g.
                float d = 18f + 75f * t * t, v = 150f * t;
                float dop = 343f / (343f + v * 0.9f);
                float g = 1.3f / (1f + d / 60f);
                float air = 350f + 13000f / (1f + d / 140f);
                float env = (1f - MathF.Exp(-t / 0.018f)) * (1f + 0.6f * MathF.Exp(-t / 0.08f));
                env *= Dsp.Smooth((len - t) / 0.5f);

                float c = r.Next();
                turb += (r.Next() - turb) * cTurb;
                turb2 += (r.Next() - turb2) * cTurb2;
                float am = 1f + Math.Clamp(turb * 9f, -0.45f, 0.45f) + Math.Clamp(turb2 * 20f, -0.2f, 0.2f);

                // Crackle: sparse, heavy-tailed pressure spikes, the signature of a solid rocket motor.
                float crk = 0f;
                if (r.Chance((near ? 1100f : 700f) * Dsp.Inv))
                {
                    float u = r.Uni();
                    crk = u * u * u * u * 14f * (r.Next() < 0f ? -1f : 1f);
                }

                float share = 0.55f + 0.45f * Dsp.Clamp01(t / 1.6f); // starts wide, narrows as it goes ahead
                float a = nA.Next(), b = nB.Next();
                float xl = c * share + a * (1f - share), xr = c * share + b * (1f - share);
                float hiss = near ? 0.4f : 0.15f;
                float l = cl.Tick(xl, crk, dop, air, hiss), rr = cr.Tick(xr, crk, dop, air, hiss);
                float gain = g * env * am * 0.85f;
                int i = s0 + k;
                if ((uint)i >= (uint)m.N) break;
                m.Dry.L[i] += l * gain; m.Dry.R[i] += rr * gain;
                m.Send[i] += (l + rr) * 0.5f * gain * (0.35f + 0.9f * (1f - Dsp.Clamp01(g)));
            }

            return m.Finish(near ? 0.55f : 0.75f, 0.86f, 0.5f, 0.9f, 2.5f);
        }

        /// <summary>The rocket motor's noise: rumble, the main roar band, crackle and hiss, then air absorption.</summary>
        private struct RoarChain
        {
            private Svf _rumble, _band, _crk, _hiss, _air1, _air2;
            public float Tick(float x, float crackle, float dop, float air, float hiss)
            {
                _rumble.Set(220f * dop, 0.7f);
                _band.Set(1150f * dop, 0.55f);
                _crk.Set(2600f * dop, 0.9f);
                _hiss.Set(4500f, 0.7f);
                _air1.Set(air, 0.6f); _air2.Set(air * 1.4f, 0.6f);
                _rumble.Tick(x); _band.Tick(x); _crk.Tick(crackle); _hiss.Tick(x);
                float s = _rumble.Lp * 1.7f + _band.BpN * 0.9f + _crk.BpN * 0.8f + _hiss.Hp * hiss;
                return _air2.Tick(_air1.Tick(s));
            }
        }

        /// <summary>
        /// A warhead or a jet blowing up: a sharp crack, a driven low boom, a burst of hot gas that darkens, a long
        /// rumble and some debris. big = the jet's fuel going too.
        /// </summary>
        public static Buf Explosion(uint seed, bool big)
        {
            var m = new Mix(big ? 5f : 3.5f, seed);
            var r = m.R;
            Burst(m, 0f, 0f, 0.004f, 1.0f, 0f, 0.6f, Band.Hp, 600f, 600f, 0.7f, 2f, 0.4f);
            Thump(m, 0f, 62f, 27f, big ? 0.45f : 0.3f, 1.1f, 0f, 0.6f, 2.5f);
            Burst(m, 0.002f, 0.004f, big ? 0.32f : 0.22f, 1.0f, 0f, 0.7f, Band.Lp, 2400f, 160f, 0.8f, 2f, 0.5f);
            Burst(m, 0.02f, 0.06f, big ? 1.4f : 0.8f, 0.7f, 0f, 0.9f, Band.Lp, 260f, 90f, 0.9f, 0.5f, 0.6f);
            if (big)
            {
                Burst(m, 0.09f + r.Range(0f, 0.04f), 0.03f, 0.55f, 0.8f, r.Range(-0.3f, 0.3f), 0.8f, Band.Lp, 1400f, 120f, 0.8f, 1.5f, 0.5f);
                Thump(m, 0.1f, 48f, 24f, 0.5f, 0.7f, 0f, 0.6f, 2f);
            }
            // Debris and fire: crackles falling off.
            int n = At(big ? 2.2f : 1.2f);
            var f = new Svf(); f.Set(2800f, 0.8f);
            for (int k = 0; k < n; k++)
            {
                float t = k * Dsp.Inv;
                float x = 0f;
                if (r.Chance(260f * MathF.Exp(-t / 0.5f) * Dsp.Inv)) { float u = r.Uni(); x = u * u * 6f * (r.Next() < 0f ? -1f : 1f); }
                f.Tick(x);
                float p = r.Range(-0.7f, 0.7f);
                m.Put(k + At(0.03f), f.BpN * 0.35f, 1f - p * 0.5f, 1f + p * 0.5f, 0.7f);
            }
            return m.Finish(0.85f, 0.9f, 0.55f, 0.9f, 2f);
        }

        // ------------------------------------------------------------ countermeasures

        /// <summary>
        /// One dispense of flares and chaff, from the cockpit. A rapid-fire run of cartridge shots, alternating between
        /// the dispensers on each side: each one a hard pyrotechnic snap, a knock through the airframe, a little metal
        /// ring, and the flare hissing away. Chaff bursts with a soft puff and a glitter of foil, and the flares burn
        /// behind us as the salvo ends.
        /// </summary>
        public static Buf FlareSalvo(uint seed) => Dispense(seed, 0, true, 2.6f, 1.8f, 0.09f);

        /// <summary>
        /// One pair of flares, as the flight sim drops them (a pair every half second while the button is held): two
        /// cartridges left and right, the flares tearing away, and a shorter burn behind. No chaff. Short enough that a
        /// held button gives one readable dispense per pair instead of a pile of overlapping salvos.
        /// </summary>
        public static Buf FlarePair(uint seed) => Dispense(seed, 2, false, 1.3f, 0.9f, 0.07f);

        /// <param name="count">Cartridges fired; 0 picks 6 to 8.</param>
        private static Buf Dispense(uint seed, int count, bool chaff, float seconds, float burn, float burnGain)
        {
            var m = new Mix(seconds, seed);
            var r = m.R;
            int shots = count > 0 ? count : 6 + (int)(r.Uni() * 3f);
            float t = 0.004f, side = r.Chance(0.5f) ? -1f : 1f;
            for (int s = 0; s < shots; s++)
            {
                float pan = side * r.Range(0.35f, 0.7f);
                float lv = r.Range(0.8f, 1f) * (s == 0 ? 1.1f : 1f);
                // Squib snap.
                Burst(m, t, 0f, r.Range(0.0018f, 0.003f), 1.0f * lv, pan, 0.25f, Band.Hp, 900f, 900f, 0.7f, 2.5f, 0.2f);
                // Breech knock and the airframe answering.
                Burst(m, t + 0.0005f, 0f, 0.009f, 0.45f * lv, pan * 0.6f, 0.15f, Band.Bp, r.Range(950f, 1300f), 700f, 1.6f, 1f);
                Thump(m, t, r.Range(170f, 210f), 85f, 0.016f, 0.5f * lv, pan * 0.4f, 0.1f, 1f);
                Modes(m, t + 0.0003f, new[] { 2350f, 3480f, 4890f, 6620f }, 0.012f, 0.18f * lv, pan, 0.1f, 0.06f);
                // The flare leaving: a short tearing hiss, falling away behind.
                FlareWhoosh(m, t + 0.006f, pan, lv);
                t += r.Range(0.048f, 0.066f);
                side = -side;
            }

            // Chaff: a soft puff and a sparkle of foil spreading in the slipstream.
            if (chaff)
            {
                Burst(m, 0.012f, 0.008f, 0.07f, 0.35f, 0f, 0.3f, Band.Lp, 1400f, 500f, 0.7f, 0.5f, 0.8f);
                Burst(m, 0.03f + t * 0.5f, 0.008f, 0.06f, 0.25f, 0f, 0.3f, Band.Lp, 1200f, 450f, 0.7f, 0.5f, 0.8f);
                var glit = new Svf(); glit.Set(6500f, 1.2f);
                int n = At(1.1f);
                for (int k = 0; k < n; k++)
                {
                    float tt = k * Dsp.Inv;
                    float x = 0f;
                    if (r.Chance(900f * MathF.Exp(-tt / 0.3f) * Dsp.Inv)) x = r.Range(0.2f, 1f) * (r.Next() < 0f ? -1f : 1f);
                    glit.Tick(x);
                    float p = r.Range(-0.9f, 0.9f);
                    m.Put(k + At(0.025f), glit.BpN * 0.22f, 1f - p * 0.6f, 1f + p * 0.6f, 0.3f);
                }
            }

            // The flares burning behind: a wide, receding sizzle.
            var bl = new Svf(); var br = new Svf();
            int b0 = At(0.05f), bn = At(burn);
            for (int k = 0; k < bn; k++)
            {
                float tt = k * Dsp.Inv;
                float env = Dsp.Smooth(tt / 0.25f) * MathF.Exp(-tt / 0.55f) * Dsp.Smooth((burn - tt) / 0.25f);
                float fc = 3200f / (1f + tt * 1.5f);
                bl.Set(fc, 0.8f); br.Set(fc * 1.07f, 0.8f);
                float spit = r.Chance(80f * Dsp.Inv) ? r.Range(1f, 4f) : 0f;
                bl.Tick(r.Next() + spit); br.Tick(r.Next() - spit);
                int i = b0 + k;
                if (i >= m.N) break;
                m.Dry.L[i] += bl.BpN * env * burnGain; m.Dry.R[i] += br.BpN * env * burnGain;
                m.Send[i] += (bl.BpN + br.BpN) * env * 0.05f;
            }

            return m.Finish(0.35f, 0.75f, 0.5f, 0.85f, 1f);
        }

        private static void FlareWhoosh(Mix m, float t0, float pan, float lv)
        {
            var r = m.R;
            var f = new Svf();
            float dur = r.Range(0.22f, 0.34f), f0 = r.Range(4200f, 5200f), f1 = r.Range(700f, 1000f);
            int s0 = At(t0), n = At(dur);
            for (int k = 0; k < n; k++)
            {
                float t = k * Dsp.Inv, u = t / dur;
                float env = Dsp.Smooth(t / 0.008f) * (1f - u) * (1f - u);
                f.Set(f0 * MathF.Pow(f1 / f0, u), 1.1f);
                f.Tick(r.Next());
                float p = pan * (1f + 0.8f * u);
                m.Put(s0 + k, f.BpN * env * 0.28f * lv, 1f - p * 0.5f, 1f + p * 0.5f, 0.25f);
            }
        }

        /// <summary>The dispenser firing on an empty magazine: dull dry clicks of the sequencer with nothing to shoot.</summary>
        public static Buf DispenserEmpty(uint seed)
        {
            var m = new Mix(0.6f, seed);
            var r = m.R;
            for (int s = 0; s < 3; s++)
            {
                float t = 0.005f + s * 0.07f, pan = (s % 2 == 0 ? -1f : 1f) * 0.4f;
                Burst(m, t, 0f, 0.005f, 0.5f, pan, 0.1f, Band.Bp, 700f, 500f, 1.2f, 0.5f);
                Thump(m, t, 130f, 80f, 0.012f, 0.4f, pan * 0.5f, 0.05f);
                Modes(m, t, new[] { 1450f, 2260f }, 0.01f, 0.06f, pan, 0.05f);
            }
            return m.Finish(0.15f, 0.6f, 0.6f, 0.5f);
        }
    }
}
