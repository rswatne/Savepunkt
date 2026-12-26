using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using F = System.Windows.Forms;
partial class Savepunkt
{
    static void Dashboard() { try { BuildDashboard().ShowDialog(); } catch (Exception e) { Say(e.Message); } }
    static Window BuildDashboard()
    {
        StackPanel b, a; var d = Sheet("Dashboard", out b, out a); d.Height = Math.Min(SystemParameters.WorkArea.Height, 760);
        var hero = new StackPanel(); b.Children.Add(hero);
        var cancel = new System.Threading.CancellationTokenSource(); bool closed = false;
        Action refresh = null;
        refresh = async () =>
        {
            if (closed) return;
            cancel.Cancel(); cancel = new System.Threading.CancellationTokenSource(); var token = cancel.Token;
            hero.Children.Clear(); var title = Note(hero, "Checking your profiles…", true); title.FontSize = 20;
            var notes = new StackPanel(); var profiles = ProfileList(notes); var list = new List<ProfileStatus>();
            try
            {
                foreach (var pair in profiles)
                {
                    if (profiles.Count > 1) title.Text = "Checking " + (list.Count + 1) + " of " + profiles.Count + "…";
                    list.Add(await Task.Run(() => QuickStatus(pair.Key, pair.Value, token), token));
                    if (token.IsCancellationRequested) return;
                }
                hero.Children.Clear(); ShowStatus(d, hero, list, refresh);
                if (profiles.Count > 0) hero.Children.Add(notes);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { title.Text = "Could not check your profiles. " + ex.Message; }
        };
        d.Loaded += (s, e) => refresh(); d.Closed += (s, e) => { closed = true; cancel.Cancel(); };

        Title(b, "Current selection", "What is ticked on the Backup page right now. The status above covers saved profiles only.");
        var cards = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 }; b.Children.Add(cards);
        foreach (var item in new[] { new[] { "Selected sources", Selected().Length.ToString() }, new[] { "Free space", Free(dest) < 0 ? "Unavailable" : SizeText(Free(dest)) }, new[] { "Schedule", prefs.Frequency == "Daily" || prefs.Frequency == "Weekly" ? prefs.Frequency + " " + prefs.Time : prefs.Frequency } })
        {
            var panel = new StackPanel(); Note(panel, item[0]); Note(panel, item[1], true);
            cards.Children.Add(new Border { Child = panel, Padding = new Thickness(10), Margin = new Thickness(3), CornerRadius = new CornerRadius(14), Background = Paint("E3E6FE") });
        }
        Note(b, activeName + "   ·   " + (dest ?? "Choose a destination"));
        var last = HistoryLines().FirstOrDefault(); string[] parts = last == null ? new string[0] : last.Split('\t');
        Note(b, parts.Length < 4 ? "No backup history yet." : "Last run   ·   " + parts[0] + "   ·   " + parts[2] + "\n" + parts[1]);
        var result = scheduleStatus != "" ? scheduleStatus : prefs.ByProfile ? prefs.LastResult : "";
        if (!string.IsNullOrEmpty(result)) Note(b, result);
        var row = new WrapPanel(); b.Children.Add(row);
        if (parts.Length == 4 && File.Exists(Path.Combine(parts[3], "Savepunkt.tsv"))) Act(row, "Verify last backup", () => RunTool(d, "Verification", j => VerifyBackup(parts[3], j)), true);
        Act(row, "Preview selection", () => { d.Close(); Preview(); });
        Note(b, "Backup tools", true); Note(b, "Open any backup folder to verify its files, compare two indexes or export a ZIP.");
        var tools = new WrapPanel(); b.Children.Add(tools);
        Act(tools, "Open backup", () => { var root = Pick(); if (root != null) ToolsFor(d, root); }, true);
        Act(tools, "Storage management", () => Cleanup(d));
        Act(tools, "Installed games", () => { d.Close(); Games(null); });
        Title(b, "Automation and filters", "A schedule makes copies at set times. Backup drives controls what happens when a drive is connected. Backup options covers copy method and exclusions.");
        Note(b, (prefs.Smart ? "Smart Backup" : "Full copies") + "   ·   " + Patterns(prefs.Exclude).Length + " exclusion rules");
        var coming = prefs.ByProfile ? NextRun(prefs, DateTime.Now) : null;
        Note(b, ScheduleSummary(prefs) + (coming == null ? "" : "   ·   Next " + coming.Value.ToString("dddd HH:mm")));
        var warning = TaskProblem(); if (warning != null) Note(b, warning).Foreground = Paint("994608");
        var options = new WrapPanel(); b.Children.Add(options);
        Action reopen = () => { d.Close(); w.Dispatcher.BeginInvoke(new Action(Dashboard)); };
        Act(options, "Edit schedule", () => { if (EditSchedule(d)) reopen(); });
        Act(options, "Backup drives", () => { var drives = DrivesWindow(); drives.Owner = d; drives.ShowDialog(); });
        Act(options, "Backup options", () => { if (Preferences(d)) reopen(); });
        Note(b, "Savepunkt " + AppVersion, true);
        BindUpdates(d, b);
        Act(a, "Close", d.Close); return d;
    }
    static void ShowStatus(Window d, Panel host, List<ProfileStatus> list, Action refresh)
    {
        bool safe = list.Count > 0 && list.All(x => x.State == Shield.Protected);
        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 6) }; host.Children.Add(top);
        if (list.Count > 0)
        {
            var side = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(side, Dock.Right); top.Children.Add(side);
            Act(side, "Verify all files", () =>
            {
                RunTool(d, "Verify all files", j => VerifyProfiles(list.Select(x => new KeyValuePair<string, Profile>(x.File, x.Profile)), j)); refresh();
            });
        }
        Mark(top, safe ? Shield.Protected : Shield.Attention, 26);
        var words = new StackPanel(); top.Children.Add(words);
        Title(words, Headline(list), "Protected means the latest copy on every backup drive matches your files by name, size and time. Verify all files also reads the content of the copies.").FontSize = 20;
        Note(words, list.Count == 0 ? "Save a profile to see whether its files are backed up." : "Quick check of names, sizes and times at " + DateTime.Now.ToString("HH:mm") + ".");
        if (list.Count == 0) Act(host, "Create a profile", () => { d.Close(); Profiles(); }, true);
        bool primary = true;
        foreach (var item in list.Where(x => x.State != Shield.Protected).OrderBy(x => x.State == Shield.None ? 0 : 1).ThenBy(x => x.Profile.Name, CI))
        {
            var row = new DockPanel();
            host.Children.Add(new Border { Child = row, Padding = new Thickness(14, 8, 10, 8), Margin = new Thickness(2, 4, 2, 4), CornerRadius = new CornerRadius(15), Background = Paint("FFE2C6") });
            var side = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(side, Dock.Right); row.Children.Add(side);
            Act(side, FixTitle(item.Fix), () => ApplyFix(d, item, refresh), primary && item.Fix == Fix.BackUp);
            if (item.Fix == Fix.BackUp) primary = false;
            Mark(row, item.State, 18);
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; row.Children.Add(text);
            Note(text, item.Profile.Name).FontWeight = FontWeights.SemiBold;
            Note(text, item.Message + (item.Last == null ? "" : "   ·   Last backup " + Ago(item.Last.Value, DateTime.Now)));
        }
        var good = list.Where(x => x.State == Shield.Protected).OrderBy(x => x.Profile.Name, CI).ToArray();
        if (good.Length == 0) return;
        var card = Card(host);
        foreach (var item in good)
        {
            var row = new DockPanel(); card.Children.Add(row);
            var side = Note(row, (item.Drives == 1 ? "1 drive" : item.Drives + " drives") + (item.Last == null ? "" : "   ·   " + Ago(item.Last.Value, DateTime.Now)));
            DockPanel.SetDock(side, Dock.Right);
            Mark(row, Shield.Protected, 16); Note(row, item.Profile.Name);
        }
    }
    static void Mark(DockPanel row, Shield state, double size)
    {
        var icon = new TextBlock { Text = state == Shield.Protected ? "\uE73E" : "\uE7BA", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = size, Margin = new Thickness(2, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = Paint(state == Shield.Protected ? "00645F" : "994608") };
        System.Windows.Automation.AutomationProperties.SetName(icon, state == Shield.Protected ? "Protected" : state == Shield.None ? "Not protected" : "Needs attention");
        row.Children.Add(icon);
    }
    static string FixTitle(Fix fix)
    {
        return fix == Fix.BackUp ? "Back up now" : fix == Fix.Protection ? "Review protection" : fix == Fix.Profiles ? "Edit profile" : fix == Fix.Relocate ? "Use new letter" : "Check again";
    }
    static void ApplyFix(Window d, ProfileStatus item, Action refresh)
    {
        if (item.Fix == Fix.Protection) Protection(d, item.File, item.Profile, () => { });
        else if (item.Fix == Fix.Profiles) { d.Close(); Profiles(); return; }
        else if (item.Fix == Fix.Relocate)
        {
            foreach (var check in item.Checks.Where(x => x.Moved != null).ToArray())
            {
                if (MessageBox.Show(d, "Use " + check.Moved + " for " + item.Profile.Name + "?\n\nIt is the same drive as before. The profile now points to " + check.Path + ".", "Drive letter changed", MessageBoxButton.OKCancel) != MessageBoxResult.OK) return;
                MoveDestination(item.File, check.Path, check.Moved);
            }
        }
        else if (item.Fix == Fix.BackUp)
        {
            if (!BackUpProfile(d, item.File, item.Profile, item.Message, item.Stale)) return;
            foreach (var target in item.Away) MarkWaiting(item.File, target);
        }
        refresh();
    }
    static bool BackUpProfile(Window d, string file, Profile p, string note = null, string[] only = null)
    {
        var scope = new Scope(p); var roots = scope.Roots;
        if (roots.Length == 0) throw new Exception("Nothing is selected in this profile. Select sources on the Backup page, then choose Update from current list in My profiles.");
        if (string.IsNullOrEmpty(p.Target)) throw new Exception("Update the profile with sources and destination.");
        if (MessageBox.Show(d, (note == null ? "" : note + ".\n\n") + "Back up these sources to " + (only == null ? p.Target : string.Join(" and ", only)) + "?\n\n" + string.Join("\n", roots.Take(10)) + (roots.Length > 10 ? "\nAnd " + (roots.Length - 10) + " more" : "") + "\n\nClose the game first.", "Back up " + p.Name, MessageBoxButton.OKCancel) != MessageBoxResult.OK) return false;
        RunTool(d, "Back up " + p.Name, j => ProfileBackup(file, p, scope.Scan(), j, "", false, only).Split('\n').ToList());
        return true;
    }
}
