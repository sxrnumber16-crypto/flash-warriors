namespace NeonClash.Sim
{
    /// Deterministic RNG (mulberry32) — identical sequences on every platform,
    /// required for lockstep. Never use System.Random or UnityEngine.Random in the sim.
    public sealed class Rng
    {
        private uint _state;

        public Rng(int seed)
        {
            _state = (uint)seed;
        }

        public uint NextUInt()
        {
            _state += 0x6D2B79F5u;
            uint t = _state;
            t = (t ^ (t >> 15)) * (t | 1u);
            t ^= t + ((t ^ (t >> 7)) * (t | 61u));
            return t ^ (t >> 14);
        }

        /// [0, 1)
        public float NextFloat()
        {
            return (NextUInt() >> 8) * (1f / 16777216f);
        }

        public int Range(int minInclusive, int maxInclusive)
        {
            if (maxInclusive <= minInclusive) return minInclusive;
            return minInclusive + (int)(NextFloat() * (maxInclusive - minInclusive + 1));
        }
    }
}
