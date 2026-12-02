namespace AllTheCircles.Sim
{
    /// <summary>Small deterministic RNG (xorshift32) so a seed reproduces a whole match.</summary>
    public sealed class SimRandom
    {
        private uint _state;

        public SimRandom(int seed)
        {
            _state = (uint)seed * 2654435761u + 0x9E3779B9u;
            if (_state == 0) _state = 0x12345678u;
        }

        public uint NextUInt()
        {
            uint x = _state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return x;
        }

        /// <summary>Uniform float in [0, 1).</summary>
        public float Value() => (NextUInt() >> 8) * (1f / 16777216f);

        public float Range(float min, float max) => min + (max - min) * Value();

        public bool Chance(float probability) => Value() < probability;
    }
}
