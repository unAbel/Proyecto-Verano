using System;
using System.IO;
using System.Text;
using ChainFall.Features.Profile.Application;
using UnityEngine;

namespace ChainFall.Features.Profile.Persistence
{
    public sealed class LocalProfileStore : IProfileStore
    {
        private enum SaveFileStatus { Missing, Valid, Invalid, FutureSchema }

        private readonly struct SaveFile
        {
            public SaveFile(SaveFileStatus status, ProfileState profile = default)
            {
                Status = status;
                Profile = profile;
            }

            public SaveFileStatus Status { get; }
            public ProfileState Profile { get; }
        }

        private const string ProfileFileName = "profile.json";
        private readonly string _directory;
        private readonly string _primaryPath;
        private readonly string _backupPath;
        private readonly string _temporaryPath;

        public LocalProfileStore(string directory)
        {
            _directory = Path.GetFullPath(directory);
            _primaryPath = Path.Combine(_directory, ProfileFileName);
            _backupPath = _primaryPath + ".bak";
            _temporaryPath = _primaryPath + ".tmp";
        }

        public ProfileLoad Load()
        {
            try
            {
                var (primary, backup, temporary) = ReadProfileFiles();
                return SelectProfile(primary, backup, temporary);
            }
            catch (Exception exception) when (IsStorageFailure(exception))
            {
                return new ProfileLoad(ProfileLoadStatus.Unavailable, null,
                    $"Local profile could not be read ({exception.GetType().Name}).");
            }
        }

        public bool TrySave(ProfileState profile, out string error)
        {
            if (profile.SaveId == Guid.Empty)
                throw new ArgumentException("Cannot save an uninitialized profile.", nameof(profile));

            try
            {
                var (primary, backup, temporary) = ReadProfileFiles();
                var current = SelectProfile(primary, backup, temporary);
                if (current.Status == ProfileLoadStatus.Unavailable)
                {
                    error = current.Message;
                    return false;
                }
                if (current.Profile is ProfileState stored &&
                    (stored.SaveId != profile.SaveId || stored.BestScore > profile.BestScore))
                {
                    error = "Local profile changed. The existing record was preserved.";
                    return false;
                }

                Directory.CreateDirectory(_directory);
                if (primary.Status == SaveFileStatus.Missing && backup.Status == SaveFileStatus.Missing &&
                    temporary.Status == SaveFileStatus.Valid)
                {
                    File.Move(_temporaryPath, _primaryPath);
                    primary = temporary;
                }

                if (primary.Status == SaveFileStatus.Valid && primary.Profile.BestScore == profile.BestScore)
                {
                    error = null;
                    return true;
                }

                var payload = JsonUtility.ToJson(new ProfileSaveV1
                {
                    schemaVersion = ProfileSaveV1.Version,
                    saveId = profile.SaveId.ToString("D"),
                    bestScore = profile.BestScore
                });

                using (var stream = new FileStream(_temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    var bytes = Encoding.UTF8.GetBytes(payload);
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(flushToDisk: true);
                }

                if (primary.Status == SaveFileStatus.Missing)
                    File.Move(_temporaryPath, _primaryPath);
                else
                    File.Replace(_temporaryPath, _primaryPath,
                        primary.Status == SaveFileStatus.Valid ? _backupPath : null);

                error = null;
                return true;
            }
            catch (Exception exception) when (IsStorageFailure(exception))
            {
                error = $"Local record could not be saved ({exception.GetType().Name}).";
                return false;
            }
        }

        private (SaveFile Primary, SaveFile Backup, SaveFile Temporary) ReadProfileFiles() =>
            (Read(_primaryPath), Read(_backupPath), Read(_temporaryPath));

        private static ProfileLoad SelectProfile(SaveFile primary, SaveFile backup, SaveFile temporary)
        {
            if (primary.Status == SaveFileStatus.FutureSchema ||
                backup.Status == SaveFileStatus.FutureSchema ||
                temporary.Status == SaveFileStatus.FutureSchema)
            {
                return new ProfileLoad(ProfileLoadStatus.Unavailable,
                    primary.Status == SaveFileStatus.Valid ? primary.Profile : null,
                    "A newer profile file was preserved. Local saving is unavailable.");
            }
            if (primary.Status == SaveFileStatus.Valid)
                return new ProfileLoad(ProfileLoadStatus.Loaded, primary.Profile);
            if (backup.Status == SaveFileStatus.Valid)
                return new ProfileLoad(ProfileLoadStatus.Recovered, backup.Profile, "Record recovered from backup.");
            if (primary.Status == SaveFileStatus.Missing && backup.Status == SaveFileStatus.Missing)
            {
                if (temporary.Status == SaveFileStatus.Valid)
                    return new ProfileLoad(ProfileLoadStatus.Recovered, temporary.Profile, "Record recovered after interrupted creation.");
                if (temporary.Status == SaveFileStatus.Missing)
                    return new ProfileLoad(ProfileLoadStatus.New, null);
            }
            return new ProfileLoad(ProfileLoadStatus.Unavailable, null,
                "Profile files could not be recovered. They were preserved.");
        }

        private static SaveFile Read(string path)
        {
            string json;
            try
            {
                json = File.ReadAllText(path);
            }
            catch (FileNotFoundException)
            {
                return new SaveFile(SaveFileStatus.Missing);
            }
            catch (DirectoryNotFoundException)
            {
                return new SaveFile(SaveFileStatus.Missing);
            }

            var payload = new ProfileSaveV1();
            try
            {
                JsonUtility.FromJsonOverwrite(json, payload);
            }
            catch (ArgumentException)
            {
                return new SaveFile(SaveFileStatus.Invalid);
            }

            if (payload.schemaVersion > ProfileSaveV1.Version)
                return new SaveFile(SaveFileStatus.FutureSchema);
            if (payload.schemaVersion != ProfileSaveV1.Version || payload.bestScore < 0 ||
                !Guid.TryParseExact(payload.saveId, "D", out var saveId) || saveId == Guid.Empty)
                return new SaveFile(SaveFileStatus.Invalid);

            return new SaveFile(SaveFileStatus.Valid, new ProfileState(saveId, payload.bestScore));
        }

        private static bool IsStorageFailure(Exception exception) =>
            exception is IOException or UnauthorizedAccessException or NotSupportedException;
    }
}
