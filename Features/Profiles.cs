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
    static void SaveProfile(string name, string file) { WriteLocal(file, Json().Serialize(CurrentProfile(name))); }
    static Profile CurrentProfile(string name)
    {
        var p = new Profile { Name = name, Target = dest, ProjectRoots = projectRoots.ToArray(), SpecialRoots = specialRoots.ToArray(), Paths = dirs.ToArray(), DirectFiles = directFiles.ToArray(), Rules = picks.rules, Filters = filters, Labels = Items().ToDictionary(c => (string)c.Tag, c => c.Content.ToString()) };
        return p;
    }
    static void Remember() { try { SaveProfile(activeName, "session.json"); } catch (Exception ex) { Say("Could not save selection. " + ex.Message); } }
    static void ApplyProfile(string file)
    {
        var p = Json().Deserialize<Profile>(File.ReadAllText(file));
        if (p == null || p.Paths == null || p.Rules == null || p.Filters == null || p.Labels == null || p.Paths.Any(x => x.Length < 4 || x[1] != ':' || Path.GetFullPath(x) != x) || p.Filters.Any(kv => kv.Value.Any(f => !Under(Path.GetFullPath(f), kv.Key) || f != Path.GetFullPath(f)))) throw new Exception("Invalid profile.");
        loading = true;
        try
        {
            Get<TextBox>("Filter").Clear(); Get<StackPanel>("Rows").Children.Clear(); dirs.Clear(); directFiles = new HashSet<string>((p.DirectFiles ?? new string[0]).Where(x => p.Paths.Contains(x, CI)), CI); pendingSizes.Clear(); openTrees.Clear();
            picks = new Picks(); foreach (var rule in p.Rules) picks.rules[rule.Key] = rule.Value;
            filters = new Dictionary<string, string[]>(p.Filters, StringComparer.OrdinalIgnoreCase);
            specialRoots = new HashSet<string>(p.SpecialRoots ?? new string[0], StringComparer.OrdinalIgnoreCase); projectRoots = new HashSet<string>(p.ProjectRoots ?? new string[0], StringComparer.OrdinalIgnoreCase); activeName = p.Name == "Siste utvalg" ? "Last selection" : p.Name; dest = p.Target; ShowTarget();
            int missing = 0;
            foreach (var path in p.Paths)
            {
                Add(path, false); var row = Items().Last(); string label; if (p.Labels.TryGetValue(path, out label))
                {
                    if (label.Contains("programprofil") || label.Contains("profilfiler")) label = Path.GetFileName(path) + " · app profile";
                    if (label.StartsWith("CAD og 3D")) label = "CAD and 3D";
                    if (label.StartsWith("Spill-ID ")) label = Label(path);
                    row.Content = label;
                }
                if (!Available(path)) { missing++; row.Content = label + "  ·  unavailable"; }
            }
            Say(activeName + "   ·   " + missing + " unavailable folders. Refresh the app selection for new profile files.");
        }
        finally { loading = false; Count(); }
    }
    static void ShowTarget() { Get<TextBlock>("PathLabel").Text = dest == null ? "No destination selected" : dest + (Directory.Exists(dest) ? "" : "  ·  unavailable"); }
    static string[] Saved()
    {
        return Directory.Exists(store) ? Directory.GetFiles(store, "profil-*.json").OrderByDescending(File.GetLastWriteTimeUtc).ToArray() : new string[0];
    }
    static void Profiles()
    {
        StackPanel b, a; var d = Sheet("My profiles", out b, out a);
        Note(b, "Save current selection", true); Note(b, "Includes folders, individual selections, app filters and destination. Saving a new profile keeps previous profiles.");
        var name = new TextBox { Padding = new Thickness(10), Margin = new Thickness(2, 6, 2, 10), MaxLength = 64 }; b.Children.Add(name);
        Act(b, "Save as new profile", () =>
        {
            string n = name.Text.Trim(); if (n == "") throw new Exception("Enter a profile name.");
            SaveProfile(n, "profil-" + Guid.NewGuid().ToString("N") + ".json"); activeName = n; Remember(); Say("Profile saved · " + n); d.Close();
        }, true);
        Note(b, "Load saved selection", true);
        var files = Saved(); if (files.Length == 0) Note(b, "No named profiles yet. Your last selection is saved when you close the app.");
        foreach (var file in files) try
            {
                var p = Json().Deserialize<Profile>(File.ReadAllText(file));
                Act(b, p.Name + "    ·    " + p.Paths.Length + " sources in list    ·    " + File.GetLastWriteTime(file).ToString("dd.MM.yyyy HH:mm"), () =>
                {
                    if (MessageBox.Show("Replace the current selection with " + p.Name + "?", "Load profile", MessageBoxButton.OKCancel) == MessageBoxResult.OK) { ApplyProfile(file); d.Close(); }
                });
            }
            catch { Note(b, "Could not read " + Path.GetFileName(file)); }
        Act(a, "Close", d.Close); d.ShowDialog();
    }
}
