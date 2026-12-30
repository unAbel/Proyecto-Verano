using System;

namespace ChainFall.Features.Profile.Application
{
    public readonly struct ProfileState
    {
        public ProfileState(Guid saveId, long bestScore)
        {
            if (saveId == Guid.Empty)
                throw new ArgumentException("A profile requires a save identifier.", nameof(saveId));
            if (bestScore < 0)
                throw new ArgumentOutOfRangeException(nameof(bestScore));

            SaveId = saveId;
            BestScore = bestScore;
        }

        public Guid SaveId { get; }
        public long BestScore { get; }
    }
}
