using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using F = System.Windows.Forms;
partial class Savepunkt
{
    static string Verified(string f, string to, string expected, Job job = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(to));
        string tmp = to + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";
        bool mine = false;
        try
        {
            string hash;
            using (var input = File.OpenRead(f))
            using (var output = new FileStream(tmp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                mine = true; if (job == null) input.CopyTo(output); else job.Transfer(input, output); output.Flush(true); input.Position = output.Position = 0;
                hash = job == null ? Hash(input) : job.Digest(input, true);
                if ((expected != null && expected != hash) || hash != (job == null ? Hash(output) : job.Digest(output, true))) throw new Exception("Checksum mismatch");
            }
            if (job != null) job.Check(); File.SetLastWriteTimeUtc(tmp, File.GetLastWriteTimeUtc(f)); File.Move(tmp, to); mine = false; return hash;
        }
        finally { if (mine) File.Delete(tmp); }
    }
    static string Hash(Stream s) { using (var h = SHA256.Create()) return Convert.ToBase64String(h.ComputeHash(s)); }
    static string Copy(string target, string[] src, Action<string> status, bool fromUI = false, Plan plan = null, Job job = null)
    {
        if (LinkedParent(target) || src.Any(p => LinkedParent(p))) throw new Exception("Choose folders without links.");
        if (src.Any(p => Under(target, p))) throw new Exception("Choose a destination outside the source folders.");
        var log = new List<string>();
        if (plan == null && src.Any(x => filters.Keys.Any(y => Under(y, x) && !string.Equals(x, y, StringComparison.OrdinalIgnoreCase)))) throw new Exception("A folder includes a filtered app profile. Deselect its parent folder.");
        if (plan != null) log.AddRange(plan.Errors);
        var files = plan != null ? plan.Files : src.Where(p => !src.Any(q => !string.Equals(p, q, StringComparison.OrdinalIgnoreCase) && Under(p, q))).SelectMany(p => fromUI ? Sources(p, log) : RawFiles(p, log)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (files.Length == 0) throw new Exception("No readable files found. Check the folders and permissions.");
        var root = Path.Combine(target, "Savepunkt-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6));
        Directory.CreateDirectory(root);
        if (job != null) job.Root = root;
        var baseline = new Baseline(target); var index = new List<string>(); int ok = 0, i = 0;
        foreach (var f in files)
        {
            if (job != null) { job.Index = i + 1; job.Current = f; if (job.Cancel) break; }
            if (i++ % 25 == 0) status("Copying and verifying  ·  " + i + " / " + files.Length);
            try
            {
                if (LinkedParent(Path.GetDirectoryName(f)) || Link(f)) throw new Exception("Skipped link");
                var to = Path.Combine(root, f.Substring(0, 1), f.Substring(3));
                if (job != null) { job.Check(); if (new FileInfo(f).Length != plan.Lengths[f]) throw new IOException("File size changed after preview"); }
                var hash = baseline.Reuse(f, to, to.Substring(root.Length + 1), job) ?? Verified(f, to, null, job);
                if (job != null) job.VerifiedBytes += plan.Lengths[f];
                index.Add(hash + "\t" + to.Substring(root.Length + 1)); ok++;
            }
            catch (OperationCanceledException) { break; }
            catch (Exception e) { log.Add(f + "  " + e.Message); }
        }
        File.WriteAllLines(Path.Combine(root, "Savepunkt.tsv"), index);
        File.WriteAllLines(Path.Combine(root, "Folders.tsv"), Folders().Select(x => x.Key + "\t" + x.Value));
        File.WriteAllLines(Path.Combine(root, "Applications.txt"), Inventory(), System.Text.Encoding.UTF8);
        string report = (job != null && job.Cancel ? "Canceled · " : "") + ok + " of " + files.Length + " files verified. Errors or skipped items: " + log.Count;
        File.WriteAllLines(Path.Combine(root, "Report.txt"), new[] { report, "Reused via hard links: " + baseline.Reused, "Selected folders:" }.Concat(src).Concat(new[] { "Errors or skipped items:" }).Concat(log));
        return report + "\n" + root;
    }
    class Job
    {
        public System.Threading.ManualResetEventSlim Gate = new System.Threading.ManualResetEventSlim(true);
        public volatile bool Cancel;
        public long Done, VerifiedBytes;
        public int Index;
        public volatile string Current = "Preparing…";
        public string Root;
        public void Check() { Gate.Wait(); if (Cancel) throw new OperationCanceledException(); }
        public void Stop() { Cancel = true; Gate.Set(); }
        public string Digest(Stream stream, bool count)
        {
            var buffer = new byte[262144];
            using (var sha = SHA256.Create())
            {
                int n; while ((n = stream.Read(buffer, 0, buffer.Length)) > 0) { Check(); sha.TransformBlock(buffer, 0, n, buffer, 0); if (count) System.Threading.Interlocked.Add(ref Done, n); }
                sha.TransformFinalBlock(buffer, 0, 0); return Convert.ToBase64String(sha.Hash);
            }
        }
        public void Transfer(Stream input, Stream output)
        {
            var buffer = new byte[262144]; int n;
            while ((n = input.Read(buffer, 0, buffer.Length)) > 0) { Check(); output.Write(buffer, 0, n); System.Threading.Interlocked.Add(ref Done, n); }
            Check();
        }
    }
}
