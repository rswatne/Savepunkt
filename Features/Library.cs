using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Savepunkt
{
    static void Library() { BuildLibrary().ShowDialog(); }
    static Window BuildLibrary()
    {
        StackPanel b, a; var d = Sheet("Game library", out b, out a);
        d.Width = Math.Min(840, SystemParameters.WorkArea.Width); d.Height = Math.Min(770, SystemParameters.WorkArea.Height);
        Note(b, "Each named profile is a library entry. Health checks compare selected files against the latest matching snapshot.", false);
        var tools = new WrapPanel(); b.Children.Add(tools);
        Act(tools, "Create or edit profiles", () => { d.Close(); Profiles(); }, true);
        Act(tools, "Find duplicates in selection", () =>
        {
            var roots = Selected(); if (roots.Length == 0) throw new Exception("Select files or folders in Backup first.");
            RunTool(d, "Duplicate Save Finder", j => Duplicates(Prepare(roots), j));
        });
        var search = new TextBox { Padding = new Thickness(6), Foreground = Paint("19243F"), CaretBrush = Paint("19243F"), Background = Brushes.Transparent, BorderThickness = new Thickness(0), ToolTip = "Filter game profiles" };
        var find = new DockPanel(); var label = Note(find, "Search profiles"); label.VerticalAlignment = VerticalAlignment.Center; find.Children.Add(search);
        b.Children.Add(new Border { Background = Paint("F4F7FF"), CornerRadius = new CornerRadius(15), Padding = new Thickness(12, 3, 8, 3), Margin = new Thickness(2, 9, 2, 6), Child = find });
        var host = new StackPanel(); b.Children.Add(host);
        Job active = null;
        Action refresh = null;
        refresh = () =>
        {
            if (active != null) active.Stop(); active = new Job(); host.Children.Clear();
            foreach (var item in ProfileList(host))
            {
                if (item.Value.Name.IndexOf(search.Text, StringComparison.OrdinalIgnoreCase) < 0) continue;
                GameCard(d, host, item.Key, item.Value, active, refresh);
            }
        };
        var artwork = Act(tools, "Match Steam covers", () => {});
        artwork.Click += (s,e) => MatchArtwork(d,artwork,refresh);
        search.TextChanged += (s, e) => refresh(); d.Closed += (s, e) => { if (active != null) active.Stop(); };
        Act(a, "Refresh", refresh); Act(a, "Close", d.Close); d.Loaded += (s, e) => refresh(); return d;
    }
    static readonly System.Threading.SemaphoreSlim healthGate = new System.Threading.SemaphoreSlim(1);
    static async void GameCard(Window d, Panel host, string file, Profile p, Job job, Action refresh)
    {
        var card = Card(host); var head = new DockPanel(); card.Children.Add(head);
        var art = new Border { CornerRadius = new CornerRadius(12), Width = 74, Height = 90, Background = Paint("5F50D4"), Margin = new Thickness(0, 0, 15, 0) };
        head.Children.Add(art);
        art.Child = new TextBlock { Text = p.Name.Substring(0, 1).ToUpperInvariant(), Foreground = Brushes.White, FontSize = 32, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        try
        {
            if (!string.IsNullOrEmpty(p.CoverFile) && File.Exists(p.CoverFile) && !Link(p.CoverFile))
            {
                var img = new BitmapImage(); img.BeginInit(); img.CacheOption = BitmapCacheOption.OnLoad; img.DecodePixelWidth = 156; img.UriSource = new Uri(p.CoverFile); img.EndInit(); img.Freeze();
                art.Background = new ImageBrush(img) { Stretch = Stretch.UniformToFill }; art.Child = null;
            }
        }
        catch { }
        var info = new StackPanel(); head.Children.Add(info); Note(info, (p.Favorite ? "★   " : "") + p.Name, true);
        var health = Note(info, "Checking…"); var detail = Note(info, p.Target ?? "No backup destination");
        var actions = new WrapPanel(); card.Children.Add(actions);
        Scope scope; try { scope = new Scope(p); } catch { health.Text = "Invalid profile"; return; }
        Act(actions, "Back up", () =>
        {
            var roots = scope.Roots;
            if (roots.Length == 0 || string.IsNullOrEmpty(p.Target)) throw new Exception("Update the profile with sources and destination.");
            if (MessageBox.Show(d, "Back up these sources to " + p.Target + "?\n\n" + string.Join("\n", roots.Take(10)) + (roots.Length > 10 ? "\nAnd " + (roots.Length - 10) + " more" : "") + "\n\nClose the game first.", "Back up " + p.Name, MessageBoxButton.OKCancel) != MessageBoxResult.OK) return;
            RunTool(d, "Back up " + p.Name, j => ProfileBackup(file, p, scope.Scan(), j).Split('\n').ToList()); refresh();
        }, true);
        var snapshots = new List<Snapshot>();
        var timeline = Act(actions, "Timeline & restore", () => { Timeline(d, p.Name, snapshots); refresh(); }); timeline.IsEnabled = false;
        Act(actions, "Snapshot", () => { NamedCopy(d,file,p); refresh(); });
        Act(actions, "Protection", () => Protection(d,file,p,refresh));
        if (rulesByProfile.ContainsKey(Path.GetFileName(file))) Act(actions, "Launch", () => LaunchGame(d,file,p));
        var more = new WrapPanel();
        card.Children.Add(new Expander { Header = "More tools", Foreground = Paint("19243F"), Content = more, Margin = new Thickness(4,8,0,2) });
        actions = more;
        Act(actions, "Smart Cleanup", () => { CleanupProfile(d,file,p); refresh(); });
        Act(actions, "Duplicates", () => RunTool(d, "Duplicate Save Finder", j => Duplicates(scope.Scan(), j)));
        Act(actions, "Cover", () =>
        {
            var open = new Microsoft.Win32.OpenFileDialog { Filter = "Local artwork|*.png;*.jpg;*.jpeg;*.bmp" };
            if (open.ShowDialog(d) == true) { p.CoverFile = open.FileName; StoreProfile(p, file); refresh(); }
        });
        Act(actions, "Load", () => { if (MessageBox.Show(d, "Load this profile in place of your current selection?", "Load", MessageBoxButton.OKCancel) == MessageBoxResult.OK) { ApplyProfile(file); d.Close(); } });
        ExitOptions(d, actions, file, p, refresh);
#if DEMO
  health.Text=p.Favorite?"●   Protected":"●   Changes detected";
  health.Foreground=Paint(p.Favorite?(night?"67E6B8":"00644B"):(night?"FFD586":"884900"));
  detail.Text=(p.Favorite?"14 files   ·   3.6 MB   ·   Today, 18:42":"8 files   ·   12 MB   ·   Yesterday, 20:15")+"\n"+p.Target;
  timeline.IsEnabled=true;await Task.CompletedTask;return;
#else
        await healthGate.WaitAsync();
        try
        {
            if (job.Cancel) return;
            var errors = new List<string>();
            var plan = await Task.Run(() => scope.Scan());
            if (job.Cancel) return;
            snapshots = await Task.Run(() => Snapshots(scope, errors));
            if (job.Cancel) return;
            timeline.IsEnabled = snapshots.Count > 0;
            var last = snapshots.FirstOrDefault();
            detail.Text = plan.Files.Length + " files   ·   " + SizeText(plan.Total) + "   ·   " + (last == null ? "No match" : last.Label) + "\n" + (p.Target ?? "No destination");
            string status = !Directory.Exists(p.Target) ? "Destination unavailable" : errors.Count > 0 ? "Unreadable backup index" : await Task.Run(() => Health(plan, last, job));
            string warning = await Task.Run(() => Risk(plan,last));
            string liveWarning;
            if (liveWarnings.TryGetValue(Path.GetFileName(file), out liveWarning)) warning = liveWarning;
            var policy = OptionsFor(file);
            if (policy.Live) detail.Text += portable && !confirmedPolicies.Contains(Path.GetFileName(file)) ? "\nLive Backup · confirm this session" : "\nLive Backup · " + policy.Delay + " s";
            if (warning != null) status = "Review saves   ·   " + warning;
            health.Text = "●   " + status; health.FontWeight = FontWeights.SemiBold;
            var shade = status == "Protected" ? (night ? "67E6B8" : "00644B") : status == "Changes detected" ? (night ? "FFD586" : "884900") : status.Contains("unavailable") ? (night ? "CAD4ED" : "455373") : (night ? "FFABA5" : "A12A36");
            health.Foreground = Paint(shade);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { health.Text = "●   Check failed · " + ex.Message; }
        finally { healthGate.Release(); }
#endif
    }
    static void Timeline(Window owner, string name, List<Snapshot> versions)
    {
        StackPanel b, a; var d = Sheet("Save timeline", out b, out a); d.Owner = owner;
        Note(b, name, true); Note(b, "Matching files in the current destination, newest first. Comparisons use the saved SHA-256 indexes. Restore checks the actual files.");
        foreach (var version in versions)
        {
            var row = Card(b); Note(row, version.Label, true); Note(row, version.Root);
            var controls = new WrapPanel(); row.Children.Add(controls);
            Act(controls, "Restore to original paths", () => ReviewRestore(d, version.Root, version.Files, "", null), true);
            Act(controls, "Explore", () => Explore(d,version.Root,version.Files));
            Act(controls, "Extract elsewhere", () => { var target = Pick(); if (target != null) ReviewRestore(d, version.Root, version.Files, "", target); });
            if (version != versions[0]) Act(controls, "Compare to latest", () => RunTool(d, "Comparison", j => CompareIndexes(version.Files, versions[0].Files)));
            var files = new Expander { Header = "Show files", Foreground = Paint("19243F"), Content = new ListBox { ItemsSource = version.Files.Keys, Height = 135, Background = Paint("F4F7FF"), Foreground = Paint("19243F") } };
            row.Children.Add(files);
        }
        Act(a, "Close", d.Close); d.ShowDialog();
    }
}
