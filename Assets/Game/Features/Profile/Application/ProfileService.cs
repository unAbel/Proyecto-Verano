using System;

namespace ChainFall.Features.Profile.Application
{
    public sealed class ProfileService
    {
        private readonly IProfileStore _store;
        private Guid _lastRunId;
        private bool _hasPendingSave;

        public ProfileService(IProfileStore store)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            var loaded = _store.Load();
            Profile = loaded.Profile ?? new ProfileState(Guid.NewGuid(), 0);
            Message = loaded.Message;
            _hasPendingSave = loaded.Status is ProfileLoadStatus.New or ProfileLoadStatus.Recovered;
        }

        public ProfileState Profile { get; private set; }
        public string Message { get; private set; }

        public bool TryUpdateBestScore(Guid runId, long score)
        {
            if (runId == Guid.Empty || runId == _lastRunId || score < 0)
                return false;

            _lastRunId = runId;
            if (score <= Profile.BestScore)
                return false;

            Profile = new ProfileState(Profile.SaveId, score);
            _hasPendingSave = true;
            Flush();
            return true;
        }

        public void Flush()
        {
            if (!_hasPendingSave)
                return;

            var saved = _store.TrySave(Profile, out var error);
            _hasPendingSave = !saved;
            Message = error;
        }
    }
}
