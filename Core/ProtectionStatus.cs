using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

partial class Savepunkt
{
    enum Shield { Protected, Attention, None }
    enum Fix { Nothing, BackUp, Protection, Profiles, Relocate, Check }
    sealed class ProfileStatus
    {
        public string File, Message;
        public Profile Profile;
        public Shield State;
        public Fix Fix;
        public int Drives;
        public DateTime? Last;
        public List<TargetCheck> Checks = new List<TargetCheck>();
        // Connected destinations that need a new copy.
        public string[] Stale { get { return Checks.Where(x => x.Connected && !x.Current).Select(x => x.Path).ToArray(); } }
        public string[] Away { get { return Checks.Where(x => !x.Connected && !x.Current).Select(x => x.Path).ToArray(); } }
    }
    // One destination as seen by the quick check.
    sealed class TargetCheck
    {
        public string Path, Volume, Folder, Message, Moved;
        public bool Current, Known, Connected;
        public DateTime? Last;
        public Fix Fix = Fix.BackUp;
    }
    static bool NothingSelected(Profile p) { return new Scope(p).Roots.Length == 0; }
    static DateTime? ResultTime(string text)
    {
        DateTime time;
        return DateTime.TryParseExact(text, "o", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out time) ? time.ToLocalTime() : (DateTime?)null;
    }
    static string Ago(DateTime time, DateTime now)
    {
        int days = (now.Date - time.Date).Days;
        return days <= 0 ? "today " + time.ToString("HH:mm") : days == 1 ? "yesterday " + time.ToString("HH:mm") : days + " days ago";
    }
    static string DriveName(BackupResult entry)
    {
        return string.IsNullOrEmpty(entry.Label) ? "drive " + entry.Path.Substring(0, 2) : "\"" + entry.Label + "\"";
    }
    static bool BackupExists(string target, string folder)
    {
        return !string.IsNullOrEmpty(folder) && folder == Path.GetFileName(folder) && File.Exists(Path.Combine(target, folder, "Savepunkt.tsv"));
    }
    // Backups made before results were saved. Copies keep the source timestamp,
    // so size and time are enough for a quick check. FAT stores two-second steps.
    static void CheckOlderBackup(TargetCheck check, string key, ICollection<string> damaged, Scope scope, Plan plan, CancellationToken token)
    {
        string root = null; Dictionary<string, string> files = null;
        foreach (var folder in Backups(check.Path).Where(x => !damaged.Contains(Path.GetFileName(x))).OrderByDescending(Directory.GetCreationTimeUtc))
        {
            token.ThrowIfCancellationRequested();
            try
            {
                bool own = CI.Equals(ReadStamp(folder).ProfileKey, key);
                if (root != null && !own) continue;
                var subset = Index(folder).Where(x => scope.Includes(Original(x.Key))).ToDictionary(x => x.Key, x => x.Value, CI);
                if (subset.Count == 0) continue;
                root = folder; files = subset;
                if (own) break;
            }
            catch (Exception ex) { if (ex is OutOfMemoryException) throw; }
        }
        if (root == null) return;
        check.Known = true; check.Folder = Path.GetFileName(root); check.Last = Directory.GetCreationTime(root);
        check.Current = files.Count == plan.Files.Length && plan.Files.All(file =>
        {
            token.ThrowIfCancellationRequested();
            if (!files.ContainsKey(file.Remove(1, 1))) return false;
            var copy = new FileInfo(SafePayload(root, file.Remove(1, 1)));
            return copy.Exists && copy.Length == plan.Lengths[file] && Math.Abs((copy.LastWriteTimeUtc - File.GetLastWriteTimeUtc(file)).TotalSeconds) <= 2;
        });
    }
    static TargetCheck CheckTarget(string file, string target, ProfileResults results, string fingerprint, Scope scope, Plan plan, List<Volume> volumes, CancellationToken token)
    {
        var check = new TargetCheck { Path = target };
        var known = results.Destinations.Where(x => CI.Equals(x.Path, target)).OrderByDescending(x => x.Attempt, StringComparer.Ordinal).ToArray();
        var volume = volumes.FirstOrDefault(x => char.ToUpperInvariant(x.Root[0]) == char.ToUpperInvariant(target[0]));
        var entry = volume == null ? known.FirstOrDefault() : known.FirstOrDefault(x => CI.Equals(x.Volume, volume.Id));
        check.Connected = volume != null;
        if (entry == null && known.Any(x => x.Volume != null))
        {
            // Another drive took this letter. Never treat it as the remembered one.
            entry = known.First(x => x.Volume != null); check.Connected = false;
        }
        if (!check.Connected)
        {
            if (entry != null)
            {
                check.Volume = entry.Volume; check.Folder = entry.Folder; check.Last = ResultTime(entry.Success); check.Known = check.Last != null;
                check.Current = check.Known && entry.Fingerprint != null && entry.Fingerprint == fingerprint;
                var moved = LocateOn(target, entry.Volume, volumes);
                check.Message = moved != null ? char.ToUpperInvariant(DriveName(entry)[0]) + DriveName(entry).Substring(1) + " is now " + moved.Substring(0, 2) + ""
                    : volume != null ? "A different drive is using " + target.Substring(0, 2) + ". Connect " + DriveName(entry)
                    : "Connect " + DriveName(entry) + " to update its copy";
                check.Moved = moved; check.Fix = moved != null ? Fix.Relocate : Fix.Check;
            }
            else { check.Message = "Drive " + target.Substring(0, 2) + " is not connected"; check.Fix = Fix.Check; }
            return check;
        }
        check.Volume = volume.Id;
        if (!Directory.Exists(target)) { check.Message = "Destination folder is missing: " + target; check.Fix = Fix.Profiles; return check; }
        if (entry != null && entry.Success != null && BackupExists(target, entry.Folder))
        {
            check.Known = true; check.Folder = entry.Folder; check.Last = ResultTime(entry.Success);
            check.Current = entry.Fingerprint != null && entry.Fingerprint == fingerprint;
        }
        else CheckOlderBackup(check, Path.GetFileName(file), entry == null ? new List<string>() : entry.Damaged, scope, plan, token);
        if (!check.Current)
            check.Message = entry != null && !string.IsNullOrEmpty(entry.Error) ? "Last backup failed: " + entry.Error
                : check.Known ? "Changed since the last backup" : "No backup on " + target.Substring(0, 2) + " yet";
        return check;
    }
    static List<TargetCheck> CheckTargets(string file, Profile p, Policy policy, Scope scope, Plan plan, CancellationToken token)
    {
        var results = ResultsFor(file); string fingerprint = Fingerprint(plan); var volumes = Volumes();
        return TargetsOf(p, policy).Select(x => CheckTarget(file, x, results, fingerprint, scope, plan, volumes, token)).ToList();
    }
    // Compares names, sizes and times. It never reads file contents.
    static ProfileStatus QuickStatus(string file, Profile p, CancellationToken token = default(CancellationToken))
    {
        var status = new ProfileStatus { File = file, Profile = p, State = Shield.Attention };
        try
        {
            if (string.IsNullOrEmpty(p.Target)) { status.State = Shield.None; status.Message = "No backup destination"; status.Fix = Fix.Profiles; return status; }
            Policy policy;
            try { policy = OptionsFor(file); }
            catch (Exception) { status.Message = "Protection settings cannot be read"; status.Fix = Fix.Protection; return status; }
            var scope = new Scope(p); var plan = scope.Scan(token);
            var checks = status.Checks = CheckTargets(file, p, policy, scope, plan, token);
            status.Last = checks.Where(x => x.Known).Max(x => x.Last);
            status.Drives = checks.Where(x => x.Current).Select(x => x.Volume).Distinct(CI).Count();
            if (plan.Errors.Count > 0 || plan.Files.Length == 0)
            {
                status.Message = scope.Roots.Length == 0 ? "Nothing is selected in this profile" : plan.Files.Length == 0 && plan.Errors.Count == 0 ? "No files found in the selected sources" : "Some source files are missing or unavailable";
                status.Fix = Fix.Profiles;
                return status;
            }
            if (checks.All(x => x.Current)) { status.State = Shield.Protected; return status; }
            if (checks.All(x => !x.Known)) status.State = Shield.None;
            // A connected drive can be fixed right away, so it comes first.
            var first = checks.Where(x => !x.Current).OrderByDescending(x => x.Connected).First();
            status.Message = first.Message; status.Fix = first.Fix;
            if (first.Fix == Fix.BackUp && policy.Extra.Count > 0 && (policy.Selection != RuleId(p) || (portable && !confirmedPolicies.Contains(Path.GetFileName(file)))))
            { status.Message = "Confirm the extra destinations"; status.Fix = Fix.Protection; }
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { status.State = Shield.Attention; status.Message = "Check failed: " + ex.Message; status.Fix = Fix.Check; }
        return status;
    }
    static string Headline(IList<ProfileStatus> list)
    {
        int good = list.Count(x => x.State == Shield.Protected);
        if (list.Count == 0) return "No profiles to protect yet";
        if (list.Count == 1) return good == 1 ? "Your profile is protected" : "Your profile needs attention";
        return good == list.Count ? "All " + good + " profiles are protected" : good + " of " + list.Count + " profiles are protected";
    }
    // Reads the latest copy of every profile on each connected drive.
    static List<string> VerifyProfiles(IEnumerable<KeyValuePair<string, Profile>> profiles, Job job)
    {
        var lines = new List<string>(); int good = 0, bad = 0, skipped = 0;
        foreach (var pair in profiles)
        {
            job.Check(); job.Current = pair.Value.Name;
            try
            {
                var scope = new Scope(pair.Value);
                foreach (var check in CheckTargets(pair.Key, pair.Value, OptionsFor(pair.Key), scope, scope.Scan(), CancellationToken.None))
                {
                    string name = pair.Value.Name + "   ·   " + check.Path + "   ·   ";
                    if (!check.Connected || check.Folder == null) { skipped++; lines.Add(name + (check.Connected ? "No backup to check" : "Drive not connected")); continue; }
                    List<string> report;
                    try { report = VerifyBackup(Path.Combine(check.Path, check.Folder), job); }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex) { report = new List<string> { ex.Message, "" }; }
                    if (report.Count == 1) { good++; lines.Add(name + report[0]); continue; }
                    bad++; lines.Add(name + "Damaged   ·   " + report[0]); lines.AddRange(report.Skip(1).Where(x => x != "").Take(20));
                    // Keeps the quick check from calling this copy protected.
                    var time = check.Last ?? DateTime.Now;
                    SaveResult(pair.Key, check.Path, x =>
                    {
                        x.Folder = check.Folder; x.Fingerprint = null; x.Error = "The latest copy is damaged. Make a new backup";
                        if (!x.Damaged.Contains(check.Folder)) x.Damaged.Add(check.Folder);
                        x.Success = x.Success ?? time.ToUniversalTime().ToString("o");
                    });
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { skipped++; lines.Add(pair.Value.Name + "   ·   " + ex.Message); }
        }
        lines.Insert(0, good + (good == 1 ? " copy" : " copies") + " verified   ·   " + bad + " damaged   ·   " + skipped + " not checked");
        return lines;
    }
}
