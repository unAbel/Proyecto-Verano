using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace ChainFall.Features.Puzzle.Authoring
{
    internal sealed class GameplayLabStore
    {
        private readonly string _path;

        public GameplayLabStore(string directory) => _path = Path.Combine(directory, "gameplay-lab.json");

        public GameplayLabDraft Load(out string warning)
        {
            warning = null;
            foreach (var candidate in new[] { _path, _path + ".bak" })
            {
                if (!File.Exists(candidate))
                    continue;
                try
                {
                    var draft = JsonUtility.FromJson<GameplayLabDraft>(File.ReadAllText(candidate));
                    if (draft == null)
                        throw new ArgumentException("The saved draft is empty.");
                    if (draft.Version > GameplayLabDraft.CurrentVersion)
                    {
                        warning = "A newer Gameplay Lab file was preserved.";
                        return null;
                    }
                    draft.CreateController();
                    return draft;
                }
                catch (Exception exception) when (IsExpected(exception))
                {
                    warning = $"Gameplay Lab could not read {Path.GetFileName(candidate)}: {exception.Message}";
                }
            }
            return null;
        }

        public bool TrySave(GameplayLabDraft draft, out string warning)
        {
            warning = null;
            try
            {
                draft.CreateController();
                var backup = _path + ".bak";
                var replaceWithBackup = false;
                if (File.Exists(_path))
                {
                    try
                    {
                        var current = JsonUtility.FromJson<GameplayLabDraft>(File.ReadAllText(_path));
                        if (current?.Version > GameplayLabDraft.CurrentVersion)
                            throw new InvalidOperationException("A newer Gameplay Lab file was preserved.");
                        current?.CreateController();
                        replaceWithBackup = current != null;
                    }
                    catch (ArgumentException)
                    {
                        // Preserve the last confirmed backup if the primary has become corrupt.
                    }
                }

                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                var temporary = _path + ".tmp";
                using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    var bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(draft, true));
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(flushToDisk: true);
                }
                if (File.Exists(_path))
                    File.Replace(temporary, _path, replaceWithBackup ? backup : null);
                else
                    File.Move(temporary, _path);
                return true;
            }
            catch (Exception exception) when (IsExpected(exception))
            {
                warning = $"Gameplay Lab could not save {Path.GetFileName(_path)}: {exception.Message}";
                return false;
            }
        }

        private static bool IsExpected(Exception error) =>
            error is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException;
    }
}
