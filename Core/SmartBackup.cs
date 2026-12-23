using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using F = System.Windows.Forms;
partial class Savepunkt
{
    static string SafePayload(string folder, string key)
    {
        var file = Path.GetFullPath(Path.Combine(folder, key));
        if (!Under(file, folder) || LinkedParent(Path.GetDirectoryName(file)) || Link(file)) throw new IOException("Unsafe path or link.");
        return file;
    }
    static string[] Backups(string target)
    {
        if (string.IsNullOrEmpty(target) || !Directory.Exists(target) || LinkedParent(target)) return new string[0];
        return Directory.GetDirectories(target, "Savepunkt-*").Where(x => Regex.IsMatch(Path.GetFileName(x), @"^Savepunkt-\d{8}-\d{6}-[a-f0-9]{6}$") && !Link(x) && File.Exists(Path.Combine(x, "Savepunkt.tsv"))).OrderByDescending(x => x, CI).ToArray();
    }
    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    static extern bool CreateHardLink(string path, string existing, IntPtr reserved);
    class Baseline
    {
        public string Root;
        public Dictionary<string, string> Map;
        public int Reused;
        public Baseline(string target)
        {
            if (!prefs.Smart) return;
            try
            {
                if (new DriveInfo(Path.GetPathRoot(target)).DriveFormat != "NTFS") return;
                foreach (string dir in Backups(target))
                {
                    try { var data = Index(dir); if (data.Count > 0) { Root = dir; Map = data; break; } } catch { }
                }
            }
            catch { }
        }
        public string Reuse(string source, string to, string key, Job job)
        {
            string hash;
            if (Map == null || !Map.TryGetValue(key, out hash)) return null;
            try
            {
                string old = SafePayload(Root, key);
                if (File.GetLastWriteTimeUtc(source) != File.GetLastWriteTimeUtc(old)) return null;
                using (var input = File.OpenRead(source))
                using (var prior = File.OpenRead(old))
                {
                    if (input.Length != prior.Length) return null;
                    if ((job == null ? Hash(input) : job.Digest(input, false)) != hash || (job == null ? Hash(prior) : job.Digest(prior, false)) != hash) return null;
                    if (job != null) job.Check();
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    if (!CreateHardLink(to, old, IntPtr.Zero)) return null;
                    Reused++;
                    if (job != null) System.Threading.Interlocked.Add(ref job.Done, input.Length * 3);
                    return hash;
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }
    }
}
