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
    static void RunTool(Window owner, string name, Func<Job, List<string>> run)
    {
        StackPanel b, a; var d = Sheet(name, out b, out a); d.Owner = owner;
        var job = new Job(); var state = Note(b, "Preparing…", true);
        var bar = new ProgressBar { IsIndeterminate = true, Height = 6, Foreground = Paint("503BC3") }; b.Children.Add(bar);
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
        timer.Tick += (s, e) => state.Text = job.Current;
        bool done = false; var stop = Act(a, "Cancel", () => { if (done) d.Close(); else job.Stop(); });
        d.Closing += (s, e) => { if (!done) { e.Cancel = true; job.Stop(); } };
        d.Loaded += async (s, e) =>
        {
            timer.Start();
            try
            {
                var lines = await Task.Run(() => run(job)); job.Check(); state.Text = lines.First();
                if (lines.Count > 1) b.Children.Add(new ListBox { ItemsSource = lines.Skip(1), Height = 300, Background = Paint("F4F7FF"), Foreground = Paint("19243F") });
            }
            catch (OperationCanceledException) { state.Text = "Canceled."; }
            catch (Exception ex) { state.Text = ex.Message; }
            finally { timer.Stop(); bar.Visibility = Visibility.Collapsed; done = true; stop.Content = "Close"; }
        }; d.ShowDialog();
    }
    static void ToolsFor(Window owner, string root)
    {
        StackPanel b, a; var d = Sheet("Backup tools", out b, out a); d.Owner = owner; d.Height = 480;
        Note(b, root, true);
        Act(b, "Backup Explorer", () => Explore(d,root,Index(root)), true);
        Act(b, "Export encrypted 7z", () => EncryptedExport(d,root)); Note(b, "Read every indexed file and check its SHA-256 digest.");
        Act(b, "Verify backup", () => RunTool(d, "Verification", j => VerifyBackup(root, j)), true);
        Note(b, "Choose a second backup to see how its index differs from this one.");
        Act(b, "Compare with another backup", () => { string other = Pick(); if (other != null) RunTool(d, "Index comparison", j => CompareBackups(root, other)); });
        Note(b, "Create a separate, unencrypted ZIP. The original stays in place.");
        Act(b, "Export verified ZIP", () =>
        {
            var save = new Microsoft.Win32.SaveFileDialog { Filter = "ZIP archive|*.zip", FileName = Path.GetFileName(root) + ".zip", OverwritePrompt = true };
            if (save.ShowDialog(d) == true) { if (File.Exists(save.FileName)) throw new IOException("Choose a new filename."); RunTool(d, "ZIP export", j => Pack(root, save.FileName, j)); }
        });
        Act(a, "Close", d.Close); d.ShowDialog();
    }

}
