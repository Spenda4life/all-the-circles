using System;

namespace AllTheCircles.Game.Audio
{
    /// <summary>
    /// The airframe shaking in its own torn airflow: dull thumps at an uneven pace over a low rush of air. Light, it is a
    /// flutter under the engine; deep, near the stall, slower, heavier blows. Not through the headset: it is the jet itself.
    /// </summary>
    public sealed class Buffet
    {
        public float Light, Deep;    // 0..1 each, set every frame
        public float Level = 1f;

        private float _light, _deep, _ph, _hit = 1f, _env;
        private Svf _thump, _air;
        private readonly Rng _r = new Rng(0xB0FFE7);

        public bool Silent => Light <= 0f && Deep <= 0f && _light < 1e-4f && _deep < 1e-4f;

        public void Render(float[] l, float[] r, int n, float duck)
        {
            if (Silent) return;
            float c = Dsp.Follow(0.06f), cEnv = Dsp.Follow(0.004f);
            _thump.Set(105f - 30f * _deep, 1.4f);
            _air.Set(420f, 0.7f);
            for (int i = 0; i < n; i++)
            {
                _light = Dsp.Toward(_light, Light, c);
                _deep = Dsp.Toward(_deep, Deep, c);
                _ph += (15f - 6f * _deep) * Dsp.Inv; // blows a second
                if (_ph >= 1f) { _ph -= 1f + _r.Range(-0.25f, 0.25f); _hit = _r.Range(0.45f, 1f); }
                float t = Math.Max(_ph, 0f), blow = (1f - t) * (1f - t) * _hit;
                _env += (blow - _env) * cEnv;
                float x = _r.Next();
                _thump.Tick(x); _air.Tick(x);
                float s = (_thump.Lp * 5f * _env + _air.Lp * (0.25f + 0.75f * _env)) * (0.10f * _light + 0.34f * _deep) * Level * duck;
                l[i] += s; r[i] += s;
            }
        }
    }
}
