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
        var p = ReadProfile(file);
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
    // An empty profile cannot be backed up, scheduled or offered when a drive is connected.
    static string EmptyProfileWarning(Profile p)
    {
        return !NothingSelected(p) ? null : "Nothing is selected on the Backup page, so " + p.Name + " will not back up any files.\n\nTo fix this, select folders or files on the Backup page first.\n\nSave the empty profile anyway?";
    }
    static bool AllowEmpty(Window owner, Profile p)
    {
        string warning = EmptyProfileWarning(p);
        return warning == null || MessageBox.Show(owner, warning, "Nothing selected", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
    }
    static void Profiles()
    {
        StackPanel b, a; var d = Sheet("My profiles", out b, out a);
        Title(b, "Save current selection", HelpProfile); Note(b, "Includes folders, individual selections, app filters and destination. Saving a new profile keeps previous profiles.");
        var name = new TextBox { Background = Paint("F4F7FF"), Foreground = Paint("19243F"), CaretBrush = Paint("19243F"), Padding = new Thickness(10), Margin = new Thickness(2, 6, 2, 10), MaxLength = 64 }; b.Children.Add(name);
        Act(b, "Save as new profile", () =>
        {
            string n = name.Text.Trim(); if (n == "") throw new Exception("Enter a profile name.");
            if (!AllowEmpty(d, CurrentProfile(n))) return;
            SaveNamed(n); d.Close();
        }, true);
        Note(b, "Manage saved profiles", true); Note(b, "To edit sources, load a profile, change your selection, then choose Update from current list. Right-click a source to remove it from the list."); ManageProfiles(d, b);
        Act(a, "Close", d.Close); d.ShowDialog();
    }
}
