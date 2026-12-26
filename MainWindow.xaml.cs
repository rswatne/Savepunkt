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
    static Window w;
    static T Get<T>(string n) where T : FrameworkElement { return (T)w.FindName(n); }
    static string dest;
    static List<string> dirs = new List<string>();
    static void Setup()
    {
        Get<Button>("RefreshSizes").Click += (s, e) => { foreach (var c in Items()) QueueSize(c); RefreshSelectionSize(Selected()); };

        SetupHelp();
        Get<Button>("Library").Click += (s, e) => Library();
        Get<Button>("Profiles").Click += (s, e) => Profiles();
        Get<Button>("Personal").Click += (s, e) => Personal();
        Get<Button>("Overview").Click += (s, e) => Dashboard();
        Get<Button>("History").Click += (s, e) => Overview(true);
        Get<TextBox>("Filter").TextChanged += (s, e) => Count(false);
        Get<Button>("Preview").Click += (s, e) => Preview();
        Get<Button>("All").Click += (s, e) => { foreach (var c in Items().Where(x => x.Visibility == Visibility.Visible)) picks.Set((string)c.Tag, true); SyncRows(); };
        Get<Button>("None").Click += (s, e) => { picks.rules.Clear(); SyncRows(); };
        bool ascending = true;
        Get<Button>("Sort").Click += (s, e) =>
        {
            var list = Items().OrderBy(x => x.Content.ToString()).ToArray(); if (!ascending) Array.Reverse(list);
            var rows = Get<StackPanel>("Rows").Children; rows.Clear(); foreach (var item in list) rows.Add(item);
            ascending = !ascending; Get<Button>("Sort").Content = ascending ? "Sort A–Z" : "Sort Z–A";
        };
        Count();
    }
    static string Pick() { using (var d = new F.FolderBrowserDialog()) { return d.ShowDialog() == F.DialogResult.OK ? d.SelectedPath : null; } }
    static void Say(string t) { Get<TextBlock>("Status").Text = t; }
    static async void Run(string[] src, bool includeDatabase)
    {
        var panel = Get<Grid>("Main"); panel.IsEnabled = false;
        Get<ProgressBar>("Busy").IsIndeterminate = true;
        try
        {
            {
                Say("Looking for game saves…");
                var errors = new List<string>();
                var results = await Task.Run(() => ScanMatches(src, errors, includeDatabase));
                int before = dirs.Count;
                Get<TextBox>("Filter").Clear();
                foreach (var p in results) Add(p, false);
                Say(results.Length + " matches   ·   " + (dirs.Count - before) + " new folders   ·   " + errors.Count + " skipped. Review before selecting.");
            }
        }
        catch (Exception e) { Say("Stopped. " + e.Message); }
        finally { panel.IsEnabled = true; Get<ProgressBar>("Busy").IsIndeterminate = false; }
    }
}
