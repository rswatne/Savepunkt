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
    static HashSet<string> projectTypes = new HashSet<string>(new[] { ".stl", ".3mf", ".step", ".stp", ".fcstd", ".scad", ".iges", ".igs", ".obj", ".gcode", ".blend", ".dxf", ".dwg", ".f3d", ".ipt", ".sldprt", ".sldasm" }, StringComparer.OrdinalIgnoreCase);
    static string[] Projects(string dir, List<string> log) { return Walk(dir, log, false).Where(x => projectTypes.Contains(Path.GetExtension(x))).ToArray(); }
    static void Personal()
    {
        StackPanel b, a; var d = Sheet("Personal folders", out b, out a);
        Note(b, "Choose entire folders", true); Note(b, "Includes all files in selected folders. You can refine your selection in the folder tree.");
        var places = new Dictionary<string, string> { { "Documents", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) }, { "Desktop", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) }, { "Pictures", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) }, { "Videos", Environment.GetFolderPath(Environment.SpecialFolder.MyVideos) }, { "Music", Environment.GetFolderPath(Environment.SpecialFolder.MyMusic) }, { "Downloads", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads") } };
        var boxes = new List<CheckBox>();
        foreach (var kv in places.Where(x => Directory.Exists(x.Value)))
        {
            var box = new CheckBox { Content = kv.Key + "   ·   " + kv.Value, Tag = kv.Value, Margin = new Thickness(5, 8, 5, 8) }; boxes.Add(box); b.Children.Add(box);
        }
        Note(b, "CAD and 3D files only", true);
        Note(b, "Choose one project folder to find .3mf, .stl, .step, .FCStd, .scad, .blend and other project files. New files are detected before each backup.");
        var scan = new Button { Content = "Scan project folder", Margin = new Thickness(0, 5, 0, 5) }; b.Children.Add(scan);
        var info = Note(b, ""); string source = null; string[] files = null; bool busy = false;
        d.Closing += (s, e) => e.Cancel = busy;
        scan.Click += async (s, e) =>
        {
            var dir = Pick(); if (dir == null || dir.Length <= 3) return;
            busy = true; d.IsEnabled = false; info.Text = "Scanning…"; source = null; files = null;
            try { var log = new List<string>(); files = await Task.Run(() => Projects(dir, log)); source = dir; info.Text = files.Length + " project files in " + dir + "   ·   " + log.Count + " skipped"; }
            catch (Exception ex) { info.Text = ex.Message; }
            finally { busy = false; d.IsEnabled = true; }
        };
        Act(a, "Cancel", d.Close); Act(a, "Add selected", () =>
        {
            var full = boxes.Where(x => x.IsChecked == true).Select(x => (string)x.Tag).ToArray();
            if (full.Length == 0 && (files == null || files.Length == 0)) throw new Exception("Choose a folder or scan for project files first.");
            bool project = files != null && files.Length > 0;
            if (full.Any(p => filters.Keys.Any(k => Under(k, p)) || (project && Under(source, p)))) throw new Exception("Choose either the entire folder or the filtered selection. They overlap.");
            if (project && filters.ContainsKey(source) && !projectRoots.Contains(source)) throw new Exception("This folder has an active app filter.");
            if (project && Selected().Any(p => Under(source, p) && !filters.ContainsKey(p))) throw new Exception("Deselect the project folder or its parent first.");
            foreach (var path in full) { Add(path, false); picks.Set(path, true); }
            if (project)
            {
                projectRoots.Add(source); filters[source] = files; Add(source, false); picks.Set(source, true);
                var row = Items().First(x => string.Equals((string)x.Tag, source, StringComparison.OrdinalIgnoreCase)); QueueSize(row); row.Content = "CAD and 3D   ·   " + files.Length + " files";
                if (openTrees.ContainsKey(row)) Details(row);
            }
            Get<TextBox>("Filter").Clear(); SyncRows(); d.Close(); Say("Selection updated. Click Show to review files.");
        }, true); d.ShowDialog();
    }
}
