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
    static Dictionary<string, string> Index(string root)
    {
        if (LinkedParent(root) || Link(Path.Combine(root, "Savepunkt.tsv"))) throw new Exception("Invalid backup folder.");
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in File.ReadLines(Path.Combine(root, "Savepunkt.tsv")))
        {
            var a = line.Split('\t');
            if (a.Length != 2 || a[1].Length < 3 || a[1][1] != '\\' || !char.IsLetter(a[1][0]) || a[1].Contains(":") || a[1].Contains("/") || a[1].Split('\\').Any(x => x == "" || x.EndsWith(".") || x.EndsWith(" ")) || Convert.FromBase64String(a[0]).Length != 32) throw new Exception("Invalid backup index.");
            files.Add(a[1], a[0]);
        }
        return files;
    }
    static string Restore(string root, string target, Dictionary<string, string> files, string prefix)
    {
        if (Under(target, root) || Under(root, target) || LinkedParent(target)) throw new Exception("Choose a separate destination without links.");
        int ok = 0, skip = 0, bad = 0; string first = "";
        foreach (var pair in files)
        {
            if (!pair.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
            try
            {
                var src = Path.Combine(root, pair.Key); var to = Path.Combine(target, pair.Key.Substring(prefix.Length));
                if (!Under(Path.GetFullPath(to), target) || !Under(Path.GetFullPath(src), root) || LinkedParent(Path.GetDirectoryName(src)) || Link(src) || LinkedParent(Path.GetDirectoryName(to))) throw new Exception("Invalid path or link.");
                if (File.Exists(to)) { skip++; continue; }
                Verified(src, to, pair.Value); ok++;
            }
            catch (Exception e) { if (bad++ == 0) first = "\n" + pair.Key + " · " + e.Message; }
        }
        return ok + " restored · " + skip + " existing files kept · " + bad + " errors" + first;
    }
    static async void Recover()
    {
        if (MessageBox.Show("Select a Savepunkt backup folder containing Savepunkt.tsv. Next, choose where to restore the files.", "Restore", MessageBoxButton.OKCancel) != MessageBoxResult.OK) return;
        var root = Pick(); if (root == null) return;
        var panel = Get<Grid>("Main"); panel.IsEnabled = false;
        try
        {
            var files = await Task.Run(() => Index(root));
            if (files.Count == 0) throw new Exception("No verified files in this backup.");
            string prefix = "";
            var choice = MessageBox.Show(files.Count + " files. Restore just one subfolder?\n\nYes – select a folder inside the backup.\nNo – restore the entire backup including drive folders.", "Choose contents", MessageBoxButton.YesNoCancel);
            if (choice == MessageBoxResult.Cancel) return;
            if (choice == MessageBoxResult.Yes)
            {
                var sub = Pick(); if (sub == null) return;
                if (!Under(sub, root) || sub.Length <= root.Length) throw new Exception("Select a subfolder inside the backup.");
                prefix = sub.Substring(root.Length + 1) + "\\";
            }
            var keys = files.Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (keys.Length == 0) throw new Exception("No files in the selected folder.");
            MessageBox.Show("Select a destination for " + keys.Length + " files. You can use the original game folder or an empty folder.");
            var target = Pick(); if (target == null) return;
            if (MessageBox.Show(keys.Length + " files to " + target + "\n\n" + string.Join("\n", keys.Take(5).Select(k => k.Substring(prefix.Length))) + "\n\nExisting files will be kept. Continue?", "Restore from a trusted backup", MessageBoxButton.OKCancel) != MessageBoxResult.OK) return;
            Say("Verifying and restoring…");
            var result = await Task.Run(() => Restore(root, target, files, prefix)); Say(result.Split('\n')[0]); MessageBox.Show(result);
        }
        catch (Exception e) { Say("Could not restore. " + e.Message); }
        finally { panel.IsEnabled = true; }
    }

    static Dictionary<string, string> Folders()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return new Dictionary<string, string>{
 {"X86",Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)},{"Home",home},{"Local",Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)},
 {"Low",home+@"\AppData\LocalLow"},{"Roaming",Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)},
 {"Documents",Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)},
 {"Public",Environment.GetFolderPath(Environment.SpecialFolder.CommonDocuments)},
 {"Desktop",Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)},
 {"Data",Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)},
 {"Steam",Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)+@"\Steam\userdata"}};
    }
    static string Original(string key) { return key.Insert(1, ":"); }
    static Dictionary<string, string> OldFolders(string root, IEnumerable<string> keys)
    {
        var old = new Dictionary<string, string>();
        var path = Path.Combine(root, "Folders.tsv"); if (!File.Exists(path)) path = Path.Combine(root, "Mapper.tsv");
        if (File.Exists(path))
        {
            if (Link(path)) throw new Exception("Invalid folder map.");
            foreach (var line in File.ReadLines(path)) { var a = line.Split('\t'); if (a.Length == 2 && a[1].Length > 3) old[a[0]] = a[1]; }
        }
        else
        {
            var users = keys.Select(k => k.Split('\\')).Where(a => a.Length >= 4 && a[1].Equals("Users", StringComparison.OrdinalIgnoreCase) && !a[2].Equals("Public", StringComparison.OrdinalIgnoreCase)).Select(a => a[0] + @":\Users\" + a[2]).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (users.Length == 1)
            {
                var h = users[0]; old["Home"] = h; old["Documents"] = h + @"\Documents"; old["Desktop"] = h + @"\Desktop";
                old["Roaming"] = h + @"\AppData\Roaming"; old["Low"] = h + @"\AppData\LocalLow"; old["Local"] = h + @"\AppData\Local";
            }
            old["Public"] = @"C:\Users\Public\Documents"; old["Data"] = @"C:\ProgramData"; old["Steam"] = @"C:\Program Files (x86)\Steam\userdata";
        }
        return old;
    }
    static string Destination(string key, Dictionary<string, string> old, Dictionary<string, string> now)
    {
        var f = Original(key);
        foreach (var kv in old.OrderByDescending(x => x.Value.Length))
        {
            string basePath;
            if (!now.TryGetValue(kv.Key, out basePath) || string.IsNullOrEmpty(basePath) || !Under(f, kv.Value) || f.Length <= kv.Value.Length + 1) continue;
            var sub = f.Substring(kv.Value.Length + 1);
            if (kv.Key == "X86") return null;
            if (kv.Key == "Data" && !sub.StartsWith(@"Steam\", StringComparison.OrdinalIgnoreCase)) return null;
            var dst = Path.GetFullPath(Path.Combine(basePath, sub));
            if (!Under(dst, basePath) || dst.IndexOf(@"\Microsoft\Windows\Start Menu\", StringComparison.OrdinalIgnoreCase) >= 0 || dst.IndexOf(@"\Startup\", StringComparison.OrdinalIgnoreCase) >= 0) return null;
            return dst;
        }
        return null;
    }
    class Entry { public string Key, To; }
    static string Rebuild(string root, Dictionary<string, string> files, List<Entry> plan)
    {
        int ok = 0, skip = 0, bad = 0; string first = "";
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in plan)
        {
            try
            {
                var src = Path.Combine(root, item.Key); var to = item.To;
                if (to == null || Under(to, root) || !Under(Path.GetFullPath(src), root) || LinkedParent(Path.GetDirectoryName(src)) || Link(src) || LinkedParent(Path.GetDirectoryName(to))) throw new Exception("Invalid path or link.");
                if (File.Exists(to) || !used.Add(to)) { skip++; continue; }
                Verified(src, to, files[item.Key]); ok++;
            }
            catch (Exception e) { bad++; if (first == "") first = "\n" + item.Key + " · " + e.Message; }
        }
        return ok + " restored · " + skip + " existing or overlapping files kept · " + bad + " errors" + first;
    }
    static async void Reinstall()
    {

        MessageBox.Show("Choose a trusted Savepunkt backup containing Savepunkt.tsv. You can review the destinations before any files are written.", "Windows migration");
        var root = Pick(); if (root == null) return;
        var panel = Get<Grid>("Main"); panel.IsEnabled = false;
        try
        {
            Say("Reading backup…");
            var files = await Task.Run(() => Index(root)); var old = OldFolders(root, files.Keys); var now = Folders();
            var plan = await Task.Run(() => files.Keys.Select(k => new Entry { Key = k, To = Destination(k, old, now) }).ToList());
            var dialog = (Window)ReadWindow("Restore"); dialog.Owner = w; DialogTheme(dialog);
            var list = (StackPanel)dialog.FindName("Choices"); var choices = new List<CheckBox>();
            int omitted = plan.Count(x => x.To == null);
            foreach (var group in plan.Where(x => x.To != null).GroupBy(x => Path.GetDirectoryName(x.To), StringComparer.OrdinalIgnoreCase).OrderBy(g => g.Key))
            {
                var c = new CheckBox { Tag = group.ToList(), IsChecked = true, Foreground = Paint("19243F"), Margin = new Thickness(6, 8, 6, 8), Content = new TextBlock { Text = group.Key + "   ·   " + group.Count() + " files\nFrom " + Path.GetDirectoryName(Original(group.First().Key)), TextWrapping = TextWrapping.Wrap } };
                list.Children.Add(c); choices.Add(c);
            }
        ((TextBlock)dialog.FindName("Summary")).Text = choices.Count + " destination folders. " + omitted + " files have no automatic destination. Use Restore files to extract them manually.";
            ((Button)dialog.FindName("Toggle")).Click += (s, e) => { bool on = !choices.All(c => c.IsChecked == true); foreach (var c in choices) c.IsChecked = on; };
            ((Button)dialog.FindName("Go")).Click += (s, e) => { if (choices.Any(c => c.IsChecked == true)) dialog.DialogResult = true; };
            if (dialog.ShowDialog() != true) { Say("No files written."); return; }
            var selected = choices.Where(c => c.IsChecked == true).SelectMany(c => (List<Entry>)c.Tag).ToList();
            Say("Restoring and verifying " + selected.Count + " files…");
            var result = await Task.Run(() => Rebuild(root, files, selected)); Say(result.Split('\n')[0]); MessageBox.Show(result + "\n" + (files.Count - selected.Count) + " files outside the selection.", "Windows migration");
        }
        catch (Exception e) { Say(e.Message); }
        finally { panel.IsEnabled = true; }
    }
}
