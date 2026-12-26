using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

partial class Savepunkt
{
    // Last known outcome for one profile on one drive. Times are UTC, ISO 8601.
    public sealed class BackupResult
    {
        public string Path, Volume, Label, Attempt, Error;
        public string Success, Folder, Selection, Fingerprint;
        public int Files;
        public long Bytes;
    }
    public sealed class ProfileResults
    {
        public int Version = 1;
        public List<BackupResult> Destinations = new List<BackupResult>();
    }
    static readonly object resultLock = new object();
    static string ResultsName(string file) { return "results-" + System.IO.Path.GetFileName(file); }

    // Derived data. Unreadable results count as unknown and never stop a backup.
    static ProfileResults ResultsFor(string file)
    {
        try
        {
            var path = System.IO.Path.Combine(store, ResultsName(file));
            if (!File.Exists(path) || Link(path) || new FileInfo(path).Length > 1000000) return new ProfileResults();
            var saved = Json().Deserialize<ProfileResults>(File.ReadAllText(path));
            if (saved == null || saved.Destinations == null) return new ProfileResults();
            saved.Destinations.RemoveAll(x => x == null || string.IsNullOrEmpty(x.Path) || x.Path.Length < 3);
            return saved;
        }
        catch { return new ProfileResults(); }
    }
    static BackupResult ResultEntry(ProfileResults results, string target, Volume volume)
    {
        // Rotated drives may share a letter, and one drive may change letter.
        BackupResult entry = volume == null
            ? results.Destinations.Where(x => CI.Equals(x.Path, target)).OrderByDescending(x => x.Attempt, StringComparer.Ordinal).FirstOrDefault()
            : results.Destinations.FirstOrDefault(x => CI.Equals(x.Volume, volume.Id) && CI.Equals(x.Path.Substring(3), target.Substring(3)))
              ?? results.Destinations.FirstOrDefault(x => x.Volume == null && CI.Equals(x.Path, target));
        if (entry == null) results.Destinations.Add(entry = new BackupResult());
        entry.Path = target;
        if (volume != null) { entry.Volume = volume.Id; entry.Label = volume.Label; }
        return entry;
    }
    // Returns false when the outcome could not be saved. The backup itself stands.
    static bool SaveResult(string file, string target, Action<BackupResult> change)
    {
        if (string.IsNullOrEmpty(target)) return true;
        try
        {
            lock (resultLock)
            {
                var results = ResultsFor(file);
                var entry = ResultEntry(results, target, VolumeAt(target));
                entry.Attempt = DateTime.UtcNow.ToString("o");
                change(entry);
                WriteLocal(ResultsName(file), Json().Serialize(results));
            }
            return true;
        }
        catch { return false; }
    }
    static bool SaveFailure(string file, string target, string message)
    {
        return SaveResult(file, target, x => x.Error = message);
    }
    static void ForgetResults(string file)
    {
        try { File.Delete(System.IO.Path.Combine(store, ResultsName(file))); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
