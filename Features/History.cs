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
    static string[] HistoryLines()
    {
        string path = Path.Combine(store, "historikk.txt");
        return File.Exists(path) ? File.ReadAllLines(path).Reverse().Take(200).ToArray() : new string[0];
    }
    static void Record(string root, string result, long bytes)
    {
        CheckStorage();
        Directory.CreateDirectory(store);
        File.AppendAllText(Path.Combine(store, "historikk.txt"), DateTime.Now.ToString("dd.MM.yyyy HH:mm") + "\t" + result.Replace("\n", " ") + "\t" + SizeText(bytes) + "\t" + root + Environment.NewLine, System.Text.Encoding.UTF8);
    }
    static void Overview(bool history)
    {
        StackPanel b, a; var d = Sheet(history ? "History" : "Overview", out b, out a);
        if (!history)
        {
            Note(b, activeName, true); Note(b, Selected().Length + " active sources out of " + dirs.Count + " listed   ·   " + Saved().Length + " saved profiles");
            Note(b, "Destination", true); Note(b, dest ?? "Not selected");
            if (dest != null) Note(b, Space(dest));
            Act(b, "Preview selection", () => { d.Close(); Preview(); }, true);
        }
        Note(b, history ? "Latest 200 backups on this PC" : "Recent backups", true);
        var entries = HistoryLines(); if (entries.Length == 0) Note(b, "No backups recorded yet.");
        foreach (var line in entries.Take(history ? 200 : 3))
        {
            var x = line.Split('\t'); if (x.Length != 4) continue;
            Note(b, x[0] + "    ·    " + x[2], true); Note(b, x[1] + "\n" + x[3]);
            var report = Path.Combine(x[3], "Report.txt"); if (!File.Exists(report)) report = Path.Combine(x[3], "Rapport.txt");
            if (File.Exists(report)) Act(b, "View report", () => { StackPanel content, footer; var reportWindow = Sheet("Backup report", out content, out footer); reportWindow.Owner = d; Note(content, File.ReadAllText(report)); Act(footer, "Close", reportWindow.Close); reportWindow.ShowDialog(); });
            else Note(b, "Report unavailable."); if (File.Exists(Path.Combine(x[3], "Savepunkt.tsv"))) Act(b, "Verify, compare or export", () => ToolsFor(d, x[3]));
        }
        Act(a, "Close", d.Close); d.ShowDialog();
    }
}
