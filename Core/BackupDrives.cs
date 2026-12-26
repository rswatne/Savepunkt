using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

partial class Savepunkt
{
    public sealed class DriveRule
    {
        public string Volume, Label;
        public bool Automatic, Ask = true;
    }
    // One profile with an outdated or missing copy on a connected drive.
    sealed class DriveJob
    {
        public string File, Configured, Path;
        public Profile Profile;
        public bool Moved { get { return !CI.Equals(Configured, Path); } }
    }
    static DriveRule RuleFor(string volume)
    {
        return (prefs.DriveRules ?? new List<DriveRule>()).FirstOrDefault(x => x != null && CI.Equals(x.Volume, volume)) ?? new DriveRule { Volume = volume };
    }
    static void SaveDriveRule(Volume drive, bool automatic, bool ask)
    {
        var next = Json().Deserialize<Options>(Json().Serialize(prefs));
        next.DriveRules = (next.DriveRules ?? new List<DriveRule>()).Where(x => x != null && !CI.Equals(x.Volume, drive.Id)).ToList();
        if (automatic || !ask) next.DriveRules.Add(new DriveRule { Volume = drive.Id, Label = drive.Label, Automatic = automatic, Ask = ask });
        var previous = prefs; prefs = next;
        try { SaveOptions(); } catch { prefs = previous; throw; }
    }
    static string DriveTitle(Volume drive) { return string.IsNullOrEmpty(drive.Label) ? "Drive " + drive.Root.Substring(0, 2) : drive.Label; }
    static IEnumerable<string> TargetsOf(Profile p, Policy policy)
    {
        return new[] { p.Target }.Concat(policy.Extra).Where(x => !string.IsNullOrEmpty(x) && x.Length >= 3).Distinct(CI);
    }
    // waitingOnly limits the answer to copies that already failed because the drive was away.
    static List<DriveJob> PendingOn(Volume drive, List<Volume> volumes, bool waitingOnly, CancellationToken token = default(CancellationToken))
    {
        var jobs = new List<DriveJob>();
        foreach (var file in Saved())
        {
            token.ThrowIfCancellationRequested();
            try
            {
                var p = ReadProfile(file); var policy = OptionsFor(file); var results = ResultsFor(file);
                Scope scope = null; Plan plan = null; string fingerprint = null;
                foreach (var target in TargetsOf(p, policy))
                {
                    var known = results.Destinations.Where(x => CI.Equals(x.Path, target)).ToArray();
                    var entry = known.FirstOrDefault(x => CI.Equals(x.Volume, drive.Id));
                    // A drive that has never been used is only offered when it has the
                    // chosen letter and folder, and no other drive is remembered there.
                    if (entry == null) entry = known.All(x => x.Volume == null) && char.ToUpperInvariant(target[0]) == drive.Root[0] ? known.FirstOrDefault() ?? new BackupResult { Path = target } : null;
                    if (entry == null || (waitingOnly && !entry.Waiting)) continue;
                    var path = entry.Volume == null ? target : LocateOn(target, drive.Id, volumes);
                    if (path == null || char.ToUpperInvariant(path[0]) != drive.Root[0] || !Directory.Exists(path)) continue;
                    if (scope == null) { scope = new Scope(p); plan = scope.Scan(token); fingerprint = Fingerprint(plan); }
                    if (plan.Errors.Count > 0 || plan.Files.Length == 0) break;
                    bool current = CI.Equals(path, target) ? CheckTarget(file, target, results, fingerprint, scope, plan, volumes, token).Current
                        : entry.Fingerprint != null && entry.Fingerprint == fingerprint && BackupExists(path, entry.Folder);
                    if (!current) jobs.Add(new DriveJob { File = file, Profile = p, Configured = target, Path = path });
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
        }
        return jobs;
    }
    // Follows a drive to its new letter. Confirmations that were valid stay valid,
    // because the drive and folder are the same.
    static Profile MoveDestination(string file, string from, string to)
    {
        var p = ReadProfile(file); var policy = OptionsFor(file); string before = RuleId(p), key = Path.GetFileName(file);
        var all = TargetsOf(p, policy).ToArray();
        if (!all.Contains(from, CI)) throw new IOException("The destination has already changed.");
        if (all.Contains(to, CI)) throw new IOException(to + " is already a destination for " + p.Name + ".");
        if (CI.Equals(p.Target, from)) { p.Target = to; StoreProfile(p, file); }
        string after = RuleId(p); bool confirmed = policy.Selection == before;
        policy.Extra = policy.Extra.Select(x => CI.Equals(x, from) ? to : x).ToList();
        if (confirmed) policy.Selection = after;
        if (File.Exists(Path.Combine(store, PolicyPath(file)))) WriteLocal(PolicyPath(file), Json().Serialize(policy));
        ExitRule rule;
        if (before != after && rulesByProfile.TryGetValue(key, out rule) && rule.Selection == before) { rule.Selection = after; WriteRule(file, rule); }
        lock (resultLock)
        {
            var results = ResultsFor(file); var volume = VolumeAt(to);
            foreach (var entry in results.Destinations.Where(x => volume != null && CI.Equals(x.Volume, volume.Id) && CI.Equals(x.Path, from))) entry.Path = to;
            WriteLocal(ResultsName(file), Json().Serialize(results));
        }
        return p;
    }
    // Backs up only to this drive. The safety pause for missing or shrunken files applies.
    static List<string> RunDriveJobs(IEnumerable<DriveJob> jobs, Volume drive, Job job)
    {
        var problems = new List<string>(); int copied = 0;
        foreach (var item in jobs)
        {
            job.Check(); job.Current = item.Profile.Name;
            try
            {
                var here = VolumeAt(item.Path);
                if (here == null || !CI.Equals(here.Id, drive.Id)) throw new IOException("The drive was disconnected.");
                var p = item.Moved ? MoveDestination(item.File, item.Configured, item.Path) : ReadProfile(item.File);
                ProfileBackup(item.File, p, new Scope(p).Scan(), job, "", true, new[] { item.Path });
                copied++;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { problems.Add(item.Profile.Name + ": " + ex.Message.Replace("\n", " ")); }
        }
        problems.Insert(0, DriveTitle(drive) + "   ·   " + copied + " backed up" + (problems.Count == 0 ? "" : "   ·   " + problems.Count + " need attention"));
        return problems;
    }
}
