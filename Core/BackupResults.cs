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
        // Folders that failed verification. Never fall back to these.
        public List<string> Damaged = new List<string>();
        // The drive was away the last time this copy was due.
        public bool Waiting;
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
            foreach (var entry in saved.Destinations.Where(x => x != null && x.Damaged == null)) entry.Damaged = new List<string>();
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
    // Unattended backups never write to a drive that replaced a remembered one.
    static bool FamiliarDrive(string file, string target)
    {
        var known = ResultsFor(file).Destinations.Where(x => x.Volume != null && x.Success != null && CI.Equals(x.Path, target)).ToArray();
        var volume = VolumeAt(target);
        return known.Length == 0 || volume == null || known.Any(x => CI.Equals(x.Volume, volume.Id));
    }
    static bool ChangeResult(string file, string target, Volume volume, Action<BackupResult> change)
    {
        if (string.IsNullOrEmpty(target)) return true;
        try
        {
            lock (resultLock)
            {
                var results = ResultsFor(file); change(ResultEntry(results, target, volume));
                WriteLocal(ResultsName(file), Json().Serialize(results));
            }
            return true;
        }
        catch { return false; }
    }
    // Returns false when the outcome could not be saved. The backup itself stands.
    static bool SaveResult(string file, string target, Action<BackupResult> change)
    {
        return ChangeResult(file, target, VolumeAt(target), x => { x.Attempt = DateTime.UtcNow.ToString("o"); change(x); });
    }
    static bool SaveFailure(string file, string target, string message)
    {
        // A drive that is away, or replaced by another one, keeps its own record.
        var volume = FamiliarDrive(file, target) ? VolumeAt(target) : null;
        return ChangeResult(file, target, volume, x => { x.Attempt = DateTime.UtcNow.ToString("o"); x.Error = message; x.Waiting = volume == null; });
    }
    static void MarkWaiting(string file, string target) { ChangeResult(file, target, null, x => x.Waiting = true); }
    static void ForgetResults(string file)
    {
        try { File.Delete(System.IO.Path.Combine(store, ResultsName(file))); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
