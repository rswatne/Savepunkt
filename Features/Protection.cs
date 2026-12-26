using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

partial class Savepunkt
{
    static TextBox LabeledInput(Panel body, string label, string value)
    {
        Note(body, label);
        var box = new TextBox { Text = value, Background = Paint("F4F7FF"), Foreground = Paint("19243F"), CaretBrush = Paint("19243F"), Padding = new Thickness(8), MaxLength = 80 };
        body.Children.Add(box); return box;
    }
    static void Protection(Window owner, string file, Profile p, Action refresh)
    {
        var options = OptionsFor(file);
        string key = Path.GetFileName(file);
        StackPanel b,a; var d = Sheet("Protection", out b, out a); d.Owner = owner;
        Note(b, p.Name, true);
        var live = Field(b, "Live Backup while Savepunkt is open", options.Live);
        Note(b, "Checks size and modification times every 5 seconds when idle. Automatic copies pause for missing or sharply smaller files. Review the source before a manual backup.");
        var delay = LabeledInput(b, "Wait after the last change (5–3600 seconds)", options.Delay.ToString());
        var keep = LabeledInput(b, "Smart Cleanup · ordinary copies to keep per destination", options.Keep.ToString());
        Title(b, "Destinations", "Every backup of this profile is copied to all destinations. If a drive is not connected, its copy waits until the drive is back.");
        Note(b, "Primary   ·   " + p.Target);
        Note(b, "Add another drive or a local OneDrive, Dropbox or Google Drive folder. Your sync app handles uploads. Copies include unencrypted paths and application inventory.");
        var targets = new StackPanel(); b.Children.Add(targets);
        Action show = null;
        show = () => {
            targets.Children.Clear();
            foreach (var path in options.Extra)
            {
                var row = new DockPanel(); targets.Children.Add(row);
                Act(row, "Remove", () => { options.Extra.Remove(path); show(); });
                Note(row, path);
            }
        };
        show();
        Act(b, "Add drive or cloud folder", () => {
            var path = Pick(); if (path == null) return;
            if (options.Extra.Contains(path, CI) || CI.Equals(path, p.Target)) throw new IOException("Already selected.");
            options.Extra.Add(path); show();
        });
        Note(b, "Applies to Game library, Live Backup and exit rules. Portable copies require confirmation each session.");
        Act(a, "Cancel", d.Close);
        Act(a, "Save protection", () => {
            if (!int.TryParse(delay.Text, out options.Delay) || options.Delay < 5 || options.Delay > 3600 ||
                !int.TryParse(keep.Text, out options.Keep) || options.Keep < 1) throw new IOException("Check the delay and retention count.");
            options.Live = live.IsChecked == true;
            var scope = new Scope(p);
            if (options.Live || options.Extra.Count > 0)
            {
                foreach (var path in new[]{p.Target}.Concat(options.Extra))
                    if (!Directory.Exists(path) || LinkedParent(path) || scope.Roots.Any(r => Under(path,r)))
                        throw new IOException("Choose available destinations outside your sources, without links.");
                if (scope.Roots.Length == 0 || scope.Roots.Any(r => Under(store,r) || Under(r,store))) throw new IOException("Select sources outside Savepunkt's settings folder and exclude its parent.");
            }
            options.Selection = RuleId(p);
            WriteLocal(PolicyPath(file), Json().Serialize(options));
            confirmedPolicies.Add(key); watches.Remove(key); liveWarnings.Remove(key);
            d.Close(); refresh();
        }, true);
        d.ShowDialog();
    }
    static void CleanupProfile(Window owner, string file, Profile profile)
    {
        var policy = OptionsFor(file); var key = Path.GetFileName(file);
        StackPanel b,a; var d = Sheet("Smart Cleanup", out b, out a); d.Owner = owner;
        Note(b, profile.Name + "   ·   Keep latest " + policy.Keep, true);
        Note(b, "Only older ordinary copies made by this profile are listed. Named snapshots and legacy backups stay in place.");
        var choices = new List<CheckBox>();
        foreach (var target in new[]{profile.Target}.Concat(policy.Extra))
        {
            Note(b, target);
            if (!Directory.Exists(target)) { Note(b, "Unavailable"); continue; }
            foreach (var root in ExpiredCopies(target,key,policy.Keep))
            {
                var box = Field(b, Path.GetFileName(root), true); box.Tag = root; choices.Add(box);
            }
        }
        if (choices.Count == 0) Note(b, "No older copies found.");
        Act(a, "Cancel", d.Close);
        Act(a, "Review removal", () => {
            var selected = choices.Where(x => x.IsChecked == true).Select(x => (string)x.Tag).ToArray();
            if (selected.Length == 0 || MessageBox.Show(d, "Remove these copies? Recycling may be unavailable and cloud deletions may sync.\n\n" + string.Join("\n", selected), "Smart Cleanup", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            foreach (var path in selected)
            {
                if (!ExpiredCopies(Path.GetDirectoryName(path), key, policy.Keep).Contains(path,CI) || !Managed(path)) throw new IOException("Unexpected folder contents. Stopped.");
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(path, Microsoft.VisualBasic.FileIO.UIOption.AllDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin, Microsoft.VisualBasic.FileIO.UICancelOption.ThrowException);
            }
            d.Close();
        });
        d.ShowDialog();
    }
}
