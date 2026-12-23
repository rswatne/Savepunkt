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
    static bool LinkedParent(string p)
    {
        for (var d = new DirectoryInfo(p); d != null; d = d.Parent) if (d.Exists && Link(d.FullName)) return true;
        return false;
    }


    static bool Under(string a, string b) { return (a.TrimEnd('\\') + "\\").StartsWith(b.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase); }
    static bool Link(string p) { return (File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0; }
    static IEnumerable<string> Walk(string p, List<string> errors, bool scan, System.Threading.CancellationToken token = default(System.Threading.CancellationToken))
    {
        string[] entries;
        try { if (Link(p)) { errors.Add(p + " (link)"); yield break; } entries = Directory.GetFileSystemEntries(p); }
        catch (Exception e) { errors.Add(p + " " + e.Message); yield break; }
        foreach (var f in entries)
        {
            token.ThrowIfCancellationRequested();
            bool dir;
            try { if (Link(f)) { errors.Add(f + " (link)"); continue; } dir = Directory.Exists(f); }
            catch (Exception e) { errors.Add(f + " " + e.Message); continue; }
            if (!dir) { yield return f; continue; }
            if (scan && new[] { "cache", "temp", "code cache", "gpucache", "node_modules", "crashdumps", "webcache" }.Contains(Path.GetFileName(f).ToLowerInvariant())) continue;
            foreach (var x in Walk(f, errors, scan, token)) yield return x;
        }
    }
    static long Free(string path)
    {
        try
        {
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path)) return -1;
            long free, total, raw; if (GetDiskFreeSpaceEx(path, out free, out total, out raw)) return free;
        }
        catch { }
        return -1;
    }
    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    static extern bool GetDiskFreeSpaceEx(string path, out long free, out long total, out long raw);
    static string Space(string p) { long n = Free(p); return n < 0 ? "Destination or available space unavailable." : SizeText(n) + " free"; }
}
