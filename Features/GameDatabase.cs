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
    static Dictionary<string, string> titles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    static void LoadDb(string home, string docs, string roaming, string local)
    {
        var paths = new Dictionary<string, string> { { "<home>", home }, { "<winDocuments>", docs }, { "<winAppData>", roaming }, { "<winLocalAppData>", local }, { "<winLocalAppDataLow>", home + @"\AppData\LocalLow" } };
        foreach (var line in Resource("db").Split('\n'))
        {
            var a = line.TrimEnd('\r').Split('\t'); if (a.Length != 2) continue;
            string k = a[0]; int slash = k.IndexOf('/');
            if (slash > 0) k = Path.Combine(paths[k.Substring(0, slash)], k.Substring(slash + 1).Replace('/', '\\'));
            if (!titles.ContainsKey(k)) titles[k] = a[1];
            else if (titles[k] != a[1]) titles[k] = "Multiple games";
        }
    }
    static string Label(string p)
    {
        string title;
        if (known.TryGetValue(p, out title) || titles.TryGetValue(p, out title)) return title;
        var name = Path.GetFileName(p);
        var id = name.Equals("remote", StringComparison.OrdinalIgnoreCase) ? Path.GetFileName(Path.GetDirectoryName(p)) : name;
        if (Number(id)) return titles.TryGetValue(id, out title) ? title + " · " + id : "Game ID " + id;
        return name;
    }
    static Dictionary<string, string> known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    static string[] Locations(string roaming, string pub, string data, string steam)
    {
        known.Clear();
        known[roaming + @"\Goldberg SteamEmu Saves"] = "Goldberg";
        known[roaming + @"\GSE Saves"] = "GSE";
        known[roaming + @"\Goldberg UplayEmu Saves"] = "Goldberg Uplay";
        known[roaming + @"\FLT"] = "FLT";
        known[pub + @"\Steam\CODEX"] = "CODEX";
        known[pub + @"\Steam\RUNE"] = "RUNE";
        known[pub + @"\EMPRESS"] = "EMPRESS";
        known[pub + @"\OnlineFix"] = "OnlineFix";
        known[pub + @"\uPlay\CODEX\Saves"] = "CODEX · Ubisoft";
        known[data + @"\Steam\RLD!"] = "RELOADED";
        known[steam] = "Steam";
        return known.Keys.ToArray();
    }
    const string VodkaLabel = "GTA VI · VODKA";
    static string[] WithVodka(string[] roots, string roaming)
    {
        var saves = Path.Combine(roaming, @"app.skuza.vodka\data\7952987A\saves");
        known[saves] = VodkaLabel;
        return roots.Concat(new[] { saves }).Distinct(CI).ToArray();
    }
    static bool VodkaArchive(string path)
    {
        if (!Path.GetFileName(path).StartsWith("saves-backup-", StringComparison.OrdinalIgnoreCase)) return false;
        string label;
        var parent = Path.GetDirectoryName(path);
        return parent != null && known.TryGetValue(Path.Combine(parent, "saves"), out label) && label == VodkaLabel;
    }
    static bool Number(string n) { return n.Length > 0 && n.All(char.IsDigit); }
    static HashSet<string> markers = new HashSet<string>(new[] { "saves", "savegames", "saved games", "savedata", "savegame", "save", "save data", "3DMGAME", "win64_save", "GSE Saves", "Goldberg SteamEmu Saves" }, StringComparer.OrdinalIgnoreCase);
    static HashSet<string> extensions = new HashSet<string>(new[] { ".sav", ".save", ".rpgsave", ".ess", ".sl2", ".lsv", ".fos", ".sgm" }, StringComparer.OrdinalIgnoreCase);
    static void Search(string p, string root, HashSet<string> hits, List<string> errors)
    {
        try
        {
            if (VodkaArchive(p)) return;
            if (Link(p)) { errors.Add(p); return; }
            string label;
            if (known.TryGetValue(p, out label))
            {
                if (label == VodkaLabel)
                {
                    if (!LinkedParent(p)) hits.Add(p);
                    return;
                }
                if (label != "Steam")
                {
                    hits.Add(p);
                    foreach (var game in Directory.GetDirectories(p)) if (Number(Path.GetFileName(game)) && !Link(game)) hits.Add(game);
                    return;
                }
                foreach (var user in Directory.GetDirectories(p))
                {
                    if (!Number(Path.GetFileName(user)) || Link(user)) continue;
                    foreach (var game in Directory.GetDirectories(user))
                    {
                        var remote = Path.Combine(game, "remote");
                        if (Number(Path.GetFileName(game)) && Directory.Exists(remote) && !Link(game) && !Link(remote)) hits.Add(remote);
                    }
                }
                return;
            }
            var name = Path.GetFileName(p);
            if (markers.Contains(name) || (name.Equals("remote", StringComparison.OrdinalIgnoreCase) && Number(Path.GetFileName(Path.GetDirectoryName(p))))) { hits.Add(p); return; }
            if (new[] { "cache", "temp", "code cache", "gpucache", "node_modules", "crashdumps", "webcache" }.Contains(name.ToLowerInvariant())) return;
            if (p != root && Directory.EnumerateFiles(p).Any(f => extensions.Contains(Path.GetExtension(f)))) { hits.Add(p); return; }
            foreach (var sub in Directory.EnumerateDirectories(p)) Search(sub, root, hits, errors);
        }
        catch (Exception e) { errors.Add(p + " " + e.Message); }
    }
    static string[] Find(string[] roots, List<string> errors)
    {
        var hits = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in roots.Where(Directory.Exists)) Search(r, r, hits, errors);
        return hits.OrderByDescending(x => known.ContainsKey(x)).ThenBy(x => x).ToArray();
    }
    static bool SaveLocation(string path)
    {
        return known.ContainsKey(path) && known[path] != "Steam";
    }
    static string[] AlternativeFiles(string dir, List<string> log)
    {
        return Walk(dir, log, false).Where(AlternativeEligible).ToArray();
    }
    static bool AlternativeEligible(string f)
    {
        return Eligible(f) && !System.Text.RegularExpressions.Regex.IsMatch(f, @"(?i)\.(com|scr|iso|msi|zip|rar|7z|binpatch|asi|jar|vbs|js|sys|drv|patch)$");
    }
    static void SpecialSaves()
    {
        var errors = new List<string>();
        StackPanel body, footer; var d = Sheet("Cracked Games", out body, out footer);
        Note(body, "Possible save locations", true);
        Note(body, "Folder names are only clues. This list cannot determine how a game was installed. Review the files before backing up. Standard Steam folders are listed separately in Quick scan.");
        var choices = new List<CheckBox>();
        foreach (var root in known.Keys.Where(SaveLocation).OrderBy(x => known[x]))
        {
            try
            {
                if (!Directory.Exists(root) || LinkedParent(root)) continue;
                var folders = known[root] == VodkaLabel ? new[] { root } : Directory.GetDirectories(root).Where(x => !Link(x) && !new[] { "settings", "cache", "logs", "steam_settings" }.Contains(Path.GetFileName(x).ToLowerInvariant())).OrderBy(Label).ToArray();
                if (known[root] != VodkaLabel) Note(body, known[root], true);
                if (folders.Length == 0) folders = new[] { root };
                foreach (var folder in folders)
                {
                    var item = new CheckBox { Tag = folder, Content = new TextBlock { Text = Label(folder) + "\n" + folder, TextWrapping = TextWrapping.Wrap }, Margin = new Thickness(6, 7, 0, 7) };
                    choices.Add(item); body.Children.Add(item);
                }
            }
            catch (Exception ex) { errors.Add(ex.Message); }
        }
        if (choices.Count == 0) Note(body, "No matching folders were found.");
        var info = Note(body, errors.Count + " locations skipped. Use Show in the main list to inspect files.");
        var add = new Button { Content = "Add selected", Padding = new Thickness(16, 9, 16, 9), Background = Paint("5F50D4"), Foreground = System.Windows.Media.Brushes.White };
        Act(footer, "Cancel", d.Close); footer.Children.Add(add);
        bool busy = false; d.Closing += (s, e) => e.Cancel = busy;
        add.Click += async (s, e) =>
        {
            var selected = choices.Where(x => x.IsChecked == true).Select(x => (string)x.Tag).ToArray();
            if (selected.Length == 0) { info.Text = "Select at least one folder."; return; }
            if (selected.Any(path => Selected().Any(parent => Under(path, parent) && !path.Equals(parent, StringComparison.OrdinalIgnoreCase))))
            {
                info.Text = "Deselect the parent folder in the main list before adding a filtered game."; return;
            }
            busy = true; d.IsEnabled = false;
            try
            {
                var found = await Task.Run(() => selected.ToDictionary(path => path, path => AlternativeFiles(path, errors)));
                int count = 0;
                foreach (var pair in found)
                {
                    if (pair.Value.Length == 0) continue;
                    string path = pair.Key;
                    Add(path, false);
                    var row = Items().FirstOrDefault(x => path.Equals((string)x.Tag, StringComparison.OrdinalIgnoreCase)); if (row == null) continue;
                    filters[path] = pair.Value; specialRoots.Add(path); projectRoots.Remove(path); picks.Set(path, true);
                    QueueSize(row); row.Content = "Cracked Games · " + Label(path); if (openTrees.ContainsKey(row)) Details(row); count++;
                }
                Get<TextBox>("Filter").Clear(); SyncRows(); busy = false;
                if (count == 0) { info.Text = "No eligible files found."; return; }
                Say(count + " save folders added · " + (selected.Length - count) + " empty or unavailable · " + errors.Count + " skipped paths. Use Show to review files."); d.Close();
            }
            catch (Exception ex) { info.Text = ex.Message; }
            finally { busy = false; d.IsEnabled = true; }
        };
        d.ShowDialog();
    }

}
