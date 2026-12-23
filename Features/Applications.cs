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
    static IEnumerable<string> Expand(string p, string[] parts, int pos, bool files, List<string> warnings)
    {
        if (pos == parts.Length) { yield return p; yield break; }
        string pattern = parts[pos]; bool last = pos == parts.Length - 1;
        string[] hits;
        try
        {
            if (!Directory.Exists(p) || Link(p)) yield break;
            if (pattern == "**") hits = Directory.GetDirectories(p);
            else if (last && files) hits = Directory.GetFiles(p, pattern);
            else hits = Directory.GetDirectories(p, pattern);
        }
        catch (Exception e) { warnings.Add(e.Message); yield break; }
        if (pattern == "**")
        {
            if (last) { foreach (var x in Walk(p, warnings, false)) yield return x; yield break; }
            foreach (var x in Expand(p, parts, pos + 1, files, warnings)) yield return x;
        }
        foreach (var item in hits)
        {
            try { if (Link(item)) continue; } catch (Exception e) { warnings.Add(e.Message); continue; }
            foreach (var x in Expand(item, parts, pattern == "**" ? pos : pos + 1, files, warnings)) yield return x;
        }
    }
    static bool Eligible(string path)
    {
        return !System.Text.RegularExpressions.Regex.IsMatch(path, @"(?i)(\\(cache|temp|logs?|certs|licensedata|cookies|secrets?|tokens?|credentials|\.system)\\|password|passwd|auth_token|access.token|private.key|api.key|license\.json|session\.json|\.(exe|dll|pfx|key|pem|crt|log|tmp|bat|cmd|lnk|ps1)$)");
    }
    class Config { public string Category, Title, Path; public string[] Files; }
    static List<Config> Discover(Dictionary<string, string> roots, List<string> warnings, bool unknown)
    {
        var result = new List<Config>();
        var serializer = new System.Web.Script.Serialization.JavaScriptSerializer();
        var rules = serializer.Deserialize<string[][]>(Resource("applications"));
        var top = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rule in rules)
        {
            var parts = rule[2].Split('/'); string root;
            if (!roots.TryGetValue(parts[0], out root) || string.IsNullOrEmpty(root)) continue;
            top.Add(Path.Combine(root, parts[1]));
            foreach (var folder in Expand(root, parts, 1, false, warnings))
            {
                if (LinkedParent(folder)) continue;
                var files = rule[3].Split(';').SelectMany(m => Expand(folder, m.Split('/'), 0, true, warnings)).Where(Eligible).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                if (files.Length > 0) result.Add(new Config { Category = rule[0], Title = rule[1], Path = folder, Files = files });
            }
        }
        if (unknown) foreach (var key in new[] { "Roaming", "Local", "Low" })
            {
                if (!roots.ContainsKey(key)) continue;
                foreach (var dir in Expand(roots[key], new[] { "*" }, 0, false, warnings))
                {
                    if (top.Contains(dir) || LinkedParent(dir) || System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(dir), "(?i)^(microsoft|packages|temp|.*cache.*|discord|nordvpn|qBittorrent|steam|opera.*|mozilla|.*wallet.*|.*password.*|.*vpn.*)$")) continue;
                    var files = Expand(dir, new[] { "*" }, 0, true, warnings).Where(f => Eligible(f) && System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(f), @"(?i)^(preferences|settings|options|config|user|keybindings|layout)\.(ini|json|cfg|xml|toml|yaml|conf)$")).ToArray();
                    if (files.Length > 0) result.Add(new Config { Category = "Unknown · review contents", Title = Path.GetFileName(dir), Path = dir, Files = files });
                }
            }
        return result;
    }
    static string[] Inventory()
    {
        var lines = new SortedSet<string>(StringComparer.CurrentCultureIgnoreCase);
        int errors = 0;
        foreach (var hive in new[] { Microsoft.Win32.Registry.CurrentUser, Microsoft.Win32.Registry.LocalMachine })
            foreach (var path in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" })
            {
                try
                {
                    using (var parent = hive.OpenSubKey(path))
                    {
                        if (parent == null) continue;
                        foreach (var sub in parent.GetSubKeyNames()) try
                            {
                                using (var k = parent.OpenSubKey(sub))
                                {
                                    if (k == null || k.GetValue("ParentKeyName") != null || Convert.ToString(k.GetValue("SystemComponent")) == "1") continue;
                                    string name = Convert.ToString(k.GetValue("DisplayName")); if (name.Length > 0) lines.Add("[ ] " + name + "   " + Convert.ToString(k.GetValue("DisplayVersion")));
                                }
                            }
                            catch { errors++; }
                    }
                }
                catch { errors++; }
            }
        try
        {
            using (var store = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages"))
            {
                if (store == null) errors++;
                else foreach (var pkg in store.GetSubKeyNames())
                    {
                        var a = pkg.Split('_'); if (a.Length >= 2) lines.Add("[ ] Store · " + a[0] + "   " + a[1]);
                    }
            }
        }
        catch { errors++; }
        return new[] { "Savepunkt · installed apps and packages · " + DateTime.Now.ToShortDateString(), "Reinstallation checklist. May include system components. Portable apps may be missing.", "Inaccessible registry entries or sources: " + errors, "" }.Concat(new[] { "APPLICATIONS" }).Concat(lines.Where(x => !x.StartsWith("[ ] Store · "))).Concat(new[] { "", "WINDOWS AND STORE PACKAGES" }).Concat(lines.Where(x => x.StartsWith("[ ] Store · "))).ToArray();
    }
    static void ShowApps()
    {

        var dialog = (Window)ReadWindow("Applications"); dialog.Owner = w; DialogTheme(dialog);
        var rows = (StackPanel)dialog.FindName("AppRows"); var summary = (TextBlock)dialog.FindName("Summary");
        var accept = (Button)dialog.FindName("Accept");
        var filter = (TextBox)dialog.FindName("SearchApps");
        var boxes = new List<CheckBox>();
        var local = picks.Clone();
        var trees = new List<BrowserTree>();

        Action update = () =>
        {
            int visible = 0;
            foreach (var b in boxes) { var a = (Config)b.Tag; bool show = (a.Title + " " + a.Category + " " + a.Path).IndexOf(filter.Text.Trim(), StringComparison.OrdinalIgnoreCase) >= 0; b.Visibility = show ? Visibility.Visible : Visibility.Collapsed; if (show) visible++; }
            foreach (var b in boxes) b.IsChecked = local.State(((Config)b.Tag).Path);
            foreach (var t in trees) t.Sync();
            summary.Text = visible + " matches  ·  " + boxes.Count(b => b.IsChecked != false) + " selected  ·  " + boxes.Sum(b => ((Config)b.Tag).Files.Count(local.Has)) + " files";
            accept.IsEnabled = boxes.Count > 0;
        };
        filter.TextChanged += (s, e) => update();
        ((Button)dialog.FindName("Inventory")).Click += (s, e) =>
        {
            var viewer = new Window { Owner = dialog, Title = "Installed apps", Width = 680, Height = 540, WindowStartupLocation = WindowStartupLocation.CenterOwner };
            Theme(viewer); viewer.Content = new TextBox { Foreground = Paint("19243F"), Background = Paint("DCE7FC"), BorderThickness = new Thickness(0), Text = string.Join("\r\n", Inventory()), IsReadOnly = true, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(15) };
            viewer.ShowDialog();
        };
        accept.Click += (s, e) => dialog.DialogResult = true;
        dialog.Loaded += async (s, e) =>
        {
            try
            {
                var warnings = new List<string>(); var roots = Folders();
                var result = await Task.Run(() => Discover(roots, warnings, true));
                foreach (var a in result)
                {
                    var row = new StackPanel { Margin = new Thickness(8, 0, 0, 0) };
                    row.Children.Add(new TextBlock { Text = a.Category + "   /   " + a.Title + "    ·    " + a.Files.Length + " files", Foreground = Paint("19243F"), FontWeight = FontWeights.SemiBold });
                    row.Children.Add(new TextBlock { Text = a.Path, Foreground = Paint("516080"), FontSize = 12, TextWrapping = TextWrapping.Wrap });
                    var box = new CheckBox { Tag = a, Content = row, Margin = new Thickness(10, 8, 0, 6), IsChecked = Items().Any(c => string.Equals((string)c.Tag, a.Path, StringComparison.OrdinalIgnoreCase) && c.IsChecked == true && filters.ContainsKey(a.Path)) };
                    box.Click += (sender, args) => { local.Set(a.Path, box.IsChecked == true); update(); }; boxes.Add(box); rows.Children.Add(box);
                    var details = new Expander { Header = "Select folders and files", Foreground = Paint("5843C5"), Margin = new Thickness(34, 0, 0, 4) };
                    details.Expanded += async (sender, args) =>
                    {
                        if (details.Content != null) return;
                        details.Content = "Reading…";
                        try
                        {
                            var errors = new List<string>();
                            var root = await Task.Run(() => Branch.Make(a.Path, a.Files, errors));
                            var tree = new BrowserTree(root, local, update); trees.Add(tree);
                            details.Content = new ScrollViewer { MaxHeight = 250, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = tree.Panel };
                            if (errors.Count > 0) details.Header = "Select folders and files · " + errors.Count + " skipped";
                        }
                        catch (Exception ex) { details.Content = ex.Message; }
                    };
                    rows.Children.Add(details);
                    details.SetBinding(UIElement.VisibilityProperty, new System.Windows.Data.Binding("Visibility") { Source = box });
                }
                update(); ((TextBlock)dialog.FindName("Info")).Text = warnings.Count + " read errors. Review files for private data. Rescan after changes.";
            }
            catch (Exception ex) { summary.Text = ex.Message; }
        };
        if (dialog.ShowDialog() != true) return;
        int added = 0; Get<TextBox>("Filter").Clear();
        foreach (var b in boxes)
        {
            var a = (Config)b.Tag;
            var c = Items().FirstOrDefault(x => string.Equals((string)x.Tag, a.Path, StringComparison.OrdinalIgnoreCase));
            if (b.IsChecked == false) { if (c != null && filters.ContainsKey(a.Path)) picks.Set(a.Path, false); continue; }
            picks.Replace(a.Path, local);
            projectRoots.Remove(a.Path); filters[a.Path] = a.Files;
            if (c == null) { Add(a.Path, false); c = Items().FirstOrDefault(x => string.Equals((string)x.Tag, a.Path, StringComparison.OrdinalIgnoreCase)); }
            if (c == null) continue;
            if (openTrees.ContainsKey(c)) Details(c);
            c.Content = a.Title + "   ·   app profile"; c.IsChecked = picks.State(a.Path); QueueSize(c); added++;
        }
        SyncRows(); Say(added + " profile folders selected. Close apps before copying. Expand a row to edit the selection.");
    }
}
