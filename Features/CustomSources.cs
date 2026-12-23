using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;

partial class Savepunkt
{
    static HashSet<string> directFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    static bool Available(string path) { return directFiles.Contains(path) ? File.Exists(path) : Directory.Exists(path); }
    static void AddSources(string[] paths)
    {
        int count = 0, skipped = 0; string first = "";
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var exclude = Patterns(prefs.Exclude); int omitted = 0;
        Get<TextBox>("Filter").Clear();
        try
        {
            loading = true;
            foreach (string raw in paths) try
                {
                    string p = Path.GetFullPath(raw);
                    if (p.Length <= 3 || p[1] != ':' || !char.IsLetter(p[0])) throw new IOException("Choose a local file or subfolder on a drive.");
                    if (!seen.Add(p)) continue;
                    bool file = File.Exists(p);
                    if (!file && !Directory.Exists(p)) throw new IOException("Unavailable source.");
                    if (Link(p) || LinkedParent(file ? Path.GetDirectoryName(p) : p)) throw new IOException("Links are skipped.");
                    if (!file && filters.ContainsKey(p)) throw new IOException("This folder already has a profile filter. Use Show to review it.");
                    if (dirs.Contains(p, CI) && directFiles.Contains(p) != file) throw new IOException("Source type has changed.");
                    if (file) directFiles.Add(p);
                    Add(p, false);
                    picks.Set(p, true); count++;
                    if (exclude.Any(rule => rule.IsMatch(p))) omitted++;
                }
                catch (Exception e) { skipped++; if (first == "") first = e.Message; }
        }
        finally { loading = false; SyncRows(); }
        Say(count + " selected   ·   " + skipped + " skipped" + (first == "" ? "" : "   ·   " + first) + (omitted == 0 ? "" : "   ·   " + omitted + " excluded by Backup options.") + " Check Preview before copying.");
        if (count > 0 && w.IsVisible) Items().Last().BringIntoView();
    }
    static void SetupSources()
    {
        Get<Button>("AddFiles").Click += (s, e) =>
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Title = "Select files to back up", Multiselect = true, CheckFileExists = true, DereferenceLinks = false, Filter = "All files (*.*)|*.*" };
            if (dialog.ShowDialog(w) == true) AddSources(dialog.FileNames);
        };
        Get<Button>("Extra").Click += (s, e) => { var folder = Pick(); if (folder != null) AddSources(new[] { folder }); };
        var grid = Get<Grid>("Main"); grid.AllowDrop = true;
        grid.PreviewDragOver += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effects = DragDropEffects.Copy; e.Handled = true; } };
        grid.PreviewDrop += (s, e) =>
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            e.Handled = true; var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths != null && grid.IsEnabled) AddSources(paths);
        };
    }
}
