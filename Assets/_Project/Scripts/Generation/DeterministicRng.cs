using System;
using System.Collections.Generic;

namespace HadalSalvage.Generation
{
    /// <summary>
    /// Owned SplitMix64 PRNG so a given integer seed reproduces the exact same sequence across
    /// Unity versions, platforms, and runtimes (never touches global UnityEngine.Random).
    /// </summary>
    public struct DeterministicRng
    {
        private ulong _state;

        public DeterministicRng(int seed)
        {
            _state = unchecked((ulong)(long)seed);
        }

        public DeterministicRng(ulong state)
        {
            _state = state;
        }

        public ulong NextU64()
        {
            unchecked
            {
                _state += 0x9E3779B97F4A7C15UL;
                ulong z = _state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        /// <summary>Unbiased integer in [0, maxExclusive).</summary>
        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "maxExclusive must be > 0.");
            }

            ulong bound = (ulong)maxExclusive;
            ulong threshold = unchecked((0UL - bound) % bound);

            while (true)
            {
                ulong r = NextU64();
                if (r >= threshold)
                {
                    return (int)(r % bound);
                }
            }
        }

        /// <summary>Uniform float in [0, 1).</summary>
        public float NextFloat()
        {
            // Top 24 bits mapped cleanly into [0, 1).
            return (NextU64() >> 40) * (1.0f / 16777216.0f);
        }

        /// <summary>Derives an independent deterministic sub-seed for a subsystem (layout, loot, enemies).</summary>
        public int DeriveSubSeed(uint salt)
        {
            var mixer = new DeterministicRng(_state ^ ((ulong)salt * 0xD6E8FEB86659FD93UL));
            return unchecked((int)mixer.NextU64());
        }

        /// <summary>In-place Fisher-Yates shuffle.</summary>
        public void Shuffle<T>(IList<T> list)
        {
            if (list == null || list.Count <= 1)
            {
                return;
            }

            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = NextInt(i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }
    }
}
