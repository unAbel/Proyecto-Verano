namespace ChainFall.Features.Profile.Application
{
    public enum ProfileLoadStatus { Loaded, New, Recovered, Unavailable }

    public readonly struct ProfileLoad
    {
        internal ProfileLoad(ProfileLoadStatus status, ProfileState? profile, string message = null)
        {
            Status = status;
            Profile = profile;
            Message = message;
        }

        public ProfileLoadStatus Status { get; }
        public ProfileState? Profile { get; }
        public string Message { get; }
    }

    public interface IProfileStore
    {
        ProfileLoad Load();
        bool TrySave(ProfileState profile, out string error);
    }
}
