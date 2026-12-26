using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

partial class Savepunkt
{
    static Profile ReadProfile(string file)
    {
        if (Link(file) || new FileInfo(file).Length > 64000000) throw new IOException("Unsupported profile file.");
        var p = Json().Deserialize<Profile>(File.ReadAllText(file));
        Func<string, bool> valid = x => !string.IsNullOrEmpty(x) && x.Length >= 4 && char.IsLetter(x[0]) && x[1] == ':' && x[2] == '\\' && Path.GetFullPath(x) == x;
        if (p == null || string.IsNullOrWhiteSpace(p.Name) || p.Paths == null || p.Rules == null || p.Filters == null || p.Labels == null ||
          p.Paths.Any(x => !valid(x)) || p.Paths.Distinct(CI).Count() != p.Paths.Length ||
          p.Filters.Any(k => !valid(k.Key) || k.Value == null || k.Value.Any(f => !valid(f) || !Under(f, k.Key))) ||
          p.Labels.Values.Any(x => x == null) || p.Rules.Keys.Any(x => !valid(x)) ||
          (p.Target != null && (p.Target.Length < 3 || p.Target[1] != ':' || p.Target[2] != '\\' || Path.GetFullPath(p.Target) != p.Target))) throw new IOException("Invalid profile.");
        p.Filters = new Dictionary<string, string[]>(p.Filters, CI);
        p.DirectFiles = p.DirectFiles ?? new string[0]; p.ProjectRoots = p.ProjectRoots ?? new string[0]; p.SpecialRoots = p.SpecialRoots ?? new string[0];
        if (p.DirectFiles.Concat(p.ProjectRoots).Concat(p.SpecialRoots).Any(x => !valid(x))) throw new IOException("Invalid source.");
        return p;
    }
    static void StoreProfile(Profile p, string path = null)
    {
        if (string.IsNullOrWhiteSpace(p.Name) || p.Name.Any(char.IsControl)) throw new Exception("Enter a valid name.");
        WriteLocal(path == null ? "profil-" + Guid.NewGuid().ToString("N") + ".json" : Path.GetFileName(path), Json().Serialize(p));
    }
    static void RemoveSource(CheckBox row)
    {
        string path = (string)row.Tag;
        if (MessageBox.Show("Remove this source from the current list?\n" + path + "\n\nNo files are deleted. Update the saved profile separately.", "Remove source", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        var prior = picks.Clone(); picks.Set(path, false);
        foreach (string child in dirs.Where(d => !CI.Equals(d, path) && Under(d, path))) picks.Replace(child, prior);
        dirs.Remove(path); filters.Remove(path); specialRoots.Remove(path); projectRoots.Remove(path); directFiles.Remove(path); openTrees.Remove(row);
        Get<StackPanel>("Rows").Children.Remove(row); SyncRows();
    }
    static void ManageProfiles(Window owner, Panel body)
    {
        var host = new StackPanel(); Action refresh = null;
        Act(body, "Import profile", () =>
        {
            var open = new Microsoft.Win32.OpenFileDialog { Filter = "Savepunkt profile|*.json" };
            if (open.ShowDialog(owner) != true) return;
            var item = ReadProfile(open.FileName); item.CoverFile = null; item.Favorite = false;
            if (MessageBox.Show(owner, "Import " + item.Name + " as a new profile?\n" + item.Paths.Length + " sources\n" + item.Target + "\nReview paths before use. No automatic rule will be imported.", "Import", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            StoreProfile(item); refresh();
        });
        body.Children.Add(host);
        refresh = () =>
        {
            host.Children.Clear(); var profiles = ProfileList(host);
            foreach (var pair in profiles)
            {
                var file = pair.Key; var p = pair.Value;
                var card = Card(host); var title = new TextBox { Text = p.Name, Background = Paint("F4F7FF"), Foreground = Paint("19243F"), CaretBrush = Paint("19243F"), MaxLength = 64, Padding = new Thickness(7) }; card.Children.Add(title);
                Note(card, p.Paths.Length + " listed   ·   " + (NothingSelected(p) ? "Nothing selected   ·   " : "") + (p.Target ?? "No destination"));
                var actions = new WrapPanel(); card.Children.Add(actions);
                Act(actions, "Load", () =>
                {
                    if (MessageBox.Show(owner, "Replace the current list with " + p.Name + "?", "Load profile", MessageBoxButton.OKCancel) == MessageBoxResult.OK) { ApplyProfile(file); owner.Close(); }
                }, true);
                Act(actions, "Rename", () => { p.Name = title.Text.Trim(); StoreProfile(p, file); refresh(); });
                Act(actions, p.Favorite ? "★ Unpin" : "☆ Favorite", () => { p.Favorite = !p.Favorite; StoreProfile(p, file); refresh(); });
                Act(actions, "Duplicate", () => { p.Name += " (copy)"; StoreProfile(p); refresh(); });
                Act(actions, "Update from current list", () =>
                {
                    if (!AllowEmpty(owner, CurrentProfile(p.Name))) return;
                    if (MessageBox.Show(owner, "Replace the saved selection and destination for " + p.Name + "? Its exit rule will be disabled.", "Update profile", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                    var changed = CurrentProfile(p.Name); changed.Favorite = p.Favorite; changed.CoverFile = p.CoverFile; ForgetRule(file); StoreProfile(changed, file); refresh();
                });
                Act(actions, "Export", () =>
                {
                    var save = new Microsoft.Win32.SaveFileDialog { Filter = "Savepunkt profile|*.json", FileName = "Savepunkt-profile.json" };
                    if (MessageBox.Show(owner, "This file includes unencrypted personal paths. Only share with trusted recipients.", "Export", MessageBoxButton.OKCancel) != MessageBoxResult.OK || save.ShowDialog(owner) != true) return;
                    using (var stream = new StreamWriter(new FileStream(save.FileName, FileMode.CreateNew, FileAccess.Write))) stream.Write(Json().Serialize(p));
                });
                Act(actions, "Delete", () =>
                {
                    if (MessageBox.Show(owner, "Delete the profile " + p.Name + " and its rule? Backups and source files remain.", "Delete profile", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                    CheckStorage(); ForgetRule(file); File.Delete(file); ForgetResults(file); refresh();
                });
            }
        }; refresh();
    }
    static List<KeyValuePair<string, Profile>> ProfileList(Panel host)
    {
        var list = new List<KeyValuePair<string, Profile>>();
        foreach (string file in Saved()) try { list.Add(new KeyValuePair<string, Profile>(file, ReadProfile(file))); } catch { Note(host, "Unreadable profile · " + Path.GetFileName(file)); }
        if (list.Count == 0) Note(host, "Save a named profile for each game in My profiles.");
        return list.OrderByDescending(x => x.Value.Favorite).ThenBy(x => x.Value.Name, CI).ToList();
    }
    static StackPanel Card(Panel parent)
    {
        var body = new StackPanel(); parent.Children.Add(new Border { Background = Paint("E3E6FE"), Padding = new Thickness(14), CornerRadius = new CornerRadius(15), Margin = new Thickness(2, 6, 2, 6), Child = body }); return body;
    }
}
