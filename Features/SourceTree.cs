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
    static void Stamp(CheckBox c, string text)
    {
        c.ApplyTemplate(); var badge = c.Template.FindName("Badge", c) as TextBlock;
        if (badge != null) badge.Text = text;
    }
    static void Cover(CheckBox c)
    {
        try
        {
            string path = (string)c.Tag; var id = Path.GetFileName(path);
            if (id == "remote") id = Path.GetFileName(Path.GetDirectoryName(path));
            if (!Number(id)) id = titles.FirstOrDefault(x => Number(x.Key) && x.Value == c.Content.ToString()).Key;
            if (string.IsNullOrEmpty(id)) return;
            var dir = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) + @"\Steam\appcache\librarycache";
            var file = new[] { Path.Combine(dir, id + "_library_600x900.jpg"), Path.Combine(dir, id, "library_600x900.jpg"), Path.Combine(dir, id + "_header.jpg") }.FirstOrDefault(File.Exists);
            if (file == null) return;
            var pic = new System.Windows.Media.Imaging.BitmapImage(); pic.BeginInit(); pic.DecodePixelWidth = 100; pic.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; pic.UriSource = new Uri(file); pic.EndInit();
            ((Image)c.Template.FindName("Cover", c)).Source = pic;
        }
        catch (Exception) { }
    }
    class Picks
    {
        public Dictionary<string, bool> rules = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        public bool Has(string path)
        {
            while (!string.IsNullOrEmpty(path)) { bool b; if (rules.TryGetValue(path, out b)) return b; path = Path.GetDirectoryName(path); }
            return false;
        }
        public void Set(string p, bool on)
        {
            foreach (var key in rules.Keys.Where(k => Under(k, p)).ToArray()) rules.Remove(key);
            if (Has(p) != on) rules[p] = on;
        }
        public bool? State(string p)
        {
            bool val = Has(p);
            return rules.Any(k => Under(k.Key, p) && k.Value != val) ? (bool?)null : val;
        }
        public Picks Clone() { var copy = new Picks(); foreach (var kv in rules) copy.rules[kv.Key] = kv.Value; return copy; }
        public void Replace(string p, Picks other)
        {
            Set(p, other.Has(p));
            foreach (var kv in other.rules.Where(x => Under(x.Key, p))) rules[kv.Key] = kv.Value;
        }
    }
    static Picks picks = new Picks();
    class Branch
    {
        public string PathName;
        public long Bytes;
        public int N;
        public bool File;
        public DateTime Date;
        public SortedDictionary<string, Branch> Kids = new SortedDictionary<string, Branch>(StringComparer.CurrentCultureIgnoreCase);
        public static Branch Make(string root, IEnumerable<string> files, List<string> errors)
        {
            var tree = new Branch { PathName = root };
            foreach (var f in files) try
                {
                    var info = new FileInfo(f); long size = info.Length; var date = info.LastWriteTime;
                    var node = tree; node.N++; node.Bytes += size;
                    foreach (var segment in f.Substring(root.Length + 1).Split('\\'))
                    {
                        Branch child;
                        if (!node.Kids.TryGetValue(segment, out child)) node.Kids.Add(segment, child = new Branch { PathName = Path.Combine(node.PathName, segment) });
                        node = child; node.N++; node.Bytes += size;
                    }
                    node.File = true; node.Date = date;
                }
                catch (Exception ex) { errors.Add(ex.Message); }
            return tree;
        }
    }
    class BrowserTree
    {
        public Picks Choice;
        public Action Notify;
        public StackPanel Panel = new StackPanel();
        public List<CheckBox> Controls = new List<CheckBox>();
        public BrowserTree(Branch root, Picks choice, Action notify) { Choice = choice; Notify = notify; Fill(root, Panel); }
        public void Sync() { foreach (var c in Controls) c.IsChecked = Choice.State((string)c.Tag); }
        void Fill(Branch branch, StackPanel parent)
        {
            foreach (var child in branch.Kids.Values.OrderBy(x => x.File))
            {
                var p = child.PathName;
                var line = new DockPanel { Margin = new Thickness(0, 2, 8, 2), Background = System.Windows.Media.Brushes.Transparent };
                var meta = new TextBlock { Text = (child.File ? child.Date.ToString("dd.MM.yyyy  HH:mm") : child.N + " files") + "     ·     " + SizeText(child.Bytes), Foreground = Paint("516080"), VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
                meta.SetResourceReference(TextBlock.ForegroundProperty, "tone516080"); DockPanel.SetDock(meta, Dock.Right); line.Children.Add(meta);
                string name = Path.GetFileName(p); string title;
                if (!child.File && Number(name) && titles.TryGetValue(name, out title)) name = title + "  ·  " + name;
                var box = new CheckBox { Style = (Style)w.Resources["SmallCheck"], Tag = p, ToolTip = p, IsChecked = Choice.State(p), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 4, 8, 4), Content = new TextBlock { Text = name, Foreground = child.File ? Paint("394766") : Paint("19243F"), FontWeight = child.File ? FontWeights.Normal : FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis } };
                ((TextBlock)box.Content).SetResourceReference(TextBlock.ForegroundProperty, child.File ? "tone394766" : "tone19243F"); Controls.Add(box);
                box.Click += (s, e) => { e.Handled = true; Choice.Set(p, box.IsChecked == true); Sync(); Notify(); };
                if (child.File) { box.Margin = new Thickness(32, 4, 8, 4); line.Children.Add(box); parent.Children.Add(line); continue; }
                var inner = new StackPanel { Margin = new Thickness(22, 0, 0, 0), Visibility = Visibility.Collapsed };
                var arrow = new Button { Content = "›", ToolTip = "Show or hide subfolders", Style = new Style(typeof(Button)), Background = System.Windows.Media.Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Paint("5843C5"), FontSize = 20, Width = 28, Height = 28, Cursor = System.Windows.Input.Cursors.Hand };
                arrow.SetResourceReference(Button.ForegroundProperty, "tone5843C5"); arrow.Click += (s, e) => { e.Handled = true; if (inner.Children.Count == 0) Fill(child, inner); bool open = inner.Visibility != Visibility.Visible; inner.Visibility = open ? Visibility.Visible : Visibility.Collapsed; arrow.Content = open ? "⌄" : "›"; };
                line.Children.Add(arrow); line.Children.Add(box); parent.Children.Add(line); parent.Children.Add(inner);
            }
        }
    }
    static Dictionary<CheckBox, BrowserTree> openTrees = new Dictionary<CheckBox, BrowserTree>();
    static void SyncRows()
    {
        foreach (var row in Items())
        {
            row.IsChecked = picks.State((string)row.Tag);
        }
        foreach (var tree in openTrees.Values) tree.Sync();
        Count();
    }
    static IEnumerable<string> RawFiles(string p, List<string> log)
    {
        string[] match;
        if (directFiles.Contains(p)) return new[] { p };
        if (filters.TryGetValue(p, out match)) return match;
        return Walk(p, log, false);
    }
    static async void Details(CheckBox c)
    {
        var body = (StackPanel)c.Template.FindName("Files", c);
        var button = (Button)c.Template.FindName("Expand", c);
        if (body.Visibility == Visibility.Visible) { body.Visibility = Visibility.Collapsed; button.Content = "Show  ⌄"; openTrees.Remove(c); body.Children.Clear(); return; }
        body.Visibility = Visibility.Visible; button.Content = "Hide  ⌃"; body.Children.Clear();
        var header = new TextBlock { Text = "Reading folders…", Foreground = Paint("516080"), Margin = new Thickness(0, 6, 0, 8) }; header.SetResourceReference(TextBlock.ForegroundProperty, "tone516080"); body.Children.Add(header);
        var folder = (string)c.Tag;
        try
        {
            var errors = new List<string>(); string[] filtered; filters.TryGetValue(folder, out filtered);
            var root = await Task.Run(() => Branch.Make(folder, filtered ?? Walk(folder, errors, false).ToArray(), errors));
            if (!body.Children.Contains(header)) return;
            c.Uid = errors.Count > 0 && root.N == 0 ? "N/A" : SizeText(root.Bytes) + (errors.Count > 0 ? " *" : "");
            header.Text = root.Kids.Values.Count(x => !x.File) + " subfolders   ·   " + root.N + " files   ·   " + SizeText(root.Bytes) + (errors.Count > 0 ? "   ·   " + errors.Count + " skipped" : "");
            var tree = new BrowserTree(root, picks, SyncRows); openTrees[c] = tree;
            body.Children.Add(new FileListViewer { MaxHeight = 320, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = tree.Panel });
        }
        catch (Exception e) { header.Text = e.Message; }
    }
    static Dictionary<string, string[]> filters = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
    static IEnumerable<string> Sources(string p, List<string> log)
    {
        return RawFiles(p, log).Where(picks.Has);
    }
}
