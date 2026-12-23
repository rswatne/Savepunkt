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
    static void Add(string p, bool selected)
    {
#if !DEMO
        if (!loading && !Available(p)) return;
#endif
        if (dirs.Any(x => string.Equals(x, p, StringComparison.OrdinalIgnoreCase))) return;
        if (p.Length <= 3 || p[1] != ':') { MessageBox.Show("Select a subfolder on a local drive."); return; }
        dirs.Add(p); if (selected) picks.Set(p, true);
        var label = directFiles.Contains(p) ? Path.GetFileName(p) : Label(p);
        var colors = new[] { "#E3DCFF", "#C4EFE9", "#D1E6FF", "#FFE2C6" };
        var inks = new[] { "#6146C4", "#00695F", "#2359B2", "#994608" };
        int idx = (dirs.Count - 1) % 4; var bc = new System.Windows.Media.BrushConverter();
        var c = new CheckBox { Tag = p, Content = label, Uid = "…", ToolTip = p, IsChecked = picks.State(p), Background = (System.Windows.Media.Brush)bc.ConvertFromString(colors[idx]), Foreground = (System.Windows.Media.Brush)bc.ConvertFromString(inks[idx]) };
        c.SetResourceReference(CheckBox.BackgroundProperty, "tone" + colors[idx].Substring(1)); c.SetResourceReference(CheckBox.ForegroundProperty, "tone" + inks[idx].Substring(1)); c.Loaded += (s, e) => { if (directFiles.Contains(p)) { ((Button)c.Template.FindName("Expand", c)).Visibility = Visibility.Collapsed; ((System.Windows.Shapes.Path)c.Template.FindName("SourceGlyph", c)).Data = System.Windows.Media.Geometry.Parse("M4,1 H14 L20,7 V22 H4 Z M14,1 V7 H20 M8,12 H16 M8,16 H16"); } else Cover(c); };
        var menu = new ContextMenu(); var remove = new MenuItem { Header = "Remove from list" }; remove.Click += (s, e) => RemoveSource(c); menu.Items.Add(remove); c.ContextMenu = menu;
        c.Click += (s, e) => { if (e.OriginalSource == c) { picks.Set(p, c.IsChecked == true); SyncRows(); } else if (e.OriginalSource == c.Template.FindName("Expand", c)) { e.Handled = true; Details(c); } }; Get<StackPanel>("Rows").Children.Add(c); QueueSize(c); if (!loading) Count();
    }
    static bool Active(CheckBox c)
    {
        var p = (string)c.Tag;
        if (picks.Has(p)) return true;
        return c.IsChecked == null && picks.rules.Any(r => r.Value && Under(r.Key, p) && !dirs.Any(d => !string.Equals(d, p, StringComparison.OrdinalIgnoreCase) && Under(d, p) && Under(r.Key, d)));
    }
    static string[] Selected() { return Items().Where(Active).Select(c => (string)c.Tag).ToArray(); }
    static IEnumerable<CheckBox> Items() { return Get<StackPanel>("Rows").Children.Cast<CheckBox>(); }
    static void Count(bool recalculate = true)
    {
        string q = Get<TextBox>("Filter").Text.Trim(); int visible = 0, hidden = 0;
        foreach (var c in Items())
        {
            bool show = (c.Content + " " + c.Tag).IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
            c.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (show) visible++; else if (Active(c)) hidden++;
        }
        Get<TextBlock>("Hint").Visibility = q.Length == 0 ? Visibility.Visible : Visibility.Hidden;
        Get<TextBlock>("Empty").Visibility = visible == 0 ? Visibility.Visible : Visibility.Hidden;
        Get<TextBlock>("Empty").Text = dirs.Count == 0 ? "Add files or a folder, or drop them here." : "No matches in the list";
        var selected = Selected();
        Get<TextBlock>("Count").Text = visible + " OF " + dirs.Count + " SOURCES     /     " + selected.Length + " SELECTED" + (hidden > 0 ? "   (" + hidden + " hidden)" : "");
        if (recalculate) RefreshSelectionSize(selected);
    }
    static readonly Queue<CheckBox> pendingSizes = new Queue<CheckBox>();
    static bool calculating;
    static void QueueSize(CheckBox row)
    {
        row.Uid = "…";
        if (!pendingSizes.Contains(row)) pendingSizes.Enqueue(row);
        if (calculating) return;
        calculating = true;
        w.Dispatcher.BeginInvoke(new Action(ReadSizes), System.Windows.Threading.DispatcherPriority.Background);
    }
    static string MeasureSingle(string path) { try { return Link(path) || LinkedParent(Path.GetDirectoryName(path)) ? "N/A" : SizeText(new FileInfo(path).Length); } catch { return "N/A"; } }
    static string MeasureFolder(string path, string[] files)
    {
        try
        {
            if (!Directory.Exists(path) || LinkedParent(path)) return "N/A";
            var errors = new List<string>(); long total = 0; bool any = false;
            IEnumerable<string> list = files == null ? Walk(path, errors, false) : files;
            foreach (var f in list) try
                {
                    if (files != null && (LinkedParent(Path.GetDirectoryName(f)) || Link(f))) { errors.Add(f); continue; }
                    total += new FileInfo(f).Length; any = true;
                }
                catch (Exception e) { errors.Add(e.Message); }
            if (errors.Count > 0 && !any) return "N/A";
            return SizeText(total) + (errors.Count > 0 ? " *" : "");
        }
        catch { return "N/A"; }
    }
    static async void ReadSizes()
    {
        try
        {
            while (pendingSizes.Count > 0)
            {
                var c = pendingSizes.Dequeue(); string path = (string)c.Tag; string[] files; filters.TryGetValue(path, out files);
                bool single = directFiles.Contains(path); var value = await Task.Run(() => single ? MeasureSingle(path) : MeasureFolder(path, files));
                if (!pendingSizes.Contains(c) && Get<StackPanel>("Rows").Children.Contains(c) && c.Uid == "…") c.Uid = value;
            }
        }
        finally { calculating = false; }
    }
    static string SizeText(long n)
    {
        string[] units = { "B", "KB", "MB", "GB", "TB" }; double v = n; int i = 0;
        while (v >= 1024 && i < 4) { i++; v /= 1024; }
        return v.ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("en-US")) + " " + units[i];
    }
}
