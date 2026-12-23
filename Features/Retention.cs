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
    static bool Managed(string path)
    {
        if (LinkedParent(path) || !File.Exists(Path.Combine(path, "Report.txt"))) return false;
        var map = Index(path); if (map.Count == 0 || Link(Path.Combine(path, "Report.txt"))) return false;
        var allowed = new HashSet<string>(map.Keys.Concat(Meta), CI);
        var dirsAllowed = new HashSet<string>(CI);
        foreach (string file in map.Keys) for (string p = Path.GetDirectoryName(file); !string.IsNullOrEmpty(p); p = Path.GetDirectoryName(p)) dirsAllowed.Add(p);
        var pending = new Stack<string>(); pending.Push(path);
        while (pending.Count > 0) foreach (var f in Directory.GetFileSystemEntries(pending.Pop()))
            {
                if (Link(f)) return false;
                var key = f.Substring(path.Length + 1);
                if (Directory.Exists(f)) { if (!dirsAllowed.Contains(key)) return false; pending.Push(f); }
                else if (!allowed.Contains(key)) return false;
            }
        return true;
    }
    static void Cleanup(Window owner)
    {
        if (!Directory.Exists(dest)) throw new IOException("Choose your backup destination first.");
        var roots = Backups(dest); StackPanel b, a; var d = Sheet("Storage management", out b, out a); d.Owner = owner;
        Note(b, dest, true); Note(b, roots.Length + " backup folders   ·   " + Space(dest));
        Note(b, "Protect the newest backups across all profiles in this destination. Review older folders individually. ZIP archives are never selected.");
        var keep = new TextBox { Text = prefs.Keep.ToString(), Padding = new Thickness(8), Width = 90, HorizontalAlignment = HorizontalAlignment.Left }; b.Children.Add(keep);
        var list = new StackPanel(); var choices = new List<CheckBox>();
        Action refresh = () =>
        {
            choices.Clear(); list.Children.Clear(); int count;
            if (!int.TryParse(keep.Text, out count) || count < 1) { Note(list, "Keep at least one backup."); return; }
            foreach (var path in roots.Skip(count))
            {
                if (File.Exists(Path.Combine(path, StampFile)) && !string.IsNullOrEmpty(ReadStamp(path).Label)) continue;
                var item = Field(list, Path.GetFileName(path), false); item.Tag = path; choices.Add(item);
            }
            if (choices.Count == 0) Note(list, "No older folders.");
        };
        keep.TextChanged += (s, e) => refresh(); Act(b, "Save retention count", () => { int k; if (!int.TryParse(keep.Text, out k) || k < 1) throw new Exception("Enter a positive number."); prefs.Keep = k; SaveOptions(); }); b.Children.Add(list); refresh();
        Act(a, "Cancel", d.Close);
        Act(a, "Review removal", () =>
        {
            var selected = choices.Where(x => x.IsChecked == true).Select(x => (string)x.Tag).ToArray();
            if (selected.Length == 0) throw new Exception("Select an older backup.");
            if (MessageBox.Show(d, "Remove these backup folders? Windows may delete them permanently if recycling is unavailable.\n\n" + string.Join("\n", selected), "Confirm removal", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            foreach (string path in selected)
            {
                if (!string.IsNullOrEmpty(ReadStamp(path).Label) || !Managed(path) || !Backups(dest).Skip(int.Parse(keep.Text)).Contains(path, CI)) throw new IOException("Folder changed or contains unrelated files. Stopped at " + path);
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(path, Microsoft.VisualBasic.FileIO.UIOption.AllDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin, Microsoft.VisualBasic.FileIO.UICancelOption.ThrowException);
            }
            d.Close();
        });
        d.ShowDialog();
    }
}
