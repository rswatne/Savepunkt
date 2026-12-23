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
    class Plan
    {
        public string[] Roots, Files;
        public long Total;
        public Dictionary<string, long> Sizes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, long> Lengths = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        public List<string> Errors = new List<string>();
        public string Apps;
    }
    static Plan Prepare(string[] src)
    {
        var plan = new Plan { Roots = src }; var omit = Patterns(prefs.Exclude);
        if (src.Any(x => filters.Keys.Any(y => Under(y, x) && !string.Equals(x, y, StringComparison.OrdinalIgnoreCase)))) throw new Exception("A folder contains a filtered selection. Deselect its parent or load another profile.");
        foreach (var p in src)
        {
            long size = 0;
            if (!Available(p) || LinkedParent(p)) { plan.Errors.Add("Unavailable or linked folder · " + p); continue; }
            if (projectRoots.Contains(p)) filters[p] = Projects(p, plan.Errors); if (specialRoots.Contains(p)) filters[p] = AlternativeFiles(p, plan.Errors);
            foreach (var file in Sources(p, plan.Errors)) try
                {
                    if (omit.Any(rule => rule.IsMatch(file))) continue;
                    if (LinkedParent(Path.GetDirectoryName(file)) || Link(file)) throw new Exception("Link");
                    long n = new FileInfo(file).Length; size += n;
                    if (!plan.Lengths.ContainsKey(file)) { plan.Lengths[file] = n; plan.Total += n; }
                }
                catch (Exception e) { plan.Errors.Add(file + " · " + e.Message); }
            plan.Sizes[p] = size;
        }
        plan.Files = plan.Lengths.Keys.ToArray(); plan.Apps = Running(src); return plan;
    }
    static string Running(string[] paths)
    {
        var found = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var keys = new string[] { "bambu", "freecad", "gibbs", "fancontrol", "lghub", "afterburner", "rtss", "steam", "chrome", "msedge", "blender", "openscad", "code", "studio64", "devenv", "losslessscaling", "pxplay", "codex", "qbittorrent", "consolepc", "doom", "thegreatcircle" };
            var all = string.Join("|", paths).ToLowerInvariant().Replace(" ", "");
            foreach (var proc in System.Diagnostics.Process.GetProcesses()) using (proc) try
                    {
                        string name = proc.ProcessName, token = name.ToLowerInvariant().Replace(" ", "");
                        if (keys.Any(k => token.StartsWith(k) && (all.Contains(k) || (k == "msedge" && all.Contains("edge")) || (k == "rtss" && all.Contains("rivatuner")) || (k == "studio64" && all.Contains("androidstudio")) || (k == "devenv" && all.Contains("visualstudio")))) || (token.Length >= 5 && all.Contains(token))) found.Add(name);
                    }
                    catch { }
            return found.Count == 0 ? "No known matches. Close games and apps before starting." : "Possible matches · " + string.Join(", ", found) + ". Close these before copying.";
        }
        catch { return "Could not check running apps."; }
    }
    static string Problem(Plan plan, string path)
    {
        if (plan.Files.Length == 0) return "No accessible files selected.";
        if (string.IsNullOrEmpty(path) || !Directory.Exists(path)) return "Select an available destination.";
        if (path.Length < 3 || path[1] != ':') return "Choose a local or mapped drive.";
        if (plan.Roots.Any(p => Under(path, p))) return "Destination is inside a source folder.";
        if (LinkedParent(path)) return "Choose a destination without links.";
        long free = Free(path); if (free < 0) return "Cannot check available space.";
        if (free < plan.Total + 1048576L + plan.Files.LongLength * 4096L) return "Insufficient space including room for the index and report.";
        return "";
    }
}
