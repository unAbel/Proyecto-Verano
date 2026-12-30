using System;

namespace ChainFall.Features.Puzzle.Domain
{
    // PCG-XSH-RR 64/32. A stream selects an odd increment of the same generator.
    internal sealed class MatchRandom
    {
        private const ulong Multiplier = 6364136223846793005UL;
        private readonly ulong _increment;

        public MatchRandom(int seed, uint stream)
        {
            _increment = ((ulong)stream << 1) | 1;
            NextUInt();
            State = unchecked(State + (uint)seed);
            NextUInt();
        }

        internal MatchRandom Copy() => (MatchRandom)MemberwiseClone();

        public ulong State { get; private set; }

        internal void RestoreState(ulong state) => State = state;

        public uint NextUInt()
        {
            var previous = State;
            State = unchecked(previous * Multiplier + _increment);
            var mixed = (uint)(((previous >> 18) ^ previous) >> 27);
            var rotation = (int)(previous >> 59);
            return (mixed >> rotation) | (mixed << ((-rotation) & 31));
        }

        public int Next(int upperExclusive)
        {
            if (upperExclusive <= 0)
                throw new ArgumentOutOfRangeException(nameof(upperExclusive));

            var bound = (uint)upperExclusive;
            var threshold = unchecked(0u - bound) % bound;
            uint value;
            do
            {
                value = NextUInt();
            } while (value < threshold);
            return (int)(value % bound);
        }

        public int Next(int minimum, int upperExclusive) => minimum + Next(upperExclusive - minimum);
    }
}
