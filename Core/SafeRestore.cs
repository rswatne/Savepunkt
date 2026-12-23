using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

partial class Savepunkt
{
    sealed class RestoreItem
    {
        public string Source, Target, Hash, Before;
    }
    static List<RestoreItem> RestorePlan(string root, Dictionary<string, string> map, string prefix, string target)
    {
        if (target != null && (Under(root, target) || Under(target, root) || LinkedParent(target))) throw new IOException("Choose a separate destination without links.");
        var list = new List<RestoreItem>();
        foreach (var pair in map.Where(x => x.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
        {
            var destFile = target == null ? Original(pair.Key) : Path.Combine(target, pair.Key.Substring(prefix.Length));
            if (!CI.Equals(Path.GetFullPath(destFile), destFile) || Under(destFile, root) || (target != null && !Under(destFile, target)) || LinkedParent(Path.GetDirectoryName(destFile)) || Directory.Exists(destFile) || (File.Exists(destFile) && Link(destFile))) throw new IOException("Unsafe destination: " + destFile);
            list.Add(new RestoreItem { Target = destFile, Source = SafePayload(root, pair.Key), Hash = pair.Value });
        }
        if (list.Count == 0) throw new IOException("No matching files.");
        return list;
    }
    static string RestoreWithSafety(string root, List<RestoreItem> files, string safetyParent, Job job)
    {
        var prior = new List<string>(); string safety = null; int restored = 0, kept = 0;
        if (safetyParent != null && (!Directory.Exists(safetyParent) || LinkedParent(safetyParent) || Under(safetyParent, root))) throw new IOException("Invalid safety copy location.");
        foreach (var f in files)
        {
            job.Check(); job.Current = "Checking   " + f.Source; f.Before = null;
            if (FileDigest(f.Source, job) != f.Hash) throw new IOException("Damaged backup. No files restored: " + f.Source);
        }
        try
        {
            if (safetyParent != null)
            {
                foreach (var f in files.Where(x => File.Exists(x.Target)))
                {
                    job.Check(); job.Current = "Saving current file   " + f.Target;
                    if (LinkedParent(Path.GetDirectoryName(f.Target)) || Link(f.Target)) throw new IOException("Link detected.");
                    if (safety == null)
                    {
                        safety = Path.Combine(safetyParent, "Before-restore-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6));
                        Directory.CreateDirectory(safety);
                    }
                    string key = f.Target.Remove(1, 1);
                    f.Before = Verified(f.Target, Path.Combine(safety, key), null, job);
                    prior.Add(f.Before + "\t" + key);
                }
                if (safety != null)
                {
                    File.WriteAllLines(Path.Combine(safety, "Savepunkt.tsv"), prior);
                    File.WriteAllLines(Path.Combine(safety, "Folders.tsv"), Folders().Select(x => x.Key + "\t" + x.Value));
                    File.WriteAllText(Path.Combine(safety, "Report.txt"), "Safety copy before restore · " + prior.Count + " files");
                    if (Index(safety).Count != prior.Count) throw new IOException("Safety copy incomplete.");
                    Record(safety, "Before restore · " + prior.Count + " files", files.Where(x => x.Before != null).Sum(x => new FileInfo(Path.Combine(safety, x.Target.Remove(1, 1))).Length));
                }
            }
            foreach (var f in files)
            {
                job.Check(); job.Current = "Restoring   " + f.Target;
                if (LinkedParent(Path.GetDirectoryName(f.Target))) throw new IOException("Linked destination.");
                if (f.Before == null)
                {
                    if (File.Exists(f.Target)) { kept++; continue; }
                    Verified(f.Source, f.Target, f.Hash, job);
                }
                else
                {
                    var stage = f.Target + "." + Guid.NewGuid().ToString("N").Substring(0, 10) + ".new";
                    Verified(f.Source, stage, f.Hash, job);
                    try
                    {
                        if (FileDigest(f.Target, job) != f.Before) throw new IOException("Destination changed during restore: " + f.Target);
                        job.Check(); File.Replace(stage, f.Target, null);
                    }
                    finally { if (File.Exists(stage)) File.Delete(stage); }
                }
                restored++;
            }
            return restored + " restored   ·   " + kept + " kept" + (safety == null ? "" : "\nSafety copy: " + safety);
        }
        catch (Exception e) { throw new IOException("Stopped after " + restored + " files. " + e.Message + (safety == null ? "" : "\nSafety folder: " + safety)); }
    }
    static void ReviewRestore(Window owner, string root, Dictionary<string, string> map, string prefix, string target)
    {
        var files = RestorePlan(root, map, prefix, target);
        StackPanel b, a; var d = Sheet("Safe restore", out b, out a); d.Owner = owner;
        int existing = files.Count(f => File.Exists(f.Target));
        Note(b, files.Count + " files   ·   " + existing + " already exist", true);
        Note(b, "Review the exact destinations. Close games and apps. Restore only trusted backups.");
        b.Children.Add(new ListBox { ItemsSource = files.Select(x => x.Target), Height = 190, Background = Paint("F4F7FF"), Foreground = Paint("19243F") });
        Note(b, "Existing files are kept by default. Replace first creates an independent, verified safety copy. If interrupted, files already restored remain in place.");
        Action<bool> run = replace =>
        {
            string folder = null;
            if (replace)
            {
                if (MessageBox.Show(d, "Choose a separate folder for the safety copy. After verification, replace existing files at the listed paths?", "Confirm replacement", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                folder = Pick(); if (folder == null) return;
            }
            d.Close();
            RunTool(owner, "Safe restore", job => RestoreWithSafety(root, files, folder, job).Split('\n').ToList());
        };
        Act(a, "Cancel", d.Close);
        if (existing > 0) Act(a, "Back up and replace", () => run(true));
        Act(a, existing > 0 ? "Keep existing" : "Restore", () => run(false), true);
        d.ShowDialog();
    }
}
