using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

partial class Savepunkt
{
    public sealed class Policy
    {
        public string Selection;
        public List<string> Extra = new List<string>();
        public int Delay = 30, Keep = 10;
        public bool Live;
    }
    public sealed class SnapshotStamp
    {
        public string ProfileKey, Label;
    }
    const string StampFile = "Snapshot.json";
    static SnapshotStamp ReadStamp(string root)
    {
        var path = Path.Combine(root, StampFile);
        if (!File.Exists(path)) return new SnapshotStamp();
        if (Link(path) || new FileInfo(path).Length > 4096) throw new IOException("Invalid snapshot metadata.");
        return Json().Deserialize<SnapshotStamp>(File.ReadAllText(path)) ?? new SnapshotStamp();
    }
    static string PolicyPath(string file) { return "options-" + Path.GetFileName(file); }
    static Policy OptionsFor(string file)
    {
        var path = Path.Combine(store, PolicyPath(file));
        if (!File.Exists(path)) return new Policy();
        if (Link(path) || new FileInfo(path).Length > 64000) throw new IOException("Invalid backup options.");
        var policy = Json().Deserialize<Policy>(File.ReadAllText(path));
        if (policy == null || policy.Extra == null || policy.Delay < 5 || policy.Keep < 1)
            throw new IOException("Check backup options.");
        return policy;
    }
    static string Risk(Plan plan, Snapshot last)
    {
        if (last == null) return null;
        foreach (var key in last.Files.Keys)
        {
            long size;
            if (!plan.Lengths.TryGetValue(Original(key), out size)) return "Missing file: " + Original(key);
            var before = new FileInfo(SafePayload(last.Root, key)).Length;
            if (before > 0 && size <= before / 2) return "File shrank by at least 50%: " + Original(key);
        }
        return null;
    }
    static string ProfileBackup(string file, Profile p, Plan plan, Job job, string label = "", bool automatic = false, ICollection<string> only = null)
    {
        var policy = OptionsFor(file);
        var targets = new[] { p.Target }.Concat(policy.Extra).Distinct(CI).Where(x => only == null || only.Contains(x, CI)).ToArray();
        if (targets.Length == 0) throw new IOException("The destination has changed. Check the profile.");
        try { CheckProfileBackup(file, p, plan, policy, automatic, only == null ? p.Target : targets[0]); }
        catch (IOException ex)
        {
            foreach (var target in targets) SaveFailure(file, target, ex.Message);
            throw;
        }
        return CopyProfile(file, p, plan, targets, job, label, automatic);
    }
    static void CheckProfileBackup(string file, Profile p, Plan plan, Policy policy, bool automatic, string compare)
    {
        string key = Path.GetFileName(file);
        if (automatic)
        {
            var errors = new List<string>();
            var versions = Snapshots(new Scope(p), errors, compare);
            if (errors.Count != 0) throw new IOException("Review unreadable backup indexes in Game library.");
            var last = versions.FirstOrDefault(v => CI.Equals(ReadStamp(v.Root).ProfileKey, key)) ?? versions.FirstOrDefault();
            string warning = Risk(plan, last);
            if (warning != null) throw new IOException(warning + ". Review in Game library.");
        }
        if (policy.Extra.Count > 0 && (policy.Selection != RuleId(p) || (portable && !confirmedPolicies.Contains(key))))
            throw new IOException("Confirm extra destinations in Protection before backing up.");
    }
    static string CopyProfile(string file, Profile p, Plan plan, string[] targets, Job job, string label, bool automatic)
    {
        string key = Path.GetFileName(file), selection = RuleId(p), fingerprint = null;
        // Taken before copying, so an edit made during the backup shows as a change later.
        try { fingerprint = Fingerprint(plan); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        bool saved = true;
        Dictionary<string,string> primary = null;
        var failures = new List<string>();
        foreach (var target in targets)
        {
            job.Check();
            try
            {
                if (automatic && !FamiliarDrive(file, target)) throw new IOException("A different drive is using " + target.Substring(0, 2) + ". Back up once from Game library to allow it.");
                var problem = Problem(plan, target);
                if (problem != "" || plan.Errors.Count > 0) throw new IOException(problem != "" ? problem : "Some sources are unavailable.");
                job.VerifiedBytes = 0;
                var report = Copy(target, plan.Roots, t => { }, true, plan, job);
                job.Check();
                Record(job.Root, p.Name + " · " + report.Split('\n')[0], job.VerifiedBytes);
                var map = Index(job.Root);
                if (map.Count != plan.Files.Length) throw new IOException("Incomplete backup. Check Report.txt.");
                if (primary == null) primary = map;
                else if (CompareIndexes(primary, map).Count != 1) throw new IOException("Files changed between destinations.");
                SafeWrite(job.Root, StampFile, Json().Serialize(new SnapshotStamp { ProfileKey = key, Label = label }));
                saved &= SaveResult(file, target, x =>
                {
                    x.Success = x.Attempt; x.Error = null; x.Waiting = false; x.Folder = Path.GetFileName(job.Root);
                    x.Files = plan.Files.Length; x.Bytes = job.VerifiedBytes;
                    x.Selection = selection; x.Fingerprint = fingerprint;
                });
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { saved &= SaveFailure(file, target, ex.Message); failures.Add(target + "   " + ex.Message); }
        }
        if (failures.Count != 0) throw new IOException("Backup incomplete. Check History.\n" + string.Join("\n", failures));
        return plan.Files.Length + " files verified per destination\n" + string.Join("\n", targets)
            + (saved ? "" : "\nThe backup is complete, but its status could not be saved.");
    }
    static string[] ExpiredCopies(string target, string key, int keep)
    {
        return Backups(target).Where(root => {
            var stamp = ReadStamp(root);
            return CI.Equals(stamp.ProfileKey, key) && string.IsNullOrEmpty(stamp.Label);
        }).OrderByDescending(Directory.GetCreationTimeUtc).Skip(Math.Max(1, keep)).ToArray();
    }
}
