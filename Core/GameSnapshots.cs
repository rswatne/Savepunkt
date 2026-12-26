using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

partial class Savepunkt
{
    sealed class Scope
    {
        public Profile Profile;
        public Picks Choice = new Picks();
        public HashSet<string> Singles;
        public string[] Roots;
        readonly System.Text.RegularExpressions.Regex[] omit;
        public Scope(Profile p)
        {
            Profile = p;
            Choice.rules = new Dictionary<string, bool>(p.Rules, CI);
            Singles = new HashSet<string>(p.DirectFiles ?? new string[0], CI);
            omit = Patterns(prefs.Exclude);
            Roots = p.Paths.Where(x => Choice.Has(x) || p.Rules.Any(r => r.Value && Under(r.Key, x) && !p.Paths.Any(d => !CI.Equals(d, x) && Under(d, x) && Under(r.Key, d)))).ToArray();
        }
        public bool Includes(string file)
        {
            if (!Choice.Has(file) || omit.Any(r => r.IsMatch(file))) return false;
            foreach (var x in Roots)
            {
                if (Singles.Contains(x)) { if (CI.Equals(x, file)) return true; continue; }
                if (!Under(file, x)) continue;
                if ((Profile.ProjectRoots ?? new string[0]).Contains(x, CI)) { if (projectTypes.Contains(Path.GetExtension(file))) return true; continue; }
                if ((Profile.SpecialRoots ?? new string[0]).Contains(x, CI)) { if (AlternativeEligible(file)) return true; continue; }
                string[] allowed;
                if (!Profile.Filters.TryGetValue(x, out allowed) || allowed.Contains(file, CI)) return true;
            }
            return false;
        }
        public Plan Scan(System.Threading.CancellationToken token = default(System.Threading.CancellationToken))
        {
            var plan = new Plan { Roots = Roots };
            if (Roots.Any(x => Profile.Filters.Keys.Any(y => Under(y, x) && !CI.Equals(x, y)))) throw new IOException("Deselect the parent of a filtered source.");
            foreach (string root in Roots)
            {
                token.ThrowIfCancellationRequested();
                if (LinkedParent(root) || (Singles.Contains(root) ? !File.Exists(root) : !Directory.Exists(root))) { plan.Errors.Add(root); continue; }
                string[] fixedPaths; IEnumerable<string> files;
                if (Singles.Contains(root)) files = new[] { root };
                else if (Profile.Filters.TryGetValue(root, out fixedPaths) && !(Profile.ProjectRoots ?? new string[0]).Contains(root, CI) && !(Profile.SpecialRoots ?? new string[0]).Contains(root, CI)) files = fixedPaths;
                else files = Walk(root, plan.Errors, false, token);
                foreach (string f in files)
                {
                    token.ThrowIfCancellationRequested();
                    if (plan.Lengths.ContainsKey(f) || !Includes(f)) continue;
                    try
                    {
                        if (Link(f) || LinkedParent(Path.GetDirectoryName(f))) throw new IOException();
                        long size = new FileInfo(f).Length; plan.Lengths[f] = size; plan.Total += size;
                    }
                    catch { plan.Errors.Add(f); }
                }
            }
            plan.Files = plan.Lengths.Keys.ToArray(); return plan;
        }
    }
    sealed class Snapshot
    {
        public string Root;
        public Dictionary<string, string> Files;
        public string Title;
        public string Label { get { return (string.IsNullOrEmpty(Title) ? "" : Title + "   ·   ") + Directory.GetCreationTime(Root).ToString("yyyy-MM-dd   HH:mm:ss") + "   ·   " + Files.Count + " files"; } }
    }
    static List<Snapshot> Snapshots(Scope scope, List<string> errors, string target = null)
    {
        var result = new List<Snapshot>();
        foreach (var root in Backups(target ?? scope.Profile.Target).OrderByDescending(Directory.GetCreationTimeUtc))
        {
            try
            {
                var subset = Index(root).Where(x => scope.Includes(Original(x.Key))).ToDictionary(x => x.Key, x => x.Value, CI);
                if (subset.Count > 0) result.Add(new Snapshot { Root = root, Files = subset, Title = ReadStamp(root).Label });
            }
            catch { errors.Add(root); }
        }
        return result;
    }
    static string FileDigest(string file, Job j)
    {
        if (Link(file) || LinkedParent(Path.GetDirectoryName(file))) throw new IOException("Linked path");
        using (var stream = File.OpenRead(file)) return j.Digest(stream, false);
    }
    static string Health(Plan plan, Snapshot last, Job job)
    {
        if (plan.Errors.Count != 0 || plan.Files.Length == 0) return "Source unavailable";
        if (last == null) return "Not backed up";
        if (last.Files.Count != plan.Files.Length) return "Changes detected";
        foreach (string file in plan.Files)
        {
            job.Check(); var key = file.Remove(1, 1); string hash;
            if (!last.Files.TryGetValue(key, out hash)) return "Changes detected";
            if (FileDigest(file, job) != hash) return "Changes detected";
            if (FileDigest(SafePayload(last.Root, key), job) != hash) return "Backup damaged";
        }
        return "Protected";
    }
    static List<string> Duplicates(Plan plan, Job job)
    {
        var entries = new List<Tuple<string, string, DateTime>>(); var issues = new List<string>(plan.Errors);
        foreach (string file in plan.Files)
        {
            job.Current = file; job.Check();
            try { entries.Add(Tuple.Create(file, FileDigest(file, job), File.GetLastWriteTime(file))); }
            catch (OperationCanceledException) { throw; }
            catch { issues.Add(file); }
        }
        var lines = new List<string>(); int same = 0, variants = 0;
        foreach (var group in entries.GroupBy(x => x.Item2).Where(g => g.Count() > 1))
        {
            same++; lines.Add("Identical   ·   SHA-256 " + group.Key);
            foreach (var item in group.OrderByDescending(x => x.Item3)) lines.Add(item.Item3.ToString("yyyy-MM-dd HH:mm:ss") + "   " + item.Item1);
        }
        foreach (var group in entries.GroupBy(x => Path.GetFileName(x.Item1), CI).Where(g => g.Select(x => x.Item2).Distinct().Count() > 1))
        {
            variants++; lines.Add("Different contents   ·   " + group.Key);
            foreach (var item in group.OrderByDescending(x => x.Item3)) lines.Add(item.Item3.ToString("yyyy-MM-dd HH:mm:ss") + "   " + item.Item1);
        }
        lines.AddRange(issues.Select(x => "Skipped   " + x));
        lines.Insert(0, same + " identical groups   ·   " + variants + " names with variants   ·   " + issues.Count + " skipped");
        return lines;
    }
    static string GameCopy(Profile profile, Plan plan, Job job)
    {
        var problem = Problem(plan, profile.Target);
        if (problem != "" || plan.Errors.Count != 0) throw new IOException(problem != "" ? problem : "Some sources are unavailable. Check the profile.");
        var result = Copy(profile.Target, plan.Roots, t => { }, true, plan, job);
        Record(job.Root, profile.Name + " · " + result.Split('\n')[0], job.VerifiedBytes);
        return result;
    }
}
