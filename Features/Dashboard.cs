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
        StackPanel b, a; var d = Sheet("Dashboard", out b, out a); d.Height = Math.Min(SystemParameters.WorkArea.Height, 730);
        var cards = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 }; b.Children.Add(cards);
        foreach (var item in new[] { new[] { "Selected sources", Selected().Length.ToString() }, new[] { "Free space", Free(dest) < 0 ? "Unavailable" : SizeText(Free(dest)) }, new[] { "Schedule", prefs.Frequency } })
        {
            var panel = new StackPanel(); Note(panel, item[0]); Note(panel, item[1], true);
            cards.Children.Add(new Border { Child = panel, Padding = new Thickness(10), Margin = new Thickness(3), CornerRadius = new CornerRadius(14), Background = Paint("E3E6FE") });
        }
        Note(b, activeName + "   ·   " + Saved().Length + " saved profiles   ·   " + (dest ?? "Choose a destination"), true);
        var last = HistoryLines().FirstOrDefault(); string[] parts = last == null ? new string[0] : last.Split('\t');
        Note(b, parts.Length < 4 ? "No backup history yet." : "Last run   ·   " + parts[0] + "   ·   " + parts[2] + "\n" + parts[1]);
        if (scheduleStatus != "") Note(b, scheduleStatus);
        var row = new WrapPanel(); b.Children.Add(row);
        if (parts.Length == 4 && File.Exists(Path.Combine(parts[3], "Savepunkt.tsv"))) Act(row, "Verify last backup", () => RunTool(d, "Verification", j => VerifyBackup(parts[3], j)), true);
        Act(row, "Preview selection", () => { d.Close(); Preview(); });
        Note(b, "Backup tools", true); Note(b, "Open any backup folder to verify its files, compare two indexes or export a ZIP.");
        var tools = new WrapPanel(); b.Children.Add(tools);
        Act(tools, "Open backup", () => { var root = Pick(); if (root != null) ToolsFor(d, root); }, true);
        Act(tools, "Storage management", () => Cleanup(d));
        Act(tools, "Installed games", () => { d.Close(); Games(null); });
        Note(b, "Automation and filters", true);
        Note(b, (prefs.Smart ? "Smart Backup" : "Full copies") + "   ·   " + Patterns(prefs.Exclude).Length + " exclusion rules");
        Act(b, "Backup options", () => { var old = prefs; Preferences(d); if (old != prefs) { d.Close(); w.Dispatcher.BeginInvoke(new Action(Dashboard)); } });
        Note(b, "Savepunkt " + AppVersion, true);
        var status = Note(b, UpdateStatus); var actions = new WrapPanel(); b.Children.Add(actions);
        var check = Act(actions, "Check for updates", () => { });
        check.Click += async (s, e) => { check.IsEnabled = false; status.Text = "Checking…"; await CheckRelease(); status.Text = UpdateStatus; check.IsEnabled = true; };
        Act(actions, "GitHub Releases", () => System.Diagnostics.Process.Start(ReleasePage));
        Act(a, "Close", d.Close); return d;
    }
}
