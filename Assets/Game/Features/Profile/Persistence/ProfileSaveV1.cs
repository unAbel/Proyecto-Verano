using System;

namespace ChainFall.Features.Profile.Persistence
{
    [Serializable]
    internal sealed class ProfileSaveV1
    {
        public const int Version = 1;
        public int schemaVersion;
        public string saveId;
        public long bestScore = -1;
    }
}
