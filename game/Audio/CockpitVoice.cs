namespace AllTheCircles.Game.Audio
{
    /// <summary>
    /// The cockpit's spoken warnings (owner's ask, 2027-01-02: "pull up" and "altitude"). One voice, one word at a time, into
    /// the same headset as the tones. Which word, and when, is GroundWarning's call; this only says it: "altitude" twice,
    /// "pull up" again and again until it is no longer asked for.
    /// </summary>
    public sealed class CockpitVoice
    {
        public Buf Altitude, PullUp;          // null: nothing is said
        public float Gain = 0.9f;
        public float PullUpGap = 0.16f, AltitudeGap = 0.12f; // s of silence between one and the next

        private Buf _clip;
        private int _pos, _wait, _again, _fade;

        /// <summary>"Pull up" is wanted now. Set each frame.</summary>
        public bool PullUpOn;
        public bool Silent => _clip == null && !PullUpOn;
        /// <summary>A word is being said, or the next is a moment away.</summary>
        public bool Talking => _clip != null;

        public void SayAltitude()
        {
            if (_clip != null || PullUpOn || Altitude == null) return;
            _clip = Altitude; _pos = _wait = _fade = 0; _again = 1;
        }

        /// <summary>Whatever is being said fades out at once.</summary>
        public void Cut()
        {
            PullUpOn = false; _again = 0;
            if (_clip != null && _fade == 0) _fade = FadeLen;
        }

        private const int FadeLen = Dsp.Sr / 50; // 20 ms

        public void Render(float[] l, float[] r, int n, float duck)
        {
            for (int i = 0; i < n; i++)
            {
                if (_clip == null)
                {
                    if (!PullUpOn || PullUp == null) return;
                    _clip = PullUp; _pos = _wait = _fade = _again = 0;
                }
                if (_clip == Altitude && PullUpOn && _fade == 0) _fade = FadeLen; // the urgent one doesn't wait its turn
                if (_wait > 0)
                {
                    if (--_wait > 0 && _fade == 0) continue;
                    _pos = 0;
                    bool more = _fade == 0 && (_clip == PullUp ? PullUpOn : _again-- > 0);
                    if (!more) { _clip = null; continue; }
                }
                float g = Gain * duck;
                if (_fade > 0)
                {
                    g *= _fade / (float)FadeLen;
                    if (--_fade == 0) { _clip = null; continue; }
                }
                l[i] += _clip.L[_pos] * g; r[i] += _clip.R[_pos] * g;
                if (++_pos >= _clip.Length) _wait = (int)((_clip == PullUp ? PullUpGap : AltitudeGap) * Dsp.Sr);
            }
        }
    }
}
