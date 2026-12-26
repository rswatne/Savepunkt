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
    static bool PreviewDialog(Plan plan)
    {
        StackPanel b, a; var d = Sheet("Backup preview", out b, out a);
        d.Height = 705;
        var cards = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(0, 0, 0, 10) }; b.Children.Add(cards);
        foreach (var pair in new[] { new[] { "Total size", SizeText(plan.Total) }, new[] { "Unique files", plan.Files.Length.ToString("N0") }, new[] { "Sources", plan.Roots.Length.ToString() } })
        {
            var card = new StackPanel(); Note(card, pair[0]); Note(card, pair[1], true);
            cards.Children.Add(new Border { CornerRadius = new CornerRadius(14), Margin = new Thickness(3), Padding = new Thickness(9), Background = Paint("E3E6FE"), Child = card });
        }
        Note(b, "Destination", true); var target = Note(b, "");
        var meter = new ProgressBar { Maximum = 100, Height = 8, Margin = new Thickness(2, 4, 2, 4), Foreground = Paint("5843C5") }; b.Children.Add(meter);
        var warning = Note(b, "");
        warning.Foreground = (night ? System.Windows.Media.Brushes.LightSalmon : System.Windows.Media.Brushes.DarkRed);
        var choose = Act(b, "Choose destination", () => { });
        Note(b, "Running apps · estimated", true); Note(b, plan.Apps);
        if (prefs.Smart) Note(b, "Smart Backup · unchanged files may share storage with an older backup."); if (!string.IsNullOrWhiteSpace(prefs.Exclude)) Note(b, "Exclusions · " + prefs.Exclude); Note(b, "The backup is unencrypted and includes Applications.txt. Files are verified with SHA-256.");
        if (plan.Errors.Count > 0)
        {
            var alert = Note(b, plan.Errors.Count + " skipped", true); alert.Foreground = (night ? System.Windows.Media.Brushes.LightSalmon : System.Windows.Media.Brushes.DarkRed);
            Note(b, string.Join("\n", plan.Errors.Take(5)));
        }
        var folders = new Expander { Header = "Sources and sizes", Margin = new Thickness(0, 6, 0, 8) };
        var detail = new StackPanel(); foreach (var kv in plan.Sizes) Note(detail, SizeText(kv.Value) + "   ·   " + kv.Key); folders.Content = detail; b.Children.Add(folders);
        var files = new Expander { Header = "All selected files", Margin = new Thickness(0, 4, 0, 8) };
        files.Content = new ListBox { Background = Paint("F4F7FF"), Foreground = Paint("19243F"), ItemsSource = plan.Files, Height = 160 }; b.Children.Add(files);
        Act(a, "Back", d.Close);
        var go = Act(a, "Start backup", () => { if (Problem(plan, dest) != "") throw new Exception(Problem(plan, dest)); d.DialogResult = true; }, true);
        Action refresh = () =>
        {
            string problem = Problem(plan, dest); go.IsEnabled = problem == "";
            long available = Free(dest); meter.Visibility = available > 0 ? Visibility.Visible : Visibility.Collapsed;
            meter.Value = Math.Min(100, 100.0 * plan.Total / Math.Max(1, available));
            meter.ToolTip = "Share of available space needed for the files";
            target.Text = dest == null ? "No destination selected" : dest + "\n" + Space(dest);
            warning.Text = problem != "" ? problem : plan.Roots.Any(p => Under(dest, Path.GetPathRoot(p))) ? "Same drive as source. Use a separate disk before reinstalling Windows." : "";
        };
        choose.Click += (s, e) => { var p = Pick(); if (p != null) { dest = p; ShowTarget(); refresh(); } }; refresh();
        if (testing) { d.Measure(new Size(720, 705)); d.Arrange(new Rect(0, 0, 720, 705)); if (!go.IsEnabled) throw new Exception("preview blocked"); return false; }
        return d.ShowDialog() == true;
    }
    static void BeginJob(Plan plan)
    {
        StackPanel b, a; var d = Sheet("Backup progress", out b, out a); d.Height = 430;
        var job = new Job(); var sw = System.Diagnostics.Stopwatch.StartNew();
        var title = Note(b, "Preparing…", true);
        var progress = new ProgressBar { Maximum = 100, Height = 12, Margin = new Thickness(2, 14, 2, 12), Foreground = Paint("5843C5") }; b.Children.Add(progress);
        var stats = Note(b, ""); var file = Note(b, ""); bool done = false;
        var tick = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        tick.Tick += (s, e) =>
        {
            double n = System.Threading.Interlocked.Read(ref job.Done) / 3.0;
            progress.Value = Math.Min(99.9, 100 * n / Math.Max(1, plan.Total));
            title.Text = (job.Cancel ? "Canceling" : !job.Gate.IsSet ? "Paused" : "Copying and verifying") + "   ·   " + job.Index + " of " + plan.Files.Length;
            stats.Text = progress.Value.ToString("0.0") + " %   ·   " + SizeText((long)n) + " of " + SizeText(plan.Total) + "   ·   " + SizeText((long)(n / Math.Max(.1, sw.Elapsed.TotalSeconds))) + "/s";
            file.Text = job.Current;
        };
        Button pause = null; pause = Act(a, "Pause", () => { if (job.Gate.IsSet) { job.Gate.Reset(); sw.Stop(); pause.Content = "Resume"; } else { sw.Start(); job.Gate.Set(); pause.Content = "Pause"; } });
        var cancel = Act(a, "Cancel", () => { job.Stop(); pause.IsEnabled = false; });
        var close = Act(a, "Close", d.Close, true); close.Visibility = Visibility.Collapsed;
        d.Closing += (s, e) => { if (!done) { e.Cancel = true; job.Stop(); pause.IsEnabled = false; } };
        string target = dest;
        d.Loaded += async (s, e) =>
        {
            tick.Start(); string summary = ""; string report = "";
            try
            {
                var result = await Task.Run(() => Copy(target, plan.Roots, t => { }, true, plan, job));
                summary = result.Split('\n')[0]; report = job.Root;
                if (!job.Cancel && summary.Contains("skipped items: 0")) { progress.Value = 100; foreach (var c in Items().Where(Active)) Stamp(c, "✓ Copied " + DateTime.Now.ToString("HH:mm")); }
            }
            catch (Exception ex) { summary = "Error · " + ex.Message; report = job.Root ?? target; }
            finally
            {
                tick.Stop(); done = true; title.Text = summary; stats.Text = SizeText(job.VerifiedBytes) + " verified"; file.Text = report;
                if (ReadyProfile() == null) file.Text += "\nThis was a single backup. Save the selection under My profiles to get a protection status, schedules and drive notices.";
                try { Record(report, summary, job.VerifiedBytes); } catch { file.Text += "\nCould not save history."; }
                Say(summary); pause.Visibility = cancel.Visibility = Visibility.Collapsed; close.Visibility = Visibility.Visible;
            }
        };
        d.ShowDialog();
    }
    static async void Preview()
    {

        var src = Selected();
        if (src.Length == 0) { Say("Select at least one folder or file to preview."); return; }
        var panel = Get<Grid>("Main"); panel.IsEnabled = false; Get<ProgressBar>("Busy").IsIndeterminate = true;
        Plan plan = null;
        try
        {
            Say("Calculating selection and size…");
            if (sizing != null) sizing.Cancel();
            plan = await Task.Run(() => Prepare(src));
            ShowSelectionSize(plan);
            foreach (var c in Items().Where(Active))
            {
                if (specialRoots.Contains((string)c.Tag) && openTrees.ContainsKey(c)) Details(c); if (projectRoots.Contains((string)c.Tag))
                {
                    if (openTrees.ContainsKey(c)) Details(c);
                    c.Content = "CAD and 3D   ·   " + filters[(string)c.Tag].Length + " files";
                }
                long size; if (c.IsChecked == true && plan.Sizes.TryGetValue((string)c.Tag, out size) && plan.Errors.Count == 0) c.Uid = SizeText(size); else QueueSize(c); Stamp(c, "");
            }
            Say(plan.Files.Length + " unique files   ·   " + SizeText(plan.Total) + "   ·   " + plan.Errors.Count + " skipped");
        }
        catch (Exception e) { Say(e.Message); }
        finally { panel.IsEnabled = true; Get<ProgressBar>("Busy").IsIndeterminate = false; }
        try { if (!testing && plan != null && PreviewDialog(plan)) { Remember(); BeginJob(plan); } } catch (Exception ex) { Say(ex.Message); }
    }
}
